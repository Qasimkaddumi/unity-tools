using Kaddumi.UnityTools.Notifications.Core;
using System;

namespace Kaddumi.UnityTools.Notifications.Interfaces
{
    /// <summary>A provider that schedules notifications on the device itself.</summary>
    public interface ILocalNotificationProvider : INotificationProvider
    {
        /// <summary>
        /// How many notifications the platform keeps pending (iOS keeps the soonest 64 and drops
        /// the rest). <see cref="int.MaxValue"/> when there is no practical limit.
        /// </summary>
        int MaxPendingNotifications { get; }

        /// <summary>Creates or updates a channel. A no-op on platforms without channels.</summary>
        void RegisterChannel(NotificationChannel channel);

        /// <summary>
        /// Schedules <paramref name="request"/>, replacing any pending notification with the same ID.
        /// The request arrives with its ID, channel and defaults already filled by the service.
        /// </summary>
        void Schedule(NotificationRequest request, Action<NotificationResult> onComplete);

        /// <summary>Cancels a pending notification and removes it from the tray if it was shown.</summary>
        void Cancel(string id);

        /// <summary>Cancels every pending notification this app scheduled.</summary>
        void CancelAll();

        /// <summary>Removes delivered notifications from the tray without touching pending ones.</summary>
        void ClearDelivered();

        NotificationStatus GetStatus(string id);

        /// <summary>Sets the app icon badge. 0 clears it.</summary>
        void SetBadge(int count);
    }
}
