// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Menus contextuels unifiés sous <c>Create &gt; Talleyrand</c> (<c>State Machine</c> et <c>Channel State Machine</c>) :
    /// - Clic droit sur un <c>.cs</c> d'<c>enum</c> : ouvre la pop-up pré-remplie sur cet enum (et remonte automatiquement hors de <c>Channels/</c> ou <c>Enums/</c>).
    /// - Clic droit dans le vide ou sur un dossier : ouvre la pop-up complète générant l'enum + la machine + les états + les SO éventuels.
    /// </summary>
    internal static class StateMachineContextMenu
    {
        private const string CreatePrivateMenuPath = "Assets/Create/Talleyrand/State Machine";
        private const string CreateChannelMenuPath = "Assets/Create/Talleyrand/Channel State Machine";

        private static readonly MethodInfo GetActiveFolderPathMethod = typeof(ProjectWindowUtil).GetMethod(
            "GetActiveFolderPath",
            BindingFlags.Static | BindingFlags.NonPublic);

        [MenuItem(CreatePrivateMenuPath, isValidateFunction: true)]
        private static bool ValidateCreatePrivateStateMachine() => CanExecuteContextAction();

        [MenuItem(CreateChannelMenuPath, isValidateFunction: true)]
        private static bool ValidateCreateChannelStateMachine() => CanExecuteContextAction();

        [MenuItem(CreatePrivateMenuPath, isValidateFunction: false, priority = -19)]
        private static void CreatePrivateStateMachine()
        {
            ExecuteContextAction(StateMachineVariant.PrivateFiniteStateMachine);
        }

        [MenuItem(CreateChannelMenuPath, isValidateFunction: false, priority = -18)]
        private static void CreateChannelStateMachine()
        {
            ExecuteContextAction(StateMachineVariant.ChannelStateMachine);
        }

        private static bool CanExecuteContextAction()
        {
            UnityEngine.Object active = Selection.activeObject;

            if (active == null)
            {
                return true;
            }

            string assetPath = AssetDatabase.GetAssetPath(active);
            if (string.IsNullOrEmpty(assetPath))
            {
                return true;
            }

            if (AssetDatabase.IsValidFolder(assetPath))
            {
                return true;
            }

            if (active is MonoScript monoScript && assetPath.EndsWith(".cs"))
            {
                return EnumScriptAnalyzer.Analyze(monoScript.text).ContainsEnum;
            }

            return false;
        }

        private static void ExecuteContextAction(StateMachineVariant variant)
        {
            UnityEngine.Object active = Selection.activeObject;

            if (active is MonoScript monoScript)
            {
                string scriptPath = AssetDatabase.GetAssetPath(monoScript);
                OpenFromExistingEnumScript(monoScript, scriptPath, variant);
                return;
            }

            string rawFolder = ResolveActiveProjectFolder();
            string cleanFolder = StateMachineScaffolder.ResolveCleanParentFolder(rawFolder);
            StateMachineCreationPopup.OpenFromScratch(cleanFolder, variant);
        }

        private static void OpenFromExistingEnumScript(
            MonoScript monoScript,
            string assetPath,
            StateMachineVariant variant)
        {
            string source = !string.IsNullOrEmpty(assetPath) && File.Exists(assetPath)
                ? File.ReadAllText(assetPath)
                : monoScript.text;

            EnumAnalysisResult analysis = EnumScriptAnalyzer.Analyze(source);

            if (!analysis.ContainsEnum)
            {
                EditorUtility.DisplayDialog(
                    "No Enum Found",
                    $"No C# enum declaration was found in '{assetPath}'.",
                    "OK");
                return;
            }

            if (!analysis.IsPublic)
            {
                EditorUtility.DisplayDialog(
                    "Enum Must Be Public",
                    $"'{analysis.EnumName}' is not declared 'public'. Generated StateMachine classes are public and require a public state enum.",
                    "OK");
                return;
            }

            if (analysis.Members == null || analysis.Members.Count == 0)
            {
                EditorUtility.DisplayDialog(
                    "Empty Enum",
                    $"'{analysis.EnumName}' does not define any enum values. Add at least one state value before generating a State Machine.",
                    "OK");
                return;
            }

            string rawParent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            string cleanParent = StateMachineScaffolder.ResolveCleanParentFolder(rawParent);

            StateMachineCreationPopup.OpenFromExistingEnum(analysis, cleanParent, variant);
        }

        private static string ResolveActiveProjectFolder()
        {
            UnityEngine.Object active = Selection.activeObject;
            if (active != null)
            {
                string path = AssetDatabase.GetAssetPath(active);
                if (!string.IsNullOrEmpty(path))
                {
                    if (AssetDatabase.IsValidFolder(path))
                    {
                        return path.Replace('\\', '/');
                    }

                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir))
                    {
                        return dir.Replace('\\', '/');
                    }
                }
            }

            if (GetActiveFolderPathMethod != null)
            {
                if (GetActiveFolderPathMethod.Invoke(null, null) is string activeFolder &&
                    !string.IsNullOrEmpty(activeFolder))
                {
                    return activeFolder.Replace('\\', '/');
                }
            }

            return "Assets";
        }
    }

    /// <summary>
    /// Pop-up de création de dossier State Machine (à partir d'un enum existant ou de zéro),
    /// permettant notamment de vérifier/choisir le dossier de sortie et l'architecture.
    /// </summary>
    internal sealed class StateMachineCreationPopup : EditorWindow
    {
        private bool _fromExistingEnum;
        private string _existingEnumName;
        private string _existingEnumNamespace;
        private IReadOnlyList<string> _existingEnumMembers;

        private StateMachineVariant _variant;
        private string _parentFolder = "Assets";
        private string _baseName = "NewActor";
        private string _statesCsv = "Idle, Active";
        private string _targetNamespace = string.Empty;

        public static void OpenFromScratch(string parentFolder, StateMachineVariant variant)
        {
            var window = CreateInstance<StateMachineCreationPopup>();
            window.titleContent = new GUIContent("Create State Machine");
            window._fromExistingEnum = false;
            window._parentFolder = string.IsNullOrWhiteSpace(parentFolder) ? "Assets" : parentFolder;
            window._variant = variant;

            if (variant == StateMachineVariant.ChannelStateMachine)
            {
                window._baseName = "GameFlow";
                window._statesCsv = "Boot, MainMenu, Playing, Paused";
            }
            else
            {
                window._baseName = "NewActor";
                window._statesCsv = "Idle, Active, Disabled";
            }

            window.minSize = new Vector2(510f, 285f);
            window.maxSize = new Vector2(720f, 330f);
            window.ShowUtility();
        }

        public static void OpenFromExistingEnum(
            EnumAnalysisResult enumAnalysis,
            string cleanParentFolder,
            StateMachineVariant variant)
        {
            var window = CreateInstance<StateMachineCreationPopup>();
            window.titleContent = new GUIContent($"Create State Machine ({enumAnalysis.EnumName})");
            window._fromExistingEnum = true;
            window._existingEnumName = enumAnalysis.EnumName;
            window._existingEnumNamespace = enumAnalysis.NamespaceName ?? string.Empty;
            window._existingEnumMembers = enumAnalysis.Members;
            window._variant = variant;
            window._baseName = StateMachineScaffolder.DeriveBaseNameFromEnum(enumAnalysis.EnumName);
            window._targetNamespace = enumAnalysis.NamespaceName ?? string.Empty;
            window._parentFolder = string.IsNullOrWhiteSpace(cleanParentFolder) ? "Assets" : cleanParentFolder;

            window.minSize = new Vector2(510f, 285f);
            window.maxSize = new Vector2(720f, 330f);
            window.ShowUtility();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Scaffold State Machine Folder", EditorStyles.boldLabel);
            EditorGUILayout.Space(4f);

            _variant = (StateMachineVariant)EditorGUILayout.EnumPopup("Architecture", _variant);
            _baseName = EditorGUILayout.TextField("Base Name", _baseName);

            if (_fromExistingEnum)
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.TextField("Source Enum", _existingEnumName);
                    EditorGUILayout.TextField("Detected States", string.Join(", ", _existingEnumMembers));
                }
            }
            else
            {
                _statesCsv = EditorGUILayout.TextField("Enum States (CSV)", _statesCsv);
            }

            _targetNamespace = EditorGUILayout.TextField("Namespace (Optional)", _targetNamespace);

            using (new EditorGUILayout.HorizontalScope())
            {
                _parentFolder = EditorGUILayout.TextField("Destination Folder", _parentFolder);
                if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
                {
                    BrowseParentFolder();
                }
            }

            EditorGUILayout.Space(8f);

            string validationError = ValidateInputs(out IReadOnlyList<string> finalStates);
            bool isValid = validationError == null;

            if (!isValid)
            {
                EditorGUILayout.HelpBox(validationError, MessageType.Warning);
            }
            else
            {
                string trimmedBase = _baseName.Trim();
                string enumName = _fromExistingEnum ? _existingEnumName : $"{trimmedBase}State";
                string machineName = StateMachineScaffolder.GetMachineClassName(trimmedBase, _variant);
                string rootPath = $"{_parentFolder.TrimEnd('/', '\\')}/{machineName}";
                string enumNote = _fromExistingEnum ? string.Empty : $"{enumName}.cs, ";

                string channelDetails = _variant == StateMachineVariant.ChannelStateMachine
                    ? $"\nChannel Script: {EventChannelScriptGenerator.ConfiguredOutputFolder}/{EventChannelScriptGenerator.BuildChannelClassName(enumName)}.cs" +
                      $"\nAuto-Created SOs: {rootPath}/SO/ (ChangeState, StateEntered, StateExited)"
                    : string.Empty;

                EditorGUILayout.HelpBox(
                    $"Machine Folder: {rootPath}/\n" +
                    $"Scripts: {enumNote}{machineName}.cs, {trimmedBase}EventToState.cs + {finalStates.Count} state script(s) in States/.{channelDetails}",
                    MessageType.Info);
            }

            GUILayout.FlexibleSpace();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Cancel"))
                {
                    Close();
                    GUIUtility.ExitGUI();
                }

                using (new EditorGUI.DisabledScope(!isValid))
                {
                    if (GUILayout.Button("Create Folder & Scripts"))
                    {
                        string cleanBase = _baseName.Trim();
                        string enumName = _fromExistingEnum ? _existingEnumName : $"{cleanBase}State";

                        var request = new StateMachineScaffoldRequest
                        {
                            OutputParentFolder = _parentFolder.Trim(),
                            BaseName = cleanBase,
                            EnumName = enumName,
                            EnumNamespace = _fromExistingEnum ? _existingEnumNamespace : _targetNamespace.Trim(),
                            TargetNamespace = _targetNamespace.Trim(),
                            GenerateEnumScript = !_fromExistingEnum,
                            Variant = _variant,
                            StateNames = finalStates
                        };

                        if (StateMachineScaffolder.GenerateOnDisk(request))
                        {
                            Close();
                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }

            EditorGUILayout.Space(4f);
        }

        private void BrowseParentFolder()
        {
            string projectRoot = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/');
            string initial = Directory.Exists(_parentFolder) ? _parentFolder : "Assets";
            string selected = EditorUtility.OpenFolderPanel("Select Destination Parent Folder", initial, "");

            if (string.IsNullOrEmpty(selected))
            {
                return;
            }

            string normalized = selected.Replace('\\', '/');
            if (normalized.StartsWith(projectRoot + "/Assets", StringComparison.OrdinalIgnoreCase))
            {
                _parentFolder = normalized.Substring(projectRoot.Length + 1);
            }
            else
            {
                EditorUtility.DisplayDialog(
                    "Invalid Folder",
                    "Please select a folder inside this project's 'Assets/' directory.",
                    "OK");
            }
        }

        private string ValidateInputs(out IReadOnlyList<string> finalStates)
        {
            finalStates = null;

            if (string.IsNullOrWhiteSpace(_baseName) || !EnumScriptAnalyzer.IsValidIdentifier(_baseName.Trim()))
            {
                return "Base Name must be a valid C# identifier (e.g. 'Enemy', 'Player', 'GameFlow').";
            }

            if (_fromExistingEnum)
            {
                finalStates = _existingEnumMembers;
            }
            else
            {
                if (!StateMachineScaffolder.TryParseStateNames(_statesCsv, out List<string> parsed, out string stateError))
                {
                    return stateError;
                }
                finalStates = parsed;
            }

            if (!string.IsNullOrWhiteSpace(_targetNamespace) &&
                !EventChannelScriptGenerator.IsValidTypeReference(_targetNamespace.Trim()))
            {
                return $"'{_targetNamespace}' is not a valid C# namespace.";
            }

            if (string.IsNullOrWhiteSpace(_parentFolder) ||
                !_parentFolder.Replace('\\', '/').Trim().StartsWith("Assets"))
            {
                return "Destination Folder must be inside 'Assets/'.";
            }

            return null;
        }
    }
}
