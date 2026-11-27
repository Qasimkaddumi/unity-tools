using Kaddumi.UnityTools.Notifications.Data;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Kaddumi.UnityTools.EditorTools.ScriptableObjectEditors
{
    [CustomEditor(typeof(NotificationLibrary))]
    public class NotificationLibraryEditor : Editor
    {
        private SerializedProperty _notifications;
        private ReorderableList _list;

        private void OnEnable()
        {
            _notifications = serializedObject.FindProperty("notifications");
            _list = new ReorderableList(serializedObject, _notifications, true, true, true, true)
            {
                drawHeaderCallback = rect => EditorGUI.LabelField(rect, $"Notifications ({_notifications.arraySize})"),
                elementHeightCallback = _ => EditorGUIUtility.singleLineHeight + 6,
                drawElementCallback = DrawElement
            };
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SOEditorKit.Title("Notification Library", "d_console.infoicon");
            EditorGUILayout.LabelField("Schedule these by ID: NotificationManager.Instance.Schedule(\"id\").",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(4);

            _list.DoLayoutList();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawElement(Rect rect, int index, bool active, bool focused)
        {
            var element = _notifications.GetArrayElementAtIndex(index);
            var definition = element.objectReferenceValue as NotificationDefinition;

            rect.y += 3;
            rect.height = EditorGUIUtility.singleLineHeight;

            if (definition != null && IsDuplicateId(definition, index))
            {
                GUI.Label(new Rect(rect.x, rect.y, 18, rect.height), EditorGUIUtility.IconContent("console.warnicon.sml"));
                rect.x += 20;
                rect.width -= 20;
            }

            EditorGUI.PropertyField(new Rect(rect.x, rect.y, rect.width * 0.6f, rect.height), element, GUIContent.none);
            EditorGUI.LabelField(new Rect(rect.x + rect.width * 0.6f + 6, rect.y, rect.width * 0.4f - 6, rect.height),
                definition != null ? definition.ResolvedId : string.Empty, EditorStyles.miniLabel);
        }

        private bool IsDuplicateId(NotificationDefinition definition, int index)
        {
            var id = definition.ResolvedId;
            for (int i = 0; i < _notifications.arraySize; i++)
            {
                if (i == index) continue;
                var other = _notifications.GetArrayElementAtIndex(i).objectReferenceValue as NotificationDefinition;
                if (other != null && other.ResolvedId == id) return true;
            }
            return false;
        }
    }
}
