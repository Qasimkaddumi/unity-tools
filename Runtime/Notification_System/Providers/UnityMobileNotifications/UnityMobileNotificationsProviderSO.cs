using Kaddumi.UnityTools.Notifications.Interfaces;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Providers
{
    [CreateAssetMenu(fileName = "UnityMobileNotificationsProvider", menuName = "Kaddumi/Notifications/Providers/Unity Mobile Notifications")]
    public class UnityMobileNotificationsProviderSO : NotificationProviderSO
    {
        [Tooltip("iOS: register with APNs when asking for permission, so the provider exposes a device token and " +
                 "receives remote notifications. Also enable push in Project Settings > Mobile Notifications > iOS. " +
                 "Leave off when Firebase or OneSignal handles push.")]
        [SerializeField] private bool registerForPushOnIos = false;

        [Tooltip("iOS: ask for provisional authorization, which delivers quietly to Notification Center without " +
                 "showing a prompt, until the user chooses to keep or turn off notifications.")]
        [SerializeField] private bool provisionalOnIos = false;

        public override INotificationProvider CreateProvider() =>
            new UnityMobileNotificationsProvider(registerForPushOnIos, provisionalOnIos);
    }
}
