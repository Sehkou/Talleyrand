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

        Vector2 _ScrollPos;
        private CustomSOEvent[] customSOEvents;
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
            DrawDebugOption();
            EditorGUILayout.EndHorizontal();
        }

        public void GetSOEvents()
        {
            string[] guids = AssetDatabase.FindAssets("Event", new[] { "Assets/CustomEvents" });
            CustomSOEvent[] lList = new CustomSOEvent[guids.Length];
            for (int i = 0; i < guids.Length; i++)
            {
                lList[i] = AssetDatabase.LoadAssetAtPath<CustomSOEvent>(AssetDatabase.GUIDToAssetPath(guids[i]));
            }
            customSOEvents = lList;
        }

        public void DrawDebugOption()
        {
            EditorGUILayout.BeginVertical();
            EditorGUILayout.Space(5f);
            EditorGUILayout.LabelField("Events");

            _ScrollPos = GUILayout.BeginScrollView(_ScrollPos);
            for (int i = 0; i < customSOEvents.Length; i++)
            {
                GUILayout.Button(customSOEvents[i].name);
            }

            GUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }
    }
}