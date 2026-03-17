using Talleyrand.CustomEvent;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace Talleyrand.CustomEvent.Additional
{
    public class CustomEventWindow : EditorWindow
    {
        private const string WINDOW_GROUP = "CustomEvent/";
        private const string WINDOW_NAME = "ToolWindow";

        private const string SETTINGS_BUTTON = "UPDATE LIST";

        private Vector2 _ScrollPos;
        private Editor _EventInspector;
        private CustomSOEvent[] _CustomSOEvents;
        private CustomSOEvent _CurrentTarget;
        private int _TabIndex = 0;


        [MenuItem(WINDOW_GROUP + WINDOW_NAME)]
        public static void ShowExample()
        {
            CustomEventWindow lWindow = GetWindow<CustomEventWindow>();
            lWindow.titleContent = new GUIContent(WINDOW_NAME);
            lWindow.minSize = new Vector2(500f, 200f);        
        }

        public void OnGUI()
        {
            _TabIndex = GUILayout.Toolbar(_TabIndex, new string[] { "DEBUG", "CREATION" });
            if (GUILayout.Button(SETTINGS_BUTTON)) GetSOEvents();
            EditorGUILayout.BeginHorizontal();
            DrawEventSelection();
            DrawEventInfo();
            EditorGUILayout.EndHorizontal();
        }

        public void GetSOEvents()
        {
            string[] guids = AssetDatabase.FindAssets("t:CustomSOEvent");
            CustomSOEvent[] lList = new CustomSOEvent[guids.Length];
            for (int i = 0; i < guids.Length; i++)
            {
                lList[i] = AssetDatabase.LoadAssetAtPath<CustomSOEvent>(AssetDatabase.GUIDToAssetPath(guids[i]));
            }
            _CustomSOEvents = lList;
            _EventInspector = null;
            _CurrentTarget = null;
        }

        public void DrawEventSelection()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(EditorGUIUtility.currentViewWidth * 0.6f));
            EditorGUILayout.Space(5f);
            EditorGUILayout.LabelField("Events");

            _ScrollPos = GUILayout.BeginScrollView(_ScrollPos);

            if (_CustomSOEvents != null)
            {
                for (int i = 0; i < _CustomSOEvents.Length; i++)
                {
                    if (GUILayout.Button(_CustomSOEvents[i].name))
                    {
                        if (_CustomSOEvents[i] == _CurrentTarget)
                        _EventInspector = Editor.CreateEditor(_CustomSOEvents[i]);
                    }
                        
                        
                }
            }

            GUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        public void DrawEventInfo()
        {
            EditorGUILayout.BeginVertical();

            if (_CustomSOEvents != null && _CustomSOEvents.Length != 0 && _EventInspector != null)
                _EventInspector.OnInspectorGUI();
            else GUILayout.Label("Selectioner un Event");
                EditorGUILayout.EndVertical();
        }
    }
}