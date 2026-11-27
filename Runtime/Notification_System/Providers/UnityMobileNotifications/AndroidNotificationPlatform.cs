#if UNITY_MOBILE_NOTIFICATIONS_INSTALLED && UNITY_ANDROID && !UNITY_EDITOR
using Kaddumi.UnityTools.Notifications.Core;
using System;
using Unity.Notifications.Android;
using UnityEngine;
// Both namespaces define NotificationStatus; aliases win over namespace imports.
using NotificationStatus = Kaddumi.UnityTools.Notifications.Core.NotificationStatus;
using UmnStatus = Unity.Notifications.Android.NotificationStatus;

namespace Kaddumi.UnityTools.Notifications.Providers
{
    /// <summary>
    /// Android side of <see cref="UnityMobileNotificationsProvider"/>, on top of
    /// <c>AndroidNotificationCenter</c>. String IDs become ints through
    /// <see cref="NotificationIds.ToInt"/>, and the string ID plus the payload travel in the
    /// notification's IntentData.
    /// </summary>
    internal sealed class AndroidNotificationPlatform : IMobileNotificationPlatform
    {
        private string lastOpenedKey;

        public NotificationCapability Capabilities => NotificationCapability.Local | NotificationCapability.Channels;
        public int MaxPendingNotifications => int.MaxValue;
        public string PushToken => null;

        public event Action<ReceivedNotification> Received;
        public event Action<string> PushTokenChanged { add { } remove { } }

        public void Initialize()
        {
            AndroidNotificationCenter.Initialize();
            AndroidNotificationCenter.OnNotificationReceived += data => Received?.Invoke(Map(data, false));
        }

        // Unity Mobile Notifications doesn't do push on Android.
        public void SetPushConsent(bool granted) { }

        public NotificationPermission GetPermissionStatus()
        {
            switch (AndroidNotificationCenter.UserPermissionToPost)
            {
                case PermissionStatus.Allowed:
                    return NotificationPermission.Granted;
                case PermissionStatus.Denied:
                case PermissionStatus.DeniedDontAskAgain:
                case PermissionStatus.NotificationsBlockedForApp:
                    return NotificationPermission.Denied;
                default:
                    return NotificationPermission.NotDetermined;
            }
        }

        public void RequestPermission(Action<NotificationPermission> onComplete)
        {
            // Below Android 13 permission is granted at install, and the request finishes at once.
            var request = new PermissionRequest();
            MobileNotificationPolling.PollUntil(
                () => request.Status != PermissionStatus.RequestPending,
                () => onComplete?.Invoke(GetPermissionStatus()));
        }

        public void OpenSettings() => AndroidNotificationCenter.OpenNotificationSettings();

        public void RegisterChannel(NotificationChannel channel)
        {
            AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel
            {
                Id = channel.Id,
                Name = string.IsNullOrEmpty(channel.Name) ? channel.Id : channel.Name,
                Description = channel.Description ?? string.Empty,
                Importance = MapImportance(channel.Importance),
                EnableVibration = channel.EnableVibration,
                EnableLights = channel.EnableLights,
                CanShowBadge = channel.ShowBadge
            });
        }

        public NotificationResult Schedule(NotificationRequest request, DateTime now)
        {
            var data = request.Data != null
                ? new System.Collections.Generic.Dictionary<string, string>(request.Data)
                : new System.Collections.Generic.Dictionary<string, string>();
            data[NotificationIds.IdKey] = request.Id;

            var notification = new AndroidNotification
            {
                Title = request.Title,
                Text = request.Body,
                FireTime = request.Trigger.ResolveFireTime(now),
                RepeatInterval = request.Trigger.RepeatInterval,
                IntentData = NotificationIds.EncodeData(data),
                ShowInForeground = request.ShowInForeground ?? true,
                ShowTimestamp = true
            };
            if (!string.IsNullOrEmpty(request.SmallIcon)) notification.SmallIcon = request.SmallIcon;
            if (!string.IsNullOrEmpty(request.LargeIcon)) notification.LargeIcon = request.LargeIcon;
            if (!string.IsNullOrEmpty(request.Group)) notification.Group = request.Group;
            if (request.Badge.HasValue) notification.Number = request.Badge.Value;

            try
            {
                int id = NotificationIds.ToInt(request.Id);
                AndroidNotificationCenter.CancelNotification(id); // same ID replaces
                AndroidNotificationCenter.SendNotificationWithExplicitID(notification, request.ChannelId, id);
                return NotificationResult.Ok(request.Id);
            }
            catch (Exception e)
            {
                return NotificationResult.Fail(NotificationErrorType.Platform, e.Message);
            }
        }

        public void Cancel(string id) => AndroidNotificationCenter.CancelNotification(NotificationIds.ToInt(id));
        public void CancelAll() => AndroidNotificationCenter.CancelAllScheduledNotifications();
        public void ClearDelivered() => AndroidNotificationCenter.CancelAllDisplayedNotifications();

        public NotificationStatus GetStatus(string id)
        {
            switch (AndroidNotificationCenter.CheckScheduledNotificationStatus(NotificationIds.ToInt(id)))
            {
                case UmnStatus.Scheduled: return NotificationStatus.Scheduled;
                case UmnStatus.Delivered: return NotificationStatus.Delivered;
                case UmnStatus.Unknown: return NotificationStatus.NotFound;
                default: return NotificationStatus.Unknown;
            }
        }

        // Launcher badges on Android follow delivered notifications (and AndroidNotification.Number).
        public void SetBadge(int count) { }

        public bool TryGetOpenedNotification(out ReceivedNotification notification)
        {
            notification = null;
            var intent = AndroidNotificationCenter.GetLastNotificationIntent();
            if (intent == null) return false;

            // The same intent is returned until the app is opened another way; report it once.
            string key = $"{intent.Id}:{intent.Notification.FireTime.Ticks}";
            if (key == lastOpenedKey) return false;
            lastOpenedKey = key;

            notification = Map(intent, true);
            return true;
        }

        private static ReceivedNotification Map(AndroidNotificationIntentData intent, bool opened)
        {
            var n = intent.Notification;
            var data = NotificationIds.DecodeData(n.IntentData);
            if (!data.TryGetValue(NotificationIds.IdKey, out var id)) id = intent.Id.ToString();
            data.Remove(NotificationIds.IdKey);

            return new ReceivedNotification
            {
                Id = id,
                Title = n.Title,
                Body = n.Text,
                ChannelId = intent.Channel,
                Source = NotificationSource.Local,
                OpenedByUser = opened,
                ProviderName = UnityMobileNotificationsProvider.ProviderName,
                Data = data
            };
        }

        private static Importance MapImportance(NotificationImportance importance)
        {
            switch (importance)
            {
                case NotificationImportance.Low: return Importance.Low;
                case NotificationImportance.High: return Importance.High;
                default: return Importance.Default;
            }
        }
    }
}
#endif
