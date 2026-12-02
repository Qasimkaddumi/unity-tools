using Kaddumi.UnityTools.Notifications.Core;
using System;

namespace Kaddumi.UnityTools.Notifications.Interfaces
{
    /// <summary>
    /// Contract every notification backend implements. On its own it covers permission and
    /// incoming notifications; a provider adds <see cref="ILocalNotificationProvider"/> to schedule
    /// notifications on the device and/or <see cref="IPushNotificationProvider"/> to receive remote
    /// ones. <see cref="Core.NotificationService"/> checks which interfaces a provider implements
    /// and routes each call accordingly, so a backend implements only what it supports.
    /// </summary>
    public interface INotificationProvider
    {
        /// <summary>Short display name used in logs and on received notifications.</summary>
        string Name { get; }

        bool IsInitialized { get; }

        NotificationCapability Capabilities { get; }

        void Initialize(Action onComplete);

        /// <summary>The current permission state, read without showing UI.</summary>
        NotificationPermission GetPermissionStatus();

        /// <summary>Shows the system permission prompt if the user hasn't decided yet.</summary>
        void RequestPermission(Action<NotificationPermission> onComplete);

        /// <summary>Opens the app's notification page in system settings (to recover from a denial).</summary>
        void OpenSettings();

        /// <summary>
        /// Raised when a notification is delivered while the app is in the foreground, or when the
        /// user taps one while the app is running (<see cref="ReceivedNotification.OpenedByUser"/>).
        /// </summary>
        event Action<ReceivedNotification> OnReceived;

        /// <summary>
        /// Returns the notification the user tapped to launch or resume the app, once. Polled by the
        /// service at startup and on every resume, because platforms don't raise an event for it.
        /// Returns false when there's nothing new.
        /// </summary>
        bool TryGetOpenedNotification(out ReceivedNotification notification);
    }
}
