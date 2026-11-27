using Kaddumi.UnityTools.Notifications.Core;
using Kaddumi.UnityTools.Notifications.Interfaces;
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

#if FIREBASE_MESSAGING_SDK_INSTALLED
using Firebase;
using Firebase.Extensions;
using Firebase.Messaging;
#endif

namespace Kaddumi.UnityTools.Notifications.Providers
{
    /// <summary>
    /// Firebase Cloud Messaging push backend for Android and iOS. Compiles to a graceful no-op stub
    /// unless the <c>FIREBASE_MESSAGING_SDK_INSTALLED</c> scripting define is set in Player Settings,
    /// exactly like the other Firebase providers.
    ///
    /// <para>Exposes the FCM registration token (send it to your server to target this device) and
    /// topic subscriptions. FCM has no device-side user IDs or tags; target users from your server.
    /// Pushes that arrive in the foreground come through <c>OnNotificationReceived</c> and are not
    /// shown by FCM; taps (including the one that launched the app) come through
    /// <c>OnNotificationOpened</c>.</para>
    ///
    /// <para>When push consent is required, also turn off FCM's auto-init in native config
    /// (<c>firebase_messaging_auto_init_enabled</c> meta-data on Android, <c>FirebaseMessagingAutoInitEnabled</c>
    /// in Info.plist on iOS): FCM registers on first launch before any C# code can stop it.</para>
    /// </summary>
#if !FIREBASE_MESSAGING_SDK_INSTALLED
#pragma warning disable CS0067, CS0414 // The stub never raises events or reads its settings.
#endif
    public class FirebaseMessagingProvider : IPushNotificationProvider
    {
        public const string ProviderName = "FirebaseMessaging";

        private readonly bool requestPermissionOnIos;
        private bool consent = true;
        private NotificationPermission permission = NotificationPermission.NotDetermined;
        private SynchronizationContext mainThread;

        public string Name => ProviderName;
        public bool IsInitialized { get; private set; }
        public NotificationCapability Capabilities =>
            IsInitialized ? NotificationCapability.Push | NotificationCapability.Topics : NotificationCapability.None;
        public string PushToken { get; private set; }

        public event Action<ReceivedNotification> OnReceived;
        public event Action<string> OnPushTokenChanged;

        /// <param name="requestPermissionOnIos">Ask iOS for permission through FCM when the service asks every provider.</param>
        public FirebaseMessagingProvider(bool requestPermissionOnIos = true)
        {
            this.requestPermissionOnIos = requestPermissionOnIos;
        }

