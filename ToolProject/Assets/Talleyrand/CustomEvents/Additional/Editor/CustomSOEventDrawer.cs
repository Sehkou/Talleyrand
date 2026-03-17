// Author: Clement PERSYN

using UnityEditor;
using UnityEngine;

namespace Talleyrand.CustomEvent.Additional
{
    [CustomEditor(typeof(CustomSOEvent),true)]
    public class CustomSOEventDrawer : Editor
    {
        private const string DEBUG_PROPERTY = "isInDebug";
        private const string REGISTER_PROPERTY = "registerCount";

        private const string EMIT_BUTTON = "☼ EMIT ☼";
        private const string SHOW_BUTTON = "SHOW IN FOLDER";

        private CustomSOEvent _Target;


        public void OnEnable()
        {
            _Target = (CustomSOEvent)target;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty lDebugProperty = serializedObject.FindProperty(DEBUG_PROPERTY);
            EditorGUILayout.PropertyField(lDebugProperty);

            if (lDebugProperty.boolValue)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty(REGISTER_PROPERTY));
                serializedObject.ApplyModifiedProperties();

                if (GUILayout.Button(EMIT_BUTTON)) _Target.Raise();                
            }

            GUILayout.Space(EditorGUIUtility.singleLineHeight);
            if (GUILayout.Button(SHOW_BUTTON)) EditorGUIUtility.PingObject(_Target);

            serializedObject.ApplyModifiedProperties();
        }
    }
}
