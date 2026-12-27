// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Talleyrand.ProjectWindow.Editor
{
    /// <summary>Catégories d'assets associées à une bande de couleur dans la fenêtre Project.</summary>
    internal enum AssetCategory
    {
        Other = 0,
        Prefab = 1,
        Scene = 2,
        Script = 3,
        ScriptableObject = 4,
        Material = 5,
        Shader = 6,
        Texture = 7,
        Model = 8,
        Audio = 9,
        Animation = 10
    }

    /// <summary>Entrée sérialisable associant une couleur hexadécimale au GUID d'un dossier.</summary>
    [Serializable]
    internal struct FolderColorEntry
    {
        public string Guid;
        public string HexColor;
    }

    /// <summary>
    /// Modèle d'état pur C# (aucun accès disque ni AssetDatabase) : historique MRU, favoris, couleurs de dossiers,
    /// échelle de l'arbre de dossiers à gauche, verrouillage (cadenas) du tiroir et géométrie mémorisée.
    /// </summary>
    /// <remarks>
    /// <see cref="Revision"/> n'est incrémentée que par les changements <b>visuels</b> (couleurs, favoris, échelle, options)
    /// afin que le décorateur de la fenêtre Project n'invalide pas son cache à chaque sélection.
    /// </remarks>
    [Serializable]
    internal sealed class ProjectWindowStateData
    {
        public const int MaxRecentFiles = 36;
        public const int CategoryCount = 11;
        public const float MinFolderTreeScale = 1.0f;
        public const float MaxFolderTreeScale = 1.6f;

        /// <summary>Couleur par défaut proposée à l'ouverture du color picker d'un dossier non coloré.</summary>
        public static readonly Color DefaultFolderColor = new Color32(0x3D, 0x8B, 0xD9, 0xFF);

        [SerializeField] private List<string> _recentFileGuids = new List<string>();
        [SerializeField] private List<string> _favoriteGuids = new List<string>();
        [SerializeField] private List<FolderColorEntry> _folderColors = new List<FolderColorEntry>();
        [SerializeField] private string[] _categoryColorOverrides = new string[CategoryCount];
        [SerializeField] private float _folderTreeScale = 1.0f;

        [Tooltip("Active le mode Content Drawer style Unreal (tiroir flottant 2 onglets sur Ctrl+Espace, auto-close, cadenas et scaling de l'arbre gauche). Désactivé par défaut pour ne pas modifier l'éditeur des autres membres de l'équipe.")]
        public bool EnableContentDrawerMode;

        [Tooltip("Affiche une bande de couleur par type sous les assets en vue grille (opt-in).")]
        public bool ShowTypeStripes;

        [Tooltip("Affiche une étoile sur les éléments favoris.")]
        public bool ShowFavoriteStars = true;

        [Tooltip("Un sous-dossier sans couleur hérite de la couleur de son parent le plus proche.")]
        public bool InheritFolderColors = true;

        [Tooltip("État du cadenas du tiroir flottant (Project + Recent Files) : verrouillé = ne se ferme pas tout seul.")]
        public bool IsDrawerLocked;

        [Tooltip("Ferme automatiquement le tiroir flottant (si déverrouillé) après un Drag & Drop vers la Scène, la Hierarchy ou l'Inspector.")]
        public bool AutoCloseOnDragAndDrop = true;

        [Tooltip("Si Project est docké dans la fenêtre principale, Ctrl+Espace / Ctrl+H le maximise temporairement.")]
        public bool MaximizeProjectOnShortcut = true;

        // Géométrie et disposition mémorisées du tiroir flottant (Project + Recent Files)
        public bool HasSavedDrawerRect;
        public float DrawerX;
        public float DrawerY;
        public float DrawerWidth = 1400f;
        public float DrawerHeight = 380f;
        public int ProjectGridSize;
        public float ProjectDirectoriesWidth;
        public string LastActiveFolderPath = "Assets";
        public string LastActiveFolderGuid = string.Empty;

        [NonSerialized] private Dictionary<string, Color> _colorLookup;
        [NonSerialized] private int _revision;

        public IReadOnlyList<string> RecentFileGuids => _recentFileGuids;
        public IReadOnlyList<string> FavoriteGuids => _favoriteGuids;
        public int FolderColorCount => _folderColors.Count;

        /// <summary>Compteur incrémenté à chaque changement visuel (couleurs, favoris, échelle, préférences).</summary>
        public int Revision => _revision;

        /// <summary>Facteur d'échelle (icône + texte) de l'arbre des dossiers à gauche, borné entre 1.0 et 1.6.</summary>
        public float FolderTreeScale
        {
            get => Mathf.Clamp(_folderTreeScale <= 0.01f ? 1.0f : _folderTreeScale, MinFolderTreeScale, MaxFolderTreeScale);
            set
            {
                float clamped = Mathf.Clamp(value, MinFolderTreeScale, MaxFolderTreeScale);
                if (!Mathf.Approximately(_folderTreeScale, clamped))
                {
                    _folderTreeScale = clamped;
                    _revision++;
                }
            }
        }

        /// <summary>Signale un changement de préférence publique (champs modifiés directement par l'UI).</summary>
        public void NotifyVisualChange()
        {
            _revision++;
        }

        // ==================== DRAWER GEOMETRY ====================

        public void SaveDrawerRect(Rect rect)
        {
            if (rect.width < 240f || rect.height < 140f)
            {
                return;
            }

            HasSavedDrawerRect = true;
            DrawerX = rect.x;
            DrawerY = rect.y;
            DrawerWidth = rect.width;
            DrawerHeight = rect.height;
        }

        public bool TryGetSavedDrawerRect(out Rect rect)
        {
            if (HasSavedDrawerRect && DrawerWidth >= 240f && DrawerHeight >= 140f)
            {
                rect = new Rect(DrawerX, DrawerY, DrawerWidth, DrawerHeight);
                return true;
            }

            rect = default;
            return false;
        }

        // ==================== RECENT FILES (MRU) ====================

        /// <summary>Place un GUID en tête de l'historique (dédupliqué, plafonné à <see cref="MaxRecentFiles"/>). O(n), n ≤ 36.</summary>
        /// <returns><c>true</c> si l'historique a changé.</returns>
        public bool RecordRecentGuid(string guid)
        {
            if (string.IsNullOrWhiteSpace(guid))
            {
                return false;
            }

            if (_recentFileGuids.Count > 0 && string.Equals(_recentFileGuids[0], guid, StringComparison.Ordinal))
            {
                return false;
            }

            for (int i = _recentFileGuids.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_recentFileGuids[i], guid, StringComparison.Ordinal))
                {
                    _recentFileGuids.RemoveAt(i);
                }
            }

            _recentFileGuids.Insert(0, guid);

            while (_recentFileGuids.Count > MaxRecentFiles)
            {
                _recentFileGuids.RemoveAt(_recentFileGuids.Count - 1);
            }

            return true;
        }

        public bool RemoveRecentGuid(string guid)
        {
            return !string.IsNullOrEmpty(guid) && _recentFileGuids.Remove(guid);
        }

        public void ClearRecents()
        {
            _recentFileGuids.Clear();
        }

        // ==================== FAVORITES ====================

        public bool IsFavorite(string guid)
        {
            return !string.IsNullOrEmpty(guid) && _favoriteGuids.Contains(guid);
        }

        /// <summary>Ajoute ou retire un favori. Retourne <c>true</c> s'il est désormais favori.</summary>
        public bool ToggleFavorite(string guid)
        {
            bool next = !IsFavorite(guid);
            SetFavorite(guid, next);
            return next && !string.IsNullOrWhiteSpace(guid);
        }

        public void SetFavorite(string guid, bool favorite)
        {
            if (string.IsNullOrWhiteSpace(guid))
            {
                return;
            }

            int index = _favoriteGuids.IndexOf(guid);
            if (favorite && index < 0)
            {
                _favoriteGuids.Add(guid);
                _revision++;
            }
            else if (!favorite && index >= 0)
            {
                _favoriteGuids.RemoveAt(index);
                _revision++;
            }
        }

        // ==================== FOLDER COLORS ====================

        /// <summary>Définit la couleur d'un dossier, ou la supprime si <paramref name="color"/> est <c>null</c>.</summary>
        public void SetFolderColor(string folderGuid, Color? color)
        {
            if (string.IsNullOrWhiteSpace(folderGuid))
            {
                return;
            }

            for (int i = _folderColors.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_folderColors[i].Guid, folderGuid, StringComparison.Ordinal))
                {
                    _folderColors.RemoveAt(i);
                }
            }

            if (color.HasValue)
            {
                _folderColors.Add(new FolderColorEntry
                {
                    Guid = folderGuid,
                    HexColor = "#" + ColorUtility.ToHtmlStringRGB(color.Value)
                });
            }

            _colorLookup = null;
            _revision++;
        }

        /// <summary>Couleur explicitement assignée à ce dossier (sans héritage). O(1) après construction du lookup.</summary>
        public bool TryGetFolderColor(string folderGuid, out Color color)
        {
            color = DefaultFolderColor;
            if (string.IsNullOrEmpty(folderGuid))
            {
                return false;
            }

            EnsureColorLookup();
            return _colorLookup.TryGetValue(folderGuid, out color);
        }

        public void ClearAllFolderColors()
        {
            _folderColors.Clear();
            _colorLookup = null;
            _revision++;
        }

        // ==================== ASSET TYPE COLORS ====================

        public Color GetCategoryColor(AssetCategory category)
        {
            EnsureCategoryArray();
            string hex = _categoryColorOverrides[(int)category];
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color parsed))
            {
                return parsed;
            }

            return GetDefaultCategoryColor(category);
        }

        /// <summary>Surcharge la couleur d'une catégorie, ou revient au défaut si <paramref name="color"/> est <c>null</c>.</summary>
        public void SetCategoryColor(AssetCategory category, Color? color)
        {
            EnsureCategoryArray();
            _categoryColorOverrides[(int)category] = color.HasValue ? "#" + ColorUtility.ToHtmlStringRGB(color.Value) : string.Empty;
            _revision++;
        }

        public bool HasCategoryOverride(AssetCategory category)
        {
            EnsureCategoryArray();
            return !string.IsNullOrEmpty(_categoryColorOverrides[(int)category]);
        }

        public static Color GetDefaultCategoryColor(AssetCategory category)
        {
            switch (category)
            {
                case AssetCategory.Prefab: return Hex(0x3D, 0x8B, 0xD9);           // Bleu
                case AssetCategory.Scene: return Hex(0xE8, 0x75, 0x3A);            // Orange
                case AssetCategory.Script: return Hex(0x2F, 0xB3, 0xC9);           // Cyan
                case AssetCategory.ScriptableObject: return Hex(0x9B, 0x6B, 0xDF); // Violet (Data Asset)
                case AssetCategory.Material: return Hex(0x4C, 0xAF, 0x50);         // Vert
                case AssetCategory.Shader: return Hex(0x26, 0xA6, 0x9A);           // Teal
                case AssetCategory.Texture: return Hex(0xD9, 0x53, 0x4F);          // Rouge
                case AssetCategory.Model: return Hex(0xD9, 0xC0, 0x4A);            // Jaune
                case AssetCategory.Audio: return Hex(0xE0, 0x5A, 0xB0);            // Magenta
                case AssetCategory.Animation: return Hex(0x79, 0x86, 0xCB);        // Indigo
                default: return Hex(0x7D, 0x8A, 0x99);                             // Ardoise
            }
        }

        // ==================== INTERNALS ====================

        private void EnsureColorLookup()
        {
            if (_colorLookup != null)
            {
                return;
            }

            _colorLookup = new Dictionary<string, Color>(_folderColors.Count, StringComparer.Ordinal);
            for (int i = 0; i < _folderColors.Count; i++)
            {
                FolderColorEntry entry = _folderColors[i];
                if (!string.IsNullOrEmpty(entry.Guid) && TryParse(entry.HexColor, out Color parsed))
                {
                    _colorLookup[entry.Guid] = parsed;
                }
            }
        }

        private void EnsureCategoryArray()
        {
            if (_categoryColorOverrides == null || _categoryColorOverrides.Length != CategoryCount)
            {
                var resized = new string[CategoryCount];
                if (_categoryColorOverrides != null)
                {
                    Array.Copy(_categoryColorOverrides, resized, Math.Min(_categoryColorOverrides.Length, CategoryCount));
                }

                _categoryColorOverrides = resized;
            }
        }

        private static bool TryParse(string hex, out Color color)
        {
            color = default;
            return !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out color);
        }

        private static Color Hex(byte r, byte g, byte b)
        {
            return new Color32(r, g, b, 255);
        }
    }
}
