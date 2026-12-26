// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Fenêtre principale de gestion, d'inspection des objets connectés, d'historique d'activité en direct
    /// et de création de scripts <see cref="EventChannelBase"/>.
    /// Couleurs alignées sur Unity Dark Pro et layout adaptatif (large côte-à-côte ou étroit empilé à droite).
    /// </summary>
    public sealed class EventChannelWindow : EditorWindow
    {
        private enum ActiveSection
        {
            Channels = 0,
            Activity = 1,
            NewScript = 2,
            Settings = 3
        }

        private enum CategoryFilter
        {
            All = 0,
            Void = 1,
            Typed = 2
        }

        private readonly struct ChannelMetadata
        {
            public readonly EventChannelBase Asset;
            public readonly string AssetPath;
            public readonly string ShortBadge;
            public readonly string BadgeClass;
            public readonly string PayloadTypeLabel;
            public readonly bool IsVoid;

            public ChannelMetadata(
                EventChannelBase asset,
                string assetPath,
                string shortBadge,
                string badgeClass,
                string payloadTypeLabel,
                bool isVoid)
            {
                Asset = asset;
                AssetPath = assetPath;
                ShortBadge = shortBadge;
                BadgeClass = badgeClass;
                PayloadTypeLabel = payloadTypeLabel;
                IsVoid = isVoid;
            }
        }

        private readonly struct CapturedEventEntry
        {
            public readonly EventChannelBase Channel;
            public readonly string ChannelName;
            public readonly string PayloadText;
            public readonly int ListenerCount;
            public readonly int Frame;
            public readonly string TimeFormatted;

            public CapturedEventEntry(
                EventChannelBase channel,
                string channelName,
                string payloadText,
                int listenerCount,
                int frame,
                float realtimeSeconds)
            {
                Channel = channel;
                ChannelName = channelName;
                PayloadText = payloadText;
                ListenerCount = listenerCount;
                Frame = frame;
                TimeSpan span = TimeSpan.FromSeconds(Mathf.Max(0f, realtimeSeconds));
                TimeFormatted = $"{(int)span.TotalMinutes:00}:{span.Seconds:00}.{span.Milliseconds / 10:00}";
            }
        }

        private const string MenuPath = "Talleyrand/Events/Event Channels Window";
        private const int MaxCapturedHistory = 500;
        private const float NarrowBreakpointWidth = 580f;

        private readonly Dictionary<string, VectorImage> _iconCache = new Dictionary<string, VectorImage>(StringComparer.Ordinal);
        private readonly List<ChannelMetadata> _allChannels = new List<ChannelMetadata>();
        private readonly List<ChannelMetadata> _filteredChannels = new List<ChannelMetadata>();
        private readonly List<CapturedEventEntry> _eventHistory = new List<CapturedEventEntry>();
        private readonly List<CapturedEventEntry> _filteredHistory = new List<CapturedEventEntry>();

        private string _editorBaseFolder;
        private ActiveSection _activeSection = ActiveSection.Channels;
        private CategoryFilter _categoryFilter = CategoryFilter.All;
        private bool _filterActiveOnly;
        private bool _filterDebugOnly;
        private string _channelSearch = string.Empty;
        private string _feedSearch = string.Empty;
        private bool _isRecordingFeed = true;
        private int _totalEventsCaptured;
        private bool _isStackedNarrowLayout;

        private EventChannelBase _selectedChannel;

        // Top Bar
        private VisualElement _statusDot;
        private Label _statusLabel;
        private Button _tabChannelsBtn;
        private Button _tabActivityBtn;
        private Button _tabNewScriptBtn;
        private Button _settingsGearBtn;
        private Label _tabChannelsCount;
        private Label _tabActivityCount;

        // Views
        private VisualElement _channelsHost;
        private VisualElement _paneListElement;
        private VisualElement _paneDetailElement;
        private VisualElement _activityView;
        private VisualElement _newScriptView;
        private VisualElement _settingsView;

        // Channels section
        private ScrollView _channelListScroll;
        private ScrollView _detailScroll;
        private VisualElement _knownUsersContainer;
        private Label _knownUsersCountPill;
        private Button _chipAll;
        private Button _chipVoid;
        private Button _chipTyped;
        private Button _chipActive;
        private Button _chipDebug;

        // Activity section
        private ListView _feedListView;
        private Button _recordToggleBtn;

        // New Script section
        private string _genPayloadType = string.Empty;
        private string _genNamespace = string.Empty;
        private string _genCategory = EventChannelScriptGenerator.DefaultMenuCategory;
        private TextField _genPayloadField;
        private Label _genPreviewCodeLabel;
        private Label _genTargetFileLabel;
        private Button _genCreateBtn;

        // Settings section
        private TextField _settingsCurrentFolderField;
        private TextField _settingsNewFolderField;
        private Label _settingsStatusLabel;
        private Button _settingsApplyBtn;
        private Button _settingsResetBtn;

        [MenuItem(MenuPath)]
        public static void ShowWindow()
        {
            EventChannelWindow window = GetWindow<EventChannelWindow>();
            window.titleContent = new GUIContent("Event Channels");
            // Permet de docker confortablement la fenêtre en colonne étroite à droite (comme l'Inspector)
            window.minSize = new Vector2(340f, 360f);
        }

        private void OnEnable()
        {
            minSize = new Vector2(340f, 360f);
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
#if DEBUG
            EventBusTelemetry.EventRaised += OnTelemetryEventRaised;
#endif
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;
#if DEBUG
            EventBusTelemetry.EventRaised -= OnTelemetryEventRaised;
#endif
        }

        public void CreateGUI()
        {
            ResolveEditorBaseFolder();

            VisualElement root = rootVisualElement;
            root.Clear();
            root.AddToClassList("tew-root");

            StyleSheet sheet = LoadStyleSheet();
            if (sheet != null)
            {
                root.styleSheets.Add(sheet);
            }

            root.Add(BuildTopBar());

            var workspace = new VisualElement();
            workspace.AddToClassList("tew-workspace");
            root.Add(workspace);

            _isStackedNarrowLayout = position.width > 0f && position.width < NarrowBreakpointWidth;
            _channelsHost = BuildChannelsSection();
            _activityView = BuildActivitySection();
            _newScriptView = BuildNewScriptSection();
            _settingsView = BuildSettingsSection();

            workspace.Add(_channelsHost);
            workspace.Add(_activityView);
            workspace.Add(_newScriptView);
            workspace.Add(_settingsView);

            root.RegisterCallback<GeometryChangedEvent>(OnRootGeometryChanged);

            RefreshChannelAssets();
            SwitchSection(_activeSection);
            UpdatePlayModeBadge();

            root.schedule.Execute(OnPeriodicTick).Every(350);
        }

        private void OnRootGeometryChanged(GeometryChangedEvent evt)
        {
            if (evt.newRect.width <= 1f)
            {
                return;
            }

            bool shouldStack = evt.newRect.width < NarrowBreakpointWidth;
            if (shouldStack != _isStackedNarrowLayout)
            {
                _isStackedNarrowLayout = shouldStack;
                MountChannelsSplitView();
            }
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (rootVisualElement == null || rootVisualElement.childCount == 0)
            {
                return;
            }

            UpdatePlayModeBadge();
            RebuildChannelListRows();
            RebuildSelectedChannelDetail();
        }

        private void OnHierarchyChanged()
        {
            if (_activeSection == ActiveSection.Channels && _selectedChannel != null && _knownUsersContainer != null)
            {
                PopulateKnownUsersList();
            }
        }

#if DEBUG
        private void OnTelemetryEventRaised(EventBusTelemetry.EventTraceRecord trace)
        {
            if (!_isRecordingFeed)
            {
                return;
            }

            _totalEventsCaptured++;

            var entry = new CapturedEventEntry(
                trace.Channel,
                trace.ChannelName,
                trace.PayloadPreview,
                trace.ListenerCount,
                trace.FrameCount,
                trace.RealtimeSinceStartup);

            _eventHistory.Insert(0, entry);
            if (_eventHistory.Count > MaxCapturedHistory)
            {
                _eventHistory.RemoveAt(_eventHistory.Count - 1);
            }

            if (_tabActivityCount != null)
            {
                _tabActivityCount.text = _totalEventsCaptured.ToString();
            }

            if (_activeSection == ActiveSection.Activity)
            {
                RebuildFilteredFeed();
            }
        }
#endif

        private void OnPeriodicTick()
        {
            UpdatePlayModeBadge();

            if (Application.isPlaying && _activeSection == ActiveSection.Channels)
            {
                RebuildChannelListRows();
                if (_selectedChannel != null && _knownUsersContainer != null)
                {
                    PopulateKnownUsersList();
                }
            }
        }

        // ==================== COMPACT TOP BAR ====================

        private VisualElement BuildTopBar()
        {
            var bar = new VisualElement();
            bar.AddToClassList("tew-topbar");

            var navRow = new VisualElement();
            navRow.AddToClassList("tew-nav-row");

            var statusPill = new VisualElement();
            statusPill.AddToClassList("tew-status-pill");
            _statusDot = new VisualElement();
            _statusDot.AddToClassList("tew-status-dot");
            _statusLabel = CreateClassedLabel("Edit", "tew-status-text");
            statusPill.Add(_statusDot);
            statusPill.Add(_statusLabel);
            navRow.Add(statusPill);

            _tabChannelsBtn = CreateNavPill("Channels", hasCounter: true, out _tabChannelsCount, () => SwitchSection(ActiveSection.Channels));
            _tabActivityBtn = CreateNavPill("Activity", hasCounter: true, out _tabActivityCount, () => SwitchSection(ActiveSection.Activity));
            _tabNewScriptBtn = CreateNavPill("New Channel", hasCounter: false, out _, () => SwitchSection(ActiveSection.NewScript));

            _tabActivityCount.text = _totalEventsCaptured.ToString();

            navRow.Add(_tabChannelsBtn);
            navRow.Add(_tabActivityBtn);
            navRow.Add(_tabNewScriptBtn);
            bar.Add(navRow);

            var actions = new VisualElement();
            actions.AddToClassList("tew-actions-row");

            Button refreshBtn = CreateCircleIconButton("refresh", "Refresh Event Channels & Scene Objects", () =>
            {
                RefreshChannelAssets();
                RebuildSelectedChannelDetail();
            });
            actions.Add(refreshBtn);

            _settingsGearBtn = CreateCircleIconButton("settings", "Settings & Channels Folder", () =>
            {
                SwitchSection(_activeSection == ActiveSection.Settings ? ActiveSection.Channels : ActiveSection.Settings);
            });
            actions.Add(_settingsGearBtn);

            bar.Add(actions);
            return bar;
        }

        // ==================== SECTION 1: CHANNELS (ADAPTIVE WIDE / NARROW) ====================

        private VisualElement BuildChannelsSection()
        {
            var host = new VisualElement { style = { flexGrow = 1f } };

            // Pane A: Directory List
            _paneListElement = new VisualElement();
            var listCard = new VisualElement();
            listCard.AddToClassList("tew-list-card");

            var searchPill = new VisualElement();
            searchPill.AddToClassList("tew-search-pill");
            searchPill.Add(CreateIcon("search", "tew-icon--muted"));

            var searchInput = new TextField { value = _channelSearch };
            searchInput.AddToClassList("tew-search-input");
            var clearBtn = new Button { text = "×", tooltip = "Clear search" };
            clearBtn.AddToClassList("tew-clear-btn");
            clearBtn.style.display = string.IsNullOrEmpty(_channelSearch) ? DisplayStyle.None : DisplayStyle.Flex;

            searchInput.RegisterValueChangedCallback(evt =>
            {
                _channelSearch = evt.newValue ?? string.Empty;
                clearBtn.style.display = string.IsNullOrEmpty(_channelSearch) ? DisplayStyle.None : DisplayStyle.Flex;
                ApplyChannelFiltersAndRebuildRows();
            });

            clearBtn.clicked += () => searchInput.value = string.Empty;

            searchPill.Add(searchInput);
            searchPill.Add(clearBtn);
            listCard.Add(searchPill);

            var chips = new VisualElement();
            chips.AddToClassList("tew-chips-row");

            _chipAll = CreateChip("All", () => SetCategoryFilter(CategoryFilter.All));
            _chipVoid = CreateChip("Void", () => SetCategoryFilter(CategoryFilter.Void));
            _chipTyped = CreateChip("Typed", () => SetCategoryFilter(CategoryFilter.Typed));

            _chipActive = CreateChip("Listening", () =>
            {
                _filterActiveOnly = !_filterActiveOnly;
                UpdateChipVisualStates();
                ApplyChannelFiltersAndRebuildRows();
            });

            _chipDebug = CreateChip("Log On", () =>
            {
                _filterDebugOnly = !_filterDebugOnly;
                UpdateChipVisualStates();
                ApplyChannelFiltersAndRebuildRows();
            });

            chips.Add(_chipAll);
            chips.Add(_chipVoid);
            chips.Add(_chipTyped);
            chips.Add(_chipActive);
            chips.Add(_chipDebug);
            listCard.Add(chips);

            _channelListScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden
            };
            _channelListScroll.AddToClassList("tew-channel-scroll");
            listCard.Add(_channelListScroll);
            _paneListElement.Add(listCard);

            // Pane B: Selected Channel Detail
            _paneDetailElement = new VisualElement();
            _detailScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                style = { flexGrow = 1f }
            };
            _paneDetailElement.Add(_detailScroll);

            UpdateChipVisualStates();
            MountChannelsSplitView(host);
            return host;
        }

        private void MountChannelsSplitView(VisualElement targetHost = null)
        {
            VisualElement host = targetHost ?? _channelsHost;
            if (host == null || _paneListElement == null || _paneDetailElement == null)
            {
                return;
            }

            _paneListElement.RemoveFromHierarchy();
            _paneDetailElement.RemoveFromHierarchy();
            host.Clear();

            _paneListElement.ClearClassList();
            _paneDetailElement.ClearClassList();
            _paneListElement.AddToClassList("tew-pane-shell-a");
            _paneDetailElement.AddToClassList("tew-pane-shell-b");

            if (_isStackedNarrowLayout)
            {
                _paneListElement.AddToClassList("tew-pane-shell-a--stacked");
                _paneDetailElement.AddToClassList("tew-pane-shell-b--stacked");

                var verticalSplit = new TwoPaneSplitView(0, 215f, TwoPaneSplitViewOrientation.Vertical)
                {
                    style = { flexGrow = 1f }
                };
                verticalSplit.Add(_paneListElement);
                verticalSplit.Add(_paneDetailElement);
                host.Add(verticalSplit);
            }
            else
            {
                var horizontalSplit = new TwoPaneSplitView(0, 275f, TwoPaneSplitViewOrientation.Horizontal)
                {
                    style = { flexGrow = 1f }
                };
                horizontalSplit.Add(_paneListElement);
                horizontalSplit.Add(_paneDetailElement);
                host.Add(horizontalSplit);
            }
        }

        private void RebuildChannelListRows()
        {
            if (_channelListScroll == null)
            {
                return;
            }

            _channelListScroll.Clear();

            if (_filteredChannels.Count == 0)
            {
                var empty = new VisualElement();
                empty.AddToClassList("tew-empty-state");
                empty.Add(CreateClassedLabel("No channels found", "tew-card-title"));
                empty.Add(CreateClassedLabel("Clear your filters or create one in 'New Channel'.", "tew-card-subtitle"));
                _channelListScroll.Add(empty);
                return;
            }

            for (int i = 0; i < _filteredChannels.Count; i++)
            {
                ChannelMetadata meta = _filteredChannels[i];
                if (meta.Asset == null)
                {
                    continue;
                }

                var item = new VisualElement { tooltip = meta.AssetPath };
                item.AddToClassList("tew-channel-item");
                if (meta.Asset == _selectedChannel)
                {
                    item.AddToClassList("tew-channel-item--selected");
                }

                // Line 1: Full-width Name + Quick Emit Button
                var topLine = new VisualElement();
                topLine.AddToClassList("tew-channel-top-line");
                topLine.Add(CreateClassedLabel(meta.Asset.name, "tew-channel-name"));

                EventChannelBase captured = meta.Asset;
                var emitBtn = new Button(() => EmitChannelDebug(captured))
                {
                    tooltip = Application.isPlaying
                        ? $"Emit '{captured.name}'"
                        : "Enter Play Mode to emit"
                };
                emitBtn.AddToClassList("tew-mini-emit-btn");
                emitBtn.SetEnabled(Application.isPlaying);
                emitBtn.Add(CreateIcon("bolt", Application.isPlaying ? "tew-icon--white" : "tew-icon--muted"));
                topLine.Add(emitBtn);
                item.Add(topLine);

                // Line 2: Type Badge + Log Badge + Subscribers Count
                var metaLine = new VisualElement();
                metaLine.AddToClassList("tew-channel-meta-line");

                var typeBadge = new Label(meta.ShortBadge);
                typeBadge.AddToClassList("tew-badge");
                typeBadge.AddToClassList(meta.BadgeClass);
                metaLine.Add(typeBadge);

                if (meta.Asset.LogOnRaise)
                {
                    var logBadge = new Label("Log") { tooltip = "Log On Raise is enabled" };
                    logBadge.AddToClassList("tew-badge");
                    logBadge.AddToClassList("tew-badge--log");
                    metaLine.Add(logBadge);
                }

                int count = meta.Asset.ListenerCount;
                var subPill = new Label($"{count} sub{(count == 1 ? "" : "s")}");
                subPill.AddToClassList("tew-sub-pill");
                if (count > 0)
                {
                    subPill.AddToClassList("tew-sub-pill--active");
                }
                metaLine.Add(subPill);

                item.Add(metaLine);

                item.RegisterCallback<ClickEvent>(evt =>
                {
                    if (evt.target is Button)
                    {
                        return;
                    }

                    _selectedChannel = _selectedChannel == captured ? null : captured;
                    RebuildChannelListRows();
                    RebuildSelectedChannelDetail();
                });

                _channelListScroll.Add(item);
            }
        }

        private void RebuildSelectedChannelDetail()
        {
            if (_detailScroll == null)
            {
                return;
            }

            _detailScroll.Clear();
            _knownUsersContainer = null;

            if (_selectedChannel == null)
            {
                var emptyCard = new VisualElement();
                emptyCard.AddToClassList("tew-card");

                var empty = new VisualElement();
                empty.AddToClassList("tew-empty-state");
                empty.Add(CreateIcon("broadcast", "tew-icon--muted"));
                var t = CreateClassedLabel("Select a channel", "tew-card-title");
                t.style.marginTop = 8f;
                empty.Add(t);
                empty.Add(CreateClassedLabel(
                    "Click a channel to edit its test payload, emit it, or inspect all scene objects connected to it.",
                    "tew-card-subtitle"));
                emptyCard.Add(empty);
                _detailScroll.Add(emptyCard);
                return;
            }

            ChannelMetadata meta = DescribeChannel(_selectedChannel);

            // Card 1: Clean Stacked Header (Never squishes path into a vertical column!)
            var headerCard = new VisualElement();
            headerCard.AddToClassList("tew-card");

            var titleRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var badge = new Label(meta.ShortBadge);
            badge.AddToClassList("tew-badge");
            badge.AddToClassList(meta.BadgeClass);
            titleRow.Add(badge);
            titleRow.Add(CreateClassedLabel(_selectedChannel.name, "tew-card-title"));
            headerCard.Add(titleRow);

            Label pathLabel = CreateClassedLabel($"{meta.PayloadTypeLabel}  •  {meta.AssetPath}", "tew-path-line");
            pathLabel.tooltip = meta.AssetPath;
            headerCard.Add(pathLabel);

            var actionBtns = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexWrap = Wrap.Wrap,
                    alignItems = Align.Center,
                    marginTop = 8f
                }
            };

            actionBtns.Add(CreateActionButton("folder", "Locate", isPrimary: false, () =>
            {
                EditorGUIUtility.PingObject(_selectedChannel);
                Selection.activeObject = _selectedChannel;
            }));

            Button emitBtn = CreateActionButton(
                "bolt",
                Application.isPlaying ? "Emit Event" : "Emit (Play Mode)",
                isPrimary: true,
                () => EmitChannelDebug(_selectedChannel));
            emitBtn.SetEnabled(Application.isPlaying);
            actionBtns.Add(emitBtn);

            headerCard.Add(actionBtns);
            _detailScroll.Add(headerCard);

            // Card 2: Scene Objects (Compact, wrap-friendly header!)
            var usersCard = new VisualElement();
            usersCard.AddToClassList("tew-card");

            var usersHeader = new VisualElement();
            usersHeader.AddToClassList("tew-card-header-row");

            var usersTitleRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            usersTitleRow.Add(CreateClassedLabel("Scene Objects", "tew-card-title"));
            _knownUsersCountPill = new Label("0") { style = { marginLeft = 6f } };
            _knownUsersCountPill.AddToClassList("tew-sub-pill");
            usersTitleRow.Add(_knownUsersCountPill);
            usersHeader.Add(usersTitleRow);

            Button rescanBtn = CreateActionButton("refresh", "Rescan", isPrimary: false, PopulateKnownUsersList);
            rescanBtn.style.marginRight = 0f;
            usersHeader.Add(rescanBtn);
            usersCard.Add(usersHeader);

            _knownUsersContainer = new VisualElement();
            usersCard.Add(_knownUsersContainer);
            PopulateKnownUsersList();
            _detailScroll.Add(usersCard);

            // Card 3: Properties & Test Payload (Native Unity Dark Controls -> Working Toggle!)
            var propsCard = new VisualElement();
            propsCard.AddToClassList("tew-card");

            var propsTitle = CreateClassedLabel("Properties & Test Payload", "tew-card-title");
            propsTitle.style.marginBottom = 8f;
            propsCard.Add(propsTitle);

            var serializedChannel = new SerializedObject(_selectedChannel);
            SerializedProperty iterator = serializedChannel.GetIterator();
            if (iterator.NextVisible(true))
            {
                while (iterator.NextVisible(false))
                {
                    SerializedProperty copy = iterator.Copy();
                    var field = new PropertyField(copy);
                    if (copy.name == "_logOnRaise")
                    {
                        field.RegisterValueChangeCallback(_ => RebuildChannelListRows());
                    }
                    propsCard.Add(field);
                }
            }

            propsCard.Bind(serializedChannel);
            _detailScroll.Add(propsCard);
        }

        private void PopulateKnownUsersList()
        {
            if (_knownUsersContainer == null || _selectedChannel == null)
            {
                return;
            }

            _knownUsersContainer.Clear();

            List<ChannelKnownUser> users = ChannelSceneUsageScanner.FindKnownUsers(_selectedChannel);
            if (_knownUsersCountPill != null)
            {
                _knownUsersCountPill.text = users.Count.ToString();
                _knownUsersCountPill.EnableInClassList("tew-sub-pill--active", users.Count > 0);
            }

            if (users.Count == 0)
            {
                string hint = Application.isPlaying
                    ? "No active subscribers or scene components reference this channel."
                    : "No components in the open scene(s) reference this channel.";
                _knownUsersContainer.Add(CreateClassedLabel(hint, "tew-card-subtitle"));
                return;
            }

            for (int i = 0; i < users.Count; i++)
            {
                ChannelKnownUser user = users[i];

                var row = new VisualElement();
                row.AddToClassList("tew-user-row");

                var left = new VisualElement { style = { flexShrink = 1, minWidth = 0, marginRight = 8f } };
                string inactiveSuffix = !user.IsActiveInHierarchy ? " (Inactive)" : string.Empty;
                left.Add(CreateClassedLabel(user.Title + inactiveSuffix, "tew-user-title"));
                left.Add(CreateClassedLabel(user.Detail, "tew-user-detail"));
                row.Add(left);

                var roleBadge = new Label(user.Role == ChannelUserRole.ActiveListener ? "Listening" : "Referenced");
                roleBadge.AddToClassList("tew-badge");
                roleBadge.AddToClassList(user.Role == ChannelUserRole.ActiveListener ? "tew-badge--void" : "tew-badge--primitive");
                roleBadge.style.marginRight = 0f;
                row.Add(roleBadge);

                if (user.UnityTarget != null)
                {
                    UnityEngine.Object pingTarget = user.UnityTarget;
                    row.tooltip = "Click to select and ping in Hierarchy";
                    row.RegisterCallback<ClickEvent>(_ =>
                    {
                        Selection.activeObject = pingTarget;
                        EditorGUIUtility.PingObject(pingTarget);
                    });
                }

                _knownUsersContainer.Add(row);
            }
        }

        // ==================== SECTION 2: CLEAN EVENT LOG (NO CONFUSING BAR CHART) ====================

        private VisualElement BuildActivitySection()
        {
            var feedCard = new VisualElement();
            feedCard.AddToClassList("tew-card");
            feedCard.style.flexGrow = 1f;
            feedCard.style.marginBottom = 0f;

            var toolbar = new VisualElement();
            toolbar.AddToClassList("tew-card-header-row");

            var leftTools = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center } };

            _recordToggleBtn = CreateActionButton(
                "pulse",
                _isRecordingFeed ? "Recording" : "Paused",
                isPrimary: _isRecordingFeed,
                () =>
                {
                    _isRecordingFeed = !_isRecordingFeed;
                    UpdateRecordButtonVisual();
                });
            leftTools.Add(_recordToggleBtn);

            var searchPill = new VisualElement();
            searchPill.AddToClassList("tew-search-pill");
            searchPill.style.marginBottom = 0f;
            searchPill.style.minWidth = 150f;
            searchPill.style.flexGrow = 1f;
            searchPill.Add(CreateIcon("search", "tew-icon--muted"));

            var feedSearchInput = new TextField { value = _feedSearch };
            feedSearchInput.AddToClassList("tew-search-input");
            feedSearchInput.RegisterValueChangedCallback(evt =>
            {
                _feedSearch = evt.newValue ?? string.Empty;
                RebuildFilteredFeed();
            });
            searchPill.Add(feedSearchInput);
            leftTools.Add(searchPill);
            toolbar.Add(leftTools);

            Button clearBtn = CreateActionButton("trash", "Clear", isPrimary: false, () =>
            {
                _eventHistory.Clear();
                _filteredHistory.Clear();
                _totalEventsCaptured = 0;
                if (_tabActivityCount != null)
                {
                    _tabActivityCount.text = "0";
                }
                _feedListView?.Rebuild();
            });
            clearBtn.style.marginRight = 0f;
            toolbar.Add(clearBtn);
            feedCard.Add(toolbar);

            var headerRow = new VisualElement();
            headerRow.AddToClassList("tew-feed-row");
            headerRow.Add(CreateClassedLabel("Time", "tew-feed-time"));
            headerRow.Add(CreateClassedLabel("Frame", "tew-feed-frame"));
            headerRow.Add(CreateClassedLabel("Channel", "tew-feed-channel"));
            headerRow.Add(CreateClassedLabel("Payload", "tew-feed-payload"));
            headerRow.Add(CreateClassedLabel("Subs", "tew-feed-subs"));
            feedCard.Add(headerRow);

            _feedListView = new ListView(_filteredHistory, 28f, MakeFeedRowElement, BindFeedRowElement)
            {
                style = { flexGrow = 1f },
                selectionType = SelectionType.Single
            };

            _feedListView.itemsChosen += chosen =>
            {
                foreach (object item in chosen)
                {
                    if (item is CapturedEventEntry entry && entry.Channel != null)
                    {
                        _selectedChannel = entry.Channel;
                        SwitchSection(ActiveSection.Channels);
                        break;
                    }
                }
            };

            feedCard.Add(_feedListView);
            return feedCard;
        }

        private static VisualElement MakeFeedRowElement()
        {
            var row = new VisualElement();
            row.AddToClassList("tew-feed-row");
            row.Add(new Label { name = "time" });
            row.Add(new Label { name = "frame" });
            row.Add(new Label { name = "channel" });
            row.Add(new Label { name = "payload" });
            row.Add(new Label { name = "subs" });

            row.Q<Label>("time").AddToClassList("tew-feed-time");
            row.Q<Label>("frame").AddToClassList("tew-feed-frame");
            row.Q<Label>("channel").AddToClassList("tew-feed-channel");
            row.Q<Label>("payload").AddToClassList("tew-feed-payload");
            row.Q<Label>("subs").AddToClassList("tew-feed-subs");
            return row;
        }

        private void BindFeedRowElement(VisualElement element, int index)
        {
            if ((uint)index >= (uint)_filteredHistory.Count)
            {
                return;
            }

            CapturedEventEntry entry = _filteredHistory[index];
            element.Q<Label>("time").text = entry.TimeFormatted;
            element.Q<Label>("frame").text = $"#{entry.Frame}";
            element.Q<Label>("channel").text = entry.ChannelName;
            element.Q<Label>("payload").text = entry.PayloadText;
            element.Q<Label>("subs").text = entry.ListenerCount.ToString();
        }

        private void RebuildFilteredFeed()
        {
            _filteredHistory.Clear();

            for (int i = 0; i < _eventHistory.Count; i++)
            {
                CapturedEventEntry entry = _eventHistory[i];
                if (!string.IsNullOrEmpty(_feedSearch))
                {
                    bool matchChannel = entry.ChannelName.IndexOf(_feedSearch, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchPayload = entry.PayloadText != null &&
                                        entry.PayloadText.IndexOf(_feedSearch, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matchChannel && !matchPayload)
                    {
                        continue;
                    }
                }

                _filteredHistory.Add(entry);
            }

            _feedListView?.Rebuild();
        }

        // ==================== SECTION 3: NEW CHANNEL GENERATOR ====================

        private VisualElement BuildNewScriptSection()
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                style = { flexGrow = 1f }
            };

            var formCard = new VisualElement();
            formCard.AddToClassList("tew-card");

            formCard.Add(CreateClassedLabel("Create a Custom EventChannel Script", "tew-card-title"));
            var intro = CreateClassedLabel(
                "Generates a new ScriptableObject channel class for any custom struct, enum, or class.",
                "tew-card-subtitle");
            intro.style.marginBottom = 12f;
            formCard.Add(intro);

            List<string> discoveredTypes = DiscoverProjectCustomStructAndEnumTypes();
            if (discoveredTypes.Count > 0)
            {
                var choices = new List<string>(discoveredTypes.Count + 1) { "Choose an existing Struct or Enum..." };
                choices.AddRange(discoveredTypes);

                var quickPicker = new PopupField<string>("Quick Pick Type", choices, 0);
                quickPicker.RegisterValueChangedCallback(evt =>
                {
                    if (quickPicker.index > 0 && _genPayloadField != null)
                    {
                        _genPayloadField.value = evt.newValue;
                    }
                });
                formCard.Add(quickPicker);
            }

            _genPayloadField = new TextField("1. Payload Type (Required)")
            {
                value = _genPayloadType,
                tooltip = "Name of the C# struct, enum, or class carried by this event (e.g. DamageInfo)."
            };
            _genPayloadField.RegisterValueChangedCallback(e =>
            {
                _genPayloadType = e.newValue;
                RefreshGeneratorPreview();
            });
            formCard.Add(_genPayloadField);

            var nsField = new TextField("2. Namespace (Optional)")
            {
                value = _genNamespace,
                tooltip = "Leave empty if your project scripts do not use namespaces."
            };
            nsField.RegisterValueChangedCallback(e =>
            {
                _genNamespace = e.newValue;
                RefreshGeneratorPreview();
            });
            formCard.Add(nsField);

            var catField = new TextField("3. Menu Subfolder")
            {
                value = _genCategory,
                tooltip = "Subfolder inside Create > Talleyrand > Events/..."
            };
            catField.RegisterValueChangedCallback(e =>
            {
                _genCategory = e.newValue;
                RefreshGeneratorPreview();
            });
            formCard.Add(catField);

            scroll.Add(formCard);

            var previewCard = new VisualElement();
            previewCard.AddToClassList("tew-card");

            var previewHeader = new VisualElement();
            previewHeader.AddToClassList("tew-card-header-row");

            var previewTitles = new VisualElement { style = { flexShrink = 1, minWidth = 0 } };
            previewTitles.Add(CreateClassedLabel("Generated File Preview", "tew-card-title"));
            _genTargetFileLabel = CreateClassedLabel(string.Empty, "tew-path-line");
            previewTitles.Add(_genTargetFileLabel);
            previewHeader.Add(previewTitles);

            _genCreateBtn = CreateActionButton("code-plus", "Create Script", isPrimary: true, () =>
            {
                if (EventChannelScriptGenerator.TryCreateChannelScript(
                        payloadType: _genPayloadType,
                        outputFolder: EventChannelScriptGenerator.ConfiguredOutputFolder,
                        menuCategory: _genCategory,
                        targetNamespace: _genNamespace))
                {
                    RefreshChannelAssets();
                }
            });
            _genCreateBtn.style.marginRight = 0f;
            previewHeader.Add(_genCreateBtn);
            previewCard.Add(previewHeader);

            var codeBox = new VisualElement();
            codeBox.AddToClassList("tew-code-box");
            _genPreviewCodeLabel = new Label { enableRichText = true };
            _genPreviewCodeLabel.AddToClassList("tew-code-text");
            codeBox.Add(_genPreviewCodeLabel);
            previewCard.Add(codeBox);

            scroll.Add(previewCard);
            RefreshGeneratorPreview();
            return scroll;
        }

        private void RefreshGeneratorPreview()
        {
            if (_genPreviewCodeLabel == null)
            {
                return;
            }

            string folder = EventChannelScriptGenerator.ConfiguredOutputFolder;
            bool validType = EventChannelScriptGenerator.IsValidTypeReference(_genPayloadType);
            string cleanNs = (_genNamespace ?? string.Empty).Trim();
            bool validNs = string.IsNullOrEmpty(cleanNs) || EventChannelScriptGenerator.IsValidTypeReference(cleanNs);

            bool canCreate = validType && validNs;
            _genCreateBtn?.SetEnabled(canCreate);

            if (string.IsNullOrWhiteSpace(_genPayloadType))
            {
                _genTargetFileLabel.text = $"Output folder: {folder}/";
                _genPreviewCodeLabel.text = "<color=#8E8E8E>// Enter or pick a Payload Type above to preview the script.</color>";
                return;
            }

            if (!validType)
            {
                _genTargetFileLabel.text = "Invalid Payload Type identifier.";
                _genPreviewCodeLabel.text = "<color=#FFA085>// Payload Type must be a valid C# identifier.</color>";
                return;
            }

            if (!validNs)
            {
                _genTargetFileLabel.text = "Invalid optional Namespace.";
                _genPreviewCodeLabel.text = "<color=#FFA085>// Namespace must be empty or a valid C# namespace.</color>";
                return;
            }

            string className = EventChannelScriptGenerator.BuildChannelClassName(_genPayloadType);
            string cleanCat = string.IsNullOrWhiteSpace(_genCategory)
                ? EventChannelScriptGenerator.DefaultMenuCategory
                : _genCategory.Trim('/');

            _genTargetFileLabel.text = $"{folder}/{className}.cs";

            string classDecl =
                $"[<color=#F5CE70>CreateAssetMenu</color>(fileName = <color=#63E2B7>\"{className}\"</color>, menuName = <color=#63E2B7>\"Talleyrand/Events/{cleanCat}/{className}\"</color>)]\n" +
                $"<color=#87C1FA>public sealed class</color> <b>{className}</b> : EventChannel&lt;<color=#CAB2FF>{_genPayloadType.Trim()}</color>&gt; {{ }}";

            if (string.IsNullOrEmpty(cleanNs))
            {
                _genPreviewCodeLabel.text =
                    "<color=#87C1FA>using</color> Talleyrand.Events;\n" +
                    "<color=#87C1FA>using</color> UnityEngine;\n\n" +
                    classDecl;
            }
            else
            {
                string indented = "    " + classDecl.Replace("\n", "\n    ");
                _genPreviewCodeLabel.text =
                    "<color=#87C1FA>using</color> Talleyrand.Events;\n" +
                    "<color=#87C1FA>using</color> UnityEngine;\n\n" +
                    $"<color=#87C1FA>namespace</color> {cleanNs}\n{{\n{indented}\n}}";
            }
        }

        private static List<string> DiscoverProjectCustomStructAndEnumTypes()
        {
            var found = new List<string>();
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();

            for (int a = 0; a < assemblies.Length; a++)
            {
                string asmName = assemblies[a].GetName().Name;
                if (!asmName.StartsWith("Assembly-CSharp", StringComparison.Ordinal) ||
                    asmName.EndsWith("Editor", StringComparison.Ordinal))
                {
                    continue;
                }

                Type[] types;
                try
                {
                    types = assemblies[a].GetExportedTypes();
                }
                catch
                {
                    continue;
                }

                for (int t = 0; t < types.Length; t++)
                {
                    Type type = types[t];
                    if (type.IsValueType && !type.IsPrimitive && !type.IsGenericTypeDefinition && !type.IsNested)
                    {
                        found.Add(type.FullName);
                    }
                }
            }

            found.Sort(StringComparer.OrdinalIgnoreCase);
            return found;
        }

        // ==================== SECTION 4: SETTINGS ====================

        private VisualElement BuildSettingsSection()
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical) { style = { flexGrow = 1f } };

            var card = new VisualElement();
            card.AddToClassList("tew-card");

            card.Add(CreateClassedLabel("Generated Channels Folder", "tew-card-title"));
            var sub = CreateClassedLabel(
                "All generated *EventChannel.cs scripts are centralized here. Changing this folder offers to automatically move existing files.",
                "tew-card-subtitle");
            sub.style.marginBottom = 12f;
            card.Add(sub);

            string current = TalleyrandEventsSettings.Instance.GeneratedChannelsFolder;

            _settingsCurrentFolderField = new TextField("Current Folder") { value = current };
            _settingsCurrentFolderField.SetEnabled(false);
            card.Add(_settingsCurrentFolderField);

            var folderRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center } };
            _settingsNewFolderField = new TextField("New Folder") { value = current };
            _settingsNewFolderField.style.flexGrow = 1f;
            _settingsNewFolderField.RegisterValueChangedCallback(_ => RefreshSettingsValidationState());
            folderRow.Add(_settingsNewFolderField);

            Button browseBtn = CreateActionButton("folder", "Browse...", isPrimary: false, () =>
            {
                string projectRoot = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/');
                string initial = Directory.Exists(_settingsNewFolderField.value) ? _settingsNewFolderField.value : "Assets";
                string picked = EditorUtility.OpenFolderPanel("Select Generated Channels Folder", initial, "");
                if (!string.IsNullOrEmpty(picked))
                {
                    string norm = picked.Replace('\\', '/').TrimEnd('/');
                    if (norm.StartsWith(projectRoot + "/Assets/", StringComparison.OrdinalIgnoreCase))
                    {
                        _settingsNewFolderField.value = norm.Substring(projectRoot.Length + 1);
                    }
                    else
                    {
                        EditorUtility.DisplayDialog("Invalid Folder", "Please select a subfolder inside 'Assets/'.", "OK");
                    }
                }
            });
            browseBtn.style.marginLeft = 6f;
            browseBtn.style.marginRight = 0f;
            folderRow.Add(browseBtn);
            card.Add(folderRow);

            _settingsStatusLabel = CreateClassedLabel(string.Empty, "tew-card-subtitle");
            _settingsStatusLabel.style.marginTop = 8f;
            _settingsStatusLabel.style.marginBottom = 12f;
            card.Add(_settingsStatusLabel);

            var btnRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.FlexEnd } };

            _settingsResetBtn = CreateActionButton(
                "refresh",
                $"Reset ({TalleyrandEventsSettings.DefaultChannelsFolder})",
                isPrimary: false,
                () =>
                {
                    _settingsNewFolderField.value = TalleyrandEventsSettings.DefaultChannelsFolder;
                    ApplySettingsFolderChange();
                });

            _settingsApplyBtn = CreateActionButton(
                "folder",
                "Apply & Move Files",
                isPrimary: true,
                ApplySettingsFolderChange);
            _settingsApplyBtn.style.marginRight = 0f;

            btnRow.Add(_settingsResetBtn);
            btnRow.Add(_settingsApplyBtn);
            card.Add(btnRow);

            scroll.Add(card);
            RefreshSettingsValidationState();
            return scroll;
        }

        private void RefreshSettingsValidationState()
        {
            if (_settingsNewFolderField == null)
            {
                return;
            }

            string current = TalleyrandEventsSettings.Instance.GeneratedChannelsFolder;
            _settingsCurrentFolderField.value = current;

            string draft = TalleyrandEventsSettings.NormalizeFolderPath(_settingsNewFolderField.value);
            bool valid = TalleyrandEventsSettings.IsValidChannelsSubfolder(draft, out string error);
            bool changed = !string.Equals(current, draft, StringComparison.Ordinal);

            _settingsApplyBtn?.SetEnabled(valid && changed);
            _settingsResetBtn?.SetEnabled(!string.Equals(current, TalleyrandEventsSettings.DefaultChannelsFolder, StringComparison.Ordinal));

            if (!valid)
            {
                _settingsStatusLabel.text = error;
            }
            else if (changed)
            {
                int movable = TalleyrandEventsSettings.CountMovableFilesInFolder(current, draft);
                _settingsStatusLabel.text = movable > 0
                    ? $"{movable} existing file(s) in '{current}' will be offered for migration to '{draft}'."
                    : $"Future generated channels will be created in '{draft}'.";
            }
            else
            {
                _settingsStatusLabel.text = $"Active folder: {current}";
            }
        }

        private void ApplySettingsFolderChange()
        {
            TalleyrandEventsSettings settings = TalleyrandEventsSettings.Instance;
            string oldFolder = settings.GeneratedChannelsFolder;
            string newFolder = TalleyrandEventsSettings.NormalizeFolderPath(_settingsNewFolderField.value);

            int movable = TalleyrandEventsSettings.CountMovableFilesInFolder(oldFolder, newFolder);
            bool shouldMove = false;

            if (movable > 0)
            {
                int choice = EditorUtility.DisplayDialogComplex(
                    "Move Existing Channel Files?",
                    $"'{oldFolder}' contains {movable} file(s).\nMove them to '{newFolder}' while preserving Unity references?",
                    "Move Files & Save",
                    "Cancel",
                    "Change Path Only");

                if (choice == 1)
                {
                    return;
                }

                shouldMove = choice == 0;
            }

            if (settings.TrySetChannelsFolder(newFolder, shouldMove, out _, out string error))
            {
                RefreshSettingsValidationState();
                RefreshGeneratorPreview();
                RefreshChannelAssets();
            }
            else
            {
                EditorUtility.DisplayDialog("Invalid Folder", error, "OK");
            }
        }

        // ==================== NAVIGATION & HELPERS ====================

        private void SwitchSection(ActiveSection section)
        {
            _activeSection = section;

            SetSectionVisible(_channelsHost, section == ActiveSection.Channels);
            SetSectionVisible(_activityView, section == ActiveSection.Activity);
            SetSectionVisible(_newScriptView, section == ActiveSection.NewScript);
            SetSectionVisible(_settingsView, section == ActiveSection.Settings);

            SetNavPillActive(_tabChannelsBtn, section == ActiveSection.Channels);
            SetNavPillActive(_tabActivityBtn, section == ActiveSection.Activity);
            SetNavPillActive(_tabNewScriptBtn, section == ActiveSection.NewScript);

            if (_settingsGearBtn != null)
            {
                bool inSettings = section == ActiveSection.Settings;
                _settingsGearBtn.EnableInClassList("tew-circle-btn--active", inSettings);
                _settingsGearBtn.Q(className: "tew-icon")?.EnableInClassList("tew-icon--white", inSettings);
            }

            if (section == ActiveSection.Channels)
            {
                RebuildChannelListRows();
                RebuildSelectedChannelDetail();
            }
            else if (section == ActiveSection.Activity)
            {
                RebuildFilteredFeed();
            }
            else if (section == ActiveSection.NewScript)
            {
                RefreshGeneratorPreview();
            }
            else if (section == ActiveSection.Settings)
            {
                if (_settingsNewFolderField != null)
                {
                    _settingsNewFolderField.value = TalleyrandEventsSettings.Instance.GeneratedChannelsFolder;
                }
                RefreshSettingsValidationState();
            }
        }

        private void EmitChannelDebug(EventChannelBase channel)
        {
            if (channel == null || !Application.isPlaying)
            {
                return;
            }

            channel.RaiseDebug();
        }

        private void RefreshChannelAssets()
        {
            _allChannels.Clear();

            string[] guids = AssetDatabase.FindAssets($"t:{nameof(EventChannelBase)}");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                EventChannelBase asset = AssetDatabase.LoadAssetAtPath<EventChannelBase>(path);
                if (asset != null)
                {
                    _allChannels.Add(DescribeChannel(asset, path));
                }
            }

            _allChannels.Sort((a, b) => string.Compare(a.Asset.name, b.Asset.name, StringComparison.OrdinalIgnoreCase));

            if (_selectedChannel != null)
            {
                bool exists = false;
                for (int i = 0; i < _allChannels.Count; i++)
                {
                    if (_allChannels[i].Asset == _selectedChannel)
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                {
                    _selectedChannel = null;
                }
            }

            if (_tabChannelsCount != null)
            {
                _tabChannelsCount.text = _allChannels.Count.ToString();
            }

            ApplyChannelFiltersAndRebuildRows();
        }

        private void ApplyChannelFiltersAndRebuildRows()
        {
            _filteredChannels.Clear();

            for (int i = 0; i < _allChannels.Count; i++)
            {
                ChannelMetadata meta = _allChannels[i];
                if (meta.Asset == null)
                {
                    continue;
                }

                if (_categoryFilter == CategoryFilter.Void && !meta.IsVoid)
                {
                    continue;
                }

                if (_categoryFilter == CategoryFilter.Typed && meta.IsVoid)
                {
                    continue;
                }

                if (_filterActiveOnly && meta.Asset.ListenerCount <= 0)
                {
                    continue;
                }

                if (_filterDebugOnly && !meta.Asset.LogOnRaise)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(_channelSearch))
                {
                    bool nameMatch = meta.Asset.name.IndexOf(_channelSearch, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool typeMatch = meta.PayloadTypeLabel.IndexOf(_channelSearch, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!nameMatch && !typeMatch)
                    {
                        continue;
                    }
                }

                _filteredChannels.Add(meta);
            }

            RebuildChannelListRows();
        }

        private void UpdatePlayModeBadge()
        {
            if (_statusDot == null)
            {
                return;
            }

            bool playing = Application.isPlaying;
            _statusDot.EnableInClassList("tew-status-dot--live", playing);
            _statusLabel.EnableInClassList("tew-status-text--live", playing);
            _statusLabel.text = playing ? "Live" : "Edit";
        }

        private void UpdateRecordButtonVisual()
        {
            if (_recordToggleBtn == null)
            {
                return;
            }

            _recordToggleBtn.EnableInClassList("tew-btn--primary", _isRecordingFeed);
            VisualElement icon = _recordToggleBtn.Q(className: "tew-icon");
            icon?.EnableInClassList("tew-icon--white", _isRecordingFeed);

            Label lbl = _recordToggleBtn.Q<Label>();
            if (lbl != null)
            {
                lbl.text = _isRecordingFeed ? "Recording" : "Paused";
            }
        }

        private void SetCategoryFilter(CategoryFilter filter)
        {
            _categoryFilter = filter;
            UpdateChipVisualStates();
            ApplyChannelFiltersAndRebuildRows();
        }

        private void UpdateChipVisualStates()
        {
            _chipAll?.EnableInClassList("tew-chip--selected", _categoryFilter == CategoryFilter.All);
            _chipVoid?.EnableInClassList("tew-chip--selected", _categoryFilter == CategoryFilter.Void);
            _chipTyped?.EnableInClassList("tew-chip--selected", _categoryFilter == CategoryFilter.Typed);
            _chipActive?.EnableInClassList("tew-chip--selected", _filterActiveOnly);
            _chipDebug?.EnableInClassList("tew-chip--selected", _filterDebugOnly);
        }

        private static ChannelMetadata DescribeChannel(EventChannelBase asset, string knownPath = null)
        {
            string path = knownPath ?? AssetDatabase.GetAssetPath(asset);
            Type type = asset.GetType();

            if (asset is VoidEventChannel)
            {
                return new ChannelMetadata(asset, path, "Void", "tew-badge--void", "Void Signal", isVoid: true);
            }

            Type payloadType = ExtractPayloadGenericArgument(type);
            if (payloadType == null)
            {
                return new ChannelMetadata(asset, path, "Event", "tew-badge--custom", type.Name, isVoid: false);
            }

            if (payloadType == typeof(int))
            {
                return new ChannelMetadata(asset, path, "Int", "tew-badge--primitive", "EventChannel<int>", isVoid: false);
            }
            if (payloadType == typeof(float))
            {
                return new ChannelMetadata(asset, path, "Float", "tew-badge--primitive", "EventChannel<float>", isVoid: false);
            }
            if (payloadType == typeof(bool))
            {
                return new ChannelMetadata(asset, path, "Bool", "tew-badge--primitive", "EventChannel<bool>", isVoid: false);
            }
            if (payloadType == typeof(string))
            {
                return new ChannelMetadata(asset, path, "String", "tew-badge--primitive", "EventChannel<string>", isVoid: false);
            }
            if (payloadType == typeof(Vector2))
            {
                return new ChannelMetadata(asset, path, "Vec2", "tew-badge--primitive", "EventChannel<Vector2>", isVoid: false);
            }
            if (payloadType == typeof(Vector3))
            {
                return new ChannelMetadata(asset, path, "Vec3", "tew-badge--primitive", "EventChannel<Vector3>", isVoid: false);
            }
            if (payloadType == typeof(GameObject))
            {
                return new ChannelMetadata(asset, path, "Object", "tew-badge--primitive", "EventChannel<GameObject>", isVoid: false);
            }
            if (payloadType == typeof(Transform))
            {
                return new ChannelMetadata(asset, path, "Transform", "tew-badge--primitive", "EventChannel<Transform>", isVoid: false);
            }

            if (payloadType.IsEnum)
            {
                return new ChannelMetadata(asset, path, "Enum", "tew-badge--enum", $"EventChannel<{payloadType.Name}>", isVoid: false);
            }

            return new ChannelMetadata(asset, path, "Struct", "tew-badge--custom", $"EventChannel<{payloadType.Name}>", isVoid: false);
        }

        private static Type ExtractPayloadGenericArgument(Type channelType)
        {
            Type cursor = channelType;
            while (cursor != null && cursor != typeof(ScriptableObject))
            {
                if (cursor.IsGenericType && cursor.GetGenericTypeDefinition() == typeof(EventChannel<>))
                {
                    return cursor.GetGenericArguments()[0];
                }
                cursor = cursor.BaseType;
            }

            return null;
        }

        // ==================== UI FACTORIES ====================

        private static Button CreateNavPill(string title, bool hasCounter, out Label countLabel, Action onClick)
        {
            var btn = new Button(onClick);
            btn.AddToClassList("tew-nav-pill");

            var lbl = new Label(title);
            lbl.AddToClassList("tew-nav-label");
            btn.Add(lbl);

            if (hasCounter)
            {
                countLabel = new Label("0");
                countLabel.AddToClassList("tew-nav-count");
                btn.Add(countLabel);
            }
            else
            {
                countLabel = null;
            }

            return btn;
        }

        private static void SetNavPillActive(Button tab, bool active)
        {
            if (tab == null)
            {
                return;
            }

            tab.EnableInClassList("tew-nav-pill--active", active);
            tab.Q<Label>(className: "tew-nav-label")?.EnableInClassList("tew-nav-label--active", active);
            tab.Q<Label>(className: "tew-nav-count")?.EnableInClassList("tew-nav-count--active", active);
        }

        private static void SetSectionVisible(VisualElement section, bool visible)
        {
            if (section != null)
            {
                section.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private Button CreateCircleIconButton(string iconName, string tooltipText, Action onClick)
        {
            var btn = new Button(onClick) { tooltip = tooltipText };
            btn.AddToClassList("tew-circle-btn");
            btn.Add(CreateIcon(iconName));
            return btn;
        }

        private Button CreateActionButton(string iconName, string text, bool isPrimary, Action onClick)
        {
            var btn = new Button(onClick);
            btn.AddToClassList("tew-btn");
            if (isPrimary)
            {
                btn.AddToClassList("tew-btn--primary");
            }

            VisualElement icon = CreateIcon(iconName, isPrimary ? "tew-icon--white" : null);
            icon.style.marginRight = 5f;
            btn.Add(icon);
            btn.Add(new Label(text));
            return btn;
        }

        private static Button CreateChip(string text, Action onClick)
        {
            var chip = new Button(onClick) { text = text };
            chip.AddToClassList("tew-chip");
            return chip;
        }

        private static Label CreateClassedLabel(string text, string ussClass)
        {
            var label = new Label(text);
            label.AddToClassList(ussClass);
            return label;
        }

        private VisualElement CreateIcon(string iconName, string extraClass = null)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList("tew-icon");
            if (!string.IsNullOrEmpty(extraClass))
            {
                el.AddToClassList(extraClass);
            }

            VectorImage img = LoadIcon(iconName);
            if (img != null)
            {
                el.style.backgroundImage = new StyleBackground(img);
            }

            return el;
        }

        private void ResolveEditorBaseFolder()
        {
            MonoScript script = MonoScript.FromScriptableObject(this);
            if (script != null)
            {
                string path = AssetDatabase.GetAssetPath(script);
                if (!string.IsNullOrEmpty(path))
                {
                    _editorBaseFolder = Path.GetDirectoryName(path)?.Replace('\\', '/');
                }
            }

            if (string.IsNullOrEmpty(_editorBaseFolder))
            {
                _editorBaseFolder = "Packages/com.talleyrand.toolkit/Events/Editor";
            }
        }

        private StyleSheet LoadStyleSheet()
        {
            return AssetDatabase.LoadAssetAtPath<StyleSheet>($"{_editorBaseFolder}/UI/EventChannelWindow.uss");
        }

        private VectorImage LoadIcon(string iconName)
        {
            if (_iconCache.TryGetValue(iconName, out VectorImage cached) && cached != null)
            {
                return cached;
            }

            string svgPath = $"{_editorBaseFolder}/UI/Icons/{iconName}.svg";
            EnsureSvgPreservesViewport(svgPath);

            VectorImage loaded = AssetDatabase.LoadAssetAtPath<VectorImage>(svgPath);
            if (loaded != null)
            {
                _iconCache[iconName] = loaded;
            }

            return loaded;
        }

        private static void EnsureSvgPreservesViewport(string svgPath)
        {
            AssetImporter importer = AssetImporter.GetAtPath(svgPath);
            if (importer == null)
            {
                return;
            }

            using var serialized = new SerializedObject(importer);
            SerializedProperty prop = serialized.FindProperty("m_ViewportOptions");
            if (prop != null && prop.intValue != 1)
            {
                prop.intValue = 1;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                importer.SaveAndReimport();
            }
        }
    }
}
