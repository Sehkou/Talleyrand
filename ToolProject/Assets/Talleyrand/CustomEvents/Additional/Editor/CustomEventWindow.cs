using UnityEditor;
using UnityEngine;

namespace Talleyrand.CustomEvent.Additional
{
    public class CustomEventWindow : EditorWindow
    {
        private const string WINDOW_GROUP = "CustomEvent";
        private const string WINDOW_NAME = "/ToolWindow";

        private const string SETTINGS_BUTTON = "UPDATE LIST";
        private const string CREATE_BUTTON = "CREATE NEW SCRIPT";

        private Vector2 _ScrollPos;
        private Editor _EventInspector;
        private CustomSOEvent[] _CustomSOEvents;
        private CustomSOEvent _CurrentTarget;
        private int _TabIndex = 0;

        private string _Filter = "";

        private string _Path = EventStructConstructor.FOLDER_PATH;
        private string _MenuName = EventStructConstructor.MENU_NAME;
        private string _Type = "None";


        [MenuItem(WINDOW_GROUP + WINDOW_NAME)]
        public static void ShowExample()
        {
            CustomEventWindow lWindow = GetWindow<CustomEventWindow>();
            lWindow.titleContent = new GUIContent(WINDOW_NAME);
            lWindow.minSize = new Vector2(500f, 200f);
            lWindow.GetSOEvents();
        }

        public void OnGUI()
        {
            int lPreviousTab = _TabIndex;
            _TabIndex = GUILayout.Toolbar(_TabIndex, new string[] { "DEBUG", "CREATION" });

            if (lPreviousTab != _TabIndex) GUI.FocusControl(null);

            EditorGUILayout.Space(20f);

            if (_TabIndex == 0) DrawDebug();
            if (_TabIndex == 1) DrawCreation();
           
        }

        private void DrawCreation()
        {
            EditorGUILayout.LabelField("Script Creation");
            _Path = EditorGUILayout.TextField("Choose a path :", _Path);
            _MenuName = EditorGUILayout.TextField("Menu name :", _MenuName);
            EditorGUILayout.Space(16f);
            _Type = EditorGUILayout.TextField("Event Type :", _Type);
            EditorGUILayout.Space(16f);

            if (GUILayout.Button(CREATE_BUTTON)) EventStructConstructor.CreateScript(_Type, _Path, _MenuName);
        }

        private void DrawDebug()
        {
            if (GUILayout.Button(SETTINGS_BUTTON)) GetSOEvents();

            EditorGUILayout.BeginHorizontal();
            DrawEventSelection();
            DrawEventInfo();
            EditorGUILayout.EndHorizontal();
        }

        private void GetSOEvents()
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

        private void DrawEventSelection()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(EditorGUIUtility.currentViewWidth * 0.6f));
            EditorGUILayout.Space(5f);
            EditorGUILayout.LabelField("Events");

            _Filter = EditorGUILayout.TextField("Filtrer par nom :", _Filter);

            _ScrollPos = GUILayout.BeginScrollView(_ScrollPos, "box");

            if (_CustomSOEvents != null)
            {
                for (int i = 0; i < _CustomSOEvents.Length; i++)
                {
                    if (!_CustomSOEvents[i].name.Contains(_Filter)) continue;

                    GUI.color = Color.white;
                    if (_CustomSOEvents[i].isInDebug) GUI.color = Color.yellow;
                    if (_CustomSOEvents[i] == _CurrentTarget) GUI.color = Color.green;
                    if (GUILayout.Button(_CustomSOEvents[i].name))
                    {
                        if (_CurrentTarget == _CustomSOEvents[i])
                        {
                            _EventInspector = null;
                            _CurrentTarget = null;
                        }
                        else
                        {
                            _EventInspector = Editor.CreateEditor(_CustomSOEvents[i]);
                            _CurrentTarget = _CustomSOEvents[i];
                        } 
                    }   
                }
                GUI.color = Color.white;
            }

            GUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawEventInfo()
        {
            EditorGUILayout.BeginVertical();

            if (_CustomSOEvents != null && _CustomSOEvents.Length != 0 && _EventInspector != null)
                _EventInspector.OnInspectorGUI();
            else GUILayout.Label("Selectioner un Event");
                EditorGUILayout.EndVertical();
        }
    }
}