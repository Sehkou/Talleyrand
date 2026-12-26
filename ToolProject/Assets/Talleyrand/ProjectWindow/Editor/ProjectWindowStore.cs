// Author: Clement PERSYN

using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.ProjectWindow.Editor
{
    /// <summary>
    /// Point d'accès unique à <see cref="ProjectWindowStateData"/> : persistance par utilisateur dans
    /// <c>UserSettings/TalleyrandProjectWindow.json</c> (hors Git) et alimentation automatique de l'historique
    /// des fichiers récents (sélection dans le projet + imports ponctuels).
    /// </summary>
    [InitializeOnLoad]
    internal sealed class ProjectWindowStore : AssetPostprocessor
    {
        private const string StorageFilePath = "UserSettings/TalleyrandProjectWindow.json";
        private const string LegacyStorageFilePath = "UserSettings/TalleyrandContentDrawer.json";

        /// <summary>Au-delà de ce nombre d'imports simultanés (réimport massif), on n'alimente pas l'historique.</summary>
        private const int MaxImportsTrackedPerBatch = 8;

        private static ProjectWindowStateData _state;
        private static bool _saveScheduled;
        private static string _ignoredSelectionGuid;

        /// <summary>Déclenché après toute modification (historique, favoris, couleurs, préférences).</summary>
        public static event Action Changed;

        public static ProjectWindowStateData State
        {
            get
            {
                if (_state == null)
                {
                    LoadFromDisk();
                }

                return _state;
            }
        }

        static ProjectWindowStore()
        {
            Selection.selectionChanged += OnSelectionChanged;
        }

        /// <summary>Sauvegarde (différée et regroupée), notifie les vues et redessine la fenêtre Project.</summary>
        public static void NotifyChanged()
        {
            ScheduleSave();
            Changed?.Invoke();
            EditorApplication.RepaintProjectWindow();
        }

        /// <summary>
        /// Sélectionne un asset sans le remonter dans l'historique (évite que la liste Recent se réordonne sous le curseur).
        /// </summary>
        public static void SelectWithoutRecording(UnityEngine.Object asset)
        {
            if (asset == null)
            {
                return;
            }

            _ignoredSelectionGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset));
            Selection.activeObject = asset;
        }

        public static void RecordAssetPath(string assetPath)
        {
            if (!IsTrackableProjectFile(assetPath))
            {
                return;
            }

            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            if (!string.IsNullOrEmpty(guid) && State.RecordRecentGuid(guid))
            {
                ScheduleSave();
                Changed?.Invoke();
            }
        }

        public static void SaveNow()
        {
            if (_state == null)
            {
                return;
            }

            try
            {
                string dir = Path.GetDirectoryName(StorageFilePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(StorageFilePath, JsonUtility.ToJson(_state, prettyPrint: true), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Talleyrand.ProjectWindow] Failed to save '{StorageFilePath}': {ex.Message}");
            }
        }

        internal static void ScheduleSave()
        {
            if (_saveScheduled)
            {
                return;
            }

            _saveScheduled = true;
            EditorApplication.delayCall += FlushScheduledSave;
        }

        private static void FlushScheduledSave()
        {
            _saveScheduled = false;
            SaveNow();
        }

        private static void OnSelectionChanged()
        {
            string ignored = _ignoredSelectionGuid;
            _ignoredSelectionGuid = null;

            string[] guids = Selection.assetGUIDs;
            if (guids == null || guids.Length == 0)
            {
                return;
            }

            if (guids.Length == 1 && string.Equals(guids[0], ignored, StringComparison.Ordinal))
            {
                return;
            }

            bool changed = false;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (IsTrackableProjectFile(path) && State.RecordRecentGuid(guids[i]))
                {
                    changed = true;
                }
            }

            if (changed)
            {
                ScheduleSave();
                Changed?.Invoke();
            }
        }

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            bool changed = false;

            if (importedAssets != null && importedAssets.Length <= MaxImportsTrackedPerBatch)
            {
                for (int i = 0; i < importedAssets.Length; i++)
                {
                    string path = importedAssets[i];
                    if (!IsTrackableProjectFile(path))
                    {
                        continue;
                    }

                    string guid = AssetDatabase.AssetPathToGUID(path);
                    if (!string.IsNullOrEmpty(guid) && State.RecordRecentGuid(guid))
                    {
                        changed = true;
                    }
                }
            }

            bool structureChanged = (deletedAssets != null && deletedAssets.Length > 0) ||
                                    (movedAssets != null && movedAssets.Length > 0);

            if (changed)
            {
                ScheduleSave();
            }

            if (changed || structureChanged)
            {
                Changed?.Invoke();
            }
        }

        private static bool IsTrackableProjectFile(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            if (!assetPath.StartsWith("Assets/", StringComparison.Ordinal))
            {
                return false;
            }

            return !AssetDatabase.IsValidFolder(assetPath);
        }

        private static void LoadFromDisk()
        {
            // Migration transparente depuis l'ancien Content Drawer (mêmes noms de champs pour recents/favoris/couleurs).
            string source = File.Exists(StorageFilePath)
                ? StorageFilePath
                : (File.Exists(LegacyStorageFilePath) ? LegacyStorageFilePath : null);

            if (source != null)
            {
                try
                {
                    _state = JsonUtility.FromJson<ProjectWindowStateData>(File.ReadAllText(source));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Talleyrand.ProjectWindow] Corrupted '{source}', resetting state: {ex.Message}");
                    _state = null;
                }
            }

            if (_state == null)
            {
                _state = new ProjectWindowStateData();
            }
        }
    }
}
