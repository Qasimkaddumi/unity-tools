using Kaddumi.UnityTools.Notifications.Core;
using Kaddumi.UnityTools.Notifications.Data;
using UnityEditor;
using UnityEngine;

namespace Kaddumi.UnityTools.EditorTools.ScriptableObjectEditors
{
    [CustomEditor(typeof(NotificationDefinition))]
    public class NotificationDefinitionEditor : Editor
    {
        private SerializedProperty _id;
        private SerializedProperty _title;
        private SerializedProperty _subtitle;
        private SerializedProperty _body;
        private SerializedProperty _channelId;
        private SerializedProperty _largeIcon;
        private SerializedProperty _badge;
        private SerializedProperty _timing;
        private SerializedProperty _delayHours;
        private SerializedProperty _delayMinutes;
        private SerializedProperty _hour;
        private SerializedProperty _minute;
        private SerializedProperty _repeat;
        private SerializedProperty _respectQuietHours;
        private SerializedProperty _data;

        private void OnEnable()
        {
            _id = serializedObject.FindProperty(nameof(NotificationDefinition.Id));
            _title = serializedObject.FindProperty(nameof(NotificationDefinition.Title));
            _subtitle = serializedObject.FindProperty(nameof(NotificationDefinition.Subtitle));
            _body = serializedObject.FindProperty(nameof(NotificationDefinition.Body));
            _channelId = serializedObject.FindProperty(nameof(NotificationDefinition.ChannelId));
            _largeIcon = serializedObject.FindProperty(nameof(NotificationDefinition.LargeIcon));
            _badge = serializedObject.FindProperty(nameof(NotificationDefinition.Badge));
            _timing = serializedObject.FindProperty(nameof(NotificationDefinition.Timing));
            _delayHours = serializedObject.FindProperty(nameof(NotificationDefinition.DelayHours));
            _delayMinutes = serializedObject.FindProperty(nameof(NotificationDefinition.DelayMinutes));
            _hour = serializedObject.FindProperty(nameof(NotificationDefinition.Hour));
            _minute = serializedObject.FindProperty(nameof(NotificationDefinition.Minute));
            _repeat = serializedObject.FindProperty(nameof(NotificationDefinition.Repeat));
            _respectQuietHours = serializedObject.FindProperty(nameof(NotificationDefinition.RespectQuietHours));
            _data = serializedObject.FindProperty(nameof(NotificationDefinition.Data));
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var definition = (NotificationDefinition)target;

            SOEditorKit.Title("Notification", "d_console.infoicon");

            using (SOEditorKit.Box())
            {
                EditorGUILayout.PropertyField(_id);
                EditorGUILayout.LabelField($"Resolved ID: {definition.ResolvedId}", EditorStyles.miniLabel);
            }
            EditorGUILayout.Space(6);

            using (SOEditorKit.Box())
            {
                SOEditorKit.SectionHeader("Content");
                EditorGUILayout.PropertyField(_title);
                EditorGUILayout.PropertyField(_subtitle, new GUIContent("Subtitle (iOS)"));
                EditorGUILayout.PropertyField(_body);
                SOEditorKit.MissingWarning(string.IsNullOrEmpty(_title.stringValue) && string.IsNullOrEmpty(_body.stringValue),
                    "A notification needs a title or a body; scheduling this one will fail.");
                EditorGUILayout.LabelField("Use {name} placeholders, filled from the args passed when scheduling.",
                    EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.PropertyField(_channelId, new GUIContent("Channel ID"));
                EditorGUILayout.PropertyField(_largeIcon, new GUIContent("Large Icon (Android)"));
                EditorGUILayout.PropertyField(_badge);
            }
            EditorGUILayout.Space(6);

            using (SOEditorKit.Box())
            {
                SOEditorKit.SectionHeader("Timing");
                EditorGUILayout.PropertyField(_timing);
                if (_timing.enumValueIndex == (int)NotificationDefinition.TimingMode.AfterDelay)
                {
                    EditorGUILayout.PropertyField(_delayHours, new GUIContent("Hours"));
                    EditorGUILayout.PropertyField(_delayMinutes, new GUIContent("Minutes"));
                }
                else
                {
                    EditorGUILayout.PropertyField(_hour);
                    EditorGUILayout.PropertyField(_minute);
                }
                EditorGUILayout.PropertyField(_repeat);
                EditorGUILayout.PropertyField(_respectQuietHours);
                EditorGUILayout.LabelField(DescribeTiming(), EditorStyles.wordWrappedMiniLabel);
            }
            EditorGUILayout.Space(6);

            using (SOEditorKit.Box())
            {
                SOEditorKit.SectionHeader("Payload");
                EditorGUILayout.PropertyField(_data, true);
            }

            serializedObject.ApplyModifiedProperties();
        }

        private string DescribeTiming()
        {
            string when = _timing.enumValueIndex == (int)NotificationDefinition.TimingMode.AfterDelay
                ? $"Fires {_delayHours.intValue}h {_delayMinutes.intValue}m after scheduling"
                : $"Fires at the next {_hour.intValue:00}:{_minute.intValue:00}";
            var repeat = (NotificationRepeat)_repeat.enumValueIndex;
            return repeat == NotificationRepeat.None ? when + "." : $"{when}, then repeats {repeat.ToString().ToLowerInvariant()}.";
        }
    }
}
