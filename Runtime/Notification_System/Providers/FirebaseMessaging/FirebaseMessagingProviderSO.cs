using Kaddumi.UnityTools.Notifications.Interfaces;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Providers
{
    [CreateAssetMenu(fileName = "FirebaseMessagingProvider", menuName = "Kaddumi/Notifications/Providers/Firebase Messaging")]
    public class FirebaseMessagingProviderSO : NotificationProviderSO
    {
        [Tooltip("Ask for notification permission through FCM on iOS when NotificationManager.RequestPermission() runs. " +
                 "Turn off if a local provider (Unity Mobile Notifications) already asks, to avoid asking twice.")]
        [SerializeField] private bool requestPermissionOnIos = true;

        public override INotificationProvider CreateProvider() => new FirebaseMessagingProvider(requestPermissionOnIos);
    }
}
