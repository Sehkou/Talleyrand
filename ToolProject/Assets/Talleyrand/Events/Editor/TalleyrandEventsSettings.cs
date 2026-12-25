// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Configuration éditeur persistée par projet (<c>ProjectSettings/TalleyrandEventsSettings.asset</c>)
    /// contrôlant notamment le dossier central où sont générés tous les scripts <c>*EventChannel.cs</c>.
    /// </summary>
    [FilePath("ProjectSettings/TalleyrandEventsSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    public sealed class TalleyrandEventsSettings : ScriptableSingleton<TalleyrandEventsSettings>
    {
        public const string DefaultChannelsFolder = "Assets/Channels";

        [SerializeField] private string _generatedChannelsFolder = DefaultChannelsFolder;

        /// <summary>Dossier cible actuel (toujours un sous-dossier valide sous <c>Assets/</c>).</summary>
        public string GeneratedChannelsFolder => IsValidChannelsSubfolder(_generatedChannelsFolder, out _)
            ? NormalizeFolderPath(_generatedChannelsFolder)
            : DefaultChannelsFolder;

        /// <summary>Accès à l'instance singleton du projet.</summary>
        public static TalleyrandEventsSettings Instance => instance;

        /// <summary>
        /// Vérifie qu'un chemin correspond bien à un sous-dossier de <c>Assets/</c> (interdit la racine <c>Assets</c> pure
        /// pour éviter de déplacer tout le projet lors d'une migration ultérieure).
        /// </summary>
        public static bool IsValidChannelsSubfolder(string folderPath, out string error)
        {
            if (string.IsNullOrWhiteSpace(folderPath))
            {
                error = "The folder path cannot be empty.";
                return false;
            }

            string normalized = NormalizeFolderPath(folderPath);
            if (!normalized.StartsWith("Assets/", StringComparison.Ordinal))
            {
                error = "The Channels folder must be a subfolder inside 'Assets/' (e.g. 'Assets/Channels').";
                return false;
            }

            string relative = normalized.Substring("Assets/".Length);
            if (string.IsNullOrWhiteSpace(relative) || relative.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                error = "The folder path contains invalid characters.";
                return false;
            }

            // Refuse de pointer à l'intérieur d'un dossier de package Talleyrand dans Assets/Talleyrand/{Events,Utils}
            if (normalized.StartsWith("Assets/Talleyrand/Events", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith("Assets/Talleyrand/Utils", StringComparison.OrdinalIgnoreCase))
            {
                error = "Generated channels must stay outside package assembly folders ('Assets/Talleyrand/Events' and 'Assets/Talleyrand/Utils').";
                return false;
            }

            error = null;
            return true;
        }

        /// <summary>
        /// Met à jour le dossier des channels générés et déplace optionnellement tous les assets du dossier précédent
        /// vers le nouveau dossier via <see cref="AssetDatabase.MoveAsset"/> (préservant 100 % des GUID <c>.meta</c>).
        /// </summary>
        public bool TrySetChannelsFolder(
            string newFolder,
            bool moveExistingFiles,
            out int movedFilesCount,
            out string error)
        {
            movedFilesCount = 0;

            if (!IsValidChannelsSubfolder(newFolder, out error))
            {
                return false;
            }

            string targetFolder = NormalizeFolderPath(newFolder);
            string previousFolder = GeneratedChannelsFolder;

            if (string.Equals(previousFolder, targetFolder, StringComparison.Ordinal))
            {
                _generatedChannelsFolder = targetFolder;
                Save(saveAsText: true);
                return true;
            }

            if (moveExistingFiles && AssetDatabase.IsValidFolder(previousFolder))
            {
                EnsureUnityFolderExists(targetFolder);

                string[] assetGuids = AssetDatabase.FindAssets(string.Empty, new[] { previousFolder });
                var assetPathsToMove = new List<string>();
                var seenPaths = new HashSet<string>(StringComparer.Ordinal);

                for (int i = 0; i < assetGuids.Length; i++)
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(assetGuids[i]).Replace('\\', '/');
                    if (string.IsNullOrEmpty(assetPath) || !seenPaths.Add(assetPath))
                    {
                        continue;
                    }

                    // Ignore les sous-dossiers eux-mêmes (on déplace les fichiers en recréant l'arborescence relative)
                    if (AssetDatabase.IsValidFolder(assetPath))
                    {
                        continue;
                    }

                    // Si le nouveau dossier est un sous-dossier de l'ancien, ne pas redéplacer ce qui y est déjà
                    if (assetPath.StartsWith(targetFolder + "/", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    assetPathsToMove.Add(assetPath);
                }

                AssetDatabase.StartAssetEditing();
                try
                {
                    for (int i = 0; i < assetPathsToMove.Count; i++)
                    {
                        string srcPath = assetPathsToMove[i];
                        string relative = srcPath.Substring(previousFolder.Length + 1);
                        string dstPath = $"{targetFolder}/{relative}";

                        string dstDirectory = Path.GetDirectoryName(dstPath)?.Replace('\\', '/');
                        if (!string.IsNullOrEmpty(dstDirectory))
                        {
                            EnsureUnityFolderExists(dstDirectory);
                        }

                        string moveError = AssetDatabase.MoveAsset(srcPath, dstPath);
                        if (string.IsNullOrEmpty(moveError))
                        {
                            movedFilesCount++;
                        }
                        else
                        {
                            Debug.LogWarning(
                                $"[TalleyrandEventsSettings] Could not move '{srcPath}' to '{dstPath}': {moveError}");
                        }
                    }
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                }

                CleanupFolderIfEmpty(previousFolder, targetFolder);
                AssetDatabase.Refresh();
            }

            _generatedChannelsFolder = targetFolder;
            Save(saveAsText: true);
            return true;
        }

        public static string NormalizeFolderPath(string path)
        {
            return (path ?? string.Empty).Replace('\\', '/').Trim().TrimEnd('/');
        }

        internal static int CountMovableFilesInFolder(string folderPath, string excludedTargetSubfolder = null)
        {
            if (!AssetDatabase.IsValidFolder(folderPath))
            {
                return 0;
            }

            string[] guids = AssetDatabase.FindAssets(string.Empty, new[] { folderPath });
            var uniqueFiles = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]).Replace('\\', '/');
                if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(excludedTargetSubfolder) &&
                    path.StartsWith(excludedTargetSubfolder + "/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                uniqueFiles.Add(path);
            }

            return uniqueFiles.Count;
        }

        private static void EnsureUnityFolderExists(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            if (parts.Length == 0 || parts[0] != "Assets")
            {
                return;
            }

            string current = "Assets";
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static void CleanupFolderIfEmpty(string oldFolder, string newFolder)
        {
            if (newFolder.StartsWith(oldFolder + "/", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (!Directory.Exists(oldFolder))
            {
                return;
            }

            string[] remainingFiles = Directory.GetFiles(oldFolder, "*", SearchOption.AllDirectories);
            // S'il ne reste aucun fichier (hors .meta de sous-dossiers vides éventuels)
            bool hasRealFiles = false;
            for (int i = 0; i < remainingFiles.Length; i++)
            {
                if (!remainingFiles[i].EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                {
                    hasRealFiles = true;
                    break;
                }
            }

            if (!hasRealFiles)
            {
                AssetDatabase.DeleteAsset(oldFolder);
            }
        }
    }

    /// <summary>
    /// Interface éditeur partagée entre <c>Edit &gt; Project Settings &gt; Talleyrand &gt; Events</c>
    /// et l'onglet <c>Settings</c> de <see cref="EventChannelWindow"/>.
    /// </summary>
    internal static class TalleyrandEventsSettingsUI
    {
        private static string _pendingFolderInput;

        public static void ResetDraftToCurrent()
        {
            _pendingFolderInput = TalleyrandEventsSettings.Instance.GeneratedChannelsFolder;
        }

        public static void DrawGUI()
        {
            TalleyrandEventsSettings settings = TalleyrandEventsSettings.Instance;
            string currentFolder = settings.GeneratedChannelsFolder;

            if (_pendingFolderInput == null)
            {
                _pendingFolderInput = currentFolder;
            }

            EditorGUILayout.LabelField("Generated Event Channels Folder", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "All generated *EventChannel.cs scripts (from Structs or Channel State Machines) are placed in this folder.\n" +
                "Changing it can automatically move all existing files from the old folder while preserving Unity GUID references.",
                MessageType.Info);

            EditorGUILayout.Space(4f);

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.TextField("Current Active Folder", currentFolder);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                _pendingFolderInput = EditorGUILayout.TextField("New Folder Path", _pendingFolderInput);

                if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
                {
                    string picked = PromptProjectSubfolder(_pendingFolderInput);
                    if (!string.IsNullOrEmpty(picked))
                    {
                        _pendingFolderInput = picked;
                        GUI.FocusControl(null);
                    }
                }
            }

            string normalizedDraft = TalleyrandEventsSettings.NormalizeFolderPath(_pendingFolderInput);
            bool isValid = TalleyrandEventsSettings.IsValidChannelsSubfolder(normalizedDraft, out string validationError);
            bool hasChanged = !string.Equals(normalizedDraft, currentFolder, StringComparison.Ordinal);

            if (!isValid)
            {
                EditorGUILayout.HelpBox(validationError, MessageType.Warning);
            }
            else if (hasChanged)
            {
                int movableCount = TalleyrandEventsSettings.CountMovableFilesInFolder(currentFolder, normalizedDraft);
                EditorGUILayout.HelpBox(
                    movableCount > 0
                        ? $"Applying will move {movableCount} existing file(s) from '{currentFolder}' to '{normalizedDraft}'."
                        : $"No existing files in '{currentFolder}' to move. Future channels will be created in '{normalizedDraft}'.",
                    MessageType.None);
            }

            EditorGUILayout.Space(6f);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!isValid || !hasChanged))
                {
                    if (GUILayout.Button("Apply Folder Change"))
                    {
                        ApplyWithConfirmation(settings, currentFolder, normalizedDraft);
                    }
                }

                using (new EditorGUI.DisabledScope(string.Equals(currentFolder, TalleyrandEventsSettings.DefaultChannelsFolder, StringComparison.Ordinal)))
                {
                    if (GUILayout.Button($"Reset to Default ({TalleyrandEventsSettings.DefaultChannelsFolder})"))
                    {
                        _pendingFolderInput = TalleyrandEventsSettings.DefaultChannelsFolder;
                        ApplyWithConfirmation(settings, currentFolder, TalleyrandEventsSettings.DefaultChannelsFolder);
                    }
                }
            }
        }

        private static void ApplyWithConfirmation(TalleyrandEventsSettings settings, string oldFolder, string newFolder)
        {
            int movableCount = TalleyrandEventsSettings.CountMovableFilesInFolder(oldFolder, newFolder);
            bool shouldMove = false;

            if (movableCount > 0)
            {
                int choice = EditorUtility.DisplayDialogComplex(
                    "Move Existing Channel Files?",
                    $"'{oldFolder}' currently contains {movableCount} file(s).\n\n" +
                    $"Do you want to move them to '{newFolder}' (preserving all Unity references)?",
                    "Move Files & Save",
                    "Cancel",
                    "Change Path Only");

                if (choice == 1) // Cancel
                {
                    return;
                }

                shouldMove = choice == 0;
            }

            if (settings.TrySetChannelsFolder(newFolder, shouldMove, out int movedCount, out string error))
            {
                _pendingFolderInput = settings.GeneratedChannelsFolder;
                GUI.FocusControl(null);

                if (shouldMove)
                {
                    Debug.Log($"[TalleyrandEventsSettings] Channels folder set to '{newFolder}' ({movedCount} file(s) moved from '{oldFolder}').");
                }
                else
                {
                    Debug.Log($"[TalleyrandEventsSettings] Channels folder set to '{newFolder}'.");
                }
            }
            else
            {
                EditorUtility.DisplayDialog("Invalid Channels Folder", error, "OK");
            }
        }

        private static string PromptProjectSubfolder(string currentDraft)
        {
            string projectRoot = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/');
            string initial = Directory.Exists(currentDraft) ? currentDraft : "Assets";
            string selected = EditorUtility.OpenFolderPanel("Select Generated Channels Folder", initial, "");

            if (string.IsNullOrEmpty(selected))
            {
                return null;
            }

            string normalized = selected.Replace('\\', '/').TrimEnd('/');
            if (normalized.StartsWith(projectRoot + "/Assets/", StringComparison.OrdinalIgnoreCase))
            {
                return normalized.Substring(projectRoot.Length + 1);
            }

            EditorUtility.DisplayDialog(
                "Invalid Folder",
                "Please select a subfolder inside this project's 'Assets/' directory (e.g. 'Assets/Channels').",
                "OK");
            return null;
        }
    }

    internal static class TalleyrandEventsSettingsProviderRegister
    {
        [SettingsProvider]
        public static SettingsProvider CreateSettingsProvider()
        {
            return new SettingsProvider("Project/Talleyrand/Events", SettingsScope.Project)
            {
                label = "Events",
                keywords = new HashSet<string>(new[] { "Talleyrand", "Events", "Channel", "Channels", "Folder", "ScriptableObject" }),
                activateHandler = (_, _) => TalleyrandEventsSettingsUI.ResetDraftToCurrent(),
                guiHandler = _ =>
                {
                    EditorGUILayout.Space(6f);
                    TalleyrandEventsSettingsUI.DrawGUI();
                }
            };
        }
    }
}
