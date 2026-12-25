// Author: Clement PERSYN

using System;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Fenêtre Editor centralisant l'inspection/debug de tous les <see cref="EventChannelBase"/> du projet,
    /// la génération manuelle de canaux typés, et la configuration du dossier central des channels.
    /// </summary>
    public sealed class EventChannelWindow : EditorWindow
    {
        private const string MenuPath = "Talleyrand/Events/Event Channels Window";
        private const string WindowTitle = "Event Channels";

        private static readonly string[] TabLabels = { "Channels Browser", "Script Generator", "Settings" };

        private Vector2 _scrollPosition;
        private UnityEditor.Editor _cachedInspector;
        private EventChannelBase[] _channels = Array.Empty<EventChannelBase>();
        private EventChannelBase _selectedChannel;
        private int _tabIndex;
        private string _searchFilter = string.Empty;

        private string _outputFolder;
        private string _menuCategory = EventChannelScriptGenerator.DefaultMenuCategory;
        private string _targetNamespace = EventChannelScriptGenerator.DefaultNamespace;
        private string _payloadType = "MyPayloadStruct";

        [MenuItem(MenuPath)]
        public static void ShowWindow()
        {
            EventChannelWindow window = GetWindow<EventChannelWindow>();
            window.titleContent = new GUIContent(WindowTitle);
            window.minSize = new Vector2(560f, 270f);
            window.RefreshChannelList();
        }

        private void OnEnable()
        {
            _outputFolder = EventChannelScriptGenerator.ConfiguredOutputFolder;
            TalleyrandEventsSettingsUI.ResetDraftToCurrent();
            RefreshChannelList();
        }

        private void OnDisable()
        {
            DestroyCachedInspector();
        }

        private void OnGUI()
        {
            int previousTab = _tabIndex;
            _tabIndex = GUILayout.Toolbar(_tabIndex, TabLabels);

            if (previousTab != _tabIndex)
            {
                GUI.FocusControl(null);
                if (_tabIndex == 1)
                {
                    _outputFolder = EventChannelScriptGenerator.ConfiguredOutputFolder;
                }
                else if (_tabIndex == 2)
                {
                    TalleyrandEventsSettingsUI.ResetDraftToCurrent();
                }
            }

            EditorGUILayout.Space(10f);

            switch (_tabIndex)
            {
                case 0:
                    DrawBrowserTab();
                    break;
                case 1:
                    DrawGeneratorTab();
                    break;
                case 2:
                    TalleyrandEventsSettingsUI.DrawGUI();
                    break;
            }
        }

        private void DrawBrowserTab()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                _searchFilter = EditorGUILayout.TextField("Search by name", _searchFilter);
                if (GUILayout.Button("Refresh", GUILayout.Width(80f)))
                {
                    RefreshChannelList();
                }
            }

            EditorGUILayout.Space(6f);

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawChannelList();
                DrawSelectedChannelInspector();
            }
        }

        private void DrawChannelList()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(position.width * 0.48f)))
            {
                _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition, GUI.skin.box);

                Color originalBackground = GUI.backgroundColor;

                for (int i = 0; i < _channels.Length; i++)
                {
                    EventChannelBase channel = _channels[i];
                    if (channel == null)
                    {
                        continue;
                    }

                    if (!string.IsNullOrEmpty(_searchFilter) &&
                        channel.name.IndexOf(_searchFilter, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }

                    if (channel == _selectedChannel)
                    {
                        GUI.backgroundColor = new Color(0.55f, 0.95f, 0.6f);
                    }
                    else if (channel.LogOnRaise)
                    {
                        GUI.backgroundColor = new Color(1f, 0.92f, 0.5f);
                    }
                    else
                    {
                        GUI.backgroundColor = originalBackground;
                    }

                    string label = Application.isPlaying
                        ? $"{channel.name} ({channel.ListenerCount})"
                        : channel.name;

                    if (GUILayout.Button(label))
                    {
                        SelectChannel(channel == _selectedChannel ? null : channel);
                    }
                }

                GUI.backgroundColor = originalBackground;
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawSelectedChannelInspector()
        {
            using (new EditorGUILayout.VerticalScope(GUI.skin.box))
            {
                if (_selectedChannel == null)
                {
                    EditorGUILayout.HelpBox("Select an Event Channel on the left to inspect or emit it.", MessageType.Info);
                    return;
                }

                EditorGUILayout.LabelField(_selectedChannel.name, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(_selectedChannel.GetType().FullName, EditorStyles.miniLabel);
                EditorGUILayout.Space(6f);

                UnityEditor.Editor.CreateCachedEditor(_selectedChannel, null, ref _cachedInspector);
                if (_cachedInspector != null)
                {
                    _cachedInspector.OnInspectorGUI();
                }
            }
        }

        private void DrawGeneratorTab()
        {
            if (string.IsNullOrEmpty(_outputFolder))
            {
                _outputFolder = EventChannelScriptGenerator.ConfiguredOutputFolder;
            }

            EditorGUILayout.LabelField("Generate Concrete EventChannel<T> Script", EditorStyles.boldLabel);
            EditorGUILayout.Space(4f);

            _payloadType = EditorGUILayout.TextField("Payload C# Type", _payloadType);
            _targetNamespace = EditorGUILayout.TextField("Script Namespace", _targetNamespace);
            _menuCategory = EditorGUILayout.TextField("Asset Menu Category", _menuCategory);
            _outputFolder = EditorGUILayout.TextField("Output Folder (Assets/...)", _outputFolder);

            EditorGUILayout.Space(8f);

            bool isValid = EventChannelScriptGenerator.IsValidTypeReference(_payloadType)
                && EventChannelScriptGenerator.IsValidTypeReference(_targetNamespace)
                && !string.IsNullOrWhiteSpace(_outputFolder)
                && _outputFolder.Replace('\\', '/').StartsWith("Assets");

            if (!isValid)
            {
                EditorGUILayout.HelpBox(
                    "Provide a valid C# type identifier (e.g. 'DamagePayload' or 'MyGame.Combat.DamagePayload'), a valid namespace, and an output path inside 'Assets/'.",
                    MessageType.Warning);
            }
            else
            {
                string previewClass = EventChannelScriptGenerator.BuildChannelClassName(_payloadType);
                EditorGUILayout.HelpBox(
                    $"Will generate: {_outputFolder.TrimEnd('/', '\\')}/{previewClass}.cs",
                    MessageType.None);
            }

            using (new EditorGUI.DisabledScope(!isValid))
            {
                if (GUILayout.Button("Create Event Channel Script"))
                {
                    EventChannelScriptGenerator.TryCreateChannelScript(
                        _payloadType,
                        _outputFolder,
                        _menuCategory,
                        _targetNamespace);
                }
            }
        }

        private void SelectChannel(EventChannelBase channel)
        {
            if (_selectedChannel == channel)
            {
                return;
            }

            _selectedChannel = channel;
            if (_selectedChannel == null)
            {
                DestroyCachedInspector();
            }
        }

        private void RefreshChannelList()
        {
            string[] guids = AssetDatabase.FindAssets($"t:{nameof(EventChannelBase)}");
            var loaded = new EventChannelBase[guids.Length];

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                loaded[i] = AssetDatabase.LoadAssetAtPath<EventChannelBase>(path);
            }

            _channels = loaded;

            if (_selectedChannel == null || Array.IndexOf(_channels, _selectedChannel) < 0)
            {
                _selectedChannel = null;
                DestroyCachedInspector();
            }
        }

        private void DestroyCachedInspector()
        {
            if (_cachedInspector != null)
            {
                DestroyImmediate(_cachedInspector);
                _cachedInspector = null;
            }
        }
    }
}
