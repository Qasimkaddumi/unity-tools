using Kaddumi.UnityTools.Notifications.Core;
using Kaddumi.UnityTools.Notifications.Interfaces;
using System;
using System.Collections.Generic;
using UnityEngine;

#if ONESIGNAL_SDK_INSTALLED
// OneSignalSDK.Notifications also defines a NotificationPermission; alias what we need instead of importing it.
using OneSignalApi = OneSignalSDK.OneSignal;
using OSNotification = OneSignalSDK.Notifications.Models.INotification;
#endif

namespace Kaddumi.UnityTools.Notifications.Providers
{
    /// <summary>
    /// OneSignal push backend for Android and iOS (OneSignal Unity SDK v5). Compiles to a graceful
    /// no-op stub unless the <c>ONESIGNAL_SDK_INSTALLED</c> scripting define is set in Player Settings.
    ///
    /// <para><see cref="PushToken"/> is the OneSignal push subscription ID, which is what the OneSignal
    /// API targets. External user IDs map to <c>OneSignal.Login</c>/<c>Logout</c>, and tags to
    /// OneSignal tags (OneSignal has no topics; use a tag per topic). Consent maps to
    /// <c>ConsentRequired</c>/<c>ConsentGiven</c>, so nothing is sent before consent.</para>
    /// </summary>
#if !ONESIGNAL_SDK_INSTALLED
#pragma warning disable CS0067, CS0414 // The stub never raises events or reads its settings.
#endif
    public class OneSignalProvider : IPushNotificationProvider
    {
        public const string ProviderName = "OneSignal";

        private readonly string appId;
        private readonly bool showInForeground;
        private bool consent = true;

        public string Name => ProviderName;
        public bool IsInitialized { get; private set; }
        public NotificationCapability Capabilities =>
            IsInitialized ? NotificationCapability.Push | NotificationCapability.UserTags : NotificationCapability.None;
        public string PushToken { get; private set; }

        public event Action<ReceivedNotification> OnReceived;
        public event Action<string> OnPushTokenChanged;

        /// <param name="appId">OneSignal app ID from the dashboard (Settings > Keys &amp; IDs).</param>
        /// <param name="showInForeground">Let OneSignal show pushes that arrive while the app is open.</param>
        public OneSignalProvider(string appId, bool showInForeground = true)
        {
            this.appId = appId;
            this.showInForeground = showInForeground;
        }

        public void Initialize(Action onComplete)
        {
#if ONESIGNAL_SDK_INSTALLED
            if (string.IsNullOrEmpty(appId))
            {
                Debug.LogError("[Notifications] OneSignal app ID is empty; OneSignal push is disabled.");
                onComplete?.Invoke();
                return;
            }

            try
            {
                // Consent is always required so the user's choice is respected; it's simply given when not needed.
                OneSignalApi.ConsentRequired = true;
                OneSignalApi.ConsentGiven = consent;
                OneSignalApi.Initialize(appId);

                // Subscribe early: OneSignal queues taps (including the cold-start one) until the first handler.
                OneSignalApi.Notifications.Clicked += (sender, e) =>
                {
                    var received = Map(e.Notification, true);
                    received.ActionId = string.IsNullOrEmpty(e.Result?.ActionId) ? null : e.Result.ActionId;
                    OnReceived?.Invoke(received);
                };
                OneSignalApi.Notifications.ForegroundWillDisplay += (sender, e) =>
                {
                    if (!showInForeground) e.PreventDefault(); // must be called inside the handler
                    OnReceived?.Invoke(Map(e.Notification, false));
                };
                OneSignalApi.User.PushSubscription.Changed += (sender, e) => UpdateToken(e.State?.Current?.Id);

                IsInitialized = true;
                UpdateToken(OneSignalApi.User.PushSubscription.Id);
                Debug.Log("[Notifications] OneSignal initialized");
            }
            catch (Exception e)
            {
                Debug.LogError($"[Notifications] OneSignal failed to initialize: {e.Message}");
            }
            onComplete?.Invoke();
#else
            Debug.LogWarning("[Notifications] ONESIGNAL_SDK_INSTALLED isn't defined; OneSignal push is disabled.");
            onComplete?.Invoke();
#endif
        }

