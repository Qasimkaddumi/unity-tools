namespace Kaddumi.UnityTools.Notifications.Core
{
    // Payloads raised on GlobalEventSystem, so other systems (analytics, API, UI) can react to
    // notifications without referencing NotificationManager:
    //   GlobalEventSystem.Listen<NotificationOpenedEvent>(e => Debug.Log(e.Notification));

    /// <summary>A notification arrived while the app was in the foreground.</summary>
    public struct NotificationReceivedEvent
    {
        public ReceivedNotification Notification;
    }

    /// <summary>The user tapped a notification (including the one that launched the app).</summary>
    public struct NotificationOpenedEvent
    {
        public ReceivedNotification Notification;
    }

    /// <summary>A push provider got a new device token. Send it to your backend to target this device.</summary>
    public struct PushTokenChangedEvent
    {
        public string ProviderName;
        public string Token;
    }
}
