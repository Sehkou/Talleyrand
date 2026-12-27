// Author: Clement PERSYN

using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.ProjectWindow.Editor
{
    internal enum DrawerTab
    {
        Project = 0,
        Recent = 1
    }

    /// <summary>
    /// Orchestre la fenêtre tiroir à 2 onglets (<c>Project</c> + <c>Recent Files</c>) :
    /// <list type="bullet">
    /// <item><c>Ctrl + Espace</c> ouvre/bascule sur <c>Project</c> (avec <c>Recent Files</c> en 2e onglet) ou referme si déjà actif.</item>
    /// <item><c>Ctrl + H</c> ouvre/bascule sur <c>Recent Files</c> dans ce même conteneur ou referme si déjà actif.</item>
    /// <item>Synchronise le cadenas natif en haut à droite des deux onglets (<see cref="ProjectWindowStateData.IsDrawerLocked"/>).</item>
    /// <item>Si le cadenas est ouvert (et que la fenêtre est flottante), ferme automatiquement le tiroir à la perte de focus
    /// ou dès qu'un Drag &amp; Drop vers la Scène, la Hierarchy ou l'Inspector aboutit.</item>
    /// </list>
    /// </summary>
    [InitializeOnLoad]
    internal static class ProjectDrawerController
    {
        private const string ProjectBrowserTypeName = "UnityEditor.ProjectBrowser";
        private const int ShowModeMainWindow = 4;

        private static readonly Type ProjectBrowserType;
        private static readonly PropertyInfo ProjectIsLockedProp;
        private static readonly FieldInfo ProjectStartGridSizeField;
        private static readonly FieldInfo ProjectListAreaField;
        private static readonly FieldInfo ProjectDirectoriesWidthField;
        private static readonly FieldInfo ProjectViewModeField;
        private static readonly MethodInfo ProjectInitMethod;
        private static readonly MethodInfo ProjectGetActiveFolderPathMethod;
        private static readonly MethodInfo ProjectGetFolderInstanceIdMethod;
        private static readonly MethodInfo ProjectShowFolderContentsMethod;
        private static readonly PropertyInfo ListAreaGridSizeProp;
        private static readonly FieldInfo ParentHostViewField;
        private static readonly PropertyInfo ViewWindowProp;
        private static readonly PropertyInfo ContainerShowModeProp;
        private static readonly PropertyInfo ContainerPositionProp;
        private static readonly MethodInfo ContainerCloseMethod;
        private static readonly MethodInfo DockAreaAddTabMethod;
        private static readonly FieldInfo DockAreaPanesField;

        private static EditorWindow _focusBeforeDrawer;
        private static double _suppressAutoCloseUntil;
        private static bool _drawerDragArmed;
        private static bool _dropPerformedInsideProject;
        private static bool _dropPerformedOutsideDrawer;
        private static bool _closeScheduled;
        private static bool _pendingCloseFromDrop;
        private static bool _isRestoringProjectState;

        static ProjectDrawerController()
        {
            Assembly editorAsm = typeof(EditorWindow).Assembly;
            const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags AnyMember = InstanceAny | BindingFlags.Static;

            ProjectBrowserType = editorAsm.GetType(ProjectBrowserTypeName);
            ProjectIsLockedProp = ProjectBrowserType?.GetProperty("isLocked", InstanceAny);
            ProjectStartGridSizeField = ProjectBrowserType?.GetField("m_StartGridSize", InstanceAny);
            ProjectListAreaField = ProjectBrowserType?.GetField("m_ListArea", InstanceAny);
            ProjectDirectoriesWidthField = ProjectBrowserType?.GetField("m_DirectoriesAreaWidth", InstanceAny);
            ProjectViewModeField = ProjectBrowserType?.GetField("m_ViewMode", InstanceAny);
            ProjectInitMethod = ProjectBrowserType?.GetMethod("Init", InstanceAny, null, Type.EmptyTypes, null);
            ProjectGetActiveFolderPathMethod = ProjectBrowserType?.GetMethod("GetActiveFolderPath", InstanceAny, null, Type.EmptyTypes, null);
            ProjectGetFolderInstanceIdMethod = ProjectBrowserType?.GetMethod("GetFolderInstanceID", AnyMember, null, new[] { typeof(string) }, null);
            ProjectShowFolderContentsMethod = ProjectBrowserType?.GetMethod("ShowFolderContents", InstanceAny);

            Type objectListAreaType = editorAsm.GetType("UnityEditor.ObjectListArea");
            ListAreaGridSizeProp = objectListAreaType?.GetProperty("gridSize", InstanceAny);

            ParentHostViewField = typeof(EditorWindow).GetField("m_Parent", InstanceAny);
            Type viewType = editorAsm.GetType("UnityEditor.View");
            ViewWindowProp = viewType?.GetProperty("window", InstanceAny);

            Type containerType = editorAsm.GetType("UnityEditor.ContainerWindow");
            ContainerShowModeProp = containerType?.GetProperty("showMode", InstanceAny);
            ContainerPositionProp = containerType?.GetProperty("position", InstanceAny);
            ContainerCloseMethod = containerType?.GetMethod("Close", InstanceAny, null, Type.EmptyTypes, null);

            Type dockAreaType = editorAsm.GetType("UnityEditor.DockArea");
            DockAreaPanesField = dockAreaType?.GetField("m_Panes", InstanceAny);
            DockAreaAddTabMethod = dockAreaType?.GetMethod(
                "AddTab",
                InstanceAny,
                null,
                new[] { typeof(EditorWindow), typeof(bool) },
                null);

            EditorWindow.windowFocusChanged += OnFocusedWindowChanged;
            EditorApplication.update += OnEditorUpdate;
            Undo.postprocessModifications += OnPostprocessModifications;

#if UNITY_6000_3_OR_NEWER
            DragAndDrop.AddDropHandlerV2(OnSceneDrop);
            DragAndDrop.AddDropHandlerV2(OnHierarchyDrop);
            DragAndDrop.AddDropHandlerV2(OnInspectorDrop);
            DragAndDrop.AddDropHandlerV2(OnProjectBrowserDrop);
#endif
        }

        /// <summary>
        /// Point d'entrée des raccourcis clavier / menus : respecte l'opt-in <see cref="ProjectWindowStateData.EnableContentDrawerMode"/>.
        /// </summary>
        /// <param name="targetTab">Onglet cible (<c>Project</c> ou <c>Recent</c>).</param>
        /// <param name="fromMenu">Si appelé depuis le menu alors que le mode Content Drawer est désactivé, propose de l'activer.</param>
        public static void Toggle(DrawerTab targetTab, bool fromMenu = false)
        {
            ProjectWindowStateData state = ProjectWindowStore.State;

            if (!state.EnableContentDrawerMode)
            {
                if (targetTab == DrawerTab.Recent)
                {
                    RecentFilesWindow.ToggleStandaloneWindow();
                    return;
                }

                if (fromMenu)
                {
                    bool enableNow = EditorUtility.DisplayDialog(
                        "Enable Content Drawer Mode?",
                        "Content Drawer Mode (Ctrl+Space 2-tab drawer, auto-close on Drag & Drop, and folder tree scaling) is disabled by default so the package never alters Unity's Project window unless requested.\n\n" +
                        "Enable it for your local editor now? (Stored in UserSettings/, never affects teammates.)",
                        "Enable & Open",
                        "Cancel");

                    if (!enableNow)
                    {
                        return;
                    }

                    state.EnableContentDrawerMode = true;
                    state.NotifyVisualChange();
                    ProjectWindowStore.NotifyChanged();
                }
                else
                {
                    // Raccourci Ctrl+Espace silencieux tant que l'utilisateur n'a pas activé le mode Content Drawer.
                    return;
                }
            }

            EditorWindow focused = EditorWindow.focusedWindow;
            FindExistingTabs(out EditorWindow project, out RecentFilesWindow recent);

            // Cas 1 : Le tiroir est déjà ouvert et l'onglet demandé a déjà le focus -> on referme (ou restaure si docké).
            bool targetAlreadyFocused = (targetTab == DrawerTab.Project && project != null && focused == project) ||
                                        (targetTab == DrawerTab.Recent && recent != null && focused == recent);

            if (targetAlreadyFocused)
            {
                EditorWindow activeTab = targetTab == DrawerTab.Project ? project : (EditorWindow)recent;
                if (IsFloatingContainer(activeTab))
                {
                    CloseFloatingDrawer(project, recent, restoreFocus: true);
                }
                else
                {
                    if (activeTab.maximized)
                    {
                        activeTab.maximized = false;
                    }

                    RestorePreviousFocus();
                }

                return;
            }

            // Mémorise la fenêtre de travail précédente (Scene, Game, Inspector...) avant d'entrer dans le tiroir.
            if (focused != null && focused != project && focused != recent)
            {
                _focusBeforeDrawer = focused;
            }

            _suppressAutoCloseUntil = EditorApplication.timeSinceStartup + 0.3;

            // Cas 2 : Aucune fenêtre Project n'existe -> on crée la fenêtre flottante en bas avec ses 2 onglets.
            if (project == null)
            {
                SpawnFloatingTwoTabDrawer(out project, out recent);
            }
            else
            {
                // Une fenêtre Project existe déjà (flottante ou dockée) : on garantit que Recent Files est son 2e onglet.
                recent = EnsureRecentDockedNextToProject(project, recent);
            }

            // Synchronise le cadenas natif avec l'état sauvegardé
            SetProjectLocked(project, ProjectWindowStore.State.IsDrawerLocked);
            ProjectFolderTreeScaler.ApplyNow();

            // Active et focus l'onglet demandé
            if (targetTab == DrawerTab.Project && project != null)
            {
                project.Focus();
                if (!IsFloatingContainer(project) && ProjectWindowStore.State.MaximizeProjectOnShortcut && !project.maximized)
                {
                    project.maximized = true;
                }
            }
            else if (recent != null)
            {
                recent.Focus();
                if (!IsFloatingContainer(recent) && ProjectWindowStore.State.MaximizeProjectOnShortcut && !recent.maximized)
                {
                    recent.maximized = true;
                }

                recent.FocusSearchSoon();
            }
        }

        /// <summary>Appelé par <see cref="RecentFilesWindow"/> quand l'utilisateur clique sur son cadenas ou lance un drag.</summary>
        public static void SetDrawerLocked(bool locked)
        {
            ProjectWindowStateData state = ProjectWindowStore.State;
            if (state.IsDrawerLocked == locked)
            {
                return;
            }

            state.IsDrawerLocked = locked;
            FindExistingTabs(out EditorWindow project, out RecentFilesWindow recent);
            if (project != null)
            {
                SetProjectLocked(project, locked);
                project.Repaint();
            }

            if (recent != null)
            {
                recent.Repaint();
            }

            ProjectWindowStore.NotifyChanged();
        }

        public static void NotifyOutgoingDragStarted()
        {
            if (!ProjectWindowStore.State.EnableContentDrawerMode)
            {
                return;
            }

            _drawerDragArmed = true;
            _dropPerformedInsideProject = false;
            _dropPerformedOutsideDrawer = false;
        }

        /// <summary>Ferme le tiroir flottant s'il n'est pas verrouillé (ex. après ouverture d'un fichier depuis Recent Files).</summary>
        public static void CloseFloatingDrawerIfUnlocked(bool restoreFocus = false)
        {
            if (ProjectWindowStore.State.IsDrawerLocked)
            {
                return;
            }

            FindExistingTabs(out EditorWindow project, out RecentFilesWindow recent);
            EditorWindow anchor = project != null ? project : recent;
            if (anchor != null && IsFloatingContainer(anchor))
            {
                CloseFloatingDrawer(project, recent, restoreFocus);
            }
        }

        /// <summary>Révèle et ping un asset dans l'onglet Project même si le cadenas de <c>ProjectBrowser</c> est actif.</summary>
        public static void RevealAndPingInProject(UnityEngine.Object asset)
        {
            if (asset == null)
            {
                return;
            }

            _suppressAutoCloseUntil = EditorApplication.timeSinceStartup + 0.35;
            FindExistingTabs(out EditorWindow project, out _);

            bool wasLocked = project != null && GetProjectLocked(project);
            if (wasLocked)
            {
                SetProjectLocked(project, false);
            }

            try
            {
                ProjectWindowStore.SelectWithoutRecording(asset);
                if (project != null)
                {
                    project.Focus();
                }
                else
                {
                    EditorUtility.FocusProjectWindow();
                }

                EditorGUIUtility.PingObject(asset);
            }
            finally
            {
                if (wasLocked && project != null)
                {
                    SetProjectLocked(project, true);
                }
            }
        }

        // ==================== SPAWNING & CLOSING ====================

        private static void SpawnFloatingTwoTabDrawer(out EditorWindow project, out RecentFilesWindow recent)
        {
            project = null;
            recent = null;
            if (ProjectBrowserType == null)
            {
                return;
            }

            Rect targetRect = ComputeDrawerRect();

            project = (EditorWindow)ScriptableObject.CreateInstance(ProjectBrowserType);
            ApplySavedProjectLayoutBeforeInit(project);
            project.position = targetRect;
            project.Show();
            project.position = targetRect;

            recent = EnsureRecentDockedNextToProject(project, existingRecent: null);

            // Réapplique la position au ContainerWindow après l'ajout du 2e onglet
            object container = GetContainerWindow(project);
            if (container != null && ContainerPositionProp != null)
            {
                ContainerPositionProp.SetValue(container, targetRect);
            }

            RestoreSavedProjectLayoutAfterShow(project);
        }

        private static RecentFilesWindow EnsureRecentDockedNextToProject(EditorWindow project, RecentFilesWindow existingRecent)
        {
            object projectDockArea = ParentHostViewField?.GetValue(project);

            if (existingRecent != null)
            {
                object recentDockArea = ParentHostViewField?.GetValue(existingRecent);
                if (projectDockArea != null && ReferenceEquals(projectDockArea, recentDockArea))
                {
                    return existingRecent;
                }

                // Si Recent Files flottait ailleurs, on le referme pour le réintégrer en 2e onglet de Project
                if (IsFloatingContainer(existingRecent))
                {
                    existingRecent.Close();
                    existingRecent = null;
                }
                else
                {
                    return existingRecent;
                }
            }

            if (projectDockArea != null && DockAreaAddTabMethod != null)
            {
                var created = ScriptableObject.CreateInstance<RecentFilesWindow>();
                created.titleContent = new GUIContent(RecentFilesWindow.WindowTitle);
                DockAreaAddTabMethod.Invoke(projectDockArea, new object[] { created, true });
                return created;
            }

            // Fallback API 100 % publique si DockArea interne venait à changer
            return EditorWindow.GetWindow<RecentFilesWindow>(
                RecentFilesWindow.WindowTitle,
                focus: false,
                desiredDockNextTo: new[] { ProjectBrowserType });
        }

        private static void CloseFloatingDrawer(EditorWindow project, RecentFilesWindow recent, bool restoreFocus)
        {
            _drawerDragArmed = false;
            _dropPerformedInsideProject = false;
            _dropPerformedOutsideDrawer = false;

            EditorWindow anchor = project != null ? project : recent;
            if (anchor == null || !IsFloatingContainer(anchor))
            {
                return;
            }

            if (project != null)
            {
                CaptureProjectLayoutState(project);
            }

            SaveCurrentContainerRect(anchor);

            object projectContainer = project != null ? GetContainerWindow(project) : null;
            object recentContainer = recent != null ? GetContainerWindow(recent) : null;

            // Si le conteneur flottant ne contient que nos onglets, ContainerWindow.Close() ferme tout sans clignotement.
            if (projectContainer != null &&
                ContainerCloseMethod != null &&
                ContainsOnlyDrawerTabs(anchor))
            {
                if (recent != null && recentContainer != null && !ReferenceEquals(projectContainer, recentContainer) && IsFloatingContainer(recent))
                {
                    recent.Close();
                }

                ContainerCloseMethod.Invoke(projectContainer, null);
            }
            else
            {
                if (recent != null && IsFloatingContainer(recent))
                {
                    recent.Close();
                }

                if (project != null && IsFloatingContainer(project))
                {
                    project.Close();
                }
            }

            ProjectWindowStore.SaveNow();

            if (restoreFocus)
            {
                RestorePreviousFocus();
            }
        }

        private static bool ContainsOnlyDrawerTabs(EditorWindow anchor)
        {
            object dockArea = ParentHostViewField?.GetValue(anchor);
            if (dockArea == null || DockAreaPanesField == null)
            {
                return false;
            }

            if (!(DockAreaPanesField.GetValue(dockArea) is IList panes))
            {
                return false;
            }

            for (int i = 0; i < panes.Count; i++)
            {
                object pane = panes[i];
                if (pane == null)
                {
                    continue;
                }

                if (!(pane is RecentFilesWindow) && pane.GetType() != ProjectBrowserType)
                {
                    return false;
                }
            }

            return true;
        }

        private static void SaveCurrentContainerRect(EditorWindow window)
        {
            object container = GetContainerWindow(window);
            if (container != null && ContainerPositionProp != null && ContainerPositionProp.GetValue(container) is Rect rect)
            {
                ProjectWindowStore.State.SaveDrawerRect(rect);
                return;
            }

            ProjectWindowStore.State.SaveDrawerRect(window.position);
        }

        private static Rect ComputeDrawerRect()
        {
            Rect main = EditorGUIUtility.GetMainWindowPosition();

            if (ProjectWindowStore.State.TryGetSavedDrawerRect(out Rect saved))
            {
                // Garde la fenêtre visible dans les bornes raisonnables de l'écran principal d'Unity
                float width = Mathf.Clamp(saved.width, 520f, Mathf.Max(600f, main.width));
                float height = Mathf.Clamp(saved.height, 220f, Mathf.Max(260f, main.height * 0.75f));
                float x = Mathf.Clamp(saved.x, main.x - 40f, main.xMax - width + 40f);
                float y = Mathf.Clamp(saved.y, main.y + 40f, main.yMax - 80f);
                return new Rect(x, y, width, height);
            }

            float margin = Mathf.Clamp(main.width * 0.015f, 10f, 28f);
            float defaultWidth = Mathf.Max(640f, main.width - (margin * 2f));
            float defaultHeight = Mathf.Clamp(main.height * 0.36f, 300f, 440f);
            float defaultX = main.x + ((main.width - defaultWidth) * 0.5f);
            float defaultY = main.yMax - defaultHeight - 20f;
            return new Rect(defaultX, defaultY, defaultWidth, defaultHeight);
        }

        private static void RestorePreviousFocus()
        {
            if (_focusBeforeDrawer != null)
            {
                _focusBeforeDrawer.Focus();
            }

            _focusBeforeDrawer = null;
        }

        // ==================== LOCK SYNC, FOCUS LOSS & DRAG-AND-DROP AUTO-CLOSE ====================

        private static void OnEditorUpdate()
        {
            if (!ProjectWindowStore.State.EnableContentDrawerMode)
            {
                _drawerDragArmed = false;
                return;
            }

            FindExistingTabs(out EditorWindow project, out RecentFilesWindow recent);
            EditorWindow floatingAnchor = (project != null && IsFloatingContainer(project))
                ? project
                : ((recent != null && IsFloatingContainer(recent)) ? recent : null);

            if (floatingAnchor == null)
            {
                _drawerDragArmed = false;
                return;
            }

            // 1. Synchronise en continu le cadenas natif + le zoom droite / largeur colonne gauche de ProjectBrowser
            ProjectWindowStateData state = ProjectWindowStore.State;
            if (project != null)
            {
                CaptureProjectLayoutState(project);

                if (ProjectIsLockedProp != null)
                {
                    bool projectLocked = GetProjectLocked(project);
                    if (projectLocked != state.IsDrawerLocked)
                    {
                        state.IsDrawerLocked = projectLocked;
                        if (recent != null)
                        {
                            recent.Repaint();
                        }

                        ProjectWindowStore.NotifyChanged();
                    }
                }
            }

            // 2. Suivi des opérations de Drag & Drop sortantes depuis le tiroir
            bool hasPayload = HasActiveDragPayload();
            if (hasPayload)
            {
                EditorWindow focused = EditorWindow.focusedWindow;
                if (!_drawerDragArmed && (focused == project || focused == recent))
                {
                    _drawerDragArmed = true;
                    _dropPerformedInsideProject = false;
                    _dropPerformedOutsideDrawer = false;
                }
            }
            else if (_drawerDragArmed)
            {
                bool shouldCloseAfterDrop = _dropPerformedOutsideDrawer &&
                                            !_dropPerformedInsideProject &&
                                            state.AutoCloseOnDragAndDrop &&
                                            !state.IsDrawerLocked;

                _drawerDragArmed = false;
                _dropPerformedInsideProject = false;
                _dropPerformedOutsideDrawer = false;

                if (shouldCloseAfterDrop)
                {
                    ScheduleAutoClose(fromDrop: true);
                }
            }
        }

        private static void OnFocusedWindowChanged()
        {
            if (!ProjectWindowStore.State.EnableContentDrawerMode)
            {
                return;
            }

            if (EditorApplication.timeSinceStartup < _suppressAutoCloseUntil)
            {
                return;
            }

            ProjectWindowStateData state = ProjectWindowStore.State;
            if (state.IsDrawerLocked || _drawerDragArmed || HasActiveDragPayload())
            {
                return;
            }

            FindExistingTabs(out EditorWindow project, out RecentFilesWindow recent);
            EditorWindow floatingAnchor = (project != null && IsFloatingContainer(project))
                ? project
                : ((recent != null && IsFloatingContainer(recent)) ? recent : null);

            if (floatingAnchor == null)
            {
                return;
            }

            EditorWindow focused = EditorWindow.focusedWindow;
            if (focused == null || IsPartOfDrawerOrHelperPopup(focused, project, recent))
            {
                return;
            }

            ScheduleAutoClose(fromDrop: false);
        }

        private static void ScheduleAutoClose(bool fromDrop)
        {
            if (fromDrop)
            {
                _pendingCloseFromDrop = true;
            }

            if (_closeScheduled)
            {
                return;
            }

            _closeScheduled = true;
            EditorApplication.delayCall += () =>
            {
                bool wasDrop = _pendingCloseFromDrop;
                _closeScheduled = false;
                _pendingCloseFromDrop = false;

                if (EditorApplication.timeSinceStartup < _suppressAutoCloseUntil)
                {
                    return;
                }

                ProjectWindowStateData state = ProjectWindowStore.State;
                if (state.IsDrawerLocked || HasActiveDragPayload())
                {
                    return;
                }

                FindExistingTabs(out EditorWindow project, out RecentFilesWindow recent);
                EditorWindow focused = EditorWindow.focusedWindow;

                EditorWindow anchor = (project != null && IsFloatingContainer(project))
                    ? project
                    : ((recent != null && IsFloatingContainer(recent)) ? recent : null);

                if (anchor == null)
                {
                    return;
                }

                if (wasDrop)
                {
                    // Lors d'un drop sur un champ de l'Inspector, focusedWindow reste souvent sur ProjectBrowser : on ferme quand même.
                    if (focused != null && IsHelperPopupWindow(focused))
                    {
                        return;
                    }
                }
                else
                {
                    // Simple changement de focus : on ne ferme que si le focus est réellement parti ailleurs dans Unity.
                    if (focused == null || IsPartOfDrawerOrHelperPopup(focused, project, recent))
                    {
                        return;
                    }
                }

                CloseFloatingDrawer(project, recent, restoreFocus: false);
            };
        }

        private static UndoPropertyModification[] OnPostprocessModifications(UndoPropertyModification[] modifications)
        {
            if (!ProjectWindowStore.State.EnableContentDrawerMode)
            {
                return modifications;
            }

            // Couvre le Drag & Drop d'un asset directement sur un champ sérialisé (ObjectField) de l'Inspector !
            if (_drawerDragArmed &&
                !_dropPerformedInsideProject &&
                HasActiveDragPayload() &&
                ProjectWindowStore.State.AutoCloseOnDragAndDrop &&
                !ProjectWindowStore.State.IsDrawerLocked)
            {
                _dropPerformedOutsideDrawer = true;
                ScheduleAutoClose(fromDrop: true);
            }

            return modifications;
        }

#if UNITY_6000_3_OR_NEWER
        private static DragAndDropVisualMode OnSceneDrop(
            UnityEngine.Object dropUpon,
            Vector3 worldPosition,
            Vector2 viewportPosition,
            Transform parentForDraggedObjects,
            bool perform)
        {
            if (perform && _drawerDragArmed)
            {
                _dropPerformedOutsideDrawer = true;
                if (ProjectWindowStore.State.AutoCloseOnDragAndDrop && !ProjectWindowStore.State.IsDrawerLocked)
                {
                    ScheduleAutoClose(fromDrop: true);
                }
            }

            return DragAndDropVisualMode.None;
        }

        private static DragAndDropVisualMode OnHierarchyDrop(
            EntityId dropTargetEntityId,
            HierarchyDropFlags dropMode,
            Transform parentForDraggedObjects,
            bool perform)
        {
            if (perform && _drawerDragArmed)
            {
                _dropPerformedOutsideDrawer = true;
                if (ProjectWindowStore.State.AutoCloseOnDragAndDrop && !ProjectWindowStore.State.IsDrawerLocked)
                {
                    ScheduleAutoClose(fromDrop: true);
                }
            }

            return DragAndDropVisualMode.None;
        }

        private static DragAndDropVisualMode OnInspectorDrop(UnityEngine.Object[] targets, bool perform)
        {
            if (perform && _drawerDragArmed)
            {
                _dropPerformedOutsideDrawer = true;
                if (ProjectWindowStore.State.AutoCloseOnDragAndDrop && !ProjectWindowStore.State.IsDrawerLocked)
                {
                    ScheduleAutoClose(fromDrop: true);
                }
            }

            return DragAndDropVisualMode.None;
        }

        private static DragAndDropVisualMode OnProjectBrowserDrop(EntityId dragEntityId, string dropUponPath, bool perform)
        {
            if (perform && _drawerDragArmed)
            {
                // Déplacement d'un fichier dans un sous-dossier de la fenêtre Project : on garde le tiroir ouvert.
                _dropPerformedInsideProject = true;
                _dropPerformedOutsideDrawer = false;
            }

            return DragAndDropVisualMode.None;
        }
#endif

        // ==================== REFLECTION & WINDOW HELPERS ====================

        private static bool HasActiveDragPayload()
        {
            UnityEngine.Object[] refs = DragAndDrop.objectReferences;
            if (refs != null && refs.Length > 0)
            {
                return true;
            }

            string[] paths = DragAndDrop.paths;
            return paths != null && paths.Length > 0;
        }

        private static bool IsPartOfDrawerOrHelperPopup(EditorWindow candidate, EditorWindow project, RecentFilesWindow recent)
        {
            if (candidate == project || candidate == recent)
            {
                return true;
            }

            object candidateContainer = GetContainerWindow(candidate);
            if (candidateContainer != null)
            {
                if (project != null && ReferenceEquals(candidateContainer, GetContainerWindow(project)))
                {
                    return true;
                }

                if (recent != null && ReferenceEquals(candidateContainer, GetContainerWindow(recent)))
                {
                    return true;
                }
            }

            return IsHelperPopupWindow(candidate);
        }

        private static bool IsHelperPopupWindow(EditorWindow window)
        {
            if (window is FolderColorPickerWindow)
            {
                return true;
            }

            string typeName = window.GetType().FullName ?? string.Empty;
            return typeName.IndexOf("ColorPicker", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   typeName.IndexOf("PopupWindow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   typeName.IndexOf("ObjectSelector", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void FindExistingTabs(out EditorWindow project, out RecentFilesWindow recent)
        {
            project = null;
            recent = null;

            EditorWindow[] windows = Resources.FindObjectsOfTypeAll<EditorWindow>();
            for (int i = 0; i < windows.Length; i++)
            {
                EditorWindow w = windows[i];
                if (w == null)
                {
                    continue;
                }

                if (w is RecentFilesWindow r)
                {
                    if (recent == null || r.hasFocus)
                    {
                        recent = r;
                    }
                }
                else if (ProjectBrowserType != null && w.GetType() == ProjectBrowserType)
                {
                    if (project == null || w.hasFocus)
                    {
                        project = w;
                    }
                }
            }
        }

        internal static bool IsFloatingContainer(EditorWindow window)
        {
            if (window == null)
            {
                return false;
            }

            object container = GetContainerWindow(window);
            if (container != null && ContainerShowModeProp != null)
            {
                int showMode = Convert.ToInt32(ContainerShowModeProp.GetValue(container));
                return showMode != ShowModeMainWindow;
            }

            return !window.docked;
        }

        private static object GetContainerWindow(EditorWindow window)
        {
            if (window == null || ParentHostViewField == null || ViewWindowProp == null)
            {
                return null;
            }

            object hostView = ParentHostViewField.GetValue(window);
            return hostView != null ? ViewWindowProp.GetValue(hostView) : null;
        }

        private static bool GetProjectLocked(EditorWindow project)
        {
            if (project == null || ProjectIsLockedProp == null)
            {
                return ProjectWindowStore.State.IsDrawerLocked;
            }

            return (bool)ProjectIsLockedProp.GetValue(project);
        }

        private static void SetProjectLocked(EditorWindow project, bool locked)
        {
            if (project != null && ProjectIsLockedProp != null)
            {
                ProjectIsLockedProp.SetValue(project, locked);
            }
        }

        private static void ApplySavedProjectLayoutBeforeInit(EditorWindow project)
        {
            if (project == null)
            {
                return;
            }

            ProjectWindowStateData state = ProjectWindowStore.State;
            if (state.ProjectGridSize >= 16 && ProjectStartGridSizeField != null)
            {
                ProjectStartGridSizeField.SetValue(project, state.ProjectGridSize);
            }
        }

        private static void RestoreSavedProjectLayoutAfterShow(EditorWindow project)
        {
            if (project == null)
            {
                return;
            }

            ProjectWindowStateData state = ProjectWindowStore.State;
            int savedGridSize = state.ProjectGridSize;
            float savedDirWidth = state.ProjectDirectoriesWidth;
            string targetFolder = ResolveSavedActiveFolder(state);

            bool hasCustomFolder = !string.IsNullOrEmpty(targetFolder) &&
                                   !string.Equals(targetFolder, "Assets", StringComparison.Ordinal);

            if (savedGridSize < 16 && savedDirWidth < 80f && !hasCustomFolder)
            {
                return;
            }

            _isRestoringProjectState = true;
            try
            {
                // Force l'initialisation immédiate de ProjectBrowser pour que Init() / EnsureValidSetup()
                // tourne maintenant (et pas au 1er OnGUI où il réécraserait le dossier actif sur "Assets").
                ProjectInitMethod?.Invoke(project, null);

                if (savedGridSize >= 16)
                {
                    ProjectStartGridSizeField?.SetValue(project, savedGridSize);
                    object listArea = ProjectListAreaField?.GetValue(project);
                    if (listArea != null && ListAreaGridSizeProp != null)
                    {
                        ListAreaGridSizeProp.SetValue(listArea, savedGridSize);
                    }
                }

                if (savedDirWidth >= 80f && ProjectDirectoriesWidthField != null)
                {
                    ProjectDirectoriesWidthField.SetValue(project, savedDirWidth);
                }

                if (hasCustomFolder)
                {
                    OpenFolderInTwoColumnBrowser(project, targetFolder);
                }

                project.Repaint();
            }
            catch
            {
                // Tolérance stricte aux changements internes futurs d'Unity.
            }
            finally
            {
                EditorApplication.delayCall += () =>
                {
                    if (project != null && hasCustomFolder)
                    {
                        OpenFolderInTwoColumnBrowser(project, targetFolder);
                        project.Repaint();
                    }

                    _isRestoringProjectState = false;
                };
            }
        }

        private static string ResolveSavedActiveFolder(ProjectWindowStateData state)
        {
            if (!string.IsNullOrEmpty(state.LastActiveFolderGuid))
            {
                string byGuid = AssetDatabase.GUIDToAssetPath(state.LastActiveFolderGuid);
                if (!string.IsNullOrEmpty(byGuid) && AssetDatabase.IsValidFolder(byGuid))
                {
                    return byGuid;
                }
            }

            if (!string.IsNullOrEmpty(state.LastActiveFolderPath) &&
                (AssetDatabase.IsValidFolder(state.LastActiveFolderPath) ||
                 state.LastActiveFolderPath.StartsWith("Packages", StringComparison.Ordinal)))
            {
                return state.LastActiveFolderPath;
            }

            return "Assets";
        }

        private static void OpenFolderInTwoColumnBrowser(EditorWindow project, string folderPath)
        {
            if (project == null ||
                string.IsNullOrEmpty(folderPath) ||
                ProjectGetFolderInstanceIdMethod == null ||
                ProjectShowFolderContentsMethod == null)
            {
                return;
            }

            try
            {
                // ShowFolderContents n'est valide qu'en mode TwoColumns (ViewMode == 1).
                if (ProjectViewModeField != null && Convert.ToInt32(ProjectViewModeField.GetValue(project)) != 1)
                {
                    return;
                }

                object target = ProjectGetFolderInstanceIdMethod.IsStatic ? null : project;
                object folderId = ProjectGetFolderInstanceIdMethod.Invoke(target, new object[] { folderPath });
                if (folderId != null)
                {
                    ProjectShowFolderContentsMethod.Invoke(project, new[] { folderId, (object)true });
                }
            }
            catch
            {
                // Ignore silencieusement si l'API interne évolue.
            }
        }

        private static void CaptureProjectLayoutState(EditorWindow project)
        {
            if (_isRestoringProjectState || project == null || ProjectListAreaField == null)
            {
                return;
            }

            try
            {
                // Tant que m_ListArea est null, ProjectBrowser.Init() n'a pas encore tourné : on ne capture rien.
                object listArea = ProjectListAreaField.GetValue(project);
                if (listArea == null)
                {
                    return;
                }

                ProjectWindowStateData state = ProjectWindowStore.State;
                bool dirty = false;

                if (ListAreaGridSizeProp != null && ListAreaGridSizeProp.GetValue(listArea) is int gridSize && gridSize >= 16)
                {
                    if (state.ProjectGridSize != gridSize)
                    {
                        state.ProjectGridSize = gridSize;
                        dirty = true;
                    }
                }

                if (ProjectDirectoriesWidthField != null && ProjectDirectoriesWidthField.GetValue(project) is float dirWidth && dirWidth >= 80f)
                {
                    if (!Mathf.Approximately(state.ProjectDirectoriesWidth, dirWidth))
                    {
                        state.ProjectDirectoriesWidth = dirWidth;
                        dirty = true;
                    }
                }

                if (ProjectGetActiveFolderPathMethod != null &&
                    (ProjectViewModeField == null || Convert.ToInt32(ProjectViewModeField.GetValue(project)) == 1))
                {
                    string activeFolder = ProjectGetActiveFolderPathMethod.Invoke(project, null) as string;
                    if (!string.IsNullOrEmpty(activeFolder) &&
                        !string.Equals(state.LastActiveFolderPath, activeFolder, StringComparison.Ordinal))
                    {
                        state.LastActiveFolderPath = activeFolder;
                        state.LastActiveFolderGuid = AssetDatabase.AssetPathToGUID(activeFolder) ?? string.Empty;
                        dirty = true;
                    }
                }

                if (dirty)
                {
                    ProjectWindowStore.ScheduleSave();
                }
            }
            catch
            {
                // Tolérance stricte aux changements internes futurs d'Unity.
            }
        }
    }
}
