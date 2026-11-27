using Kaddumi.UnityTools.Notifications.Core;
using Kaddumi.UnityTools.Notifications.Interfaces;
using System;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Providers
{
    /// <summary>
    /// Local notifications on Android and iOS through Unity's Mobile Notifications package
    /// (<c>com.unity.mobile.notifications</c>). On iOS it can also register for remote
    /// notifications, exposing the APNs device token and receiving pushes sent straight through APNs.
    ///
    /// <para>The platform code compiles only when the <c>UNITY_MOBILE_NOTIFICATIONS_INSTALLED</c> scripting
    /// define is set in Player Settings, like the other SDK providers. In the editor and
    /// on other platforms it is a graceful no-op; add the Debug provider to try notifications in the editor.</para>
    /// </summary>
    public class UnityMobileNotificationsProvider : ILocalNotificationProvider, IPushNotificationProvider
    {
        public const string ProviderName = "UnityMobileNotifications";

        private readonly IMobileNotificationPlatform platform;

        public string Name => ProviderName;
        public bool IsInitialized { get; private set; }

        public NotificationCapability Capabilities => platform != null ? platform.Capabilities : NotificationCapability.None;
        public int MaxPendingNotifications => platform != null ? platform.MaxPendingNotifications : int.MaxValue;
        public string PushToken => platform?.PushToken;

        public event Action<ReceivedNotification> OnReceived;
        public event Action<string> OnPushTokenChanged;

        public UnityMobileNotificationsProvider(bool registerForPushOnIos = false, bool provisionalOnIos = false)
        {
#if UNITY_MOBILE_NOTIFICATIONS_INSTALLED && UNITY_ANDROID && !UNITY_EDITOR
            platform = new AndroidNotificationPlatform();
#elif UNITY_MOBILE_NOTIFICATIONS_INSTALLED && UNITY_IOS && !UNITY_EDITOR
            platform = new IosNotificationPlatform(registerForPushOnIos, provisionalOnIos);
#else
            platform = null;
#endif
        }

        public void Initialize(Action onComplete)
        {
            if (platform == null)
            {
#if !UNITY_MOBILE_NOTIFICATIONS_INSTALLED
                Debug.LogWarning("[Notifications] UNITY_MOBILE_NOTIFICATIONS_INSTALLED isn't defined; local notifications are " +
                                 "disabled. Install com.unity.mobile.notifications and add the define in Player Settings.");
#elif !UNITY_EDITOR
                Debug.Log("[Notifications] Unity Mobile Notifications only runs on Android and iOS.");
#endif
                onComplete?.Invoke();
                return;
            }

            try
            {
                platform.Initialize();
                platform.Received += n => OnReceived?.Invoke(n);
                platform.PushTokenChanged += token => OnPushTokenChanged?.Invoke(token);
                IsInitialized = true;
                Debug.Log("[Notifications] Unity Mobile Notifications initialized");
            }
            catch (Exception e)
            {
                Debug.LogError($"[Notifications] Unity Mobile Notifications failed to initialize: {e.Message}");
            }
            onComplete?.Invoke();
        }

        public void SetConsent(bool granted) => platform?.SetPushConsent(granted);

        public NotificationPermission GetPermissionStatus() =>
            IsInitialized ? platform.GetPermissionStatus() : NotificationPermission.NotDetermined;

        public void RequestPermission(Action<NotificationPermission> onComplete)
        {
            if (!IsInitialized)
            {
                onComplete?.Invoke(NotificationPermission.NotDetermined);
                return;
            }
            platform.RequestPermission(onComplete);
        }

        public void OpenSettings()
        {
            if (IsInitialized) platform.OpenSettings();
        }

        public void RegisterChannel(NotificationChannel channel)
        {
            if (IsInitialized) platform.RegisterChannel(channel);
        }

        public void Schedule(NotificationRequest request, Action<NotificationResult> onComplete)
        {
            if (!IsInitialized)
            {
                onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.NotInitialized,
                    "Unity Mobile Notifications isn't available on this platform."));
                return;
            }
            onComplete?.Invoke(platform.Schedule(request, DateTime.Now));
        }

        public void Cancel(string id)
        {
            if (IsInitialized) platform.Cancel(id);
        }

        public void CancelAll()
        {
            if (IsInitialized) platform.CancelAll();
        }

        public void ClearDelivered()
        {
            if (IsInitialized) platform.ClearDelivered();
        }

        public NotificationStatus GetStatus(string id) =>
            IsInitialized ? platform.GetStatus(id) : NotificationStatus.Unknown;

        public void SetBadge(int count)
        {
            if (IsInitialized) platform.SetBadge(count);
        }

        public bool TryGetOpenedNotification(out ReceivedNotification notification)
        {
            notification = null;
            return IsInitialized && platform.TryGetOpenedNotification(out notification);
        }

        // APNs has no topics or tags on the device side; target devices by token from your server.

        public void SubscribeToTopic(string topic, Action<NotificationResult> onComplete) => Unsupported(onComplete);
        public void UnsubscribeFromTopic(string topic, Action<NotificationResult> onComplete) => Unsupported(onComplete);
        public void SetExternalUserId(string userId, Action<NotificationResult> onComplete) => Unsupported(onComplete);
        public void SetTag(string key, string value, Action<NotificationResult> onComplete) => Unsupported(onComplete);

        private static void Unsupported(Action<NotificationResult> onComplete) =>
            onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.Unsupported,
                "Unity Mobile Notifications doesn't support topics or tags."));
    }
}
