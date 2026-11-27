using Kaddumi.UnityTools.Notifications.Core;
using Kaddumi.UnityTools.Notifications.Interfaces;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Providers
{
    [CreateAssetMenu(fileName = "DebugNotificationProvider", menuName = "Kaddumi/Notifications/Providers/Debug")]
    public class DebugNotificationProviderSO : NotificationProviderSO
    {
        [Tooltip("What the simulated permission prompt answers.")]
        [SerializeField] private NotificationPermission simulatedPermission = NotificationPermission.Granted;

        [Tooltip("Log scheduling and deliveries to the console.")]
        [SerializeField] private bool logToConsole = true;

        [Tooltip("Only create the provider in the editor, so a build that still lists this asset ignores it.")]
        [SerializeField] private bool editorOnly = true;

        public override INotificationProvider CreateProvider()
        {
            if (editorOnly && !Application.isEditor) return null;
            return new DebugNotificationProvider(simulatedPermission, true, logToConsole);
        }
    }
}
