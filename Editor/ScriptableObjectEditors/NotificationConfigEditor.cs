using Kaddumi.UnityTools.Notifications.Data;
using UnityEditor;
using UnityEngine;

namespace Kaddumi.UnityTools.EditorTools.ScriptableObjectEditors
{
    [CustomEditor(typeof(NotificationConfig))]
    public class NotificationConfigEditor : Editor
    {
        private SerializedProperty _requestPermissionOnStart;
        private SerializedProperty _clearBadgeOnOpen;
        private SerializedProperty _clearDeliveredOnOpen;
        private SerializedProperty _channels;
        private SerializedProperty _defaultSmallIcon;
        private SerializedProperty _defaultLargeIcon;
        private SerializedProperty _showInForeground;
        private SerializedProperty _quietHoursEnabled;
        private SerializedProperty _quietStartHour;
        private SerializedProperty _quietEndHour;
        private SerializedProperty _comebackReminder;
        private SerializedProperty _requireConsentForPush;
        private SerializedProperty _syncAuthUserId;

        private void OnEnable()
        {
            _requestPermissionOnStart = serializedObject.FindProperty(nameof(NotificationConfig.RequestPermissionOnStart));
            _clearBadgeOnOpen = serializedObject.FindProperty(nameof(NotificationConfig.ClearBadgeOnOpen));
            _clearDeliveredOnOpen = serializedObject.FindProperty(nameof(NotificationConfig.ClearDeliveredOnOpen));
            _channels = serializedObject.FindProperty(nameof(NotificationConfig.Channels));
            _defaultSmallIcon = serializedObject.FindProperty(nameof(NotificationConfig.DefaultSmallIcon));
            _defaultLargeIcon = serializedObject.FindProperty(nameof(NotificationConfig.DefaultLargeIcon));
            _showInForeground = serializedObject.FindProperty(nameof(NotificationConfig.ShowInForeground));
            _quietHoursEnabled = serializedObject.FindProperty(nameof(NotificationConfig.QuietHoursEnabled));
            _quietStartHour = serializedObject.FindProperty(nameof(NotificationConfig.QuietStartHour));
            _quietEndHour = serializedObject.FindProperty(nameof(NotificationConfig.QuietEndHour));
            _comebackReminder = serializedObject.FindProperty(nameof(NotificationConfig.ComebackReminder));
            _requireConsentForPush = serializedObject.FindProperty(nameof(NotificationConfig.RequireConsentForPush));
            _syncAuthUserId = serializedObject.FindProperty(nameof(NotificationConfig.SyncAuthUserId));
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SOEditorKit.Title("Notification Config", "d_console.infoicon");

#if !UNITY_MOBILE_NOTIFICATIONS_INSTALLED
            EditorGUILayout.HelpBox("UNITY_MOBILE_NOTIFICATIONS_INSTALLED isn't defined, so local notifications won't run on " +
                                    "devices. Install Unity Mobile Notifications (com.unity.mobile.notifications) from the " +
                                    "Package Manager, then add the define under Project Settings > Player > Scripting " +
                                    "Define Symbols for Android and iOS.",
                MessageType.Warning);
            EditorGUILayout.Space(4);
#endif

#if FIREBASE_MESSAGING_SDK_INSTALLED
            SOEditorKit.MissingWarning(AssetDatabase.FindAssets("google-services").Length == 0,
                "Firebase Messaging: google-services.json isn't in the project, so FCM won't work on Android.");
            SOEditorKit.MissingWarning(AssetDatabase.FindAssets("GoogleService-Info").Length == 0,
                "Firebase Messaging: GoogleService-Info.plist isn't in the project, so FCM won't work on iOS.");
#endif

            using (SOEditorKit.Box())
            {
                SOEditorKit.SectionHeader("Startup");
                EditorGUILayout.PropertyField(_requestPermissionOnStart, new GUIContent("Ask Permission On Start"));
                EditorGUILayout.PropertyField(_clearBadgeOnOpen);
                EditorGUILayout.PropertyField(_clearDeliveredOnOpen);
            }
            EditorGUILayout.Space(6);

            using (SOEditorKit.Box())
            {
                SOEditorKit.SectionHeader("Channels");
                EditorGUILayout.PropertyField(_channels, true);
                SOEditorKit.MissingWarning(_channels.arraySize == 0,
                    "No channels: a \"default\" channel is created at startup. Android 8+ needs a channel for every notification.");
                if (_channels.arraySize > 0)
                {
                    var first = _channels.GetArrayElementAtIndex(0).FindPropertyRelative("Id").stringValue;
                    EditorGUILayout.LabelField($"Default channel: {(string.IsNullOrEmpty(first) ? "default" : first)}",
                        EditorStyles.miniLabel);
                }
            }
            EditorGUILayout.Space(6);

            using (SOEditorKit.Box())
            {
                SOEditorKit.SectionHeader("Defaults");
                EditorGUILayout.PropertyField(_showInForeground);
                EditorGUILayout.PropertyField(_defaultSmallIcon, new GUIContent("Small Icon (Android)"));
                EditorGUILayout.PropertyField(_defaultLargeIcon, new GUIContent("Large Icon (Android)"));
                EditorGUILayout.HelpBox("Icon IDs are the identifiers you give icons in Project Settings > Mobile Notifications > Android.",
                    MessageType.None);
            }
            EditorGUILayout.Space(6);

            using (SOEditorKit.Box())
            {
                SOEditorKit.SectionHeader("Quiet Hours");
                EditorGUILayout.PropertyField(_quietHoursEnabled, new GUIContent("Enabled"));
                using (new EditorGUI.DisabledScope(!_quietHoursEnabled.boolValue))
                {
                    EditorGUILayout.PropertyField(_quietStartHour, new GUIContent("Start Hour"));
                    EditorGUILayout.PropertyField(_quietEndHour, new GUIContent("End Hour"));
                    if (_quietHoursEnabled.boolValue)
                    {
                        int start = _quietStartHour.intValue, end = _quietEndHour.intValue;
                        string summary = start == end
                            ? "Start and end are equal, so quiet hours have no effect."
                            : $"Notifications due between {start:00}:00 and {end:00}:00 are moved to {end:00}:00" +
                              (start > end ? " (crosses midnight)." : ".");
                        EditorGUILayout.LabelField(summary, EditorStyles.wordWrappedMiniLabel);
                    }
                }
            }
            EditorGUILayout.Space(6);

            using (SOEditorKit.Box())
            {
                SOEditorKit.SectionHeader("Push");
                EditorGUILayout.PropertyField(_requireConsentForPush);
                EditorGUILayout.PropertyField(_syncAuthUserId, new GUIContent("Sync Auth User ID"));
            }
            EditorGUILayout.Space(6);

            using (SOEditorKit.Box())
            {
                SOEditorKit.SectionHeader("Re-engagement");
                EditorGUILayout.PropertyField(_comebackReminder);
                EditorGUILayout.LabelField("Scheduled when the app goes to the background, cancelled when the player returns.",
                    EditorStyles.wordWrappedMiniLabel);
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}
