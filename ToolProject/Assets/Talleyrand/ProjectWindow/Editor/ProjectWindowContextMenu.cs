// Author: Clement PERSYN

using System.Collections.Generic;
using UnityEditor;

namespace Talleyrand.ProjectWindow.Editor
{
    /// <summary>
    /// Entrées du clic droit de la fenêtre Project (menu <c>Assets</c>), volontairement à la racine
    /// pour s'intégrer au menu natif sans ajouter un sous-menu « Talleyrand » supplémentaire.
    /// </summary>
    internal static class ProjectWindowContextMenu
    {
        private const string FolderColorPath = "Assets/Folder Color...";
        private const string FavoritePath = "Assets/Toggle Favorite";
        private const int MenuPriority = 19; // Groupé près de « Show in Explorer » / « Open »

        [MenuItem(FolderColorPath, false, MenuPriority)]
        private static void OpenFolderColor()
        {
            FolderColorPickerWindow.Open(CollectSelectedFolderGuids());
        }

        [MenuItem(FolderColorPath, true)]
        private static bool ValidateFolderColor()
        {
            return CollectSelectedFolderGuids().Count > 0;
        }

        /// <summary>Si au moins un élément sélectionné n'est pas favori, tous deviennent favoris ; sinon tous sont retirés.</summary>
        [MenuItem(FavoritePath, false, MenuPriority + 1)]
        private static void ToggleFavorite()
        {
            string[] guids = Selection.assetGUIDs;
            if (guids == null || guids.Length == 0)
            {
                return;
            }

            ProjectWindowStateData state = ProjectWindowStore.State;
            bool makeFavorite = false;
            for (int i = 0; i < guids.Length; i++)
            {
                if (!state.IsFavorite(guids[i]))
                {
                    makeFavorite = true;
                    break;
                }
            }

            for (int i = 0; i < guids.Length; i++)
            {
                state.SetFavorite(guids[i], makeFavorite);
            }

            ProjectWindowStore.NotifyChanged();
        }

        [MenuItem(FavoritePath, true)]
        private static bool ValidateToggleFavorite()
        {
            string[] guids = Selection.assetGUIDs;
            return guids != null && guids.Length > 0;
        }

        private static List<string> CollectSelectedFolderGuids()
        {
            var result = new List<string>();
            string[] guids = Selection.assetGUIDs;
            if (guids == null)
            {
                return result;
            }

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path))
                {
                    result.Add(guids[i]);
                }
            }

            return result;
        }
    }
}
