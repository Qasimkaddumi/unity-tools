using Kaddumi.UnityTools.Notifications.Core;
using Kaddumi.UnityTools.Notifications.Interfaces;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Providers
{
    /// <summary>
    /// Simulates local and push notifications without a device, for the editor and for tests.
    /// Scheduled notifications "fire" in Play Mode by logging and raising
    /// <see cref="INotificationProvider.OnReceived"/> as if they arrived in the foreground; use
    /// <see cref="SimulatePush"/>, <see cref="SimulateOpen"/> and <see cref="SimulateLaunch"/> to test
    /// handlers for pushes, taps and cold starts. Mirrors the Debug auth and analytics providers.
    /// </summary>
    public class DebugNotificationProvider : ILocalNotificationProvider, IPushNotificationProvider
    {
        public const string ProviderName = "Debug";

        private sealed class Pending
        {
            public NotificationRequest Request;
            public DateTime FireTime;
        }

        private readonly Dictionary<string, Pending> scheduled = new Dictionary<string, Pending>();
        private readonly Dictionary<string, NotificationRequest> delivered = new Dictionary<string, NotificationRequest>();
        private readonly HashSet<string> topics = new HashSet<string>();
        private readonly Dictionary<string, string> tags = new Dictionary<string, string>();
        private readonly NotificationPermission simulatedAnswer;
        private readonly bool logToConsole;
        private readonly Func<DateTime> clock;
        private ReceivedNotification launchNotification;
        private DebugNotificationTicker ticker;

        public string Name => ProviderName;
        public bool IsInitialized { get; private set; }
        public NotificationCapability Capabilities =>
            NotificationCapability.Local | NotificationCapability.Push | NotificationCapability.Channels |
            NotificationCapability.Badges | NotificationCapability.Topics | NotificationCapability.UserTags;
        public int MaxPendingNotifications => int.MaxValue;

        public NotificationPermission Permission { get; private set; } = NotificationPermission.NotDetermined;
        public string PushToken { get; private set; }
        public int Badge { get; private set; }
        public string ExternalUserId { get; private set; }
        public IReadOnlyCollection<string> Topics => topics;
        public IReadOnlyDictionary<string, string> Tags => tags;
        public IReadOnlyCollection<string> ScheduledIds => scheduled.Keys;
        public Dictionary<string, NotificationChannel> Channels { get; } = new Dictionary<string, NotificationChannel>();

        public event Action<ReceivedNotification> OnReceived;
        public event Action<string> OnPushTokenChanged;

        /// <param name="simulatedAnswer">What the fake permission prompt answers.</param>
        /// <param name="autoTick">Fire due notifications automatically in Play Mode. Tests pass false and call <see cref="Tick"/>.</param>
        /// <param name="clock">Local-time source; defaults to <see cref="DateTime.Now"/>.</param>
        public DebugNotificationProvider(NotificationPermission simulatedAnswer = NotificationPermission.Granted,
            bool autoTick = true, bool logToConsole = true, Func<DateTime> clock = null)
        {
            this.simulatedAnswer = simulatedAnswer;
            this.logToConsole = logToConsole;
            this.clock = clock ?? (() => DateTime.Now);

            if (autoTick && Application.isPlaying)
            {
                ticker = DebugNotificationTicker.Create(this);
            }
        }

        /// <summary>Last consent passed in; without it the provider holds back its push token.</summary>
        public bool PushConsent { get; private set; } = true;

        public void Initialize(Action onComplete)
        {
            IsInitialized = true;
            if (PushConsent) PushToken = NewToken();
            Log($"Initialized (push token {PushToken ?? "held until consent"})");
            onComplete?.Invoke();
        }

        public void SetConsent(bool granted)
        {
            PushConsent = granted;
            if (granted && IsInitialized && PushToken == null)
            {
                PushToken = NewToken();
                Log($"Consent given, push token {PushToken}");
                OnPushTokenChanged?.Invoke(PushToken);
            }
        }

        private static string NewToken() => "debug-" + Guid.NewGuid().ToString("N").Substring(0, 12);

        public NotificationPermission GetPermissionStatus() => Permission;

        public void RequestPermission(Action<NotificationPermission> onComplete)
        {
            if (Permission == NotificationPermission.NotDetermined) Permission = simulatedAnswer;
            Log($"Permission request answered: {Permission}");
            onComplete?.Invoke(Permission);
        }

        public void OpenSettings() => Log("OpenSettings (no-op in the editor)");

        public void RegisterChannel(NotificationChannel channel)
        {
            Channels[channel.Id] = channel;
        }

        public void Schedule(NotificationRequest request, Action<NotificationResult> onComplete)
        {
            var now = clock();
            scheduled[request.Id] = new Pending { Request = request, FireTime = request.Trigger.ResolveFireTime(now) };
            delivered.Remove(request.Id);
            Log($"Scheduled {request}, fires at {scheduled[request.Id].FireTime:T}");
            onComplete?.Invoke(NotificationResult.Ok(request.Id));

            if (request.Trigger.Kind == NotificationTrigger.TriggerKind.Immediate) Tick(now);
        }

        public void Cancel(string id)
        {
            scheduled.Remove(id);
            delivered.Remove(id);
        }

        public void CancelAll() => scheduled.Clear();
        public void ClearDelivered() => delivered.Clear();

        public NotificationStatus GetStatus(string id)
        {
            if (scheduled.ContainsKey(id)) return NotificationStatus.Scheduled;
            return delivered.ContainsKey(id) ? NotificationStatus.Delivered : NotificationStatus.NotFound;
        }

        public void SetBadge(int count) => Badge = count;

        public bool TryGetOpenedNotification(out ReceivedNotification notification)
        {
            notification = launchNotification;
            launchNotification = null;
            return notification != null;
        }

        // --- Push -------------------------------------------------------------

        public void SubscribeToTopic(string topic, Action<NotificationResult> onComplete)
        {
            topics.Add(topic);
            Log($"Subscribed to topic '{topic}'");
            onComplete?.Invoke(NotificationResult.Ok());
        }

        public void UnsubscribeFromTopic(string topic, Action<NotificationResult> onComplete)
        {
            topics.Remove(topic);
            onComplete?.Invoke(NotificationResult.Ok());
        }

        public void SetExternalUserId(string userId, Action<NotificationResult> onComplete)
        {
            ExternalUserId = userId;
            onComplete?.Invoke(NotificationResult.Ok());
        }

        public void SetTag(string key, string value, Action<NotificationResult> onComplete)
        {
            if (value == null) tags.Remove(key);
            else tags[key] = value;
            onComplete?.Invoke(NotificationResult.Ok());
        }

        // --- Simulation -------------------------------------------------------

        /// <summary>Delivers every scheduled notification due at <paramref name="now"/>.</summary>
        public void Tick(DateTime now)
        {
            if (scheduled.Count == 0) return;

            var due = new List<Pending>();
            foreach (var pending in scheduled.Values)
            {
                if (pending.FireTime <= now) due.Add(pending);
            }

            foreach (var pending in due)
            {
                var request = pending.Request;
                if (request.Trigger.Repeats && request.Trigger.RepeatInterval.Value > TimeSpan.Zero)
                {
                    pending.FireTime += request.Trigger.RepeatInterval.Value;
                }
                else
                {
                    scheduled.Remove(request.Id);
                }
                delivered[request.Id] = request;
                if (request.Badge.HasValue) Badge = request.Badge.Value;

                Log($"Delivered {request}: {request.Body}");
                OnReceived?.Invoke(ToReceived(request, NotificationSource.Local, false));
            }
        }

        /// <summary>Simulates the push backend rotating this device's token.</summary>
        public void SimulateTokenRefresh()
        {
            PushToken = NewToken();
            Log($"Push token refreshed: {PushToken}");
            OnPushTokenChanged?.Invoke(PushToken);
        }

        /// <summary>Simulates a push arriving while the app is in the foreground.</summary>
        public void SimulatePush(string title, string body, Dictionary<string, string> data = null, string id = null)
        {
            var request = new NotificationRequest(id ?? NotificationIds.NewId(), title, body) { Data = data };
            Log($"Simulated push {request}");
            OnReceived?.Invoke(ToReceived(request, NotificationSource.Push, false));
        }

        /// <summary>Simulates the user tapping a notification while the app is running.</summary>
        public void SimulateOpen(string title, string body, Dictionary<string, string> data = null, string id = null,
            NotificationSource source = NotificationSource.Local, string actionId = null)
        {
            var request = new NotificationRequest(id ?? NotificationIds.NewId(), title, body) { Data = data };
            var received = ToReceived(request, source, true);
            received.ActionId = actionId;
            OnReceived?.Invoke(received);
        }

        /// <summary>
        /// Simulates the app having been launched by tapping a notification. It is reported the next
        /// time the service polls for opened notifications (at startup or on resume).
        /// </summary>
        public void SimulateLaunch(string title, string body, Dictionary<string, string> data = null, string id = null,
            NotificationSource source = NotificationSource.Local)
        {
            var request = new NotificationRequest(id ?? NotificationIds.NewId(), title, body) { Data = data };
            launchNotification = ToReceived(request, source, true);
        }

        private static ReceivedNotification ToReceived(NotificationRequest request, NotificationSource source, bool opened) =>
            new ReceivedNotification
            {
                Id = request.Id,
                Title = request.Title,
                Subtitle = request.Subtitle,
                Body = request.Body,
                ChannelId = request.ChannelId,
                Source = source,
                OpenedByUser = opened,
                ProviderName = ProviderName,
                Data = request.Data != null ? new Dictionary<string, string>(request.Data) : new Dictionary<string, string>()
            };

        private void Log(string message)
        {
            if (logToConsole) Debug.Log($"[Notifications:Debug] {message}");
        }

        internal DateTime Now => clock();
    }

    /// <summary>Hidden Play Mode object that fires the Debug provider's due notifications.</summary>
    internal sealed class DebugNotificationTicker : MonoBehaviour
    {
        private DebugNotificationProvider provider;
        private float nextCheck;

        public static DebugNotificationTicker Create(DebugNotificationProvider provider)
        {
            // HideInHierarchy (not DontSave) so the object is destroyed when Play Mode ends.
            var go = new GameObject("[DebugNotificationTicker]") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            var ticker = go.AddComponent<DebugNotificationTicker>();
            ticker.provider = provider;
            return ticker;
        }

        private void Update()
        {
            if (provider == null || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.25f;
            provider.Tick(provider.Now);
        }
    }
}
