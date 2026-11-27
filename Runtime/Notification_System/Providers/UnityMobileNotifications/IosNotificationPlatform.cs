#if UNITY_MOBILE_NOTIFICATIONS_INSTALLED && UNITY_IOS && !UNITY_EDITOR
using Kaddumi.UnityTools.Notifications.Core;
using System;
using System.Collections.Generic;
using Unity.Notifications.iOS;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Providers
{
    /// <summary>
    /// iOS side of <see cref="UnityMobileNotificationsProvider"/>, on top of
    /// <c>iOSNotificationCenter</c>. iOS identifies notifications by string, so IDs map directly,
    /// and the payload goes into UserInfo. When push registration is on, the APNs device token
    /// comes back from the authorization request and the provider also acts as a push provider.
    /// </summary>
    internal sealed class IosNotificationPlatform : IMobileNotificationPlatform
    {
        private readonly bool registerForPush;
        private readonly bool provisional;
        private bool pushConsent = true;
        private bool initialized;
        private string lastOpenedKey;

        private bool ShouldRegisterForPush => registerForPush && pushConsent;

        public IosNotificationPlatform(bool registerForPush, bool provisional)
        {
            this.registerForPush = registerForPush;
            this.provisional = provisional;
        }

        public NotificationCapability Capabilities =>
            NotificationCapability.Local | NotificationCapability.Badges |
            (registerForPush ? NotificationCapability.Push : NotificationCapability.None);

        public int MaxPendingNotifications => 64;
        public string PushToken { get; private set; }

        public event Action<ReceivedNotification> Received;
        public event Action<string> PushTokenChanged;

        public void Initialize()
        {
            iOSNotificationCenter.OnNotificationReceived += n => Received?.Invoke(Map(n, false, null));
            iOSNotificationCenter.OnRemoteNotificationReceived += n => Received?.Invoke(Map(n, false, null));

            initialized = true;
            FetchTokenIfAuthorized();
        }

        public void SetPushConsent(bool granted)
        {
            bool wasAllowed = pushConsent;
            pushConsent = granted;
            if (granted && !wasAllowed && initialized) FetchTokenIfAuthorized();
        }

        /// <summary>Already authorized (e.g. in an earlier session): register for push without a prompt.</summary>
        private void FetchTokenIfAuthorized()
        {
            var status = GetPermissionStatus();
            if (ShouldRegisterForPush && (status == NotificationPermission.Granted || status == NotificationPermission.Provisional))
            {
                RequestPermission(null);
            }
        }

        public NotificationPermission GetPermissionStatus()
        {
            switch (iOSNotificationCenter.GetNotificationSettings().AuthorizationStatus)
            {
                case AuthorizationStatus.Authorized:
                case AuthorizationStatus.Ephemeral:
                    return NotificationPermission.Granted;
                case AuthorizationStatus.Provisional:
                    return NotificationPermission.Provisional;
                case AuthorizationStatus.Denied:
                    return NotificationPermission.Denied;
                default:
                    return NotificationPermission.NotDetermined;
            }
        }

        public void RequestPermission(Action<NotificationPermission> onComplete)
        {
            var options = AuthorizationOption.Alert | AuthorizationOption.Badge | AuthorizationOption.Sound;
            if (provisional) options |= AuthorizationOption.Provisional;

            var request = new AuthorizationRequest(options, ShouldRegisterForPush);
            MobileNotificationPolling.PollUntil(() => request.IsFinished, () =>
            {
                if (!string.IsNullOrEmpty(request.Error))
                {
                    Debug.LogWarning($"[Notifications] iOS authorization error: {request.Error}");
                }

                string token = request.DeviceToken;
                request.Dispose();

                if (!string.IsNullOrEmpty(token) && token != PushToken)
                {
                    PushToken = token;
                    PushTokenChanged?.Invoke(token);
                }
                onComplete?.Invoke(GetPermissionStatus());
            });
        }

        public void OpenSettings() => iOSNotificationCenter.OpenNotificationSettings();

        // iOS has no channels; the channel ID becomes the thread identifier at schedule time.
        public void RegisterChannel(NotificationChannel channel) { }

        public NotificationResult Schedule(NotificationRequest request, DateTime now)
        {
            var presentation = PresentationOption.Alert | PresentationOption.Sound;
            if (request.Badge.HasValue) presentation |= PresentationOption.Badge;

            var notification = new iOSNotification(request.Id)
            {
                Title = request.Title,
                Subtitle = request.Subtitle,
                Body = request.Body,
                ShowInForeground = request.ShowInForeground ?? true,
                ForegroundPresentationOption = presentation,
                ThreadIdentifier = request.ChannelId,
                Trigger = BuildTrigger(request, now)
            };
            if (request.Badge.HasValue) notification.Badge = request.Badge.Value;
            if (request.Data != null)
            {
                foreach (var pair in request.Data) notification.UserInfo[pair.Key] = pair.Value;
            }

            try
            {
                if (iOSNotificationCenter.GetScheduledNotifications().Length >= MaxPendingNotifications)
                {
                    Debug.LogWarning($"[Notifications] iOS already has {MaxPendingNotifications} pending notifications; " +
                                     "it keeps only the soonest ones, so later notifications may be dropped.");
                }
                iOSNotificationCenter.ScheduleNotification(notification); // same identifier replaces
                return NotificationResult.Ok(request.Id);
            }
            catch (Exception e)
            {
                return NotificationResult.Fail(NotificationErrorType.Platform, e.Message);
            }
        }

        /// <summary>
        /// Maps our trigger onto iOS: one-shots become a calendar date or a time interval; daily and
        /// hourly repeats become calendar triggers matching the time of day; other repeats become a
        /// repeating time interval, which on iOS always first fires one interval after scheduling.
        /// </summary>
        private static iOSNotificationTrigger BuildTrigger(NotificationRequest request, DateTime now)
        {
            var trigger = request.Trigger;
            var fire = trigger.ResolveFireTime(now);
            var delay = fire - now;
            if (delay < TimeSpan.FromSeconds(1)) delay = TimeSpan.FromSeconds(1);

            if (!trigger.Repeats)
            {
                if (trigger.Kind == NotificationTrigger.TriggerKind.DateTime && fire > now)
                {
                    return new iOSNotificationCalendarTrigger
                    {
                        Year = fire.Year, Month = fire.Month, Day = fire.Day,
                        Hour = fire.Hour, Minute = fire.Minute, Second = fire.Second,
                        Repeats = false
                    };
                }
                return new iOSNotificationTimeIntervalTrigger { TimeInterval = delay, Repeats = false };
            }

            var interval = trigger.RepeatInterval.Value;
            if (interval == TimeSpan.FromDays(1))
            {
                return new iOSNotificationCalendarTrigger { Hour = fire.Hour, Minute = fire.Minute, Second = fire.Second, Repeats = true };
            }
            if (interval == TimeSpan.FromHours(1))
            {
                return new iOSNotificationCalendarTrigger { Minute = fire.Minute, Second = fire.Second, Repeats = true };
            }

            if (interval < TimeSpan.FromMinutes(1)) interval = TimeSpan.FromMinutes(1); // iOS minimum for repeats
            if ((delay - interval).Duration() > TimeSpan.FromSeconds(1))
            {
                Debug.LogWarning($"[Notifications] iOS can't start a {interval} repeat at a custom time; " +
                                 $"'{request.Id}' will first fire {interval} from now instead of {delay}.");
            }
            return new iOSNotificationTimeIntervalTrigger { TimeInterval = interval, Repeats = true };
        }

        public void Cancel(string id)
        {
            iOSNotificationCenter.RemoveScheduledNotification(id);
            iOSNotificationCenter.RemoveDeliveredNotification(id);
        }

        public void CancelAll() => iOSNotificationCenter.RemoveAllScheduledNotifications();
        public void ClearDelivered() => iOSNotificationCenter.RemoveAllDeliveredNotifications();

        public NotificationStatus GetStatus(string id)
        {
            foreach (var n in iOSNotificationCenter.GetScheduledNotifications())
            {
                if (n.Identifier == id) return NotificationStatus.Scheduled;
            }
            foreach (var n in iOSNotificationCenter.GetDeliveredNotifications())
            {
                if (n.Identifier == id) return NotificationStatus.Delivered;
            }
            return NotificationStatus.NotFound;
        }

        public void SetBadge(int count) => iOSNotificationCenter.ApplicationBadge = count;

        public bool TryGetOpenedNotification(out ReceivedNotification notification)
        {
            notification = null;
            var responded = iOSNotificationCenter.GetLastRespondedNotification();
            if (responded == null) return false;

            string action = iOSNotificationCenter.GetLastRespondedNotificationAction();
            string key = $"{responded.Identifier}:{action}";
            if (key == lastOpenedKey) return false;
            lastOpenedKey = key;

            notification = Map(responded, true, action);
            return true;
        }

        private static ReceivedNotification Map(iOSNotification n, bool opened, string action)
        {
            var data = n.UserInfo != null ? new Dictionary<string, string>(n.UserInfo) : new Dictionary<string, string>();
            return new ReceivedNotification
            {
                Id = n.Identifier,
                Title = n.Title,
                Subtitle = n.Subtitle,
                Body = n.Body,
                ChannelId = n.ThreadIdentifier,
                Source = n.Trigger is iOSNotificationPushTrigger ? NotificationSource.Push : NotificationSource.Local,
                OpenedByUser = opened,
                ActionId = string.IsNullOrEmpty(action) ? null : action,
                ProviderName = UnityMobileNotificationsProvider.ProviderName,
                Data = data
            };
        }
    }
}
#endif
