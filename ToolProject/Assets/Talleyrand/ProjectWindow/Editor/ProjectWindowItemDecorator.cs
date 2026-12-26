// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.ProjectWindow.Editor
{
    /// <summary>
    /// Décore la fenêtre Project <b>native</b> via <see cref="EditorApplication.projectWindowItemOnGUI"/> :
    /// <list type="bullet">
    /// <item>Dossiers non colorés : 100 % icône plate native d'Unity (aucun redessin).</item>
    /// <item>Dossiers colorés (ou héritant d'un parent) : silhouette plate native d'Unity teintée, sans carré de fond.</item>
    /// <item>Assets en vue grille : fine bande de couleur par type + étoile sur les favoris.</item>
    /// </list>
    /// </summary>
    [InitializeOnLoad]
    internal static class ProjectWindowItemDecorator
    {
        private const float GridLabelHeight = 14f;

        private struct ItemInfo
        {
            public bool IsFolder;
            public bool IsEmptyFolder;
            public bool HasFolderColor;
            public Color FolderColor;
            public AssetCategory Category;
            public bool IsFavorite;
        }

        private static readonly Dictionary<string, ItemInfo> Cache = new Dictionary<string, ItemInfo>(512, StringComparer.Ordinal);
        private static readonly Color[] CategoryColors = new Color[ProjectWindowStateData.CategoryCount];
        private static readonly GUIContent StarContent = new GUIContent("★");
        private static readonly Color FavoriteGold = new Color32(242, 193, 78, 255);

        private static int _cachedRevision = int.MinValue;
        private static GUIStyle _starStyle;

        static ProjectWindowItemDecorator()
        {
            EditorApplication.projectWindowItemOnGUI += OnProjectItemGUI;
            EditorApplication.projectChanged += InvalidateCache;
        }

        public static void InvalidateCache()
        {
            Cache.Clear();
            _cachedRevision = int.MinValue;
        }

        private static void OnProjectItemGUI(string guid, Rect rect)
        {
            Event evt = Event.current;
            if (evt == null || string.IsNullOrEmpty(guid))
            {
                return;
            }

            if (evt.type != EventType.Repaint)
            {
                return;
            }

            ProjectWindowStateData state = ProjectWindowStore.State;
            if (state.Revision != _cachedRevision)
            {
                Cache.Clear();
                RebuildColorTables(state);
                _cachedRevision = state.Revision;
            }

            if (!Cache.TryGetValue(guid, out ItemInfo info))
            {
                info = Resolve(guid, state);
                Cache[guid] = info;
            }

            // En vue grille, une tuile est quasi-carrée (height ≈ width + 14).
            // En vue arbre/liste (même scalée à 26 px de haut), rect.width occupe toute la colonne (width >> height).
            bool isGrid = rect.height > 24f && rect.width <= rect.height + 20f;
            Rect iconRect = ComputeIconRect(rect, isGrid);

            if (info.IsFolder)
            {
                // Seuls les dossiers ayant une couleur (explicite ou héritée) sont teintés ;
                // les autres conservent l'icône plate native d'Unity sans aucune retouche.
                if (info.HasFolderColor)
                {
                    UnityFolderVisualState visualState = ResolveVisualState(guid, info.IsEmptyFolder, isGrid);
                    Texture2D flatMask = FolderIconFactory.GetFlatMask(visualState);
                    if (flatMask != null)
                    {
                        GUI.DrawTexture(iconRect, flatMask, ScaleMode.ScaleToFit, true, 0f, info.FolderColor, 0f, 0f);
                    }
                }
            }
            else if (isGrid && state.ShowTypeStripes && info.Category != AssetCategory.Other)
            {
                float inset = iconRect.width * 0.1f;
                var stripe = new Rect(iconRect.x + inset, iconRect.yMax - 2f, iconRect.width - (inset * 2f), 2f);
                EditorGUI.DrawRect(stripe, CategoryColors[(int)info.Category]);
            }

            if (info.IsFavorite && state.ShowFavoriteStars)
            {
                DrawFavoriteStar(rect, iconRect, isGrid);
            }
        }

        private static UnityFolderVisualState ResolveVisualState(string guid, bool isEmpty, bool isGrid)
        {
            if (isEmpty)
            {
                return UnityFolderVisualState.Empty;
            }

            if (!isGrid && ProjectFolderTreeScaler.IsFolderExpandedInTree(guid))
            {
                return UnityFolderVisualState.Opened;
            }

            return UnityFolderVisualState.Closed;
        }

        private static void DrawFavoriteStar(Rect itemRect, Rect iconRect, bool isGrid)
        {
            if (_starStyle == null)
            {
                _starStyle = new GUIStyle(EditorStyles.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 11,
                    padding = new RectOffset(0, 0, 0, 0)
                };
                _starStyle.normal.textColor = FavoriteGold;
            }

            Rect starRect = isGrid
                ? new Rect(iconRect.xMax - 14f, iconRect.y, 14f, 14f)
                : new Rect(itemRect.xMax - 16f, itemRect.y, 16f, itemRect.height);

            GUI.Label(starRect, StarContent, _starStyle);
        }

        private static Rect ComputeIconRect(Rect rect, bool isGrid)
        {
            if (isGrid)
            {
                float size = Mathf.Min(rect.width, rect.height - GridLabelHeight);
                return new Rect(rect.x + ((rect.width - size) * 0.5f), rect.y, size, size);
            }

            // Dans l'arbre (m_FolderTree / m_AssetTree), l'icône démarre exactement à rect.x et fait rect.height × rect.height.
            // Dans la liste du panneau droit (slider au minimum), Unity décale l'icône de 3 px et garde une ligne de 16 px.
            bool isRightPaneSmallList = Mathf.Approximately(rect.height, 16f) && rect.x > 120f;
            return new Rect(rect.x + (isRightPaneSmallList ? 3f : 0f), rect.y, rect.height, rect.height);
        }

        private static void RebuildColorTables(ProjectWindowStateData state)
        {
            for (int i = 0; i < CategoryColors.Length; i++)
            {
                CategoryColors[i] = state.GetCategoryColor((AssetCategory)i);
            }
        }

        private static ItemInfo Resolve(string guid, ProjectWindowStateData state)
        {
            var info = new ItemInfo { IsFavorite = state.IsFavorite(guid) };

            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path))
            {
                return info;
            }

            info.IsFolder = AssetDatabase.IsValidFolder(path);
            if (info.IsFolder)
            {
                info.HasFolderColor = TryResolveFolderColor(guid, path, state, out info.FolderColor);
                if (info.HasFolderColor)
                {
                    info.IsEmptyFolder = IsDirectoryEmptyIgnoringMeta(path);
                }
            }
            else
            {
                info.Category = Categorize(path);
            }

            return info;
        }

        private static bool IsDirectoryEmptyIgnoringMeta(string assetFolderPath)
        {
            try
            {
                if (!Directory.Exists(assetFolderPath))
                {
                    return false;
                }

                foreach (string entry in Directory.EnumerateFileSystemEntries(assetFolderPath))
                {
                    if (!entry.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryResolveFolderColor(string guid, string path, ProjectWindowStateData state, out Color color)
        {
            if (state.TryGetFolderColor(guid, out color))
            {
                return true;
            }

            if (!state.InheritFolderColors)
            {
                return false;
            }

            string current = path;
            while (true)
            {
                int slash = current.LastIndexOf('/');
                if (slash <= 0)
                {
                    return false;
                }

                current = current.Substring(0, slash);
                if (state.TryGetFolderColor(AssetDatabase.AssetPathToGUID(current), out color))
                {
                    return true;
                }
            }
        }

        internal static AssetCategory Categorize(string path)
        {
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext))
            {
                return AssetCategory.Other;
            }

            switch (ext.ToLowerInvariant())
            {
                case ".prefab":
                    return AssetCategory.Prefab;
                case ".unity":
                    return AssetCategory.Scene;
                case ".cs":
                    return AssetCategory.Script;
                case ".mat":
                    return AssetCategory.Material;
                case ".shader":
                case ".shadergraph":
                case ".shadersubgraph":
                case ".hlsl":
                case ".cginc":
                case ".compute":
                    return AssetCategory.Shader;
                case ".png":
                case ".jpg":
                case ".jpeg":
                case ".tga":
                case ".psd":
                case ".exr":
                case ".hdr":
                case ".tif":
                case ".tiff":
                case ".bmp":
                case ".svg":
                    return AssetCategory.Texture;
                case ".fbx":
                case ".obj":
                case ".blend":
                case ".dae":
                case ".3ds":
                case ".max":
                    return AssetCategory.Model;
                case ".wav":
                case ".mp3":
                case ".ogg":
                case ".aif":
                case ".aiff":
                case ".flac":
                    return AssetCategory.Audio;
                case ".anim":
                case ".controller":
                case ".overridecontroller":
                case ".mask":
                case ".playable":
                    return AssetCategory.Animation;
                case ".asset":
                    Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
                    return type != null && typeof(ScriptableObject).IsAssignableFrom(type)
                        ? AssetCategory.ScriptableObject
                        : AssetCategory.Other;
                default:
                    return AssetCategory.Other;
            }
        }
    }
}