        public void Initialize(Action onComplete)
        {
            mainThread = SynchronizationContext.Current;
#if FIREBASE_MESSAGING_SDK_INSTALLED
            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                if (task.Result != DependencyStatus.Available)
                {
                    Debug.LogError($"[Notifications] Could not resolve Firebase dependencies: {task.Result}");
                    onComplete?.Invoke();
                    return;
                }

#pragma warning disable CS0618 // Token API is deprecated in 13.16+ but works on every supported version.
                FirebaseMessaging.TokenRegistrationOnInitEnabled = consent;
                FirebaseMessaging.TokenReceived += HandleTokenReceived;
#pragma warning restore CS0618
                // Subscribing flushes messages FCM queued natively, including a cold-start tap.
                FirebaseMessaging.MessageReceived += HandleMessageReceived;

                IsInitialized = true;
                Debug.Log("[Notifications] Firebase Messaging initialized");
                onComplete?.Invoke();
            });
#else
            Debug.LogWarning("[Notifications] FIREBASE_MESSAGING_SDK_INSTALLED isn't defined; Firebase push is disabled.");
            onComplete?.Invoke();
#endif
        }

        public void SetConsent(bool granted)
        {
            bool changed = granted != consent;
            consent = granted;
            if (!IsInitialized || !changed) return;

#if FIREBASE_MESSAGING_SDK_INSTALLED
#pragma warning disable CS0618
            // Setting it to true registers and raises TokenReceived; withdrawing consent deletes the token.
            FirebaseMessaging.TokenRegistrationOnInitEnabled = granted;
            if (!granted)
            {
                PushToken = null;
                FirebaseMessaging.DeleteTokenAsync().ContinueWithOnMainThread(task =>
                {
                    if (task.IsFaulted) Debug.LogWarning($"[Notifications] Failed to delete the FCM token: {task.Exception?.GetBaseException().Message}");
                });
            }
#pragma warning restore CS0618
#endif
        }

        // FCM can't read the permission state; this is the answer to the last request.
        public NotificationPermission GetPermissionStatus() => permission;

        public void RequestPermission(Action<NotificationPermission> onComplete)
        {
#if FIREBASE_MESSAGING_SDK_INSTALLED
            if (IsInitialized && (requestPermissionOnIos || Application.platform != RuntimePlatform.IPhonePlayer))
            {
                FirebaseMessaging.RequestPermissionAsync().ContinueWithOnMainThread(task =>
                {
                    permission = task.IsFaulted || task.IsCanceled ? NotificationPermission.Denied : NotificationPermission.Granted;
                    onComplete?.Invoke(permission);
                });
                return;
            }
#endif
            onComplete?.Invoke(permission);
        }

        public void OpenSettings() => Debug.Log("[Notifications] Firebase Messaging can't open settings; use a local provider.");

        // FCM delivers taps (including cold starts) through MessageReceived, so there's nothing to poll.
        public bool TryGetOpenedNotification(out ReceivedNotification notification)
        {
            notification = null;
            return false;
        }

        public void SubscribeToTopic(string topic, Action<NotificationResult> onComplete)
        {
#if FIREBASE_MESSAGING_SDK_INSTALLED
            if (IsInitialized)
            {
                FirebaseMessaging.SubscribeAsync(topic).ContinueWithOnMainThread(task => onComplete?.Invoke(ToResult(task, topic)));
                return;
            }
#endif
            onComplete?.Invoke(NotInitialized());
        }

        public void UnsubscribeFromTopic(string topic, Action<NotificationResult> onComplete)
        {
#if FIREBASE_MESSAGING_SDK_INSTALLED
            if (IsInitialized)
            {
                FirebaseMessaging.UnsubscribeAsync(topic).ContinueWithOnMainThread(task => onComplete?.Invoke(ToResult(task, topic)));
                return;
            }
#endif
            onComplete?.Invoke(NotInitialized());
        }

        public void SetExternalUserId(string userId, Action<NotificationResult> onComplete) =>
            onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.Unsupported,
                "FCM has no device-side user IDs; map users to tokens on your server."));

        public void SetTag(string key, string value, Action<NotificationResult> onComplete) =>
            onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.Unsupported,
                "FCM has no tags; use topics instead."));

#if FIREBASE_MESSAGING_SDK_INSTALLED
        private void HandleTokenReceived(object sender, TokenReceivedEventArgs e)
        {
            RunOnMainThread(() =>
            {
                if (!consent || string.IsNullOrEmpty(e.Token) || e.Token == PushToken) return;
                PushToken = e.Token;
                OnPushTokenChanged?.Invoke(e.Token);
            });
        }

        private void HandleMessageReceived(object sender, MessageReceivedEventArgs e)
        {
            var message = e.Message;
            if (message == null) return;
            RunOnMainThread(() => OnReceived?.Invoke(Map(message)));
        }

        private static ReceivedNotification Map(FirebaseMessage message)
        {
            var data = message.Data != null ? new Dictionary<string, string>(message.Data) : new Dictionary<string, string>();
            var notification = message.Notification;

            // Data-only messages carry their text in the payload, by convention under "title" and "body".
            data.TryGetValue("title", out var dataTitle);
            data.TryGetValue("body", out var dataBody);
            if (!data.TryGetValue(NotificationIds.IdKey, out var id)) id = message.MessageId;
            data.Remove(NotificationIds.IdKey);

            return new ReceivedNotification
            {
                Id = id,
                Title = notification?.Title ?? dataTitle,
                Body = notification?.Body ?? dataBody,
                ChannelId = notification?.Android?.ChannelId,
                Source = NotificationSource.Push,
                OpenedByUser = message.NotificationOpened,
                ProviderName = ProviderName,
                Data = data
            };
        }

        private static NotificationResult ToResult(System.Threading.Tasks.Task task, string topic)
        {
            if (task.IsFaulted)
                return NotificationResult.Fail(NotificationErrorType.Platform,
                    $"Topic '{topic}': {task.Exception?.GetBaseException().Message}");
            if (task.IsCanceled)
                return NotificationResult.Fail(NotificationErrorType.Platform, $"Topic '{topic}': cancelled.");
            return NotificationResult.Ok();
        }
#endif

        /// <summary>FCM callbacks aren't documented to run on the main thread, so marshal them there.</summary>
        private void RunOnMainThread(Action action)
        {
            if (mainThread == null || SynchronizationContext.Current == mainThread) action();
            else mainThread.Post(_ => action(), null);
        }

        private static NotificationResult NotInitialized() =>
            NotificationResult.Fail(NotificationErrorType.NotInitialized, "Firebase Messaging isn't initialized.");
    }
}