        public void SetConsent(bool granted)
        {
            consent = granted;
#if ONESIGNAL_SDK_INSTALLED
            if (IsInitialized) OneSignalApi.ConsentGiven = granted;
#endif
        }

        public NotificationPermission GetPermissionStatus()
        {
#if ONESIGNAL_SDK_INSTALLED
            if (IsInitialized)
            {
                if (OneSignalApi.Notifications.Permission) return NotificationPermission.Granted;
                return OneSignalApi.Notifications.CanRequestPermission ? NotificationPermission.NotDetermined : NotificationPermission.Denied;
            }
#endif
            return NotificationPermission.NotDetermined;
        }

        public void RequestPermission(Action<NotificationPermission> onComplete)
        {
#if ONESIGNAL_SDK_INSTALLED
            if (IsInitialized)
            {
                RequestPermissionAsync(onComplete);
                return;
            }
#endif
            onComplete?.Invoke(NotificationPermission.NotDetermined);
        }

        public void OpenSettings()
        {
#if ONESIGNAL_SDK_INSTALLED
            // fallbackToSettings opens the system settings when the prompt can no longer be shown.
            if (IsInitialized) RequestPermissionAsync(null, true);
#endif
        }

        // OneSignal delivers taps (including cold starts) through its Clicked event, so there's nothing to poll.
        public bool TryGetOpenedNotification(out ReceivedNotification notification)
        {
            notification = null;
            return false;
        }

        public void SubscribeToTopic(string topic, Action<NotificationResult> onComplete) => NoTopics(onComplete);
        public void UnsubscribeFromTopic(string topic, Action<NotificationResult> onComplete) => NoTopics(onComplete);

        public void SetExternalUserId(string userId, Action<NotificationResult> onComplete)
        {
#if ONESIGNAL_SDK_INSTALLED
            if (IsInitialized)
            {
                if (string.IsNullOrEmpty(userId)) OneSignalApi.Logout();
                else OneSignalApi.Login(userId);
                onComplete?.Invoke(NotificationResult.Ok());
                return;
            }
#endif
            onComplete?.Invoke(NotInitialized());
        }

        public void SetTag(string key, string value, Action<NotificationResult> onComplete)
        {
#if ONESIGNAL_SDK_INSTALLED
            if (IsInitialized)
            {
                if (value == null) OneSignalApi.User.RemoveTag(key);
                else OneSignalApi.User.AddTag(key, value);
                onComplete?.Invoke(NotificationResult.Ok());
                return;
            }
#endif
            onComplete?.Invoke(NotInitialized());
        }

#if ONESIGNAL_SDK_INSTALLED
        private async void RequestPermissionAsync(Action<NotificationPermission> onComplete, bool fallbackToSettings = false)
        {
            try
            {
                await OneSignalApi.Notifications.RequestPermissionAsync(fallbackToSettings);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Notifications] OneSignal permission request failed: {e.Message}");
            }
            onComplete?.Invoke(GetPermissionStatus());
        }

        private void UpdateToken(string subscriptionId)
        {
            if (string.IsNullOrEmpty(subscriptionId) || subscriptionId == PushToken) return;
            PushToken = subscriptionId;
            OnPushTokenChanged?.Invoke(subscriptionId);
        }

        private static ReceivedNotification Map(OSNotification n, bool opened)
        {
            var data = new Dictionary<string, string>();
            if (n?.AdditionalData != null)
            {
                foreach (var pair in n.AdditionalData) data[pair.Key] = pair.Value?.ToString();
            }
            if (!data.TryGetValue(NotificationIds.IdKey, out var id)) id = n?.NotificationId;
            data.Remove(NotificationIds.IdKey);

            return new ReceivedNotification
            {
                Id = id,
                Title = n?.Title,
                Subtitle = n?.Subtitle,
                Body = n?.Body,
                Source = NotificationSource.Push,
                OpenedByUser = opened,
                ProviderName = ProviderName,
                Data = data
            };
        }
#endif

        private static void NoTopics(Action<NotificationResult> onComplete) =>
            onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.Unsupported,
                "OneSignal has no topics; use SetTag(topic, \"1\") and target the tag instead."));

        private static NotificationResult NotInitialized() =>
            NotificationResult.Fail(NotificationErrorType.NotInitialized, "OneSignal isn't initialized.");
    }
}
