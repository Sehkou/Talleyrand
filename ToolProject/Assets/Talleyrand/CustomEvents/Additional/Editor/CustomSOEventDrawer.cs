// Author: Clement PERSYN

using UnityEditor;
using UnityEngine;

namespace Talleyrand.CustomEvent.Additional
{
    [CustomEditor(typeof(CustomSOEvent),true)]
    public class CustomSOEventDrawer : Editor
    {
        private const string DEBUG_PROPERTY = "m_IsInDebug";
        private const string REGISTER_PROPERTY = "m_RegisterCount";

        private const string EMIT_BUTTON = "☼ EMIT ☼";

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

            serializedObject.ApplyModifiedProperties();
        }
    }
}
