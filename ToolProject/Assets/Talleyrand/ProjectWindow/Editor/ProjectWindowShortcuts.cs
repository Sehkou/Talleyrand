// Author: Clement PERSYN

using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace Talleyrand.ProjectWindow.Editor
{
    /// <summary>
    /// Raccourcis globaux (réassignables dans <c>Edit &gt; Shortcuts... &gt; Talleyrand</c>) :
    /// <list type="bullet">
    /// <item><c>Ctrl + Espace</c> : ouvre la fenêtre à 2 onglets (<c>Project</c> | <c>Recent Files</c>) avec focus sur <c>Project</c>.</item>
    /// <item><c>Ctrl + H</c> : ouvre exactement la même fenêtre à 2 onglets avec focus sur <c>Recent Files</c>.</item>
    /// </list>
    /// </summary>
    internal static class ProjectWindowShortcuts
    {
        [MenuItem("Talleyrand/Project Drawer (Project Tab)", priority = 1)]
        private static void ToggleProjectTabMenu()
        {
            ProjectDrawerController.Toggle(DrawerTab.Project);
        }

        [MenuItem("Talleyrand/Project Drawer (Recent Files Tab)", priority = 2)]
        private static void ToggleRecentTabMenu()
        {
            ProjectDrawerController.Toggle(DrawerTab.Recent);
        }

        [Shortcut("Talleyrand/Toggle Project Drawer", KeyCode.Space, ShortcutModifiers.Action)]
        private static void ToggleProjectShortcut()
        {
            ProjectDrawerController.Toggle(DrawerTab.Project);
        }

        [Shortcut("Talleyrand/Toggle Recent Files Drawer", KeyCode.H, ShortcutModifiers.Action)]
        private static void ToggleRecentShortcut()
        {
            ProjectDrawerController.Toggle(DrawerTab.Recent);
        }
    }
}
