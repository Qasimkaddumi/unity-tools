using Kaddumi.UnityTools.Notifications.Interfaces;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Providers
{
    [CreateAssetMenu(fileName = "OneSignalProvider", menuName = "Kaddumi/Notifications/Providers/OneSignal")]
    public class OneSignalProviderSO : NotificationProviderSO
    {
        [Tooltip("OneSignal app ID from the dashboard (Settings > Keys & IDs).")]
        [SerializeField] private string appId;

        [Tooltip("Let OneSignal show pushes that arrive while the app is open. They are reported through " +
                 "OnNotificationReceived either way.")]
        [SerializeField] private bool showInForeground = true;

        public string AppId => appId;

        public override INotificationProvider CreateProvider() => new OneSignalProvider(appId, showInForeground);
    }
}
