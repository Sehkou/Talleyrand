// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Talleyrand.ProjectWindow.Editor
{
    /// <summary>
    /// Second onglet du tiroir Project (<c>Ctrl + H</c> ou <c>Ctrl + Espace</c>) : historique MRU et favoris,
    /// cadenas synchronisé dans l'en-tête d'onglet (<see cref="ShowButton"/>), navigation clavier et Drag &amp; Drop.
    /// </summary>
    internal sealed class RecentFilesWindow : EditorWindow
    {
        private enum ViewMode
        {
            Recent = 0,
            Favorites = 1
        }

        public const string WindowTitle = "Recent Files";
        private const float RowHeight = 24f;
        private const float DragThresholdSqr = 36f;

        private static readonly Color FavoriteGold = new Color32(242, 193, 78, 255);
        private static GUIStyle _lockButtonStyle;

        [SerializeField] private ViewMode _mode = ViewMode.Recent;

        private readonly List<string> _visibleGuids = new List<string>();

        private ListView _list;
        private ToolbarSearchField _search;
        private ToolbarToggle _recentToggle;
        private ToolbarToggle _favoritesToggle;
        private ToolbarButton _clearButton;
        private Label _emptyLabel;

        public static void Toggle()
        {
            ProjectDrawerController.Toggle(DrawerTab.Recent);
        }

        /// <summary>Mode autonome (quand le Content Drawer est désactivé) : simple fenêtre Unity dockable sans toucher à Project.</summary>
        internal static void ToggleStandaloneWindow()
        {
            EditorWindow focused = focusedWindow;
            if (focused is RecentFilesWindow current && ProjectDrawerController.IsFloatingContainer(current))
            {
                current.Close();
                return;
            }

            var window = GetWindow<RecentFilesWindow>(WindowTitle, focus: true);
            window.FocusSearchSoon();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent(WindowTitle);
            minSize = new Vector2(260f, 160f);
            ProjectWindowStore.Changed += Rebuild;
        }

        private void OnDisable()
        {
            ProjectWindowStore.Changed -= Rebuild;
        }

        /// <summary>
        /// Callback magique natif d'Unity pour dessiner le bouton cadenas en haut à droite de la barre d'onglets
        /// (exactement au même endroit que celui de <c>ProjectBrowser</c> et <c>Inspector</c>).
        /// </summary>
        private void ShowButton(Rect rect)
        {
            if (!ProjectWindowStore.State.EnableContentDrawerMode)
            {
                return;
            }

            if (_lockButtonStyle == null)
            {
                _lockButtonStyle = "IN LockButton";
            }

            bool current = ProjectWindowStore.State.IsDrawerLocked;
            bool next = GUI.Toggle(rect, current, GUIContent.none, _lockButtonStyle);
            if (next != current)
            {
                ProjectDrawerController.SetDrawerLocked(next);
            }
        }

        public void CreateGUI()
        {
            VisualElement root = rootVisualElement;

            root.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Escape && ProjectDrawerController.IsFloatingContainer(this))
                {
                    if (ProjectWindowStore.State.EnableContentDrawerMode)
                    {
                        ProjectDrawerController.CloseFloatingDrawerIfUnlocked(restoreFocus: true);
                    }
                    else
                    {
                        Close();
                    }

                    evt.StopPropagation();
                }
            }, TrickleDown.TrickleDown);

            root.Add(BuildToolbar());

            _list = new ListView(_visibleGuids, RowHeight, MakeRow, BindRow)
            {
                selectionType = SelectionType.Single,
                reorderable = false,
                showBoundCollectionSize = false
            };
            _list.style.flexGrow = 1f;
            _list.selectionChanged += OnSelectionChanged;
            _list.itemsChosen += OnItemsChosen;
            root.Add(_list);

            _emptyLabel = new Label();
            _emptyLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _emptyLabel.style.whiteSpace = WhiteSpace.Normal;
            _emptyLabel.style.opacity = 0.6f;
            _emptyLabel.style.paddingLeft = 12f;
            _emptyLabel.style.paddingRight = 12f;
            _emptyLabel.style.paddingTop = 16f;
            root.Add(_emptyLabel);

            Rebuild();
        }

        internal void FocusSearchSoon()
        {
            if (rootVisualElement == null)
            {
                return;
            }

            rootVisualElement.schedule.Execute(() =>
            {
                VisualElement input = _search?.Q("unity-text-input");
                input?.Focus();
            }).ExecuteLater(30);
        }

        private VisualElement BuildToolbar()
        {
            var toolbar = new Toolbar();

            _recentToggle = new ToolbarToggle { text = "Recent", value = _mode == ViewMode.Recent };
            _recentToggle.RegisterValueChangedCallback(_ => SetMode(ViewMode.Recent));

            _favoritesToggle = new ToolbarToggle { text = "Favorites", value = _mode == ViewMode.Favorites };
            _favoritesToggle.RegisterValueChangedCallback(_ => SetMode(ViewMode.Favorites));

            _search = new ToolbarSearchField();
            _search.style.flexGrow = 1f;
            _search.style.flexShrink = 1f;
            _search.style.width = StyleKeyword.Auto;
            _search.style.minWidth = 60f;
            _search.RegisterValueChangedCallback(_ => Rebuild());

            _search.RegisterCallback<KeyDownEvent>(evt =>
            {
                if ((evt.keyCode == KeyCode.DownArrow || evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) &&
                    _visibleGuids.Count > 0)
                {
                    _list.Focus();
                    _list.SetSelection(0);
                    if (evt.keyCode != KeyCode.DownArrow)
                    {
                        OpenGuid(_visibleGuids[0]);
                    }

                    evt.StopPropagation();
                }
            }, TrickleDown.TrickleDown);

            _clearButton = new ToolbarButton(() =>
            {
                ProjectWindowStore.State.ClearRecents();
                ProjectWindowStore.NotifyChanged();
            })
            {
                text = "Clear",
                tooltip = "Clear recent files history"
            };

            toolbar.Add(_recentToggle);
            toolbar.Add(_favoritesToggle);
            toolbar.Add(_search);
            toolbar.Add(_clearButton);
            return toolbar;
        }

        private void SetMode(ViewMode mode)
        {
            _mode = mode;
            _recentToggle.SetValueWithoutNotify(mode == ViewMode.Recent);
            _favoritesToggle.SetValueWithoutNotify(mode == ViewMode.Favorites);
            _list.ClearSelection();
            Rebuild();
        }

        // ==================== DATA ====================

        private void Rebuild()
        {
            if (_list == null)
            {
                return;
            }

            ProjectWindowStateData state = ProjectWindowStore.State;
            IReadOnlyList<string> source = _mode == ViewMode.Recent ? state.RecentFileGuids : state.FavoriteGuids;
            string query = _search != null ? _search.value : string.Empty;
            bool hasQuery = !string.IsNullOrWhiteSpace(query);

            _visibleGuids.Clear();
            for (int i = 0; i < source.Count; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(source[i]);
                if (string.IsNullOrEmpty(path) || (!AssetDatabase.IsValidFolder(path) && !File.Exists(path)))
                {
                    continue;
                }

                if (hasQuery && Path.GetFileName(path).IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                _visibleGuids.Add(source[i]);
            }

            _list.RefreshItems();

            bool empty = _visibleGuids.Count == 0;
            _list.style.display = empty ? DisplayStyle.None : DisplayStyle.Flex;
            _emptyLabel.style.display = empty ? DisplayStyle.Flex : DisplayStyle.None;
            _emptyLabel.text = hasQuery
                ? "No match."
                : (_mode == ViewMode.Recent
                    ? "No recent files yet.\nSelect or open assets in the Project tab."
                    : "No favorites yet.\nRight-click an asset > Toggle Favorite, or click ☆ here.");

            _clearButton.style.display = _mode == ViewMode.Recent ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ==================== ROWS ====================

        private VisualElement MakeRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 6f;
            row.style.paddingRight = 4f;
            row.style.height = RowHeight;

            var icon = new Image { name = "icon", scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.style.width = 16f;
            icon.style.height = 16f;
            icon.style.flexShrink = 0f;
            icon.style.marginRight = 6f;

            var nameLabel = new Label { name = "name", pickingMode = PickingMode.Ignore };
            nameLabel.style.flexShrink = 0f;
            nameLabel.style.marginRight = 8f;
            nameLabel.style.unityTextAlign = TextAnchor.MiddleLeft;

            var pathLabel = new Label { name = "path", pickingMode = PickingMode.Ignore };
            pathLabel.style.flexGrow = 1f;
            pathLabel.style.flexShrink = 1f;
            pathLabel.style.opacity = 0.5f;
            pathLabel.style.overflow = Overflow.Hidden;
            pathLabel.style.textOverflow = TextOverflow.Ellipsis;
            pathLabel.style.whiteSpace = WhiteSpace.NoWrap;
            pathLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            pathLabel.style.fontSize = 10f;

            var star = new Label { name = "star" };
            star.style.width = 18f;
            star.style.flexShrink = 0f;
            star.style.unityTextAlign = TextAnchor.MiddleCenter;
            star.RegisterCallback<ClickEvent>(evt =>
            {
                if (row.userData is string guid)
                {
                    ProjectWindowStore.State.ToggleFavorite(guid);
                    ProjectWindowStore.NotifyChanged();
                }

                evt.StopPropagation();
            });

            row.Add(icon);
            row.Add(nameLabel);
            row.Add(pathLabel);
            row.Add(star);

            AttachDragOut(row);
            row.AddManipulator(new ContextualMenuManipulator(evt =>
            {
                if (row.userData is string guid)
                {
                    PopulateContextMenu(evt.menu, guid);
                }
            }));

            return row;
        }

        private void BindRow(VisualElement row, int index)
        {
            if (index < 0 || index >= _visibleGuids.Count)
            {
                return;
            }

            string guid = _visibleGuids[index];
            string path = AssetDatabase.GUIDToAssetPath(guid);
            bool isFolder = AssetDatabase.IsValidFolder(path);
            bool isFavorite = ProjectWindowStore.State.IsFavorite(guid);

            row.userData = guid;
            row.tooltip = path;
            row.Q<Image>("icon").image = AssetDatabase.GetCachedIcon(path);
            row.Q<Label>("name").text = isFolder ? Path.GetFileName(path) : Path.GetFileNameWithoutExtension(path);
            row.Q<Label>("path").text = Path.GetDirectoryName(path)?.Replace('\\', '/');

            Label star = row.Q<Label>("star");
            star.text = isFavorite ? "★" : "☆";
            star.style.color = isFavorite ? new StyleColor(FavoriteGold) : new StyleColor(StyleKeyword.Null);
            star.style.opacity = isFavorite ? 1f : 0.35f;
            star.tooltip = isFavorite ? "Remove from Favorites" : "Add to Favorites";
        }

        // ==================== INTERACTIONS ====================

        private void OnSelectionChanged(IEnumerable<object> items)
        {
            foreach (object item in items)
            {
                if (item is string guid)
                {
                    UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                    if (asset != null)
                    {
                        ProjectWindowStore.SelectWithoutRecording(asset);
                    }
                }

                break;
            }
        }

        private void OnItemsChosen(IEnumerable<object> items)
        {
            foreach (object item in items)
            {
                if (item is string guid)
                {
                    OpenGuid(guid);
                }

                break;
            }
        }

        private static void OpenGuid(string guid)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null)
            {
                return;
            }

            if (AssetDatabase.IsValidFolder(path))
            {
                // Bascule sur le 1er onglet (Project) et révèle le dossier
                ProjectDrawerController.RevealAndPingInProject(asset);
                return;
            }

            ProjectWindowStore.RecordAssetPath(path);
            AssetDatabase.OpenAsset(asset);
            if (ProjectWindowStore.State.EnableContentDrawerMode)
            {
                ProjectDrawerController.CloseFloatingDrawerIfUnlocked();
            }
        }

        private void PopulateContextMenu(DropdownMenu menu, string guid)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            bool isFavorite = ProjectWindowStore.State.IsFavorite(guid);

            menu.AppendAction("Open", _ => OpenGuid(guid));
            menu.AppendAction("Show in Project Tab", _ =>
            {
                UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset != null)
                {
                    ProjectDrawerController.RevealAndPingInProject(asset);
                }
            });
            menu.AppendAction("Show in Explorer", _ => EditorUtility.RevealInFinder(path));
            menu.AppendAction("Copy Path", _ => GUIUtility.systemCopyBuffer = path);
            menu.AppendSeparator();
            menu.AppendAction(isFavorite ? "Remove from Favorites" : "Add to Favorites", _ =>
            {
                ProjectWindowStore.State.ToggleFavorite(guid);
                ProjectWindowStore.NotifyChanged();
            });

            if (_mode == ViewMode.Recent)
            {
                menu.AppendAction("Remove from Recent", _ =>
                {
                    ProjectWindowStore.State.RemoveRecentGuid(guid);
                    ProjectWindowStore.NotifyChanged();
                });
            }
        }

        private static void AttachDragOut(VisualElement row)
        {
            Vector2 pressPosition = Vector2.zero;
            bool armed = false;

            row.RegisterCallback<PointerDownEvent>(evt =>
            {
                armed = evt.button == 0;
                pressPosition = evt.position;
            });

            row.RegisterCallback<PointerUpEvent>(_ => armed = false);

            row.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!armed || (evt.pressedButtons & 1) == 0)
                {
                    armed = false;
                    return;
                }

                if (((Vector2)evt.position - pressPosition).sqrMagnitude < DragThresholdSqr)
                {
                    return;
                }

                armed = false;
                if (!(row.userData is string guid))
                {
                    return;
                }

                string path = AssetDatabase.GUIDToAssetPath(guid);
                UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset == null)
                {
                    return;
                }

                ProjectDrawerController.NotifyOutgoingDragStarted();
                DragAndDrop.PrepareStartDrag();
                DragAndDrop.objectReferences = new[] { asset };
                DragAndDrop.paths = new[] { path };
                DragAndDrop.StartDrag(asset.name);
            });
        }
    }
}
