using System;

namespace Kaddumi.UnityTools.Notifications.Core
{
    /// <summary>Whether the user lets the app post notifications.</summary>
    public enum NotificationPermission
    {
        NotDetermined, // The user hasn't been asked yet
        Denied,
        Granted,
        Provisional    // iOS: delivered quietly to Notification Center until the user decides
    }

    /// <summary>What a provider can do. The service routes each call to a provider that reports the capability.</summary>
    [Flags]
    public enum NotificationCapability
    {
        None = 0,
        Local = 1 << 0,     // Schedule notifications on the device
        Push = 1 << 1,      // Receive remote notifications and expose a push token
        Channels = 1 << 2,  // Android notification channels
        Badges = 1 << 3,    // App icon badge count
        Topics = 1 << 4,    // Topic subscriptions (e.g. FCM)
        UserTags = 1 << 5,  // External user ID / tags (e.g. OneSignal)
        Actions = 1 << 6    // Action buttons
    }

    /// <summary>Where a received notification came from.</summary>
    public enum NotificationSource
    {
        Local,
        Push
    }

    /// <summary>How intrusive a channel's notifications are (maps to Android channel importance).</summary>
    public enum NotificationImportance
    {
        Low,     // No sound, shown in the shade only
        Default, // Sound, no heads-up
        High     // Sound and heads-up banner
    }

    /// <summary>State of a scheduled notification, as far as the platform can tell.</summary>
    public enum NotificationStatus
    {
        Unknown,   // The platform can't report it
        Scheduled, // Pending, not yet shown
        Delivered, // Shown and still in the tray
        NotFound   // Neither pending nor in the tray
    }

    /// <summary>Built-in repeat intervals for authored notification definitions.</summary>
    public enum NotificationRepeat
    {
        None,
        Hourly,
        Daily,
        Weekly
    }
}
