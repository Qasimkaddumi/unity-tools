using Kaddumi.UnityTools.Auth;
using Kaddumi.UnityTools.Auth.Core;
using Kaddumi.UnityTools.Consent;
using Kaddumi.UnityTools.Notifications.Core;
using Kaddumi.UnityTools.Notifications.Data;
using Kaddumi.UnityTools.Notifications.Providers;
using Kaddumi.UnityTools.Services;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications
{
    /// <summary>
    /// MonoBehaviour host for the notification system. Registers the provider assets selected in
    /// the inspector and exposes a small, SDK-agnostic API for game code. Structurally identical
    /// to <c>AuthManager</c>: it owns a <see cref="NotificationService"/> and initializes as an
    /// <see cref="IService"/>.
    ///
    /// <para>It also handles the app lifecycle: it checks for a tapped notification at startup and
    /// on every resume, optionally clears the badge, and schedules the config's comeback reminder
    /// when the app goes to the background (cancelling it when the player returns).</para>
    /// </summary>
    public class NotificationManager : MonoBehaviour, IService
    {
        public static NotificationManager Instance { get; private set; }

        public NotificationService Service { get; private set; }

        [Header("Configuration")]
        [Tooltip("Channels, defaults, quiet hours and startup behaviour. Optional; sensible defaults are used without it.")]
        [SerializeField] private NotificationConfig config;

        [Tooltip("Authored notifications that game code schedules by string ID, e.g. Schedule(\"daily_reward\").")]
        [SerializeField] private NotificationLibrary library;

        [Tooltip("Assign provider ScriptableObjects (e.g. Unity Mobile Notifications, Debug). Local scheduling uses the " +
                 "first provider that supports it; push operations go to every push provider.")]
        [SerializeField] private List<NotificationProviderSO> providers = new List<NotificationProviderSO>();

        /// <summary>A notification arrived while the app was in the foreground.</summary>
        public event Action<ReceivedNotification> OnNotificationReceived;

        /// <summary>
        /// The user tapped a notification. A notification that launched the app before anyone
        /// subscribed is delivered to the first subscriber, so subscribing late still sees it.
        /// </summary>
        public event Action<ReceivedNotification> OnNotificationOpened
        {
            add
            {
                if (Service != null) Service.OnNotificationOpened += value;
                else earlyOpenedHandlers += value;
            }
            remove
            {
                if (Service != null) Service.OnNotificationOpened -= value;
                earlyOpenedHandlers -= value;
            }
        }

        /// <summary>A push provider received or rotated its token: (provider name, token).</summary>
        public event Action<string, string> OnPushTokenChanged;

        public event Action<NotificationPermission> OnPermissionChanged;

        private Action<ReceivedNotification> earlyOpenedHandlers;
        private bool isReady;

        public bool IsReady => isReady;
        public NotificationPermission Permission => Service?.Permission ?? NotificationPermission.NotDetermined;
        public bool IsPermissionGranted =>
            Permission == NotificationPermission.Granted || Permission == NotificationPermission.Provisional;
        public ReceivedNotification LaunchNotification => Service?.LaunchNotification;
        public IReadOnlyDictionary<string, string> PushTokens => Service?.PushTokens;
        public NotificationLibrary Library => library;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Initialize(Action onComplete)
        {
            Service = new NotificationService(config);
            Service.OnNotificationReceived += n => OnNotificationReceived?.Invoke(n);
            Service.OnPushTokenChanged += (provider, token) => OnPushTokenChanged?.Invoke(provider, token);
            Service.OnPermissionChanged += p => OnPermissionChanged?.Invoke(p);
            if (earlyOpenedHandlers != null)
            {
                Service.OnNotificationOpened += earlyOpenedHandlers;
                earlyOpenedHandlers = null;
            }

            // Push consent must be known before providers initialize, so none registers early.
            Service.SetPushConsent(ResolvePushConsent());
            if (config != null && config.RequireConsentForPush && ConsentService.Instance != null)
            {
                ConsentService.Instance.OnConsentChanged += HandleConsentChanged;
            }

            var selected = new List<NotificationProviderSO>();
            foreach (var providerSO in providers)
            {
                if (providerSO != null) selected.Add(providerSO);
            }

            if (selected.Count == 0)
            {
                Debug.LogWarning("[NotificationManager] No notification providers assigned in the inspector.");
                FinalizeInitialization(onComplete);
                return;
            }

            int remaining = selected.Count;
            foreach (var providerSO in selected)
            {
                Service.RegisterProvider(providerSO.CreateProvider(), () =>
                {
                    remaining--;
                    if (remaining == 0) FinalizeInitialization(onComplete);
                });
            }
        }

        private void FinalizeInitialization(Action onComplete)
        {
            Service.RegisterConfiguredChannels();
            isReady = true;

            HandleAppOpened();

            if (config != null && config.SyncAuthUserId && AuthManager.Instance != null)
            {
                AuthManager.Instance.OnSignedIn += HandleSignedIn;
                AuthManager.Instance.OnSignedOut += HandleSignedOut;
                SyncAuthUser();
            }

            // Don't hold up startup on the permission prompt: the user may take a while to answer,
            // and ServiceLocator would time out waiting.
            onComplete?.Invoke();

            if (config != null && config.RequestPermissionOnStart &&
                Service.Permission == NotificationPermission.NotDetermined)
            {
                RequestPermission();
            }
        }

        private void OnDestroy()
        {
            if (ConsentService.Instance != null) ConsentService.Instance.OnConsentChanged -= HandleConsentChanged;
            if (AuthManager.Instance != null)
            {
                AuthManager.Instance.OnSignedIn -= HandleSignedIn;
                AuthManager.Instance.OnSignedOut -= HandleSignedOut;
            }
        }

        // --- Consent and auth -------------------------------------------------

        private bool ResolvePushConsent()
        {
            if (config == null || !config.RequireConsentForPush) return true;
            if (ConsentService.Instance == null)
            {
                Debug.LogWarning("[NotificationManager] RequireConsentForPush is on but there's no ConsentService; push stays off.");
                return false;
            }
            return ConsentService.Instance.IsConsentGranted;
        }

        private void HandleConsentChanged(bool granted)
        {
            Service.SetPushConsent(granted);
            Debug.Log($"[NotificationManager] Push consent {(granted ? "granted" : "withdrawn")}.");
            if (granted) SyncAuthUser(); // a user ID set while consent was pending was refused
        }

        private void HandleSignedIn(AuthUser user) => SyncAuthUser();

        private void HandleSignedOut()
        {
            if (CanSyncUserId()) Service.SetExternalUserId(null, WrapLog(null));
        }

        private void SyncAuthUser()
        {
            var user = AuthManager.Instance != null ? AuthManager.Instance.CurrentUser : null;
            if (user != null && CanSyncUserId()) Service.SetExternalUserId(user.UserId, WrapLog(null));
        }

        private bool CanSyncUserId() =>
            isReady && config != null && config.SyncAuthUserId && Service.PushConsent &&
            Service.SupportsPush(NotificationCapability.UserTags);

        private void OnApplicationPause(bool paused)
        {
            if (!isReady) return;
            if (paused) ScheduleComebackReminder();
            else HandleAppOpened();
        }

        /// <summary>Runs at startup and on every resume.</summary>
        private void HandleAppOpened()
        {
            Service.RefreshPermission();
            Service.CheckOpenedNotifications();

            if (config != null)
            {
                if (config.ComebackReminder != null) Service.Cancel(config.ComebackReminder.ResolvedId);
                if (config.ClearBadgeOnOpen) Service.SetBadge(0);
                if (config.ClearDeliveredOnOpen) Service.ClearDelivered();
            }
        }

        private void ScheduleComebackReminder()
        {
            if (config == null || config.ComebackReminder == null) return;
            Schedule(config.ComebackReminder);
        }

        // --- Public API -------------------------------------------------------

        public void RequestPermission(Action<NotificationPermission> onComplete = null)
        {
            if (!EnsureReady()) { onComplete?.Invoke(NotificationPermission.NotDetermined); return; }
            Service.RequestPermission(result =>
            {
                Debug.Log($"[NotificationManager] Notification permission: {result}");
                onComplete?.Invoke(result);
            });
        }

        /// <summary>Opens the app's notification settings so a user who denied permission can turn it on.</summary>
        public void OpenSettings()
        {
            if (EnsureReady()) Service.OpenSettings();
        }

        public void Schedule(NotificationRequest request, Action<NotificationResult> onComplete = null)
        {
            if (!EnsureReady())
            {
                onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.NotInitialized,
                    "NotificationManager isn't initialized yet."));
                return;
            }
            Service.Schedule(request, WrapLog(onComplete));
        }

        /// <summary>Schedules an authored definition with its own timing; <paramref name="args"/> fill {placeholders}.</summary>
        public void Schedule(NotificationDefinition definition, IDictionary<string, string> args = null,
            Action<NotificationResult> onComplete = null)
        {
            if (definition == null)
            {
                onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.InvalidRequest, "Definition is null."));
                return;
            }
            Schedule(definition.CreateRequest(args), onComplete);
        }

        /// <summary>Schedules an authored definition to fire after <paramref name="delay"/> instead of its own timing.</summary>
        public void Schedule(NotificationDefinition definition, TimeSpan delay, IDictionary<string, string> args = null,
            Action<NotificationResult> onComplete = null)
        {
            if (definition == null)
            {
                onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.InvalidRequest, "Definition is null."));
                return;
            }
            Schedule(definition.CreateRequest(delay, args), onComplete);
        }

        /// <summary>Schedules a definition from the library by its ID.</summary>
        public void Schedule(string definitionId, IDictionary<string, string> args = null,
            Action<NotificationResult> onComplete = null)
        {
            if (TryGetDefinition(definitionId, out var definition, onComplete)) Schedule(definition, args, onComplete);
        }

        /// <summary>Schedules a definition from the library by its ID, firing after <paramref name="delay"/>.</summary>
        public void Schedule(string definitionId, TimeSpan delay, IDictionary<string, string> args = null,
            Action<NotificationResult> onComplete = null)
        {
            if (TryGetDefinition(definitionId, out var definition, onComplete)) Schedule(definition, delay, args, onComplete);
        }

        /// <summary>Shows a notification right away.</summary>
        public void Show(string title, string body, Action<NotificationResult> onComplete = null) =>
            Schedule(new NotificationRequest(null, title, body), onComplete);

        public void Cancel(string id)
        {
            if (EnsureReady()) Service.Cancel(id);
        }

        public void CancelAll()
        {
            if (EnsureReady()) Service.CancelAll();
        }

        public void ClearDelivered()
        {
            if (EnsureReady()) Service.ClearDelivered();
        }

        public void SetBadge(int count)
        {
            if (EnsureReady()) Service.SetBadge(count);
        }

        public NotificationStatus GetStatus(string id) =>
            Service != null ? Service.GetStatus(id) : NotificationStatus.Unknown;

        public void RegisterChannel(NotificationChannel channel)
        {
            if (EnsureReady()) Service.RegisterChannel(channel);
        }

        // Push (fans out to every push provider that supports the operation).

        public void SubscribeToTopic(string topic, Action<NotificationResult> onComplete = null) =>
            RunPush(onComplete, cb => Service.SubscribeToTopic(topic, cb));

        public void UnsubscribeFromTopic(string topic, Action<NotificationResult> onComplete = null) =>
            RunPush(onComplete, cb => Service.UnsubscribeFromTopic(topic, cb));

        public void SetExternalUserId(string userId, Action<NotificationResult> onComplete = null) =>
            RunPush(onComplete, cb => Service.SetExternalUserId(userId, cb));

        public void SetTag(string key, string value, Action<NotificationResult> onComplete = null) =>
            RunPush(onComplete, cb => Service.SetTag(key, value, cb));

        // --- Helpers ----------------------------------------------------------

        private bool TryGetDefinition(string id, out NotificationDefinition definition, Action<NotificationResult> onComplete)
        {
            definition = null;
            if (library != null && library.TryGet(id, out definition)) return true;

            string message = library == null
                ? $"No NotificationLibrary assigned; can't resolve '{id}'."
                : $"NotificationLibrary '{library.name}' has no definition '{id}'.";
            Debug.LogWarning($"[NotificationManager] {message}");
            onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.InvalidRequest, message));
            return false;
        }

        private void RunPush(Action<NotificationResult> onComplete, Action<Action<NotificationResult>> call)
        {
            if (!EnsureReady())
            {
                onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.NotInitialized,
                    "NotificationManager isn't initialized yet."));
                return;
            }
            call(WrapLog(onComplete));
        }

        private bool EnsureReady()
        {
            if (Service != null && isReady) return true;
            Debug.LogWarning("[NotificationManager] Called before initialization finished.");
            return false;
        }

        private static Action<NotificationResult> WrapLog(Action<NotificationResult> inner)
        {
            return result =>
            {
                if (!result.Success) Debug.LogWarning($"[NotificationManager] Notification operation failed: {result.Error}");
                inner?.Invoke(result);
            };
        }

        [ContextMenu("Test/Show Notification Now")]
        private void TestShowNow()
        {
            Show("Test notification", $"Sent at {DateTime.Now:T}",
                r => Debug.Log($"[NotificationManager] Test show success={r.Success} id={r.Id} {r.Error}"));
        }

        [ContextMenu("Test/Schedule In 10 Seconds")]
        private void TestScheduleIn10()
        {
            Schedule(new NotificationRequest("test_10s", "Scheduled test", "Fired 10 seconds after scheduling",
                    NotificationTrigger.In(TimeSpan.FromSeconds(10))) { RespectQuietHours = false },
                r => Debug.Log($"[NotificationManager] Test schedule success={r.Success} id={r.Id} {r.Error}"));
        }

        [ContextMenu("Test/Request Permission")]
        private void TestRequestPermission() => RequestPermission();

        [ContextMenu("Test/Simulate Push (Debug provider)")]
        private void TestSimulatePush() =>
            FindDebugProvider()?.SimulatePush("Simulated push", "Sent from the NotificationManager context menu",
                new Dictionary<string, string> { { "screen", "shop" } });

        [ContextMenu("Test/Simulate Tap (Debug provider)")]
        private void TestSimulateOpen() =>
            FindDebugProvider()?.SimulateOpen("Simulated tap", "The user opened this notification",
                new Dictionary<string, string> { { "screen", "shop" } });

        private DebugNotificationProvider FindDebugProvider()
        {
            if (Service != null)
            {
                foreach (var provider in Service.Providers)
                {
                    if (provider is DebugNotificationProvider debug) return debug;
                }
            }
            Debug.LogWarning("[NotificationManager] Add a Debug notification provider and enter Play Mode to simulate notifications.");
            return null;
        }
    }
}
