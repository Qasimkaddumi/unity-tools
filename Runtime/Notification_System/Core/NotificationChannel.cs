using System;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Core
{
    /// <summary>
    /// A category of notifications the user can tune separately (Android 8+ requires every
    /// notification to belong to one). iOS has no channels; the ID is carried as the thread
    /// identifier so notifications of one channel group together.
    /// </summary>
    [Serializable]
    public class NotificationChannel
    {
        [Tooltip("Stable ID. Changing it creates a new channel on devices that already have the old one.")]
        public string Id = "default";

        [Tooltip("Name shown in the system notification settings.")]
        public string Name = "General";

        [Tooltip("Description shown in the system notification settings.")]
        public string Description = "General notifications";

        public NotificationImportance Importance = NotificationImportance.Default;

        public bool EnableVibration = true;
        public bool EnableLights = false;
        public bool ShowBadge = true;

        public NotificationChannel() { }

        public NotificationChannel(string id, string name, string description = null,
            NotificationImportance importance = NotificationImportance.Default)
        {
            Id = id;
            Name = name;
            Description = description ?? name;
            Importance = importance;
        }
    }
}
