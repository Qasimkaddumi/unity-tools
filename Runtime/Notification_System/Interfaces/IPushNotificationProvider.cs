using Kaddumi.UnityTools.Notifications.Core;
using System;

namespace Kaddumi.UnityTools.Notifications.Interfaces
{
    /// <summary>
    /// A provider that receives remote (push) notifications. Incoming pushes arrive through
    /// <see cref="INotificationProvider.OnReceived"/> with <see cref="NotificationSource.Push"/>.
    /// Operations a backend doesn't support (check <see cref="INotificationProvider.Capabilities"/>)
    /// complete with <see cref="NotificationErrorType.Unsupported"/>.
    /// </summary>
    public interface IPushNotificationProvider : INotificationProvider
    {
        /// <summary>The device token for this backend, or null until registration finishes.</summary>
        string PushToken { get; }

        /// <summary>Raised when the token is first received and whenever the backend rotates it.</summary>
        event Action<string> OnPushTokenChanged;

        /// <summary>
        /// Whether the user consented to push registration. Called before <see cref="INotificationProvider.Initialize"/>
        /// and again whenever consent changes. While false the provider must not register with its backend or
        /// send device data; when it turns true the provider registers and reports its token.
        /// </summary>
        void SetConsent(bool granted);

        void SubscribeToTopic(string topic, Action<NotificationResult> onComplete);

        void UnsubscribeFromTopic(string topic, Action<NotificationResult> onComplete);

        /// <summary>Links this device to your own user ID so the backend can target the user. Null clears it.</summary>
        void SetExternalUserId(string userId, Action<NotificationResult> onComplete);

        /// <summary>Sets a targeting tag (segment) on this device. A null value removes the tag.</summary>
        void SetTag(string key, string value, Action<NotificationResult> onComplete);
    }
}
