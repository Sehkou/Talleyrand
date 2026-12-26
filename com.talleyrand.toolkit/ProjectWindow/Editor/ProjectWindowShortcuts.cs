// Author: Clement PERSYN

using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace Talleyrand.ProjectWindow.Editor
{
    /// <summary>
    /// Raccourcis globaux (réassignables dans <c>Edit &gt; Shortcuts... &gt; Talleyrand</c>) et entrées du menu <c>Talleyrand</c> :
    /// <list type="bullet">
    /// <item><c>Ctrl + Espace</c> : ouvre le tiroir 2 onglets (<c>Project</c> | <c>Recent Files</c>) <b>uniquement</b> si le mode Content Drawer est activé.</item>
    /// <item><c>Ctrl + H</c> : ouvre <c>Recent Files</c> (en 2e onglet du tiroir si le mode Content Drawer est activé, sinon en fenêtre dockable autonome).</item>
    /// </list>
    /// </summary>
    internal static class ProjectWindowShortcuts
    {
        private const string EnableDrawerMenuPath = "Talleyrand/Enable Content Drawer Mode";

        [MenuItem("Talleyrand/Project Drawer (Ctrl+Space)", priority = 1)]
        private static void ToggleProjectTabMenu()
        {
            ProjectDrawerController.Toggle(DrawerTab.Project, fromMenu: true);
        }

        [MenuItem("Talleyrand/Recent Files (Ctrl+H)", priority = 2)]
        private static void ToggleRecentTabMenu()
        {
            ProjectDrawerController.Toggle(DrawerTab.Recent, fromMenu: true);
        }

        [MenuItem(EnableDrawerMenuPath, priority = 20)]
        private static void ToggleContentDrawerModeMenu()
        {
            ProjectWindowStateData state = ProjectWindowStore.State;
            state.EnableContentDrawerMode = !state.EnableContentDrawerMode;
            state.NotifyVisualChange();
            ProjectWindowStore.NotifyChanged();
        }

        [MenuItem(EnableDrawerMenuPath, validate = true)]
        private static bool ValidateToggleContentDrawerModeMenu()
        {
            Menu.SetChecked(EnableDrawerMenuPath, ProjectWindowStore.State.EnableContentDrawerMode);
            return true;
        }

        [MenuItem("Talleyrand/Project Window Preferences...", priority = 21)]
        private static void OpenPreferencesMenu()
        {
            SettingsService.OpenUserPreferences(ProjectWindowPreferencesProvider.PreferencePath);
        }

        [Shortcut("Talleyrand/Toggle Project Drawer", KeyCode.Space, ShortcutModifiers.Action)]
        private static void ToggleProjectShortcut()
        {
            ProjectDrawerController.Toggle(DrawerTab.Project, fromMenu: false);
        }

        [Shortcut("Talleyrand/Toggle Recent Files Drawer", KeyCode.H, ShortcutModifiers.Action)]
        private static void ToggleRecentShortcut()
        {
            ProjectDrawerController.Toggle(DrawerTab.Recent, fromMenu: false);
        }
    }
}
