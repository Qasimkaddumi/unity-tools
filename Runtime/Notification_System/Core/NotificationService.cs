using Kaddumi.UnityTools.GlobalEvents;
using Kaddumi.UnityTools.Notifications.Data;
using Kaddumi.UnityTools.Notifications.Interfaces;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Core
{
    /// <summary>
    /// Plain-C# domain service that owns the registered providers and routes each call by
    /// capability: local scheduling goes to the first <see cref="ILocalNotificationProvider"/>,
    /// push operations fan out to every <see cref="IPushNotificationProvider"/> (like analytics
    /// events), and incoming notifications from all providers merge into one stream.
    /// <c>NotificationManager</c> is only the MonoBehaviour host that feeds it providers.
    /// </summary>
    public class NotificationService
    {
        private readonly List<INotificationProvider> providers = new List<INotificationProvider>();
        private readonly Dictionary<string, string> pushTokens = new Dictionary<string, string>();
        private readonly List<ReceivedNotification> pendingOpened = new List<ReceivedNotification>();
        private readonly NotificationConfig config;
        private readonly Func<DateTime> clock;

        private Action<ReceivedNotification> openedHandlers;

        public IReadOnlyList<INotificationProvider> Providers => providers;

        /// <summary>Push tokens received so far, keyed by provider name.</summary>
        public IReadOnlyDictionary<string, string> PushTokens => pushTokens;

        /// <summary>Last known permission state of the primary provider.</summary>
        public NotificationPermission Permission { get; private set; } = NotificationPermission.NotDetermined;

        /// <summary>The first notification the user opened this session, usually the one that launched the app.</summary>
        public ReceivedNotification LaunchNotification { get; private set; }

        public bool CanScheduleLocal => FindLocal() != null;
        public bool HasPushProvider => FindPush().Count > 0;

        /// <summary>A notification arrived while the app was in the foreground.</summary>
        public event Action<ReceivedNotification> OnNotificationReceived;

        /// <summary>
        /// The user tapped a notification. Notifications opened before anyone subscribes (the one
        /// that cold-started the app fires before game code runs) are held and delivered to the
        /// first subscriber, so deep links from a cold start aren't lost.
        /// </summary>
        public event Action<ReceivedNotification> OnNotificationOpened
        {
            add
            {
                openedHandlers += value;
                FlushPendingOpened(value);
            }
            remove => openedHandlers -= value;
        }

        /// <summary>A push provider received or rotated its token: (provider name, token).</summary>
        public event Action<string, string> OnPushTokenChanged;

        public event Action<NotificationPermission> OnPermissionChanged;

        /// <param name="config">Defaults, channels and quiet hours. Optional.</param>
        /// <param name="clock">Local-time source; injectable for tests. Defaults to <see cref="DateTime.Now"/>.</param>
        public NotificationService(NotificationConfig config = null, Func<DateTime> clock = null)
        {
            this.config = config;
            this.clock = clock ?? (() => DateTime.Now);
        }

        // --- Registration -----------------------------------------------------

        public void RegisterProvider(INotificationProvider provider, Action onComplete)
        {
            if (provider == null)
            {
                onComplete?.Invoke();
                return;
            }

            provider.OnReceived += HandleReceived;
            if (provider is IPushNotificationProvider push)
            {
                push.OnPushTokenChanged += token => HandleToken(push, token);
                push.SetConsent(PushConsent); // before Initialize, so nothing registers without consent
            }

            providers.Add(provider);
            provider.Initialize(() =>
            {
                if (provider is IPushNotificationProvider p && !string.IsNullOrEmpty(p.PushToken))
                {
                    HandleToken(p, p.PushToken);
                }
                RefreshPermission();
                onComplete?.Invoke();
            });
        }

        // --- Permission -------------------------------------------------------

        /// <summary>Re-reads the permission state (e.g. after the user returns from system settings).</summary>
        public NotificationPermission RefreshPermission()
        {
            var primary = PrimaryProvider();
            SetPermission(primary != null ? primary.GetPermissionStatus() : NotificationPermission.NotDetermined);
            return Permission;
        }

        /// <summary>
        /// Asks every provider for permission in turn (push SDKs often need their own call to
        /// register), and reports the primary provider's answer.
        /// </summary>
        public void RequestPermission(Action<NotificationPermission> onComplete)
        {
            var primary = PrimaryProvider();
            if (primary == null)
            {
                onComplete?.Invoke(NotificationPermission.NotDetermined);
                return;
            }

            var queue = new List<INotificationProvider> { primary };
            foreach (var p in providers)
            {
                if (p != primary) queue.Add(p);
            }

            var primaryResult = NotificationPermission.NotDetermined;
            RequestNext(0);

            void RequestNext(int index)
            {
                if (index >= queue.Count)
                {
                    SetPermission(primaryResult);
                    onComplete?.Invoke(primaryResult);
                    return;
                }

                queue[index].RequestPermission(result =>
                {
                    if (index == 0) primaryResult = result;
                    RequestNext(index + 1);
                });
            }
        }

        public void OpenSettings() => PrimaryProvider()?.OpenSettings();

        // --- Local notifications ---------------------------------------------

        public void RegisterChannel(NotificationChannel channel)
        {
            if (channel == null || string.IsNullOrEmpty(channel.Id)) return;
            foreach (var local in FindLocals()) local.RegisterChannel(channel);
        }

        /// <summary>Registers every channel from the config, plus a fallback "default" channel when it has none.</summary>
        public void RegisterConfiguredChannels()
        {
            if (config != null && config.Channels != null && config.Channels.Count > 0)
            {
                foreach (var channel in config.Channels) RegisterChannel(channel);
            }
            else
            {
                RegisterChannel(new NotificationChannel());
            }
        }

        /// <summary>
        /// Schedules a local notification. Fills the ID, channel, icons and foreground option from
        /// the config, moves the first fire out of quiet hours, and rolls a repeating trigger whose
        /// start is in the past forward to its next occurrence.
        /// </summary>
        public void Schedule(NotificationRequest request, Action<NotificationResult> onComplete)
        {
            var local = FindLocal();
            if (local == null)
            {
                onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.ProviderNotAvailable,
                    "No registered provider can schedule local notifications."));
                return;
            }

            if (!TryPrepare(request, out var prepared, out var error))
            {
                onComplete?.Invoke(NotificationResult.Fail(error));
                return;
            }

            if (Permission == NotificationPermission.Denied)
            {
                Debug.LogWarning($"[Notifications] Scheduling {prepared} while notifications are denied; " +
                                 "it won't be shown unless the user enables them.");
            }

            local.Schedule(prepared, onComplete);
        }

        public void Cancel(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            foreach (var local in FindLocals()) local.Cancel(id);
        }

        public void CancelAll()
        {
            foreach (var local in FindLocals()) local.CancelAll();
        }

        public void ClearDelivered()
        {
            foreach (var local in FindLocals()) local.ClearDelivered();
        }

        public void SetBadge(int count)
        {
            foreach (var local in FindLocals())
            {
                if ((local.Capabilities & NotificationCapability.Badges) != 0) local.SetBadge(Mathf.Max(0, count));
            }
        }

        public NotificationStatus GetStatus(string id)
        {
            var local = FindLocal();
            return local != null && !string.IsNullOrEmpty(id) ? local.GetStatus(id) : NotificationStatus.Unknown;
        }

        /// <summary>Validates <paramref name="request"/> and returns a copy with every default filled in.</summary>
        public bool TryPrepare(NotificationRequest request, out NotificationRequest prepared, out NotificationError error)
        {
            prepared = null;
            error = default;

            if (request == null)
            {
                error = new NotificationError(NotificationErrorType.InvalidRequest, "Request is null.");
                return false;
            }
            if (string.IsNullOrEmpty(request.Title) && string.IsNullOrEmpty(request.Body))
            {
                error = new NotificationError(NotificationErrorType.InvalidRequest,
                    $"Notification '{request.Id}' needs a title or a body.");
                return false;
            }

            var r = request.Clone();
            var now = clock();

            if (string.IsNullOrEmpty(r.Id)) r.Id = NotificationIds.NewId();
            if (string.IsNullOrEmpty(r.ChannelId)) r.ChannelId = DefaultChannelId;
            if (string.IsNullOrEmpty(r.SmallIcon) && config != null) r.SmallIcon = config.DefaultSmallIcon;
            if (string.IsNullOrEmpty(r.LargeIcon) && config != null) r.LargeIcon = config.DefaultLargeIcon;
            if (!r.ShowInForeground.HasValue) r.ShowInForeground = config == null || config.ShowInForeground;
            r.Trigger ??= NotificationTrigger.Immediate();

            // A repeating schedule that started in the past continues from its next occurrence;
            // a one-shot in the past is a mistake worth reporting.
            if (r.Trigger.Kind == NotificationTrigger.TriggerKind.DateTime && r.Trigger.FireAt <= now)
            {
                if (!r.Trigger.Repeats || r.Trigger.RepeatInterval.Value <= TimeSpan.Zero)
                {
                    error = new NotificationError(NotificationErrorType.InvalidRequest,
                        $"Notification '{r.Id}' fire time {r.Trigger.FireAt} is in the past.");
                    return false;
                }

                var interval = r.Trigger.RepeatInterval.Value;
                long skips = (now - r.Trigger.FireAt).Ticks / interval.Ticks + 1;
                r.Trigger = r.Trigger.WithFireTime(r.Trigger.FireAt + TimeSpan.FromTicks(interval.Ticks * skips));
            }

            if (r.RespectQuietHours && r.Trigger.Kind != NotificationTrigger.TriggerKind.Immediate)
            {
                var fire = r.Trigger.ResolveFireTime(now);
                var shifted = ApplyQuietHours(fire);
                if (shifted != fire) r.Trigger = r.Trigger.WithFireTime(shifted);
            }

            prepared = r;
            return true;
        }

        /// <summary>Moves <paramref name="fireTime"/> to the end of the config's quiet hours if it falls inside them.</summary>
        public DateTime ApplyQuietHours(DateTime fireTime)
        {
            if (config == null || !config.QuietHoursEnabled) return fireTime;

            int start = Mathf.Clamp(config.QuietStartHour, 0, 23);
            int end = Mathf.Clamp(config.QuietEndHour, 0, 23);
            if (start == end) return fireTime;

            int hour = fireTime.Hour;
            bool wraps = start > end; // e.g. 22 -> 8 crosses midnight
            bool inside = wraps ? hour >= start || hour < end : hour >= start && hour < end;
            if (!inside) return fireTime;

            var endToday = fireTime.Date.AddHours(end);
            return endToday > fireTime ? endToday : endToday.AddDays(1);
        }

        public string DefaultChannelId => config != null ? config.DefaultChannelId : "default";

        // --- Push -------------------------------------------------------------

        /// <summary>Whether push providers may register with their backends. True unless consent is withheld.</summary>
        public bool PushConsent { get; private set; } = true;

        /// <summary>
        /// Passes the user's push consent to every push provider. Set it before registering providers when
        /// consent is required, so they don't register on init. Push operations fail while it is false.
        /// </summary>
        public void SetPushConsent(bool granted)
        {
            PushConsent = granted;
            foreach (var provider in providers)
            {
                if (provider is IPushNotificationProvider push) push.SetConsent(granted);
            }
        }

        /// <summary>True when at least one push provider supports <paramref name="capability"/>.</summary>
        public bool SupportsPush(NotificationCapability capability)
        {
            foreach (var push in FindPush())
            {
                if ((push.Capabilities & capability) != 0) return true;
            }
            return false;
        }

        public void SubscribeToTopic(string topic, Action<NotificationResult> onComplete) =>
            FanOutPush(NotificationCapability.Topics, (p, cb) => p.SubscribeToTopic(topic, cb), onComplete);

        public void UnsubscribeFromTopic(string topic, Action<NotificationResult> onComplete) =>
            FanOutPush(NotificationCapability.Topics, (p, cb) => p.UnsubscribeFromTopic(topic, cb), onComplete);

        public void SetExternalUserId(string userId, Action<NotificationResult> onComplete) =>
            FanOutPush(NotificationCapability.UserTags, (p, cb) => p.SetExternalUserId(userId, cb), onComplete);

        public void SetTag(string key, string value, Action<NotificationResult> onComplete) =>
            FanOutPush(NotificationCapability.UserTags, (p, cb) => p.SetTag(key, value, cb), onComplete);

        /// <summary>
        /// Runs <paramref name="call"/> on every push provider with <paramref name="capability"/>.
        /// Completes once all have answered, with the first failure or success.
        /// </summary>
        private void FanOutPush(NotificationCapability capability,
            Action<IPushNotificationProvider, Action<NotificationResult>> call, Action<NotificationResult> onComplete)
        {
            var targets = new List<IPushNotificationProvider>();
            foreach (var push in FindPush())
            {
                if ((push.Capabilities & capability) != 0) targets.Add(push);
            }

            if (targets.Count == 0)
            {
                onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.ProviderNotAvailable,
                    $"No registered push provider supports {capability}."));
                return;
            }

            if (!PushConsent)
            {
                onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.PermissionDenied,
                    "Push is on hold until the user gives consent."));
                return;
            }

            int remaining = targets.Count;
            NotificationResult? firstFailure = null;
            foreach (var target in targets)
            {
                call(target, result =>
                {
                    if (!result.Success && firstFailure == null) firstFailure = result;
                    remaining--;
                    if (remaining == 0) onComplete?.Invoke(firstFailure ?? NotificationResult.Ok());
                });
            }
        }

        // --- Incoming ---------------------------------------------------------

        /// <summary>Polls providers for a notification the user tapped to launch or resume the app.</summary>
        public void CheckOpenedNotifications()
        {
            foreach (var provider in providers)
            {
                if (provider.TryGetOpenedNotification(out var opened) && opened != null)
                {
                    DispatchOpened(opened);
                }
            }
        }

        private void HandleReceived(ReceivedNotification notification)
        {
            if (notification == null) return;

            if (notification.OpenedByUser)
            {
                DispatchOpened(notification);
                return;
            }

            GlobalEventSystem.Raise(new NotificationReceivedEvent { Notification = notification });
            OnNotificationReceived?.Invoke(notification);
        }

        private void DispatchOpened(ReceivedNotification notification)
        {
            LaunchNotification ??= notification;
            GlobalEventSystem.Raise(new NotificationOpenedEvent { Notification = notification });

            if (openedHandlers == null)
            {
                pendingOpened.Add(notification);
                return;
            }
            openedHandlers.Invoke(notification);
        }

        private void FlushPendingOpened(Action<ReceivedNotification> handler)
        {
            if (handler == null || pendingOpened.Count == 0) return;
            var pending = new List<ReceivedNotification>(pendingOpened);
            pendingOpened.Clear();
            foreach (var n in pending) handler(n);
        }

        private void HandleToken(IPushNotificationProvider provider, string token)
        {
            if (string.IsNullOrEmpty(token)) return;
            if (pushTokens.TryGetValue(provider.Name, out var known) && known == token) return;

            pushTokens[provider.Name] = token;
            GlobalEventSystem.Raise(new PushTokenChangedEvent { ProviderName = provider.Name, Token = token });
            OnPushTokenChanged?.Invoke(provider.Name, token);
        }

        private void SetPermission(NotificationPermission permission)
        {
            if (permission == Permission) return;
            Permission = permission;
            OnPermissionChanged?.Invoke(permission);
        }

        // --- Lookup -----------------------------------------------------------

        /// <summary>The provider that answers permission questions: the local one if any, else the first.</summary>
        private INotificationProvider PrimaryProvider()
        {
            var local = FindLocal();
            if (local != null) return local;
            return providers.Count > 0 ? providers[0] : null;
        }

        private ILocalNotificationProvider FindLocal()
        {
            foreach (var p in providers)
            {
                if (p is ILocalNotificationProvider local && (p.Capabilities & NotificationCapability.Local) != 0)
                    return local;
            }
            return null;
        }

        private List<ILocalNotificationProvider> FindLocals()
        {
            var result = new List<ILocalNotificationProvider>();
            foreach (var p in providers)
            {
                if (p is ILocalNotificationProvider local && (p.Capabilities & NotificationCapability.Local) != 0)
                    result.Add(local);
            }
            return result;
        }

        private List<IPushNotificationProvider> FindPush()
        {
            var result = new List<IPushNotificationProvider>();
            foreach (var p in providers)
            {
                if (p is IPushNotificationProvider push && (p.Capabilities & NotificationCapability.Push) != 0)
                    result.Add(push);
            }
            return result;
        }
    }
}
