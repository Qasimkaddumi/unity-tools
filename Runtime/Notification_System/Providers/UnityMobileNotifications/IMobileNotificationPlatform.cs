using Kaddumi.UnityTools.Notifications.Core;
using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Providers
{
    /// <summary>
    /// One platform's half of <see cref="UnityMobileNotificationsProvider"/>. Android and iOS
    /// differ enough (int vs string IDs, channels vs threads, how permission is asked) that each
    /// gets its own adapter; the provider picks one at compile time.
    /// </summary>
    internal interface IMobileNotificationPlatform
    {
        NotificationCapability Capabilities { get; }
        int MaxPendingNotifications { get; }
        string PushToken { get; }

        event Action<ReceivedNotification> Received;
        event Action<string> PushTokenChanged;

        void Initialize();
        void SetPushConsent(bool granted);
        NotificationPermission GetPermissionStatus();
        void RequestPermission(Action<NotificationPermission> onComplete);
        void OpenSettings();

        void RegisterChannel(NotificationChannel channel);
        NotificationResult Schedule(NotificationRequest request, DateTime now);
        void Cancel(string id);
        void CancelAll();
        void ClearDelivered();
        NotificationStatus GetStatus(string id);
        void SetBadge(int count);

        bool TryGetOpenedNotification(out ReceivedNotification notification);
    }

    internal static class MobileNotificationPolling
    {
        /// <summary>
        /// Checks <paramref name="isDone"/> every 100 ms on the main thread (Unity's synchronization
        /// context resumes awaits there), then runs <paramref name="onDone"/>. Used for the native
        /// permission requests, which expose a finished flag instead of a callback.
        /// </summary>
        public static async void PollUntil(Func<bool> isDone, Action onDone, float timeoutSeconds = 300f)
        {
            float waited = 0f;
            try
            {
                while (!isDone() && waited < timeoutSeconds)
                {
                    await Task.Delay(100);
                    waited += 0.1f;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[Notifications] Permission polling failed: {e.Message}");
            }
            onDone?.Invoke();
        }
    }
}
