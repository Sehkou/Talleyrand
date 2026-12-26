// Author: Clement PERSYN

using UnityEditor;
using UnityEngine;

namespace Talleyrand.ProjectWindow.Editor
{
    /// <summary>
    /// Page <c>Edit &gt; Preferences &gt; Talleyrand &gt; Project Window</c> :
    /// échelle de l'arbre des dossiers à gauche (icône + texte), comportement du cadenas / Drag &amp; Drop,
    /// et couleurs par type d'asset.
    /// </summary>
    internal sealed class ProjectWindowPreferencesProvider : SettingsProvider
    {
        private const string PreferencePath = "Preferences/Talleyrand/Project Window";

        private static readonly GUIContent TreeScaleLabel = new GUIContent(
            "Left folder tree scale",
            "Scales folder icons, row height, and font size in the Project window's left folder tree without affecting Hierarchy.");

        private static readonly GUIContent InheritLabel = new GUIContent(
            "Inherit folder colors",
            "Uncolored subfolders inherit the custom color of their nearest colored parent (keeping Unity's flat folder style).");

        private static readonly GUIContent StripesLabel = new GUIContent(
            "Asset type stripes (grid)",
            "Colored stripe under assets in grid view, by asset category.");

        private static readonly GUIContent StarsLabel = new GUIContent(
            "Favorite stars",
            "Show a star overlay on favorite items.");

        private static readonly GUIContent LockDrawerLabel = new GUIContent(
            "Lock drawer open (🔒)",
            "Same as the padlock icon in the top-right corner of Project / Recent Files: prevents auto-close on focus loss or Drag & Drop.");

        private static readonly GUIContent AutoCloseDropLabel = new GUIContent(
            "Auto-close after Drag & Drop",
            "When the floating drawer is unlocked, automatically closes it after dropping an asset into Scene, Hierarchy, or Inspector.");

        private static readonly GUIContent MaximizeLabel = new GUIContent(
            "Maximize when docked in layout",
            "If Project is docked inside the main Unity window instead of floating, Ctrl+Space / Ctrl+H temporarily maximizes it.");

        private static GUIStyle _paddedStyle;

        private ProjectWindowPreferencesProvider()
            : base(PreferencePath, SettingsScope.User, new[] { "folder", "color", "scale", "lock", "favorite", "recent", "project", "talleyrand" })
        {
        }

        [SettingsProvider]
        public static SettingsProvider Create()
        {
            return new ProjectWindowPreferencesProvider();
        }

        public override void OnGUI(string searchContext)
        {
            ProjectWindowStateData state = ProjectWindowStore.State;
            bool changed = false;

            float previousLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 220f;

            if (_paddedStyle == null)
            {
                _paddedStyle = new GUIStyle { padding = new RectOffset(10, 10, 6, 6) };
            }

            using (new EditorGUILayout.VerticalScope(_paddedStyle))
            {
                EditorGUILayout.LabelField("Folder Tree & Display", EditorStyles.boldLabel);

                using (new EditorGUILayout.HorizontalScope())
                {
                    float currentScale = state.FolderTreeScale;
                    float nextScale = EditorGUILayout.Slider(
                        TreeScaleLabel,
                        currentScale,
                        ProjectWindowStateData.MinFolderTreeScale,
                        ProjectWindowStateData.MaxFolderTreeScale);

                    if (!Mathf.Approximately(currentScale, nextScale))
                    {
                        state.FolderTreeScale = nextScale;
                        changed = true;
                    }

                    using (new EditorGUI.DisabledScope(Mathf.Approximately(state.FolderTreeScale, 1.0f)))
                    {
                        if (GUILayout.Button("100%", GUILayout.Width(52f)))
                        {
                            state.FolderTreeScale = 1.0f;
                            changed = true;
                        }
                    }
                }

                EditorGUI.BeginChangeCheck();
                state.InheritFolderColors = EditorGUILayout.Toggle(InheritLabel, state.InheritFolderColors);
                state.ShowTypeStripes = EditorGUILayout.Toggle(StripesLabel, state.ShowTypeStripes);
                state.ShowFavoriteStars = EditorGUILayout.Toggle(StarsLabel, state.ShowFavoriteStars);
                if (EditorGUI.EndChangeCheck())
                {
                    state.NotifyVisualChange();
                    changed = true;
                }

                EditorGUILayout.Space(8f);
                EditorGUILayout.LabelField("Drawer Behavior (Ctrl+Space / Ctrl+H)", EditorStyles.boldLabel);

                bool nextLocked = EditorGUILayout.Toggle(LockDrawerLabel, state.IsDrawerLocked);
                if (nextLocked != state.IsDrawerLocked)
                {
                    ProjectDrawerController.SetDrawerLocked(nextLocked);
                }

                EditorGUI.BeginChangeCheck();
                state.AutoCloseOnDragAndDrop = EditorGUILayout.Toggle(AutoCloseDropLabel, state.AutoCloseOnDragAndDrop);
                state.MaximizeProjectOnShortcut = EditorGUILayout.Toggle(MaximizeLabel, state.MaximizeProjectOnShortcut);
                if (EditorGUI.EndChangeCheck())
                {
                    changed = true;
                }

                EditorGUILayout.Space(8f);
                EditorGUILayout.LabelField("Asset Type Colors", EditorStyles.boldLabel);
                for (int i = 0; i < ProjectWindowStateData.CategoryCount; i++)
                {
                    var category = (AssetCategory)i;
                    if (category == AssetCategory.Other)
                    {
                        continue;
                    }

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        Color current = state.GetCategoryColor(category);
                        Color next = EditorGUILayout.ColorField(ObjectNames.NicifyVariableName(category.ToString()), current);
                        if (next != current)
                        {
                            state.SetCategoryColor(category, next);
                            changed = true;
                        }

                        using (new EditorGUI.DisabledScope(!state.HasCategoryOverride(category)))
                        {
                            if (GUILayout.Button("Reset", GUILayout.Width(52f)))
                            {
                                state.SetCategoryColor(category, null);
                                changed = true;
                            }
                        }
                    }
                }

                EditorGUILayout.Space(8f);
                EditorGUILayout.LabelField("Data", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button($"Clear folder colors ({state.FolderColorCount})") &&
                        EditorUtility.DisplayDialog("Clear folder colors", "Remove every custom folder color?", "Clear", "Cancel"))
                    {
                        state.ClearAllFolderColors();
                        changed = true;
                    }

                    if (GUILayout.Button($"Clear recent history ({state.RecentFileGuids.Count})"))
                    {
                        state.ClearRecents();
                        changed = true;
                    }
                }

                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(
                    "Ctrl+Space : open/close the 2-tab drawer (Project | Recent Files) focused on Project\n" +
                    "Ctrl+H : open/close the same 2-tab drawer focused on Recent Files\n" +
                    "🔒 Top-right padlock : keep the floating drawer open instead of auto-closing on click outside / Drag & Drop\n" +
                    "Right-click a folder > Folder Color...  •  Right-click any asset > Toggle Favorite",
                    MessageType.Info);
            }

            EditorGUIUtility.labelWidth = previousLabelWidth;

            if (changed)
            {
                ProjectWindowStore.NotifyChanged();
            }
        }
    }
}
