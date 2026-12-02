using Kaddumi.UnityTools.Notifications.Core;
using System.Collections.Generic;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Data
{
    /// <summary>
    /// Shared configuration for the notification system: startup behaviour, Android channels,
    /// defaults applied to every request, quiet hours, and the comeback reminder.
    /// Mirrors <c>AuthConfig</c>: assign one asset in the NotificationManager inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "NotificationConfig", menuName = "Kaddumi/Notifications/NotificationConfig")]
    public class NotificationConfig : ScriptableObject
    {
        [Header("Startup")]
        [Tooltip("Show the system permission prompt on startup if the user hasn't decided yet. Turn off to ask " +
                 "at a better moment (e.g. after the first level) with NotificationManager.RequestPermission().")]
        public bool RequestPermissionOnStart = true;

        [Tooltip("Reset the app icon badge to 0 whenever the app starts or resumes.")]
        public bool ClearBadgeOnOpen = true;

        [Tooltip("Remove this app's delivered notifications from the tray whenever the app starts or resumes.")]
        public bool ClearDeliveredOnOpen = false;

        [Header("Channels")]
        [Tooltip("Android notification channels, registered on startup. The first one is the default for requests " +
                 "that don't name a channel. On iOS the channel ID groups notifications in Notification Center.")]
        public List<NotificationChannel> Channels = new List<NotificationChannel> { new NotificationChannel() };

        [Header("Defaults")]
        [Tooltip("Android small icon ID, as named in Project Settings > Mobile Notifications. Empty uses the app icon.")]
        public string DefaultSmallIcon = "";

        [Tooltip("Android large icon ID, as named in Project Settings > Mobile Notifications. Empty shows none.")]
        public string DefaultLargeIcon = "";

        [Tooltip("Show notifications while the app is in the foreground. Requests can override this.")]
        public bool ShowInForeground = true;

        [Header("Quiet Hours")]
        [Tooltip("Move local notifications that would fire during quiet hours to the end of them.")]
        public bool QuietHoursEnabled = false;

        [Tooltip("Local hour (0-23) quiet hours start.")]
        [Range(0, 23)] public int QuietStartHour = 22;

        [Tooltip("Local hour (0-23) quiet hours end. May be smaller than the start to cross midnight.")]
        [Range(0, 23)] public int QuietEndHour = 8;

        [Header("Push")]
        [Tooltip("Hold push registration (device token, user ID, tags) until ConsentService reports consent. Needs a " +
                 "ConsentService in the scene; without one, push stays off.")]
        public bool RequireConsentForPush = false;

        [Tooltip("Link the user signed in through AuthManager as the push external user ID, and clear it on sign-out, " +
                 "so your backend can target a user on every device. Only used by providers that support user IDs.")]
        public bool SyncAuthUserId = true;

        [Header("Re-engagement")]
        [Tooltip("Scheduled every time the app goes to the background and cancelled when the player returns, " +
                 "e.g. \"Your energy is full!\" 24 hours later. Leave empty to disable.")]
        public NotificationDefinition ComebackReminder;

        public string DefaultChannelId =>
            Channels != null && Channels.Count > 0 && !string.IsNullOrEmpty(Channels[0].Id) ? Channels[0].Id : "default";

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (Channels == null) return;
            var seen = new HashSet<string>();
            foreach (var channel in Channels)
            {
                if (channel == null || string.IsNullOrEmpty(channel.Id)) continue;
                if (!seen.Add(channel.Id))
                {
                    Debug.LogWarning($"[NotificationConfig] '{name}' has a duplicate channel Id '{channel.Id}'.", this);
                }
            }
        }
#endif
    }
}
