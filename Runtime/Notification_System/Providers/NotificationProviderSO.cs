using Kaddumi.UnityTools.Notifications.Interfaces;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Providers
{
    /// <summary>
    /// Base ScriptableObject that acts as a factory for an <see cref="INotificationProvider"/>.
    /// Create a concrete asset per provider and assign it in the NotificationManager inspector
    /// to switch backends without touching code.
    /// </summary>
    public abstract class NotificationProviderSO : ScriptableObject
    {
        /// <summary>Creates a fresh runtime provider instance.</summary>
        public abstract INotificationProvider CreateProvider();
    }
}
