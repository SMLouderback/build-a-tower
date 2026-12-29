using System;
using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    public enum BuildMenuTool
    {
        Select,
        Lobby,
        SkyLobby,
        Scaffold,
        Bulldoze
    }

    /// <summary>
    /// Progressive IMGUI HUD: core strip + accordion sections + pictorial 2-column build menu.
    /// Keep the Game tab Scale at 1x (or Scale to Fit). Zoom &gt; 1x crops the HUD.
    /// </summary>
    public sealed class TowerHudController : MonoBehaviour
    {
        [SerializeField] BuildController build;
        [SerializeField] TowerSimulation simulation;
        [SerializeField] StarCelebrationController celebration;
        [SerializeField] List<RoomTypeSO> placeableRooms = new();
        [SerializeField] RoomTypeSO stairsRoom;
        [SerializeField] RoomTypeSO elevatorRoom;
        [SerializeField] RoomTypeSO expressElevatorRoom;
        [SerializeField] RoomTypeSO serviceElevatorRoom;

        public IEnumerable<RoomTypeSO> EnumerateKnownRoomTypes()
        {
            if (placeableRooms != null)
            {
                foreach (var room in placeableRooms)
                    yield return room;
            }

            yield return stairsRoom;
            yield return elevatorRoom;
            yield return expressElevatorRoom;
            yield return serviceElevatorRoom;
        }

        [SerializeField] float edgeGapPixels = 12f;

        public const float MenuIconSize = 44f;
        public const float MenuIconGap = 4f;
        public const int MenuStripColumns = 2;

        const float IconSize = MenuIconSize;
        const float IconGap = MenuIconGap;
        const int BuildToolIconCount = 5;
        const float SubgroupRoomSpacerHeight = 22f;

        /// <summary>Legacy single-variant Office / Hotel / Condo replaced by luxury catalog.</summary>
        static readonly HashSet<string> LegacyMenuRoomIds = new(StringComparer.Ordinal)
        {
            "office",
            "hotel",
            "hotel_single",
            "condo",
        };

        static bool IsLegacyMenuRoom(RoomTypeSO room) =>
            room != null && LegacyMenuRoomIds.Contains(room.id);

        public static string MenuIconIdForFamily(BuildFamily family) => family switch
        {
            BuildFamily.Office => "family_office",
            BuildFamily.Hotel => "family_hotel",
            BuildFamily.Condo => "family_condo",
            BuildFamily.Shops => "family_shops",
            BuildFamily.Leisure => "family_leisure",
            BuildFamily.Utility => "family_utility",
            BuildFamily.Transit => "family_transit",
            _ => null
        };

        public static string MenuIconIdForSubgroup(BuildSubgroup subgroup) => subgroup switch
        {
            BuildSubgroup.Food => "subgroup_food",
            BuildSubgroup.Retail => "subgroup_retail",
            BuildSubgroup.HealthSanitation => "subgroup_health",
            BuildSubgroup.Power => "subgroup_power",
            BuildSubgroup.Water => "subgroup_water",
            BuildSubgroup.BusinessSupport => "subgroup_business",
            BuildSubgroup.Services => "subgroup_services",
            BuildSubgroup.Amenities => "subgroup_amenities",
            BuildSubgroup.Venues => "subgroup_venues",
            BuildSubgroup.Atrium => "subgroup_atrium",
            _ => null
        };

        public static string MenuIconIdForRoom(RoomTypeSO room)
        {
            if (room == null || string.IsNullOrEmpty(room.id))
                return string.Empty;
            if (room.id == "metro_station")
                return "transit_metro";
            return room.id;
        }

        public static string MenuIconIdForTool(BuildMenuTool tool) => tool switch
        {
            BuildMenuTool.Select => "tool_select",
            BuildMenuTool.Lobby => "tool_lobby",
            BuildMenuTool.SkyLobby => "tool_sky_lobby",
            BuildMenuTool.Scaffold => "tool_scaffold",
            BuildMenuTool.Bulldoze => "tool_bulldoze",
            _ => null
        };

        public static Rect MenuStripIconRect(float cx, float cy, int index) =>
            IconRect(cx, cy, index, MenuStripColumns);

        const string BuildDockPrefsKey = "bat.buildDock";
        const string TutorialCoachPrefsKey = "bat.tutorialCoach";
        const float TutorialCoachGripHeight = 22f;
        const string BuildInfoPrefsKey = "bat.buildInfo";
        const float BuildDockGripHeight = 24f;
        const float BuildPanelPad = 8f;
        const float BuildPopoutGap = 4f;

        Rect _panelRect;
        Rect _dockRect;
        Rect _infoRect;
        Rect _popoutRect;
        Rect _topBarRect;
        Rect _statusBarRect;
        Rect _saveMoneyChipRect;
        Rect _goalsDropdownRect;
        Rect _infoDropdownRect;
        Rect _mapsDropdownRect;
        Rect _researchDropdownRect;
        Rect _rewardBookDropdownRect;
        Rect _mapsGraphRect;
        Rect _mapsLegendRect;
        readonly List<RoomTypeSO> _roomButtons = new();
        List<BuildCatalogFamily> _catalog = new();
        List<BuildCatalogFamily> _visibleCatalog = new();
        int _visibleCatalogStars = int.MinValue;

        enum TopInfoPanel
        {
            None,
            Shops,
            Elev,
            Tower
        }

        TopInfoPanel _infoPanel;
        bool _goalsOpen;
        bool _mapsOpen;
        bool _researchOpen;
        bool _operationsOpen;
        Rect _operationsDropdownRect;
        Rect _operationsButtonRect;
        Rect _roomBubbleRect;
        readonly RoomBubbleDragState _roomBubbleDrag = new();
        int _roomBubbleHotId;
        bool _rewardBookOpen;
        BuildFamily? _expandedFamily;
        BuildSubgroup? _expandedShopSubgroup;
        bool _buildLayoutInitialized;
        bool _dockDragging;
        bool _infoDragging;
        Vector2 _dockDragOffset;
        Vector2 _infoDragOffset;
        string _bulkOpsStatus;
        float _bulkOpsStatusUntil;
        const float BulkOpsStatusSeconds = 5f;
        Vector2 _infoScroll;
        float _lastBuildInfoTopY = 64f;
        TowerMapController _mapController;

        // Maps Graph metric toggles (shared chart).
        bool _graphShowClimate = true;
        bool _graphShowSpend;
        bool _graphShowVacancy;
        bool _graphShowPopulation = true;
        bool _graphShowIncome = true;
        bool _graphShowLosses = true;
        bool _graphShowSavings = true;
        bool _graphShowStars = true;

        ResearchBranch _researchPickBranch = ResearchBranch.Marketing;
        int _researchPickLevel = 1;
        RewardBookTab _rewardBookTab = RewardBookTab.Ready;
        readonly RewardTutorialGate _rewardTutorialGate = new();
        readonly TrophyRoomGalleryModal _trophyGalleryModal = new();

        Texture2D _whiteTex;
        string _hoverTooltip;
        readonly TowerNewsHud _newsHud = new();

        // Last-drawn build-control rects for tutorial pulse (cleared each OnGUI).
        Rect _tutorialLobbyToolRect;
        Rect _tutorialLivingOfficeRect;
        Rect _tutorialLivingHotelRect;
        Rect _tutorialLivingCondoRect;
        Rect _tutorialTransitFamilyRect;
        Rect _tutorialStairsToolRect;
        Rect _tutorialElevatorToolRect;
        bool _tutorialHasLobbyTool;
        bool _tutorialHasLivingOffice;
        bool _tutorialHasLivingHotel;
        bool _tutorialHasLivingCondo;
        bool _tutorialHasTransitFamily;
        bool _tutorialHasStairsTool;
        bool _tutorialHasElevatorTool;
        /// <summary>0 = intro pose, 1 = docked near tools (after Continue).</summary>
        float _tutorialCardDockBlend;
        TutorialStep _tutorialCardStepSeen = TutorialStep.Inactive;
        Rect _tutorialCoachRect;
        Rect _tutorialWorldHintRect;
        bool _tutorialCoachPinned;
        bool _tutorialDragging;
        Vector2 _tutorialDragOffset;

        enum PauseUiState
        {
            Playing,
            Paused,
            Options,
            Account,
            Feedback,
            Load,
            ConfirmQuit
        }

        const string TowerSceneName = "TowerSandbox";
        const string FeedbackFacebookUrl = "https://www.facebook.com/EScapeMProd";

        PauseUiState _pauseUi = PauseUiState.Playing;
        float _speedBeforePause = 1f;
        bool _clockPausedBeforeMenu;
        PauseSaveService _pauseSave;
        LocalSaveRepository _localSaves;
        bool _gridDirtyBound;
        string _pauseSaveMessage;
        string _pauseLoadMessage;
        string _pauseAccountMessage;
        string _pauseFeedbackNote;
        string _pauseFeedbackName;
        string _pauseFeedbackEmail;
        string _pauseFeedbackStatus;
        Vector2 _pauseLoadScroll;
        LocalSaveMenuPresenter _pauseLoadPresenter;
        IReadOnlyList<LocalSaveSummary> _pauseLoadSummaries;
        IReadOnlyList<CloudSlotSummary> _pauseCloudSlots = Array.Empty<CloudSlotSummary>();
        ICloudSlotSource _cloudSlots;
        Func<SyncStatus> _syncStatusProvider;
        Action _loadTowerSceneOverride;
        PlaytestFeedbackClient _feedbackClient;

        public Rect PanelScreenRect => _panelRect;
        public Rect TopBarScreenRect => _topBarRect;

        /// <summary>True when the Esc pause / quit confirm overlay is open.</summary>
        public bool IsEscPauseOpen => _pauseUi != PauseUiState.Playing;

        public bool IsLocalSaveDirty => PauseSaveOrNull?.IsDirty ?? true;

        public string LeaveTowerConfirmMessage =>
            PauseSaveOrNull?.QuitWarning ?? PauseSaveService.DirtyQuitWarning;

        public void ConfigureLocalSave(PauseSaveService pauseSave)
        {
            _pauseSave = pauseSave ?? throw new ArgumentNullException(nameof(pauseSave));
            _pauseSave.SyncFromSession();
            SubscribeGridDirty();
        }

        public void ConfigurePauseLoad(
            LocalSaveMenuPresenter presenter,
            LocalSaveRepository repository = null,
            Action loadTowerScene = null)
        {
            _pauseLoadPresenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
            if (_cloudSlots != null)
                _pauseLoadPresenter.ConfigureCloudSlots(_cloudSlots);
            if (repository != null)
                _localSaves = repository;
            if (loadTowerScene != null)
                _loadTowerSceneOverride = loadTowerScene;
        }

        public void ConfigureCloudSlots(ICloudSlotSource cloudSlots)
        {
            _cloudSlots = cloudSlots;
            if (_pauseLoadPresenter != null)
                _pauseLoadPresenter.ConfigureCloudSlots(cloudSlots);
        }

        public void ConfigureSyncStatus(Func<SyncStatus> syncStatusProvider)
        {
            _syncStatusProvider = syncStatusProvider;
        }

        public void ConfigureFeedback(PlaytestFeedbackClient feedbackClient)
        {
            _feedbackClient = feedbackClient;
        }

        public IReadOnlyList<CloudSlotSummary> PauseCloudSlots => _pauseCloudSlots;
        public string PauseFeedbackStatusText => _pauseFeedbackStatus;

        public async System.Threading.Tasks.Task<IReadOnlyList<CloudSlotSummary>> RefreshPauseCloudSlots()
        {
            EnsurePauseLoadPresenter();
            _pauseCloudSlots = await _pauseLoadPresenter.RefreshCloudSlots();
            return _pauseCloudSlots;
        }

        public string SaveFromPause()
        {
            var service = EnsurePauseSave();
            if (service == null)
            {
                GameSession.MarkSaveDirty();
                _pauseSaveMessage = "The tower is not ready to save.";
                return _pauseSaveMessage;
            }

            _pauseSaveMessage = service.Save();
            return _pauseSaveMessage;
        }

        public void BindPauseSave(SaveCoordinator coordinator, LocalSaveRepository repository = null)
        {
            if (repository != null)
                _localSaves = repository;
            ConfigureLocalSave(new PauseSaveService(coordinator));
        }

        public bool TryLoadPausedTower(string saveId, out string errorMessage)
        {
            EnsurePauseLoadPresenter();
            return _pauseLoadPresenter.TryPrepareLoad(saveId, out errorMessage);
        }

        public string SavePausedTower() => SaveFromPause();

        public bool IsLatestLocalSaveComplete => !IsLocalSaveDirty;

        public string PauseQuitWarningText => LeaveTowerConfirmMessage;

        public bool HasRestoreFallbackNotice => GameSession.HasRestoreFallbackNotice;

        public string RestoreFallbackNoticeText => GameSession.RestoreFallbackNotice;

        public void OpenPauseFeedbackForTests() => OpenPauseFeedback();

        public void SetPauseFeedbackDraftForTests(string note, string name = null, string email = null)
        {
            _pauseFeedbackNote = note;
            _pauseFeedbackName = name;
            _pauseFeedbackEmail = email;
        }

        public void DismissRestoreFallbackNotice()
        {
            GameSession.ConsumeRestoreFallbackNotice();
        }

        /// <summary>When true, world build input should be ignored.</summary>
        public bool BlocksWorldInput
        {
            get
            {
                var celeb = ResolveCelebration();
                return TrophyRoomGalleryModal.ComposeBlocksWorld(
                    IsEscPauseOpen,
                    GameSession.HasRestoreFallbackNotice,
                    _rewardTutorialGate.IsModalOpen,
                    _trophyGalleryModal.BlocksWorld,
                    celeb != null && celeb.IsActive);
            }
        }

        /// <summary>Wired by <see cref="TowerSimulation"/> when it creates the controller at runtime.</summary>
        public void BindCelebration(StarCelebrationController controller)
        {
            if (controller != null)
                celebration = controller;
        }

        /// <summary>Guided coach owned by simulation; Task 5 draws from this.</summary>
        public TutorialDirector TutorialDirector =>
            simulation != null ? simulation.TutorialDirector : null;

        public void OpenTrophyGallery() => _trophyGalleryModal.Open();

        /// <summary>True when the GUI point (IMGUI / flipped Y) is over the top bar, info/goals/maps dropdown, graph, side panel, or an open trophy gallery.</summary>
        public bool ContainsGuiPoint(Vector2 guiPoint) =>
            _roomBubbleDrag.IsPressed ||
            _trophyGalleryModal.BlocksWorld ||
            GameSession.HasRestoreFallbackNotice ||
            _topBarRect.Contains(guiPoint) ||
            _statusBarRect.Contains(guiPoint) ||
            _dockRect.Contains(guiPoint) ||
            (build?.SelectedRoom == null && _infoRect.Contains(guiPoint)) ||
            (_expandedFamily.HasValue && _popoutRect.Contains(guiPoint)) ||
            (_goalsOpen && _goalsDropdownRect.Contains(guiPoint)) ||
            (_infoPanel != TopInfoPanel.None && _infoDropdownRect.Contains(guiPoint)) ||
            (_mapsOpen && _mapsDropdownRect.Contains(guiPoint)) ||
            (_operationsOpen && _operationsDropdownRect.Contains(guiPoint)) ||
            (_researchOpen && _researchDropdownRect.Contains(guiPoint)) ||
            (_rewardBookOpen && _rewardBookDropdownRect.Contains(guiPoint)) ||
            (_mapsGraphRect.width > 0f && _mapsGraphRect.Contains(guiPoint)) ||
            (_mapsLegendRect.width > 0f && _mapsLegendRect.Contains(guiPoint)) ||
            TutorialChromeContains(guiPoint) ||
            _newsHud.ContainsGuiPoint(guiPoint) ||
            (_roomBubbleRect.width > 0f && _roomBubbleRect.Contains(guiPoint));

        /// <summary>
        /// Coach card and world hint sit over the tower. Clicks there must not
        /// deselect a room or start a one-cell lobby drag.
        /// </summary>
        bool TutorialChromeContains(Vector2 guiPoint)
        {
            var director = TutorialDirector;
            if (director == null || !director.IsActive)
                return false;
            return (_tutorialCoachRect.width > 0f && _tutorialCoachRect.Contains(guiPoint))
                || (_tutorialWorldHintRect.width > 0f && _tutorialWorldHintRect.Contains(guiPoint));
        }

        void Awake()
        {
            // Domain-reload off can keep stale keyed icons; always rebuild on play.
            MenuIconArt.ResetCache();
            SeasonHudArt.ResetCache();
            TrophyRoomDisplay.ResetChipCache();
            if (simulation == null && build != null)
                simulation = build.GetComponent<TowerSimulation>();
            ResolveCelebration();
            EnsureElevatorAndCatalog();
            GameSession.EnsureDefault();
            SubscribeGridDirty();
            SubscribeTrophyUpgradeFx();
        }

        void OnEnable()
        {
            SubscribeGridDirty();
            SubscribeTrophyUpgradeFx();
            _buildLayoutInitialized = false;
        }

        void OnDisable()
        {
            if (build != null && _gridDirtyBound)
            {
                build.GridChanged -= OnGridChangedForSave;
                _gridDirtyBound = false;
            }

            UnsubscribeTrophyUpgradeFx();
            _dockDragging = false;
            _infoDragging = false;
        }

        bool _trophyUpgradeFxBound;

        void SubscribeTrophyUpgradeFx()
        {
            if (_trophyUpgradeFxBound || simulation?.Rewards == null)
                return;
            simulation.Rewards.OnTrophyUpgraded += OnTrophyUpgraded;
            _trophyUpgradeFxBound = true;
        }

        void UnsubscribeTrophyUpgradeFx()
        {
            if (!_trophyUpgradeFxBound || simulation?.Rewards == null)
                return;
            simulation.Rewards.OnTrophyUpgraded -= OnTrophyUpgraded;
            _trophyUpgradeFxBound = false;
        }

        void OnTrophyUpgraded(ChallengeSubject subject, TrophyMetal metal)
        {
            var grid = build?.Grid;
            var trophyCase = simulation?.Rewards?.TrophyCase;
            if (grid != null && trophyCase != null)
                TrophyRoomDisplay.SyncView(grid, trophyCase);
            TrophyRoomBurstFx.HandleTrophyUpgrade(grid, Camera.main, subject, metal);
        }

        public void ResetBuildMenuLayout()
        {
            HudFloatingPanel.ClearRect(BuildDockPrefsKey);
            HudFloatingPanel.ClearRect(BuildInfoPrefsKey);
            RestoreDefaultBuildMenuLayout();
            _expandedFamily = null;
            _expandedShopSubgroup = null;
        }

        void EnsureBuildMenuLayout(float infoTopY)
        {
            _lastBuildInfoTopY = infoTopY;
            if (_buildLayoutInitialized)
                return;

            _dockRect = HudFloatingPanel.TryLoadRect(BuildDockPrefsKey, out var dock)
                ? HudFloatingPanel.SoftClamp(dock, Screen.width, Screen.height)
                : DefaultDockRect();
            _infoRect = HudFloatingPanel.TryLoadRect(BuildInfoPrefsKey, out var info)
                ? HudFloatingPanel.SoftClamp(info, Screen.width, Screen.height)
                : DefaultInfoRect();
            _panelRect = _dockRect;
            _buildLayoutInitialized = true;
        }

        void RestoreDefaultBuildMenuLayout()
        {
            _dockRect = DefaultDockRect();
            _infoRect = DefaultInfoRect();
            _popoutRect = Rect.zero;
            _panelRect = _dockRect;
            _buildLayoutInitialized = true;
        }

        Rect DefaultDockRect() =>
            BuildMenuLayoutDefaults.DefaultDock(
                Screen.width,
                Screen.height,
                BuildToolIconCount,
                VisibleCatalog.Count,
                edgeGapPixels);

        void FitDockHeightToContent()
        {
            var showStatus = !string.IsNullOrEmpty(_bulkOpsStatus) &&
                             Time.realtimeSinceStartup <= _bulkOpsStatusUntil;
            var needed = BuildMenuLayoutDefaults.DockContentHeight(BuildToolIconCount, VisibleCatalog.Count)
                         + TowerBulkOpsHudLayout.ExtraDockHeight(showStatus);
            if (_dockRect.height + 0.5f >= needed)
                return;
            _dockRect.height = needed;
            _dockRect = HudFloatingPanel.SoftClamp(_dockRect, Screen.width, Screen.height);
            _panelRect = _dockRect;
        }

        Rect DefaultInfoRect() =>
            BuildMenuLayoutDefaults.DefaultInfo(
                Screen.width,
                Screen.height,
                _lastBuildInfoTopY,
                edgeGapPixels);

        void SubscribeGridDirty()
        {
            if (_gridDirtyBound || build == null) return;
            build.GridChanged += OnGridChangedForSave;
            _gridDirtyBound = true;
        }

        void OnGridChangedForSave()
        {
            if (GameSession.PendingLoad != null) return;
            GameSession.MarkSaveDirty();
            EnsurePauseSave()?.MarkDirty();
        }

        PauseSaveService PauseSaveOrNull => _pauseSave;

        PauseSaveService EnsurePauseSave()
        {
            if (_pauseSave != null)
            {
                SubscribeGridDirty();
                return _pauseSave;
            }

            if (build == null || simulation == null)
                return null;

            _pauseSave = new PauseSaveService(
                new SaveCoordinator(_localSaves ??= LocalSaveRepository.CreateDefault(), build, simulation));
            SubscribeGridDirty();
            return _pauseSave;
        }

        void EnsurePauseLoadPresenter()
        {
            if (_pauseLoadPresenter != null) return;
            var repository = _localSaves ?? LocalSaveRepository.CreateDefault();
            _localSaves = repository;
            _pauseLoadPresenter = new LocalSaveMenuPresenter(
                repository,
                new SaveCoordinator(repository),
                _loadTowerSceneOverride
                ?? (() => UnityEngine.SceneManagement.SceneManager.LoadScene(TowerSceneName)),
                TimeZoneInfo.Local);
            if (_cloudSlots != null)
                _pauseLoadPresenter.ConfigureCloudSlots(_cloudSlots);
        }

        void Update()
        {
            if (_roomBubbleDrag.IsPressed && !Input.GetMouseButton(0) && !Input.GetMouseButtonUp(0))
                _roomBubbleDrag.Release();
            if (build == null) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_classTierDock != null && _classTierDock.Visible)
                {
                    _classTierDock.Visible = false;
                    return;
                }

                // Gallery closes on Esc even under celebration / reward-tutorial overlays.
                if (_trophyGalleryModal.HandleEsc())
                    return;

                // Continue-only while celebration modal is showing; still allow Esc to close a
                // pre-existing pause menu when celebrations are only queued and waiting.
                var celeb = ResolveCelebration();
                if (celeb != null && celeb.IsModalOpen)
                    return;
                if (_rewardTutorialGate.IsModalOpen)
                    return;

                HandlePauseEscape();
                return;
            }

            HandleLiveHotkeys();
        }

        void HandleLiveHotkeys()
        {
            if (_pauseUi != PauseUiState.Playing) return;
            if (GUIUtility.keyboardControl != 0) return;
            if (_trophyGalleryModal.IsOpen) return;
            if (_rewardTutorialGate.IsModalOpen) return;
            if (ResolveCelebration()?.IsModalOpen == true) return;

            var shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            var keys = new[]
            {
                KeyCode.Space, KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5,
                KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3, KeyCode.Keypad4, KeyCode.Keypad5,
                KeyCode.Alpha0, KeyCode.Keypad0, KeyCode.V, KeyCode.X, KeyCode.Delete, KeyCode.M, KeyCode.T
            };
            for (var i = 0; i < keys.Length; i++)
            {
                if (!Input.GetKeyDown(keys[i])) continue;
                ExecuteHotkey(TowerHotkeys.Resolve(keys[i], shift));
                return;
            }
        }

        void ExecuteHotkey(TowerHotkeyAction action)
        {
            switch (action)
            {
                case TowerHotkeyAction.TogglePause:
                    if (simulation?.Clock == null) return;
                    if (simulation.Clock.Paused)
                        simulation.SetSpeedPreset(Mathf.Max(1f, simulation.Clock.MinutesPerRealSecond), paused: false);
                    else
                        simulation.SetSpeedPreset(simulation.Clock.MinutesPerRealSecond, paused: true);
                    break;
                case TowerHotkeyAction.Speed1:
                case TowerHotkeyAction.Speed2:
                case TowerHotkeyAction.Speed3:
                case TowerHotkeyAction.Speed4:
                case TowerHotkeyAction.Speed5:
                    simulation?.SetSpeedPreset(TowerHotkeys.SpeedForAction(action), paused: false);
                    break;
                case TowerHotkeyAction.SelectTool:
                    build.SetTool(BuildTool.Select);
                    break;
                case TowerHotkeyAction.DemolishTool:
                    build.SetTool(BuildTool.Bulldoze);
                    break;
                case TowerHotkeyAction.CycleMapLens:
                {
                    var maps = FindAnyObjectByType<TowerMapController>();
                    if (maps != null)
                        maps.SetMode(TowerHotkeys.NextMapMode(maps.Mode));
                    break;
                }
                case TowerHotkeyAction.ClearMapLens:
                {
                    var maps = FindAnyObjectByType<TowerMapController>();
                    if (maps != null)
                        maps.SetMode(TowerMapMode.Off);
                    break;
                }
                case TowerHotkeyAction.ToggleTierDock:
                    ToggleClassTierDock();
                    break;
            }
        }

        void HandlePauseEscape()
        {
            if (_pauseUi == PauseUiState.ConfirmQuit
                || _pauseUi == PauseUiState.Options
                || _pauseUi == PauseUiState.Load
                || _pauseUi == PauseUiState.Account
                || _pauseUi == PauseUiState.Feedback)
            {
                _pauseLoadMessage = null;
                _pauseAccountMessage = null;
                _pauseUi = PauseUiState.Paused;
                return;
            }

            if (_pauseUi == PauseUiState.Paused)
            {
                ResumeFromPause();
                return;
            }

            EnterPause();
        }

        void EnsureElevatorAndCatalog()
        {
            if (stairsRoom == null)
                stairsRoom = Resources.Load<RoomTypeSO>("Rooms/Stairs");
            if (elevatorRoom == null)
                elevatorRoom = Resources.Load<RoomTypeSO>("Rooms/ElevatorNormal");
            if (expressElevatorRoom == null)
                expressElevatorRoom = Resources.Load<RoomTypeSO>("Rooms/ElevatorExpress");
            if (serviceElevatorRoom == null)
                serviceElevatorRoom = Resources.Load<RoomTypeSO>("Rooms/ElevatorService");
            expressElevatorRoom ??= RoomTypeSO.CreateRuntimeElevator(
                "elevator_express", "Express Elevator", ElevatorShaftKind.Express, requiredStars: 3, buildCost: 12000);
            serviceElevatorRoom ??= RoomTypeSO.CreateRuntimeElevator(
                "elevator_service", "Service Elevator", ElevatorShaftKind.Service, requiredStars: 4, buildCost: 9000);
            if (serviceElevatorRoom != null)
                serviceElevatorRoom.allowBasement = true;

            _roomButtons.Clear();
            CollectMenuRoomButtons(
                _roomButtons,
                placeableRooms,
                stairsRoom,
                elevatorRoom,
                expressElevatorRoom,
                serviceElevatorRoom);
            _catalog = BuildCatalog.Group(_roomButtons);
            _visibleCatalogStars = int.MinValue;
        }

        List<BuildCatalogFamily> VisibleCatalog =>
            _visibleCatalogStars == int.MinValue ? _catalog : _visibleCatalog;

        void RefreshVisibleCatalog(int currentStars)
        {
            if (_visibleCatalogStars == currentStars)
                return;

            _visibleCatalog = BuildMenuReveal.Filter(_catalog, currentStars);
            _visibleCatalogStars = currentStars;
            PruneExpandedBuildSelection();
        }

        void PruneExpandedBuildSelection()
        {
            if (!_expandedFamily.HasValue)
                return;

            BuildCatalogFamily active = null;
            foreach (var family in VisibleCatalog)
            {
                if (family.Family == _expandedFamily)
                {
                    active = family;
                    break;
                }
            }

            if (active == null)
            {
                _expandedFamily = null;
                _expandedShopSubgroup = null;
                return;
            }

            if (!FamilyUsesSubgroups(active.Family))
                return;

            _expandedShopSubgroup = ResolveBuildMenuSubgroup(active, _expandedShopSubgroup);
        }

        /// <summary>Builds the HUD menu catalog the same way as <see cref="EnsureElevatorAndCatalog"/>.</summary>
        public static List<BuildCatalogFamily> BuildMenuCatalogForTests(IEnumerable<RoomTypeSO> scenePlaceableRooms)
        {
            var stairs = Resources.Load<RoomTypeSO>("Rooms/Stairs");
            var elevator = Resources.Load<RoomTypeSO>("Rooms/ElevatorNormal");
            var express = Resources.Load<RoomTypeSO>("Rooms/ElevatorExpress") ?? RoomTypeSO.CreateRuntimeElevator(
                "elevator_express", "Express Elevator", ElevatorShaftKind.Express, requiredStars: 3, buildCost: 12000);
            var service = Resources.Load<RoomTypeSO>("Rooms/ElevatorService") ?? RoomTypeSO.CreateRuntimeElevator(
                "elevator_service", "Service Elevator", ElevatorShaftKind.Service, requiredStars: 4, buildCost: 9000);
            var buttons = new List<RoomTypeSO>();
            CollectMenuRoomButtons(buttons, scenePlaceableRooms, stairs, elevator, express, service);
            return BuildCatalog.Group(buttons);
        }

        /// <summary>
        /// Keeps a folder only when it belongs to the open family. A leftover folder
        /// from another family (Leisure Amenities, Utility Power) falls back to the
        /// first remaining subgroup so Shops still shows Food rooms.
        /// </summary>
        public static BuildSubgroup? ResolveBuildMenuSubgroup(
            BuildCatalogFamily family,
            BuildSubgroup? expanded)
        {
            if (family?.Subgroups == null || family.Subgroups.Count == 0)
                return null;

            if (expanded.HasValue)
            {
                foreach (var subgroup in family.Subgroups)
                {
                    if (subgroup != null && subgroup.Subgroup == expanded)
                        return expanded;
                }
            }

            return family.Subgroups[0].Subgroup;
        }

        static void CollectMenuRoomButtons(
            List<RoomTypeSO> buttons,
            IEnumerable<RoomTypeSO> scenePlaceableRooms,
            RoomTypeSO stairs,
            RoomTypeSO elevator,
            RoomTypeSO expressElevator,
            RoomTypeSO serviceElevator)
        {
            foreach (var room in scenePlaceableRooms)
            {
                if (IsLegacyMenuRoom(room)) continue;
                TryAddRoomButton(buttons, room);
            }

            if (stairs != null && !buttons.Contains(stairs))
            {
                buttons.RemoveAll(r => r != null && r.id == "stairs");
                buttons.Add(stairs);
            }

            if (elevator != null && !buttons.Contains(elevator))
            {
                buttons.RemoveAll(r => r != null && r.id == "elevator_normal");
                buttons.Add(elevator);
            }

            if (expressElevator != null && !buttons.Contains(expressElevator))
            {
                buttons.RemoveAll(r => r != null && r.id == "elevator_express");
                buttons.Add(expressElevator);
            }

            if (serviceElevator != null && !buttons.Contains(serviceElevator))
            {
                buttons.RemoveAll(r => r != null && r.id == "elevator_service");
                buttons.Add(serviceElevator);
            }

            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/CondoStudio"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/CondoAlcove"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/CondoBase"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/CondoMidStandard"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/CondoMidLoft"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/CondoMidFamily"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/CondoUpperStandard"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/CondoUpperCorner"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/CondoUpperPenthouse"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/HotelBase"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/HotelAccessible"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/HotelMidStandard"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/HotelMidExtended"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/HotelStudio"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/HotelJuniorSuite"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/HotelUpperStandard"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/HotelUpperKing"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/HotelUpperSuite"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/OfficeMicro"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/OfficeStudio"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/OfficeBase"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/OfficeMidStandard"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/OfficeMidClinic"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/OfficeMidTeam"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/OfficeUpperStandard"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/OfficeUpperCorner"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/OfficeUpperFloor"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ShopFastFood"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ShopRestaurant"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ShopRetail"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ShopFineDining"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ShopTacoCounter"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ShopChickenShack"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ShopMexicanRestaurant"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ShopGagGifts"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ShopShoeStore"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ShopDepartmentStore"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureGym"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureSpa"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisurePool"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureBowling"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureTheater"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureCasino"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureNightclub"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureChapel"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureCathedral"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureAtriumBase"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureAtriumMid"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureAtriumCap"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureArcade"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureRecRoom"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureObservation"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureSkyLounge"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/Housekeeping"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ServicePublicRestroom"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ServiceOfficeRestroom"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ServiceTrash"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ServiceClinic"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ServiceDaycare"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ServiceMedicalCenter"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/Maintenance"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ServiceMail"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ServiceRecycling"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ServiceLoadingDock"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ServicePower"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ServicePump"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ServiceTreatment"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/SecurityPost"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ServiceFireStation"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ResearchLab"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/Conference"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/EventHall"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/TrophyRoom"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ParkingUnderground"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/MetroStation"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/Valet"));
            TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/ParkingRamp"));
        }

        static void TryAddRoomButton(List<RoomTypeSO> buttons, RoomTypeSO room)
        {
            if (room != null && !room.isLobby && !IsLegacyMenuRoom(room) && !buttons.Contains(room))
                buttons.Add(room);
        }

        void AddRoomButton(RoomTypeSO room) => TryAddRoomButton(_roomButtons, room);

        void OnGUI()
        {
            if (build == null) return;
            if (_roomButtons.Count == 0 || _catalog.Count == 0)
                EnsureElevatorAndCatalog();

            if (simulation == null)
                simulation = build.GetComponent<TowerSimulation>() ?? FindAnyObjectByType<TowerSimulation>();

            _hoverTooltip = null;
            ClearTutorialHighlightRects();

            var gap = edgeGapPixels;
            const float row = 20f;
            const float btnH = 22f;

            var label = new GUIStyle(GUI.skin.label)
            {
                wordWrap = true,
                fontSize = 12
            };
            var title = new GUIStyle(label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 14
            };
            title.normal.textColor = new Color(1f, 0.86f, 0.47f);
            label.normal.textColor = Color.white;

            // First pass consumes clicks before dock/info controls; the pass at the
            // end of OnGUI paints the same panel on top.
            DrawTrophyGalleryModal(title, label);

            // Ahead of every other HUD control: stable drag ID, and first claim on popup input.
            var shieldedType = HandleRoomBubbleInput();

            var iconStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(2, 2, 2, 2),
                margin = new RectOffset(0, 0, 0, 0)
            };
            var barLabel = new GUIStyle(label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 12
            };
            var barButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            var stars = simulation?.Stars;
            RefreshVisibleCatalog(stars?.CurrentStars ?? 0);
            var agents = simulation?.Agents;
            var population = agents != null ? agents.Population : 0;
            var averageStress = agents != null ? agents.AverageStress : 0f;
            var goalsUnlocked = build.Grid != null && build.Grid.HasLobby;
            var economyUnlocked = simulation?.Economy != null && simulation.Economy.HasRecordedEconomyEvent;
            var dayIndex = simulation?.Clock != null ? simulation.Clock.DayIndex : 0;
            var newsStripHeight = _newsHud.Draw(
                simulation?.News,
                dayIndex,
                gap,
                gap,
                barLabel,
                barButton);

            var topBarHeight = DrawTopInfoBar(
                gap,
                gap + newsStripHeight,
                barLabel,
                barButton,
                title,
                label,
                stars,
                agents,
                population,
                averageStress,
                goalsUnlocked,
                economyUnlocked);

            var buildInfoTopY = gap + newsStripHeight + topBarHeight + 6f;
            EnsureBuildMenuLayout(buildInfoTopY);
            DrawBuildDock(iconStyle, title, label);
            SyncClassTierBuildDock();
            DrawFamilyPopout(iconStyle, title, label, stars);
            DrawBuildInfoPanel(title, label, stars, agents, row, btnH);
            DrawBottomStatusBar(gap, barLabel, population, economyUnlocked);
            if (shieldedType.HasValue)
                Event.current.type = shieldedType.Value;
            DrawSelectedRoomBubble(label, stars, agents, row, btnH);

            RewardClaimFx.Advance(Time.unscaledDeltaTime);
            DrawRewardClaimFx(barLabel);
            TrophyRoomBurstFx.Advance(Time.unscaledDeltaTime);
            DrawTrophyRoomBurstFx(barLabel);

            DrawTutorialCoach(title, label);
            DrawRewardTutorialModal(title, label);
            DrawHoverTooltip(label);
            DrawRestoreFallbackOverlay(title, label);
            DrawPauseOverlay(title, label);
            DrawTrophyGalleryModal(title, label);
        }

        void EnterPause()
        {
            if (_pauseUi != PauseUiState.Playing) return;
            // Continue-only while celebration modal owns pause; skip Esc pause overlay.
            if (ResolveCelebration()?.IsModalOpen == true) return;
            if (_rewardTutorialGate.IsModalOpen) return;
            if (_trophyGalleryModal.IsOpen) return;
            if (simulation?.Clock != null)
            {
                _speedBeforePause = simulation.Clock.MinutesPerRealSecond;
                _clockPausedBeforeMenu = simulation.Clock.Paused;
            }
            else
            {
                _speedBeforePause = 1f;
                _clockPausedBeforeMenu = false;
            }

            simulation?.SetSpeedPreset(_speedBeforePause, paused: true);
            _pauseSaveMessage = null;
            _pauseUi = PauseUiState.Paused;
            if (_classTierDock != null && _classTierDock.Visible)
                _classTierDock.Visible = false;
        }

        void ResumeFromPause()
        {
            if (_clockPausedBeforeMenu)
                simulation?.SetSpeedPreset(_speedBeforePause, paused: true);
            else
                simulation?.SetSpeedPreset(Mathf.Max(0.01f, _speedBeforePause), paused: false);
            _pauseSaveMessage = null;
            _pauseUi = PauseUiState.Playing;
        }

        void ReturnToMainMenu()
        {
            ClearMapsMode();
            _pauseSaveMessage = null;
            _pauseUi = PauseUiState.Playing;
            if (_classTierDock != null && _classTierDock.Visible)
                _classTierDock.Visible = false;
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }

        void ClearMapsMode()
        {
            _mapsOpen = false;
            var maps = EnsureMapController();
            if (maps != null && maps.Mode != TowerMapMode.Off)
                maps.SetMode(TowerMapMode.Off);
            _mapsGraphRect = Rect.zero;
            _mapsLegendRect = Rect.zero;
            _mapsDropdownRect = Rect.zero;
        }

        TowerMapController EnsureMapController()
        {
            if (_mapController != null) return _mapController;
            if (build != null)
                _mapController = build.GetComponent<TowerMapController>();
            if (_mapController == null)
                _mapController = FindAnyObjectByType<TowerMapController>();
            return _mapController;
        }

        /// <summary>
        /// Lazy-resolve so a controller added after HUD Awake (e.g. sibling/child via
        /// <c>EnsureCelebrationController</c>) is still found for Esc gating / BlocksWorldInput.
        /// </summary>
        StarCelebrationController ResolveCelebration()
        {
            if (celebration != null) return celebration;
            if (simulation != null)
                celebration = simulation.GetComponent<StarCelebrationController>();
            if (celebration == null && build != null)
                celebration = build.GetComponent<StarCelebrationController>();
            if (celebration == null)
                celebration = GetComponent<StarCelebrationController>() ??
                              FindAnyObjectByType<StarCelebrationController>();
            return celebration;
        }

        void DrawRestoreFallbackOverlay(GUIStyle title, GUIStyle label)
        {
            if (!GameSession.HasRestoreFallbackNotice) return;

            GUI.Box(new Rect(0, 0, Screen.width, Screen.height), GUIContent.none);
            const float panelW = 420f;
            const float panelH = 200f;
            var panel = new Rect(
                (Screen.width - panelW) * 0.5f,
                (Screen.height - panelH) * 0.5f,
                panelW,
                panelH);
            GUI.Box(panel, GUIContent.none);

            var cx = panel.x + 20f;
            var cy = panel.y + 16f;
            var inner = panelW - 40f;
            GUI.Label(new Rect(cx, cy, inner, 28f), "Could not restore save", title);
            cy += 36f;
            GUI.Label(new Rect(cx, cy, inner, 72f), GameSession.RestoreFallbackNotice, label);
            cy += 84f;
            if (GUI.Button(new Rect(cx, cy, inner, 32f), "OK"))
                DismissRestoreFallbackNotice();
        }

        void DrawPauseOverlay(GUIStyle title, GUIStyle label)
        {
            if (_pauseUi == PauseUiState.Playing) return;
            if (GameSession.HasRestoreFallbackNotice) return;

            GUI.Box(new Rect(0, 0, Screen.width, Screen.height), GUIContent.none);
            var panelW = _pauseUi == PauseUiState.Load || _pauseUi == PauseUiState.Feedback ? 440f : 360f;
            var hasSaveMessage = _pauseUi == PauseUiState.Paused && !string.IsNullOrEmpty(_pauseSaveMessage);
            float panelH = _pauseUi switch
            {
                PauseUiState.ConfirmQuit => 184f,
                PauseUiState.Options => 420f,
                PauseUiState.Account => 260f,
                PauseUiState.Feedback => 440f,
                PauseUiState.Load => 360f,
                _ => hasSaveMessage ? 488f : 456f
            };
            var panel = new Rect(
                (Screen.width - panelW) * 0.5f,
                (Screen.height - panelH) * 0.5f,
                panelW,
                panelH);
            GUI.Box(panel, GUIContent.none);

            var cx = panel.x + 20f;
            var cy = panel.y + 16f;
            var inner = panelW - 40f;
            const float btnH = 32f;

            if (_pauseUi == PauseUiState.ConfirmQuit)
            {
                GUI.Label(new Rect(cx, cy, inner, 48f), LeaveTowerConfirmMessage, label);
                cy += 56f;
                if (GUI.Button(new Rect(cx, cy, (inner - 8f) * 0.5f, btnH), "Yes"))
                    ReturnToMainMenu();
                if (GUI.Button(new Rect(cx + (inner - 8f) * 0.5f + 8f, cy, (inner - 8f) * 0.5f, btnH), "No"))
                    _pauseUi = PauseUiState.Paused;
                return;
            }

            if (_pauseUi == PauseUiState.Options)
            {
                DrawPauseOptions(cx, cy, inner, btnH, title, label);
                return;
            }

            if (_pauseUi == PauseUiState.Load)
            {
                DrawPauseLoad(cx, cy, inner, btnH, title, label);
                return;
            }

            if (_pauseUi == PauseUiState.Account)
            {
                DrawPauseAccount(cx, cy, inner, btnH, title, label);
                return;
            }

            if (_pauseUi == PauseUiState.Feedback)
            {
                DrawPauseFeedback(cx, cy, inner, btnH, title, label);
                return;
            }

            GUI.Label(new Rect(cx, cy, inner, 28f), "Paused", title);
            cy += 36f;
            GUI.Label(new Rect(cx, cy, inner, 24f), "Cloud: " + CurrentSyncStatusText(), label);
            cy += 28f;
            if (hasSaveMessage)
            {
                GUI.Label(new Rect(cx, cy, inner, 24f), _pauseSaveMessage, label);
                cy += 28f;
            }

            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Save Game"))
                SavePausedTower();
            cy += btnH + 8f;
            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Load Game"))
                OpenPauseLoad();
            cy += btnH + 8f;
            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Account"))
                _pauseUi = PauseUiState.Account;
            cy += btnH + 8f;
            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Feedback"))
                OpenPauseFeedback();
            cy += btnH + 8f;
            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Resume"))
                ResumeFromPause();
            cy += btnH + 8f;
            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Options"))
                _pauseUi = PauseUiState.Options;
            cy += btnH + 8f;
            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Reset layout"))
                ResetBuildMenuLayout();
            cy += btnH + 8f;
            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Main Menu"))
                _pauseUi = PauseUiState.ConfirmQuit;
        }

        void OpenPauseFeedback()
        {
            _pauseFeedbackStatus = string.Empty;
            _pauseUi = PauseUiState.Feedback;
        }

        void OpenPauseLoad()
        {
            _pauseLoadMessage = null;
            _pauseLoadScroll = Vector2.zero;
            EnsurePauseLoadPresenter();
            _pauseLoadSummaries = _pauseLoadPresenter?.RefreshLocalSaves()
                                  ?? Array.Empty<LocalSaveSummary>();
            _ = RefreshPauseCloudSlots();
            _pauseUi = PauseUiState.Load;
        }

        void DrawPauseLoad(float cx, float cy, float inner, float btnH, GUIStyle title, GUIStyle label)
        {
            GUI.Label(new Rect(cx, cy, inner, 28f), "Load Game", title);
            cy += 36f;

            if (!string.IsNullOrEmpty(_pauseLoadMessage))
            {
                GUI.Label(new Rect(cx, cy, inner, 40f), _pauseLoadMessage, label);
                cy += 44f;
            }

            var listH = 180f;
            var listRect = new Rect(cx, cy, inner, listH);
            var summaries = _pauseLoadSummaries ?? Array.Empty<LocalSaveSummary>();
            var cloudSlots = _pauseCloudSlots ?? Array.Empty<CloudSlotSummary>();
            var visibleCloudCount = 0;
            for (var i = 0; i < cloudSlots.Count; i++)
                if (cloudSlots[i] != null && cloudSlots[i].Occupied)
                    visibleCloudCount++;
            var contentH = Mathf.Max(listH, (summaries.Count + visibleCloudCount) * 56f + 8f);
            _pauseLoadScroll = GUI.BeginScrollView(
                listRect,
                _pauseLoadScroll,
                new Rect(0f, 0f, inner - 20f, contentH));
            var rowY = 4f;
            if (summaries.Count == 0 && visibleCloudCount == 0)
            {
                GUI.Label(new Rect(0f, rowY, inner - 24f, 24f), "No local saves found.", label);
            }
            else
            {
                for (var i = 0; i < summaries.Count; i++)
                {
                    var row = _pauseLoadPresenter.PresentRow(summaries[i]);
                    var rowRect = new Rect(0f, rowY, inner - 24f, 48f);
                    var caption = string.IsNullOrEmpty(row.MetaText)
                        ? row.TowerName + "  " + row.StatusMessage
                        : row.TowerName + "  " + row.MetaText;
                    if (row.CanLoadCurrent)
                    {
                        if (GUI.Button(rowRect, caption))
                        {
                            if (_pauseLoadPresenter.TryPrepareLoad(row.SaveId, out var error))
                                return;
                            _pauseLoadMessage = error;
                        }
                    }
                    else
                    {
                        GUI.Label(rowRect, caption, label);
                    }

                    rowY += 52f;
                }

                for (var i = 0; i < cloudSlots.Count; i++)
                {
                    var slot = cloudSlots[i];
                    if (slot == null || !slot.Occupied)
                        continue;

                    var row = _pauseLoadPresenter.PresentCloudRow(slot);
                    var caption = row.TowerName + "  " + row.MetaText;
                    if (GUI.Button(new Rect(0f, rowY, inner - 24f, 48f), caption))
                    {
                        _pauseLoadMessage = "Cloud slot "
                                            + slot.SlotId
                                            + " will replace the current tower after loading. Save locally first if needed.";
                    }

                    rowY += 52f;
                }
            }

            GUI.EndScrollView();
            cy += listH + 12f;
            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Back"))
            {
                _pauseLoadMessage = null;
                _pauseUi = PauseUiState.Paused;
            }
        }

        void DrawPauseAccount(float cx, float cy, float inner, float btnH, GUIStyle title, GUIStyle label)
        {
            GUI.Label(new Rect(cx, cy, inner, 28f), "Account", title);
            cy += 36f;
            var signedIn = !string.IsNullOrWhiteSpace(GameSession.CurrentAccountId);
            var account = signedIn
                ? "Signed in. Cloud slots are available after email verification."
                : "Sign in from the main menu to use three cloud save slots.";
            GUI.Label(new Rect(cx, cy, inner, 48f), account, label);
            cy += 56f;
            GUI.Label(new Rect(cx, cy, inner, 28f), "Cloud: " + CurrentSyncStatusText(), label);
            cy += 36f;
            if (!string.IsNullOrEmpty(_pauseAccountMessage))
            {
                GUI.Label(new Rect(cx, cy, inner, 36f), _pauseAccountMessage, label);
                cy += 44f;
            }

            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Back"))
            {
                _pauseAccountMessage = null;
                _pauseUi = PauseUiState.Paused;
            }
        }

        void DrawPauseFeedback(float cx, float cy, float inner, float btnH, GUIStyle title, GUIStyle label)
        {
            GUI.Label(new Rect(cx, cy, inner, 28f), "Feedback", title);
            cy += 36f;

            GUI.Label(new Rect(cx, cy, inner, 20f), "Note", label);
            cy += 22f;
            _pauseFeedbackNote = GUI.TextArea(new Rect(cx, cy, inner, 84f), _pauseFeedbackNote ?? string.Empty);
            cy += 92f;

            GUI.Label(new Rect(cx, cy, 56f, 24f), "Name", label);
            _pauseFeedbackName = GUI.TextField(new Rect(cx + 64f, cy, inner - 64f, 24f), _pauseFeedbackName ?? string.Empty);
            cy += 32f;

            GUI.Label(new Rect(cx, cy, 56f, 24f), "Email", label);
            _pauseFeedbackEmail = GUI.TextField(new Rect(cx + 64f, cy, inner - 64f, 24f), _pauseFeedbackEmail ?? string.Empty);
            cy += 30f;

            GUI.Label(new Rect(cx, cy, inner, 36f), "Optional — only if you want a reply.", label);
            cy += 40f;

            if (!string.IsNullOrEmpty(_pauseFeedbackStatus))
            {
                GUI.Label(new Rect(cx, cy, inner, 24f), _pauseFeedbackStatus, label);
                cy += 32f;
            }

            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Send"))
                _ = TrySendPauseFeedback();
            cy += btnH + 8f;
            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Message on Facebook"))
                Application.OpenURL(FeedbackFacebookUrl);
            cy += btnH + 8f;
            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Back"))
                _pauseUi = PauseUiState.Paused;
        }

        public async System.Threading.Tasks.Task TrySendPauseFeedback(
            System.Threading.CancellationToken cancellationToken = default)
        {
            var result = await FeedbackClient.SendAsync(
                new PlaytestFeedbackDraft
                {
                    Message = _pauseFeedbackNote,
                    Name = _pauseFeedbackName,
                    Email = _pauseFeedbackEmail,
                    Version = Application.version
                },
                cancellationToken);

            SetPauseFeedbackStatus(result.Kind);
            if (result.Kind == PlaytestFeedbackSendKind.Sent)
                _pauseFeedbackNote = string.Empty;
        }

        PlaytestFeedbackClient FeedbackClient => _feedbackClient ?? (_feedbackClient = new PlaytestFeedbackClient());

        void SetPauseFeedbackStatus(PlaytestFeedbackSendKind kind)
        {
            switch (kind)
            {
                case PlaytestFeedbackSendKind.Sent:
                    _pauseFeedbackStatus = "Thanks — sent.";
                    break;
                case PlaytestFeedbackSendKind.RejectedEmpty:
                    _pauseFeedbackStatus = "Write a note first.";
                    break;
                case PlaytestFeedbackSendKind.RejectedEmail:
                    _pauseFeedbackStatus = "Enter a valid email or leave it blank.";
                    break;
                case PlaytestFeedbackSendKind.RateLimited:
                    _pauseFeedbackStatus = "Too many tries. Wait a minute.";
                    break;
                default:
                    _pauseFeedbackStatus = "Couldn't send.";
                    break;
            }
        }

        string CurrentSyncStatusText()
        {
            var status = _syncStatusProvider == null ? SyncStatus.Synced : _syncStatusProvider();
            return status.ToString();
        }

        void DrawPauseOptions(float cx, float cy, float inner, float btnH, GUIStyle title, GUIStyle label)
        {
            GUI.Label(new Rect(cx, cy, inner, 28f), "Options", title);
            cy += 36f;

            var audio = TowerAudio.Ensure();
            var buses = audio != null ? audio.Buses : null;
            if (buses != null)
            {
                bool mute = GUI.Toggle(new Rect(cx, cy, inner, 22f), buses.MasterMute, " Master Mute", label);
                if (mute != buses.MasterMute)
                {
                    buses.MasterMute = mute;
                    PersistAudioBuses(audio);
                }

                cy += 28f;
                cy = DrawVolumeSlider(cx, cy, inner, "Master", buses.Master, label, v =>
                {
                    buses.Master = v;
                    PersistAudioBuses(audio);
                });
                cy = DrawVolumeSlider(cx, cy, inner, "SFX", buses.Sfx, label, v =>
                {
                    buses.Sfx = v;
                    PersistAudioBuses(audio);
                });
                cy = DrawVolumeSlider(cx, cy, inner, "Ambience", buses.Ambience, label, v =>
                {
                    buses.Ambience = v;
                    PersistAudioBuses(audio);
                });
                cy = DrawVolumeSlider(cx, cy, inner, "Music", buses.Music, label, v =>
                {
                    buses.Music = v;
                    PersistAudioBuses(audio);
                });
                cy += 6f;
            }

            var guided = GUI.Toggle(
                new Rect(cx, cy, inner, 22f),
                TutorialPrefs.GuidedTutorialEnabled,
                " Guided tutorial",
                label);
            if (guided != TutorialPrefs.GuidedTutorialEnabled)
                TutorialPrefs.GuidedTutorialEnabled = guided;
            cy += 26f;
            var hoverTips = GUI.Toggle(
                new Rect(cx, cy, inner, 22f),
                TutorialPrefs.HoverTipsEnabled,
                " Hover tips",
                label);
            if (hoverTips != TutorialPrefs.HoverTipsEnabled)
                TutorialPrefs.HoverTipsEnabled = hoverTips;

            cy += 28f;
            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Reset layout"))
                ResetBuildMenuLayout();
            cy += btnH + 8f;
            if (GUI.Button(new Rect(cx, cy, inner, btnH), "Back"))
                _pauseUi = PauseUiState.Paused;
        }

        static float DrawVolumeSlider(
            float cx,
            float cy,
            float inner,
            string caption,
            float value,
            GUIStyle label,
            System.Action<float> onChanged)
        {
            GUI.Label(new Rect(cx, cy, inner, 18f), $"{caption}: {Mathf.RoundToInt(value * 100f)}%", label);
            cy += 18f;
            float next = GUI.HorizontalSlider(new Rect(cx, cy, inner, 16f), value, 0f, 1f);
            if (!Mathf.Approximately(next, value))
                onChanged(next);
            return cy + 22f;
        }

        static void PersistAudioBuses(TowerAudio audio)
        {
            if (audio?.Buses == null) return;
            audio.Buses.Save();
            audio.ApplyVolumes();
        }

        /// <summary>
        /// Top command strip: title, difficulty, clock, market climate, weather, stars,
        /// then the Research, Maps, Rewards, Shops, Elev, Tower, Goals, and Menu buttons.
        /// Money, population, meters, and speed live in the bottom bar. Returns the command-bar height
        /// only — dropdowns overlay below it and must not push the build panels down.
        /// </summary>
        float DrawTopInfoBar(
            float gap,
            float barTopY,
            GUIStyle barLabel,
            GUIStyle barButton,
            GUIStyle title,
            GUIStyle wrapLabel,
            StarSystem stars,
            AgentSystem agents,
            int population,
            float averageStress,
            bool goalsUnlocked,
            bool economyUnlocked)
        {
            const float barH = 36f;
            const float pad = 8f;
            var barWidth = Screen.width - gap * 2f;
            _topBarRect = new Rect(gap, barTopY, barWidth, barH);
            _goalsDropdownRect = Rect.zero;
            _infoDropdownRect = Rect.zero;
            _mapsDropdownRect = Rect.zero;
            _researchDropdownRect = Rect.zero;
            _operationsDropdownRect = Rect.zero;
            _operationsButtonRect = Rect.zero;
            _rewardBookDropdownRect = Rect.zero;
            _mapsGraphRect = Rect.zero;
            _mapsLegendRect = Rect.zero;
            GUI.Box(_topBarRect, GUIContent.none);

            var y = barTopY + 6f;
            var lineH = 24f;
            var right = gap + barWidth - pad;
            var rewardPending = simulation?.Rewards?.Ledger?.PendingCount ?? 0;
            var rewardBookUnlocked = RewardBookHud.ShouldShowButton(
                build.Grid != null && build.Grid.HasLobby,
                rewardPending);
            var limit = right - CommandClusterWidth(goalsUnlocked, economyUnlocked, rewardBookUnlocked);

            var x = gap + pad;
            var titleText = "Build-A-Tower";
            var titleW = title.CalcSize(new GUIContent(titleText)).x + 8f;
            GUI.Label(new Rect(x, y, titleW, lineH), titleText, title);
            x += titleW + 8f;

            var difficulty = GameSession.Difficulty.ToString();
            var difficultyW = barLabel.CalcSize(new GUIContent(difficulty)).x + 8f;
            if (x + difficultyW <= limit)
            {
                GUI.Label(new Rect(x, y, difficultyW, lineH), difficulty, barLabel);
                x += difficultyW + 10f;
            }

            var clockText = simulation?.Clock != null ? simulation.Clock.FormatHud() : "—";
            var clockW = barLabel.CalcSize(new GUIContent(clockText)).x + 8f;
            if (x + clockW <= limit)
            {
                GUI.Label(new Rect(x, y, clockW, lineH), clockText, barLabel);
                x += clockW + 10f;
            }

            var climateName = simulation?.Climate?.Name ?? "—";
            const float hudTile = 24f;
            var climateW = barLabel.CalcSize(new GUIContent(climateName)).x + 4f;
            if (x + hudTile + 4f + climateW <= limit)
            {
                var tileY = y + (lineH - hudTile) * 0.5f;
                var marketRect = new Rect(x, tileY, hudTile, hudTile);
                if (MarketHudArt.TryGetTexture(out var marketTex) && marketTex != null)
                    GUI.DrawTexture(marketRect, marketTex, ScaleMode.ScaleToFit, true);
                GUI.Label(marketRect, new GUIContent(string.Empty, "Financial climate"));
                x += hudTile + 4f;
                GUI.Label(new Rect(x, y, climateW, lineH), climateName, barLabel);
                x += climateW + 10f;
            }

            if (x + hudTile <= limit)
            {
                var season = SeasonHudArt.Resolve(simulation);
                var tileY = y + (lineH - hudTile) * 0.5f;
                var seasonRect = new Rect(x, tileY, hudTile, hudTile);
                if (SeasonHudArt.TryGetTexture(season, out var seasonTex) && seasonTex != null)
                    GUI.DrawTexture(seasonRect, seasonTex, ScaleMode.ScaleToFit, true);
                GUI.Label(seasonRect, new GUIContent(string.Empty, SeasonHudArt.DisplayName(season)));
                x += hudTile + 10f;
            }

            var starTrackW = 16f * StarSystem.StarSlots;
            if (x + starTrackW <= limit)
                DrawStarTrack(x, y, lineH, stars != null ? stars.CurrentStars : 0);

            DrawTopInfoButtons(
                right,
                y,
                lineH,
                gap,
                barTopY,
                barH,
                barWidth,
                barButton,
                wrapLabel,
                stars,
                agents,
                population,
                averageStress,
                goalsUnlocked,
                rewardBookUnlocked,
                rewardPending,
                economyUnlocked);

            return barH;
        }

        float CommandClusterWidth(bool goalsUnlocked, bool economyUnlocked, bool rewardBookUnlocked)
        {
            var width = 56f + 8f + 64f + 12f;
            if (build != null && build.Grid != null && EconomySystem.CountResearchLabs(build.Grid) >= 1)
                width += 210f + 8f;
            if (rewardBookUnlocked)
                width += 92f + 8f;
            if (economyUnlocked)
                width += 64f + 8f + 56f + 8f;
            if (goalsUnlocked)
                width += 64f + 8f + 72f;
            return width;
        }

        /// <summary>
        /// Money, population, power, water, cleanliness, health, crime, and speed along the bottom edge.
        /// </summary>
        void DrawBottomStatusBar(
            float gap,
            GUIStyle barLabel,
            int population,
            bool economyUnlocked)
        {
            var economy = simulation?.Economy;
            var showMoney = economyUnlocked && economy != null;
            var barH = showMoney ? 62f : 36f;
            const float pad = 8f;
            const float lineH = 24f;
            const float speedWidth = 320f;
            var barWidth = Screen.width - gap * 2f;
            var barTopY = Screen.height - gap - barH;
            _statusBarRect = new Rect(gap, barTopY, barWidth, barH);
            GUI.Box(_statusBarRect, GUIContent.none);

            var speedX = _statusBarRect.xMax - pad - speedWidth;
            if (speedX < _statusBarRect.x + pad)
                speedX = _statusBarRect.x + pad;
            var fittedSpeedWidth = Mathf.Max(160f, _statusBarRect.xMax - pad - speedX);
            var limit = speedX - 8f;

            var saveLabel = new GUIStyle(barLabel)
            {
                fontSize = BottomHudFormat.SaveFontSize,
                fontStyle = FontStyle.Bold
            };
            var moneyLabel = new GUIStyle(barLabel);

            void DrawChip(
                ref float x,
                float y,
                string text,
                float width,
                GUIStyle style = null,
                bool trackSaveChip = false)
            {
                if (x + width > limit)
                    return;
                var chip = new Rect(x, y, width, lineH);
                GUI.Label(chip, text, style ?? barLabel);
                if (trackSaveChip)
                    _saveMoneyChipRect = chip;
                x += width + 10f;
            }

            _saveMoneyChipRect = Rect.zero;
            var row1 = barTopY + 6f;
            var x = _statusBarRect.x + pad;

            var saveText = BottomHudFormat.FormatSave(build.Wallet.Balance);
            var saveW = Mathf.Max(118f, saveLabel.CalcSize(new GUIContent(saveText)).x + 8f);
            DrawChip(ref x, row1, saveText, saveW, saveLabel, trackSaveChip: true);
            DrawChip(ref x, row1, $"Pop {population:N0}", 78f);
            DrawChip(ref x, row1, FormatPowerBarText(), 92f);
            DrawChip(ref x, row1, FormatWaterBarText(), 72f);
            DrawChip(ref x, row1, FormatCleanBarText(), 80f);
            var healthText = FormatHealthBarText();
            var healthW = Mathf.Min(220f, barLabel.CalcSize(new GUIContent(healthText)).x + 12f);
            DrawChip(ref x, row1, healthText, healthW);
            var crimeText = BottomHudFormat.FormatCrime(simulation?.Crime?.AverageCrime ?? 0f);
            var crimeW = Mathf.Max(72f, barLabel.CalcSize(new GUIContent(crimeText)).x + 8f);
            DrawChip(ref x, row1, crimeText, crimeW);

            if (showMoney)
            {
                x = _statusBarRect.x + pad;
                var row2 = row1 + lineH + 2f;
                moneyLabel.normal.textColor = BottomHudFormat.IncomeColor(economy.LastIncome);
                DrawChip(ref x, row2, BottomHudFormat.FormatIncome(economy.LastIncome), 88f, moneyLabel);
                moneyLabel.normal.textColor = BottomHudFormat.ExpenseColor(economy.LastExpense);
                DrawChip(ref x, row2, BottomHudFormat.FormatExpense(economy.LastExpense), 88f, moneyLabel);
                moneyLabel.normal.textColor = BottomHudFormat.ColorForSignedMoney(economy.AverageDailyProfit);
                DrawChip(
                    ref x,
                    row2,
                    BottomHudFormat.FormatAverageProfit(economy.AverageDailyProfit),
                    110f,
                    moneyLabel);
            }

            DrawTimeSpeedButtons(speedX, barTopY + (barH - lineH) * 0.5f, fittedSpeedWidth, lineH);
        }

        void DrawTopInfoButtons(
            float right,
            float y,
            float lineH,
            float gap,
            float barTopY,
            float barH,
            float barWidth,
            GUIStyle barButton,
            GUIStyle wrapLabel,
            StarSystem stars,
            AgentSystem agents,
            int population,
            float averageStress,
            bool goalsUnlocked,
            bool rewardBookUnlocked,
            int rewardPending,
            bool economyUnlocked)
        {
            const float shopsW = 64f;
            const float elevW = 56f;
            const float towerW = 64f;
            const float goalsW = 72f;
            const float mapsW = 64f;
            const float btnGap = 8f;

            var cursor = right;
            const float menuW = 56f;
            cursor -= menuW;
            if (GUI.Button(new Rect(cursor, y, menuW, lineH), "Menu", barButton))
            {
                // Celebration modal is Continue-only — do not open Esc pause/quit overlay.
                if (_pauseUi == PauseUiState.Playing &&
                    ResolveCelebration()?.IsModalOpen != true)
                    EnterPause();
            }
            cursor -= btnGap;

            const float rewardsW = 92f;
            if (rewardBookUnlocked)
            {
                cursor -= rewardsW;
                var rewardsRect = new Rect(cursor, y, rewardsW, lineH);
                var rewardsArrow = _rewardBookOpen ? "▼" : "▶";
                if (GUI.Button(rewardsRect, $"{rewardsArrow} Rewards", barButton))
                {
                    _rewardBookOpen = !_rewardBookOpen;
                    if (_rewardBookOpen)
                    {
                        _goalsOpen = false;
                        _mapsOpen = false;
                        _researchOpen = false;
                        _operationsOpen = false;
                        _infoPanel = TopInfoPanel.None;
                    }
                }
                DrawRewardBadge(rewardsRect, rewardPending, barButton);
                cursor -= btnGap;
            }
            else
            {
                _rewardBookOpen = false;
            }

            if (goalsUnlocked)
            {
                cursor -= goalsW;
                var goalsRect = new Rect(cursor, y, goalsW, lineH);
                var goalsArrow = _goalsOpen ? "▼" : "▶";
                if (GUI.Button(goalsRect, $"{goalsArrow} Goals", barButton))
                {
                    _goalsOpen = !_goalsOpen;
                    if (_goalsOpen)
                    {
                        _researchOpen = false;
                        _operationsOpen = false;
                    }
                    if (_goalsOpen)
                        _rewardBookOpen = false;
                }
                cursor -= btnGap;
            }

            if (goalsUnlocked)
            {
                cursor -= towerW;
                var towerRect = new Rect(cursor, y, towerW, lineH);
                var towerOpen = _infoPanel == TopInfoPanel.Tower;
                var towerArrow = towerOpen ? "▼" : "▶";
                if (GUI.Button(towerRect, $"{towerArrow} Tower", barButton))
                {
                    _infoPanel = towerOpen ? TopInfoPanel.None : TopInfoPanel.Tower;
                    if (_infoPanel != TopInfoPanel.None)
                    {
                        _researchOpen = false;
                        _operationsOpen = false;
                    }
                    if (_infoPanel != TopInfoPanel.None)
                        _rewardBookOpen = false;
                }
                cursor -= btnGap;
            }

            if (economyUnlocked)
            {
                cursor -= elevW;
                var elevRect = new Rect(cursor, y, elevW, lineH);
                var elevOpen = _infoPanel == TopInfoPanel.Elev;
                var elevArrow = elevOpen ? "▼" : "▶";
                if (GUI.Button(elevRect, $"{elevArrow} Elev", barButton))
                {
                    _infoPanel = elevOpen ? TopInfoPanel.None : TopInfoPanel.Elev;
                    if (_infoPanel != TopInfoPanel.None)
                    {
                        _researchOpen = false;
                        _operationsOpen = false;
                    }
                    if (_infoPanel != TopInfoPanel.None)
                        _rewardBookOpen = false;
                }
                cursor -= btnGap;

                cursor -= shopsW;
                var shopsRect = new Rect(cursor, y, shopsW, lineH);
                var shopsOpen = _infoPanel == TopInfoPanel.Shops;
                var shopsArrow = shopsOpen ? "▼" : "▶";
                if (GUI.Button(shopsRect, $"{shopsArrow} Shops", barButton))
                {
                    _infoPanel = shopsOpen ? TopInfoPanel.None : TopInfoPanel.Shops;
                    if (_infoPanel != TopInfoPanel.None)
                    {
                        _researchOpen = false;
                        _operationsOpen = false;
                    }
                    if (_infoPanel != TopInfoPanel.None)
                        _rewardBookOpen = false;
                }
                cursor -= btnGap;
            }

            cursor -= mapsW;
            var mapsRect = new Rect(cursor, y, mapsW, lineH);
            var mapsArrow = _mapsOpen ? "▼" : "▶";
            if (GUI.Button(mapsRect, $"{mapsArrow} Maps", barButton))
            {
                _mapsOpen = !_mapsOpen;
                if (_mapsOpen)
                {
                    _researchOpen = false;
                    _operationsOpen = false;
                    _rewardBookOpen = false;
                }
            }

            var researchLabs = build.Grid != null ? EconomySystem.CountResearchLabs(build.Grid) : 0;
            if (researchLabs < 1)
                _researchOpen = false;
            else
            {
                var caption = ResearchHudPanel.StatusCaption(simulation?.Research);
                var researchArrow = _researchOpen ? "▼" : "▶";
                var researchLabel = $"{researchArrow} {caption}";
                var researchW = Mathf.Clamp(
                    barButton.CalcSize(new GUIContent(researchLabel)).x + 14f,
                    118f,
                    210f);
                cursor -= btnGap;
                cursor -= researchW;
                var researchRect = new Rect(cursor, y, researchW, lineH);
                if (GUI.Button(researchRect, researchLabel, barButton))
                {
                    _researchOpen = !_researchOpen;
                    if (_researchOpen)
                    {
                        _goalsOpen = false;
                        _mapsOpen = false;
                        _rewardBookOpen = false;
                        _operationsOpen = false;
                        _infoPanel = TopInfoPanel.None;
                    }
                }
            }

            // Draw after Research so Operations sits to its left in the right-to-left cursor walk.
            cursor -= btnGap;
            var operationsLabel = _operationsOpen ? OperationsHud.OpenLabel : OperationsHud.ClosedLabel;
            var operationsW = Mathf.Clamp(
                barButton.CalcSize(new GUIContent(operationsLabel)).x + 14f,
                118f,
                210f);
            cursor -= operationsW;
            _operationsButtonRect = new Rect(cursor, y, operationsW, lineH);
            if (GUI.Button(_operationsButtonRect, operationsLabel, barButton))
            {
                _operationsOpen = !_operationsOpen;
                if (_operationsOpen)
                {
                    _researchOpen = false;
                    _goalsOpen = false;
                    _mapsOpen = false;
                    _rewardBookOpen = false;
                    _infoPanel = TopInfoPanel.None;
                }
            }

            if (!economyUnlocked && _infoPanel is TopInfoPanel.Shops or TopInfoPanel.Elev)
                _infoPanel = TopInfoPanel.None;
            if (!goalsUnlocked && _infoPanel == TopInfoPanel.Tower)
                _infoPanel = TopInfoPanel.None;

            if (_infoPanel != TopInfoPanel.None)
                DrawInfoDropdown(right, gap, barTopY, barH, barWidth, wrapLabel, agents, population, averageStress);

            if (_mapsOpen)
                DrawMapsDropdown(right, barTopY, barH, barWidth, barButton);

            DrawMapsOverlays(gap, barTopY, barH, barWidth, wrapLabel);

            if (_rewardBookOpen && rewardBookUnlocked)
                DrawRewardBookDropdown(right, barTopY, barH, barWidth, wrapLabel, barButton);

            if (_goalsOpen && goalsUnlocked)
            {
                var goalLines = stars != null
                    ? stars.FormatNextStarGoal(build.Grid, averageStress, population).Split('\n')
                    : new[] { "Next ★: —" };
                var dropW = Mathf.Min(320f, barWidth);
                var dropH = 8f + goalLines.Length * 18f + 8f;
                // Offset Goals panel left when an Info dropdown is also open.
                var goalsX = right - dropW;
                if (_infoPanel != TopInfoPanel.None)
                    goalsX = Mathf.Max(gap, goalsX - dropW - 8f);
                if (_mapsOpen)
                    goalsX = Mathf.Max(gap, goalsX - Mathf.Min(220f, barWidth) - 8f);
                _goalsDropdownRect = new Rect(goalsX, barTopY + barH, dropW, dropH);
                GUI.Box(_goalsDropdownRect, GUIContent.none);
                var gy = _goalsDropdownRect.y + 6f;
                foreach (var goalLine in goalLines)
                {
                    GUI.Label(
                        new Rect(_goalsDropdownRect.x + 8f, gy, dropW - 16f, 18f),
                        goalLine,
                        wrapLabel);
                    gy += 18f;
                }
            }

            if (_researchOpen && researchLabs >= 1)
                DrawResearchDropdown(right, barTopY, barH, barWidth, wrapLabel);

            if (_operationsOpen)
                DrawOperationsDropdown(right, barTopY, barH, barWidth, wrapLabel);
        }

        void DrawRewardBadge(Rect buttonRect, int pendingCount, GUIStyle label)
        {
            var text = RewardBookHud.BadgeText(pendingCount);
            if (string.IsNullOrEmpty(text))
                return;

            EnsureWhiteTex();
            var scale = RewardBookHud.BadgePulseScale(pendingCount, Time.unscaledTime);
            var alpha = RewardBookHud.BadgePulseAlpha(pendingCount, Time.unscaledTime);
            var size = Mathf.Clamp(17f * scale, 16f, 22f);
            var rect = new Rect(buttonRect.xMax - size + 3f, buttonRect.y - 5f, size, size);
            var oldColor = GUI.color;
            GUI.color = new Color(1f, 0.48f, 0.16f, alpha);
            GUI.DrawTexture(rect, _whiteTex, ScaleMode.StretchToFill);
            GUI.color = Color.white;
            GUI.Label(rect, text, label);
            GUI.color = oldColor;
        }

        void DrawRewardBookDropdown(
            float right,
            float barTopY,
            float barH,
            float barWidth,
            GUIStyle wrapLabel,
            GUIStyle barButton)
        {
            var dropW = Mathf.Min(420f, barWidth);
            var dropH = Mathf.Min(360f, Mathf.Max(140f, Screen.height - (barTopY + barH) - 8f));
            var rewardRight = right - 56f - 8f;
            _rewardBookDropdownRect = new Rect(
                Mathf.Max(8f, rewardRight - dropW),
                barTopY + barH,
                dropW,
                dropH);
            RewardBookHud.Draw(
                _rewardBookDropdownRect,
                simulation?.Rewards,
                build != null ? build.Wallet : null,
                ref _rewardBookTab,
                wrapLabel,
                barButton,
                OpenRewardTutorial,
                PlayRewardClaimFx);
        }

        void PlayRewardClaimFx(int cashPaid, int claimCount) =>
            RewardClaimFx.Play(_saveMoneyChipRect, cashPaid, claimCount);

        void DrawRewardClaimFx(GUIStyle barLabel)
        {
            if (!RewardClaimFx.IsPlaying)
                return;
            var glyph = new GUIStyle(barLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 16
            };
            glyph.normal.textColor = new Color(0.45f, 1f, 0.55f);
            RewardClaimFx.Draw(glyph);
        }

        void DrawTrophyRoomBurstFx(GUIStyle barLabel)
        {
            if (!TrophyRoomBurstFx.IsPlaying)
                return;
            var glyph = new GUIStyle(barLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 15
            };
            glyph.normal.textColor = Color.white;
            TrophyRoomBurstFx.Draw(glyph);
        }

        void OpenRewardTutorial()
        {
            _rewardTutorialGate.TryOpen(
                simulation?.Rewards,
                firstTrophyOnTower: true,
                simulation?.Clock,
                ApplyRewardTutorialSpeed);
        }

        void ApplyRewardTutorialSpeed(float minutesPerRealSecond, bool paused) =>
            simulation?.SetSpeedPreset(minutesPerRealSecond, paused);

        void DrawRewardTutorialModal(GUIStyle title, GUIStyle label)
        {
            if (!_rewardTutorialGate.IsModalOpen)
                return;

            GUI.Box(new Rect(0, 0, Screen.width, Screen.height), GUIContent.none);
            const float panelW = 420f;
            const float panelH = 216f;
            var panel = new Rect(
                (Screen.width - panelW) * 0.5f,
                (Screen.height - panelH) * 0.5f,
                panelW,
                panelH);
            GUI.Box(panel, GUIContent.none);

            var cx = panel.x + 20f;
            var cy = panel.y + 16f;
            var inner = panelW - 40f;
            GUI.Label(new Rect(cx, cy, inner, 28f), "First trophy earned", title);
            cy += 36f;
            GUI.Label(
                new Rect(cx, cy, inner, 96f),
                "Your Reward Book tracks ready payouts, contracts, and trophies. Trophy metals stay on this tower, and higher metals upgrade the same trophy slot.",
                label);
            cy += 112f;

            if (GUI.Button(new Rect(cx, cy, inner, 32f), "Continue"))
            {
                _rewardBookOpen = true;
                _rewardBookTab = RewardBookTab.Trophies;
                _rewardTutorialGate.Dismiss(simulation?.Rewards, ApplyRewardTutorialSpeed);
            }
        }

        void DrawTrophyGalleryModal(GUIStyle title, GUIStyle label)
        {
            if (!_trophyGalleryModal.IsOpen)
                return;

            EnsureWhiteTex();
            var shade = GUI.color;
            GUI.color = new Color(0.05f, 0.04f, 0.03f, 0.62f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _whiteTex);
            GUI.color = shade;

            var panelW = Mathf.Min(TrophyRoomGalleryHud.PreferredPanelWidth, Mathf.Max(320f, Screen.width - 32f));
            var panelH = Mathf.Min(TrophyRoomGalleryHud.PreferredPanelHeight, Mathf.Max(240f, Screen.height - 32f));
            var panel = new Rect(
                (Screen.width - panelW) * 0.5f,
                (Screen.height - panelH) * 0.5f,
                panelW,
                panelH);
            if (TrophyRoomGalleryHud.Draw(panel, simulation?.Rewards?.TrophyCase, title, label))
                _trophyGalleryModal.Close();

            var pointer = Event.current;
            if (pointer == null || pointer.type == EventType.Used || GUIUtility.hotControl != 0)
                return;
            if (pointer.type is EventType.MouseDown or EventType.MouseUp or EventType.MouseDrag or EventType.ScrollWheel)
                pointer.Use();
        }

        void DrawResearchDropdown(
            float right,
            float barTopY,
            float barH,
            float barWidth,
            GUIStyle wrapLabel)
        {
            const float pad = 8f;
            const float row = 20f;
            const float btnH = 22f;
            var dropW = Mathf.Min(360f, barWidth);
            // Full drawer: pool + 5 branches + effect + Start/Pause + ETA/costs + climate + notes.
            var dropH = Mathf.Min(420f, Mathf.Max(120f, Screen.height - (barTopY + barH) - 8f));
            _researchDropdownRect = new Rect(right - dropW, barTopY + barH, dropW, dropH);
            GUI.Box(_researchDropdownRect, GUIContent.none);

            var research = simulation?.Research;
            if (research == null || build.Grid == null)
            {
                _researchOpen = false;
                return;
            }

            var cx = _researchDropdownRect.x + pad;
            var cy = _researchDropdownRect.y + pad;
            var inner = dropW - pad * 2f;
            ResearchHudPanel.Draw(
                cx,
                cy,
                inner,
                btnH,
                row,
                research,
                build.Grid,
                simulation.Climate,
                ref _researchPickBranch,
                ref _researchPickLevel,
                wrapLabel);
        }

        void DrawOperationsDropdown(
            float right,
            float barTopY,
            float barH,
            float barWidth,
            GUIStyle wrapLabel)
        {
            const float pad = 8f;
            const float row = 20f;
            var btnH = OperationsHud.MinButtonHeight;
            var dropW = Mathf.Min(320f, barWidth);
            var dropH = pad + row + btnH + 4f + row + btnH + 4f + row * 2f + pad;
            var dropX = _operationsButtonRect.width > 0f
                ? _operationsButtonRect.x
                : right - dropW;
            dropX = Mathf.Clamp(dropX, pad, Mathf.Max(pad, right - dropW));
            _operationsDropdownRect = new Rect(dropX, barTopY + barH, dropW, dropH);

            var health = simulation?.Health;
            if (health == null)
            {
                _operationsOpen = false;
                return;
            }

            EnsureWhiteTex();
            GUI.DrawTexture(
                _operationsDropdownRect,
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                new Color(0.18f, 0.16f, 0.13f, 0.94f),
                0f,
                0f);

            var cx = _operationsDropdownRect.x + pad;
            var cy = _operationsDropdownRect.y + pad;
            var inner = dropW - pad * 2f;
            const float gap = 4f;

            GUI.Label(new Rect(cx, cy, inner, row), "Housekeeping", wrapLabel);
            cy += row;

            var cleanLabels = new[] { "Quick", "Normal", "Deep" };
            var cleanModes = new[] { CleanMode.Quick, CleanMode.Normal, CleanMode.Deep };
            var cleanBw = (inner - gap * (cleanLabels.Length - 1)) / cleanLabels.Length;
            for (var i = 0; i < cleanLabels.Length; i++)
            {
                var mode = cleanModes[i];
                var active = health.CleanMode == mode;
                var rect = new Rect(cx + i * (cleanBw + gap), cy, cleanBw, btnH);
                if (GUI.Toggle(rect, active, cleanLabels[i], GUI.skin.button) && !active)
                    health.CleanMode = mode;
            }

            cy += btnH + 4f;
            GUI.Label(new Rect(cx, cy, inner, row), "Security", wrapLabel);
            cy += row;

            var stanceLabels = new[] { "Friendly", "Standard", "Aggressive" };
            var stances = new[]
            {
                SecurityStance.Friendly,
                SecurityStance.Standard,
                SecurityStance.Aggressive
            };
            var stanceBw = (inner - gap * (stanceLabels.Length - 1)) / stanceLabels.Length;
            for (var i = 0; i < stanceLabels.Length; i++)
            {
                var stance = stances[i];
                var active = health.SecurityStance == stance;
                var rect = new Rect(cx + i * (stanceBw + gap), cy, stanceBw, btnH);
                if (GUI.Toggle(rect, active, stanceLabels[i], GUI.skin.button) && !active)
                    health.SecurityStance = stance;
            }

            cy += btnH + 4f;
            GUI.Label(
                new Rect(cx, cy, inner, row * 2f),
                OperationsHud.Sentence(health.SecurityStance),
                wrapLabel);

            var pointer = Event.current;
            if (pointer != null
                && pointer.type == EventType.MouseDown
                && pointer.button == 0
                && !_operationsDropdownRect.Contains(pointer.mousePosition)
                && !_operationsButtonRect.Contains(pointer.mousePosition))
                _operationsOpen = false;
        }

        void DrawMapsDropdown(
            float right,
            float barTopY,
            float barH,
            float barWidth,
            GUIStyle barButton)
        {
            var maps = EnsureMapController();
            var mode = maps != null ? maps.Mode : TowerMapMode.Off;
            var modes = new[]
            {
                TowerMapMode.Off,
                TowerMapMode.Graph,
                TowerMapMode.Crime,
                TowerMapMode.Noise,
                TowerMapMode.Traffic,
                TowerMapMode.Economic,
                TowerMapMode.Maintenance
            };

            var rowH = 22f;
            var pad = 6f;
            var subH = 0f;
            if (mode == TowerMapMode.Traffic) subH = 44f;
            else if (mode == TowerMapMode.Economic) subH = 44f;

            var dropW = Mathf.Min(260f, barWidth);
            var dropH = pad * 2f + modes.Length * rowH + subH + 4f;
            // Sit under Maps button cluster (left of Menu).
            _mapsDropdownRect = new Rect(right - dropW - 56f - 8f, barTopY + barH, dropW, dropH);
            EnsureWhiteTex();
            GUI.DrawTexture(
                _mapsDropdownRect,
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                new Color(0.14f, 0.15f, 0.18f, 0.96f),
                0f,
                0f);

            var ly = _mapsDropdownRect.y + pad;
            var lx = _mapsDropdownRect.x + 6f;
            var innerW = dropW - 12f;

            foreach (var entry in modes)
            {
                var label = entry == TowerMapMode.Off ? "Off" : entry.ToString();
                var selected = mode == entry;
                DrawMapsChoiceButton(
                    new Rect(lx, ly, innerW, rowH - 2f),
                    label,
                    selected,
                    barButton);
                if (GUI.Button(new Rect(lx, ly, innerW, rowH - 2f), GUIContent.none, GUIStyle.none))
                {
                    if (maps != null)
                        maps.SetMode(entry);
                    mode = entry;
                }

                ly += rowH;
            }

            if (maps == null) return;

            if (mode == TowerMapMode.Traffic)
            {
                GUI.Label(
                    new Rect(lx, ly, innerW, 16f),
                    "Traffic window (click one):",
                    barButton);
                ly += 18f;
                var half = (innerW - 4f) * 0.5f;
                var todayOn = maps.TrafficWindow == TrafficMapWindow.Today;
                DrawMapsChoiceButton(new Rect(lx, ly, half, 22f), "Today", todayOn, barButton);
                if (GUI.Button(new Rect(lx, ly, half, 22f), GUIContent.none, GUIStyle.none))
                {
                    maps.TrafficWindow = TrafficMapWindow.Today;
                    maps.RebuildAndPaint();
                }

                DrawMapsChoiceButton(
                    new Rect(lx + half + 4f, ly, half, 22f),
                    "30-day Avg",
                    !todayOn,
                    barButton);
                if (GUI.Button(new Rect(lx + half + 4f, ly, half, 22f), GUIContent.none, GUIStyle.none))
                {
                    maps.TrafficWindow = TrafficMapWindow.Average30;
                    maps.RebuildAndPaint();
                }
            }
            else if (mode == TowerMapMode.Economic)
            {
                GUI.Label(
                    new Rect(lx, ly, innerW, 16f),
                    "Economic view (click one):",
                    barButton);
                ly += 18f;
                var third = (innerW - 8f) / 3f;
                var view = maps.EconomicView;
                DrawMapsSegOption(
                    lx, ly, third, "Profit", view == EconomicMapView.Profit, barButton,
                    () =>
                    {
                        maps.EconomicView = EconomicMapView.Profit;
                        maps.RebuildAndPaint();
                    });
                DrawMapsSegOption(
                    lx + third + 4f, ly, third, "Demand", view == EconomicMapView.Demand, barButton,
                    () =>
                    {
                        maps.EconomicView = EconomicMapView.Demand;
                        maps.RebuildAndPaint();
                    });
                DrawMapsSegOption(
                    lx + (third + 4f) * 2f, ly, third, "Blend", view == EconomicMapView.Blend, barButton,
                    () =>
                    {
                        maps.EconomicView = EconomicMapView.Blend;
                        maps.RebuildAndPaint();
                    });
            }
        }

        void DrawMapsSegOption(
            float x,
            float y,
            float w,
            string label,
            bool selected,
            GUIStyle barButton,
            System.Action onClick)
        {
            DrawMapsChoiceButton(new Rect(x, y, w, 22f), label, selected, barButton);
            if (GUI.Button(new Rect(x, y, w, 22f), GUIContent.none, GUIStyle.none))
                onClick?.Invoke();
        }

        void DrawMapsChoiceButton(Rect rect, string label, bool selected, GUIStyle barButton)
        {
            EnsureWhiteTex();
            var fill = selected
                ? new Color(0.28f, 0.48f, 0.78f, 1f)
                : new Color(0.22f, 0.23f, 0.26f, 1f);
            var outline = selected
                ? new Color(0.75f, 0.88f, 1f, 1f)
                : new Color(0.45f, 0.47f, 0.52f, 1f);
            GUI.DrawTexture(rect, _whiteTex, ScaleMode.StretchToFill, false, 0f, fill, 0f, 0f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), _whiteTex, ScaleMode.StretchToFill, false, 0f, outline, 0f, 0f);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), _whiteTex, ScaleMode.StretchToFill, false, 0f, outline, 0f, 0f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), _whiteTex, ScaleMode.StretchToFill, false, 0f, outline, 0f, 0f);
            GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), _whiteTex, ScaleMode.StretchToFill, false, 0f, outline, 0f, 0f);

            var style = new GUIStyle(barButton)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = selected ? FontStyle.Bold : FontStyle.Normal,
                normal = { textColor = selected ? Color.white : new Color(0.82f, 0.84f, 0.88f) }
            };
            var text = selected ? $"● {label}" : label;
            GUI.Label(rect, text, style);
        }

        void DrawMapsOverlays(
            float gap,
            float barTopY,
            float barH,
            float barWidth,
            GUIStyle wrapLabel)
        {
            var maps = EnsureMapController();
            if (maps == null) return;

            if (maps.Mode == TowerMapMode.Graph)
                DrawMapsGraphPanel(gap, barTopY, barH, barWidth, wrapLabel, maps);

            if (maps.Mode is TowerMapMode.Crime or TowerMapMode.Noise or TowerMapMode.Traffic
                or TowerMapMode.Economic or TowerMapMode.Maintenance)
                DrawMapsLegend(gap, barTopY, barH, wrapLabel, maps);
        }

        void DrawMapsGraphPanel(
            float gap,
            float barTopY,
            float barH,
            float barWidth,
            GUIStyle wrapLabel,
            TowerMapController maps)
        {
            var history = maps.Analytics.DayHistory;
            var stars = maps.Analytics.StarEvents;

            // Large analytics panel sits below the top bar; the build dock now floats over the world.
            var panelX = gap;
            var panelY = barTopY + barH + 4f;
            var panelRight = Screen.width - gap;
            if (_dockRect.width > 0f && _dockRect.x > Screen.width * 0.5f)
                panelRight = Mathf.Min(panelRight, _dockRect.x - gap);
            var panelW = Mathf.Max(240f, panelRight - panelX);
            var panelH = Mathf.Max(280f, Screen.height - panelY - gap);

            var candidate = new Rect(panelX, panelY, panelW, panelH);
            if (_infoRect.width > 0f && candidate.Overlaps(_infoRect))
            {
                var insetX = Mathf.Max(gap, _infoRect.xMax + 8f);
                var insetW = panelRight - insetX;
                if (insetW >= 320f)
                {
                    panelX = insetX;
                    panelW = insetW;
                }
                else
                {
                    panelY = _infoRect.yMax + 4f;
                    panelW = Mathf.Max(240f, panelRight - panelX);
                    panelH = Mathf.Max(220f, Screen.height - panelY - gap);
                }
            }

            _mapsGraphRect = new Rect(panelX, panelY, panelW, panelH);
            EnsureWhiteTex();
            // Solid panel so tower tiles do not wash out the chart.
            GUI.DrawTexture(
                _mapsGraphRect,
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                new Color(0.12f, 0.13f, 0.16f, 0.97f),
                0f,
                0f);
            GUI.DrawTexture(
                new Rect(panelX, panelY, panelW, 2f),
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                new Color(0.55f, 0.6f, 0.7f, 1f),
                0f,
                0f);

            var titleStyle = new GUIStyle(wrapLabel) { fontStyle = FontStyle.Bold };
            var pad = 10f;
            var y = panelY + 8f;

            const float closeW = 88f;
            const float closeH = 28f;
            var closeRect = new Rect(panelX + panelW - pad - closeW, panelY + 6f, closeW, closeH);
            var closeStyle = new GUIStyle(GUI.skin.button)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13
            };
            if (GUI.Button(closeRect, "Close", closeStyle))
            {
                maps.SetMode(TowerMapMode.Off);
                _mapsOpen = false;
                _mapsGraphRect = Rect.zero;
                return;
            }

            GUI.Label(
                new Rect(panelX + pad, y, panelW - closeW - pad * 3f, 22f),
                "Tower Analytics · last 90 midnights",
                titleStyle);
            y += 24f;
            var climateName = simulation?.Climate?.Name ?? "—";
            GUI.Label(
                new Rect(panelX + pad, y, panelW - pad * 2f, 18f),
                $"Climate: {climateName}",
                wrapLabel);
            y += 20f;

            // Metric toggles — same chart space, on/off per series.
            var toggleH = 22f;
            var tx = panelX + pad;
            var toggleRowY = y;
            void MetricToggle(ref bool on, string label, Color swatch, float width)
            {
                if (tx + width > panelX + panelW - pad)
                {
                    tx = panelX + pad;
                    toggleRowY += toggleH + 4f;
                }

                var r = new Rect(tx, toggleRowY, width, toggleH);
                var prev = GUI.color;
                GUI.color = new Color(swatch.r, swatch.g, swatch.b, on ? 1f : 0.35f);
                EnsureWhiteTex();
                GUI.DrawTexture(new Rect(r.x + 4f, r.y + 6f, 10f, 10f), _whiteTex);
                GUI.color = prev;
                var text = on ? $"● {label}" : $"○ {label}";
                if (GUI.Button(new Rect(r.x + 16f, r.y, width - 16f, toggleH), text))
                    on = !on;
                tx += width + 6f;
            }

            MetricToggle(ref _graphShowClimate, "Climate", new Color(0.45f, 0.75f, 1f), 88f);
            MetricToggle(ref _graphShowSpend, "Spend ×", new Color(0.55f, 0.9f, 0.55f), 88f);
            MetricToggle(ref _graphShowVacancy, "Vacancy", new Color(1f, 0.75f, 0.4f), 88f);
            MetricToggle(ref _graphShowPopulation, "Population", new Color(0.75f, 0.55f, 1f), 100f);
            MetricToggle(ref _graphShowIncome, "Income", new Color(0.25f, 0.85f, 0.4f), 88f);
            MetricToggle(ref _graphShowLosses, "Losses", new Color(0.95f, 0.3f, 0.25f), 80f);
            MetricToggle(ref _graphShowSavings, "Savings", new Color(1f, 0.85f, 0.25f), 88f);
            MetricToggle(ref _graphShowStars, "★ Stars", new Color(1f, 0.95f, 0.55f), 88f);
            y = toggleRowY + toggleH + 8f;

            // Reserve gutters for axis labels inside the panel.
            const float yAxisW = 58f;
            const float xAxisH = 22f;
            var plotOuter = new Rect(
                panelX + pad,
                y,
                panelW - pad * 2f,
                panelY + panelH - y - pad - 18f);
            var chart = new Rect(
                plotOuter.x + yAxisW,
                plotOuter.y,
                Mathf.Max(80f, plotOuter.width - yAxisW),
                Mathf.Max(60f, plotOuter.height - xAxisH));

            EnsureWhiteTex();
            GUI.DrawTexture(
                chart,
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                new Color(0.08f, 0.09f, 0.12f, 1f),
                0f,
                0f);

            if (history == null || history.Count == 0)
            {
                GUI.Label(
                    new Rect(chart.x + 12f, chart.y + 12f, chart.width - 24f, 40f),
                    "No midnight samples yet — advance time past a day roll.",
                    wrapLabel);
                return;
            }

            var n = history.Count;
            // Horizontal grid
            for (var g = 0; g <= 4; g++)
            {
                var gy = chart.y + chart.height * (g / 4f);
                GUI.DrawTexture(
                    new Rect(chart.x, gy, chart.width, 1f),
                    _whiteTex,
                    ScaleMode.StretchToFill,
                    false,
                    0f,
                    new Color(1f, 1f, 1f, 0.08f),
                    0f,
                    0f);
            }

            // Vertical grid (day ticks)
            for (var g = 0; g <= 4; g++)
            {
                var gx = chart.x + chart.width * (g / 4f);
                GUI.DrawTexture(
                    new Rect(gx, chart.y, 1f, chart.height),
                    _whiteTex,
                    ScaleMode.StretchToFill,
                    false,
                    0f,
                    new Color(1f, 1f, 1f, 0.06f),
                    0f,
                    0f);
            }

            DrawGraphAxes(chart, history, wrapLabel);

            if (_graphShowStars && stars != null)
                DrawStarMarkers(chart, history, stars, wrapLabel);

            void DrawMetric(bool on, Color color, System.Func<TowerDaySample, float> pick)
            {
                if (!on) return;
                DrawNormalizedSeries(chart, history, pick, color);
            }

            DrawMetric(_graphShowClimate, new Color(0.45f, 0.75f, 1f), s => s.ClimateStep / 4f);
            DrawMetric(_graphShowSpend, new Color(0.55f, 0.9f, 0.55f), s => Mathf.Clamp01((s.SpendMult - 0.6f) / 0.8f));
            DrawMetric(_graphShowVacancy, new Color(1f, 0.75f, 0.4f), s => s.Vacancy);
            DrawMetric(_graphShowPopulation, new Color(0.75f, 0.55f, 1f), s => s.Population);
            DrawMetric(_graphShowIncome, new Color(0.25f, 0.85f, 0.4f), s => s.DailyIncome);
            DrawMetric(_graphShowLosses, new Color(0.95f, 0.3f, 0.25f), s => s.DailyExpense);
            DrawMetric(_graphShowSavings, new Color(1f, 0.85f, 0.25f), s => s.Savings);

            // Latest values strip
            var last = history[n - 1];
            var footer =
                $"Day {last.DayIndex}  ·  Pop {last.Population}  ·  In ${last.DailyIncome:N0}  ·  Loss ${last.DailyExpense:N0}  ·  Cash ${last.Savings:N0}  ·  {last.Stars}★";
            GUI.Label(
                new Rect(panelX + pad, panelY + panelH - 16f, panelW - pad * 2f, 14f),
                footer,
                wrapLabel);
        }

        void DrawGraphAxes(
            Rect chart,
            System.Collections.Generic.IReadOnlyList<TowerDaySample> history,
            GUIStyle wrapLabel)
        {
            if (history == null || history.Count == 0) return;

            var firstDay = history[0].DayIndex;
            var lastDay = history[history.Count - 1].DayIndex;
            var tiny = new GUIStyle(wrapLabel) { fontSize = Mathf.Max(10, wrapLabel.fontSize - 1) };

            // X-axis: day labels (always when history exists).
            GUI.Label(new Rect(chart.x, chart.yMax + 2f, 70f, 16f), $"Day {firstDay}", tiny);
            if (lastDay != firstDay)
            {
                var mid = (firstDay + lastDay) / 2;
                GUI.Label(
                    new Rect(chart.x + chart.width * 0.5f - 28f, chart.yMax + 2f, 70f, 16f),
                    $"Day {mid}",
                    tiny);
                GUI.Label(
                    new Rect(chart.xMax - 70f, chart.yMax + 2f, 70f, 16f),
                    $"Day {lastDay}",
                    tiny);
            }

            GUI.Label(
                new Rect(chart.x + chart.width * 0.5f - 16f, chart.yMax + 14f, 40f, 14f),
                "Day",
                tiny);

            // Y-axis: depends on which value series are selected (stars are markers only).
            var moneyOn = (_graphShowIncome ? 1 : 0) + (_graphShowLosses ? 1 : 0) + (_graphShowSavings ? 1 : 0);
            var otherCount =
                (_graphShowClimate ? 1 : 0) +
                (_graphShowSpend ? 1 : 0) +
                (_graphShowVacancy ? 1 : 0) +
                (_graphShowPopulation ? 1 : 0);
            var valueSeries = moneyOn + otherCount;

            if (valueSeries == 0)
            {
                GUI.Label(new Rect(chart.x - 56f, chart.y + chart.height * 0.5f - 8f, 54f, 16f), "—", tiny);
                return;
            }

            string FormatY(float t01, float max, string kind)
            {
                var v = t01 * max;
                return kind switch
                {
                    "money" => AbbreviateAxisMoney(v),
                    "pop" => Mathf.RoundToInt(v).ToString(),
                    "climate" => ClimateAxisLabel(t01),
                    "spend" => $"{0.6f + t01 * 0.8f:0.00}×",
                    "vacancy" => $"{Mathf.RoundToInt(t01 * 100f)}%",
                    _ => $"{Mathf.RoundToInt(t01 * 100f)}%"
                };
            }

            // Single series → absolute units. Mixed → relative % + scale note.
            string kind;
            float max;
            string axisTitle;
            if (valueSeries == 1 && moneyOn == 1)
            {
                kind = "money";
                max = MaxOfEnabledMoney(history);
                axisTitle = _graphShowIncome && !_graphShowLosses && !_graphShowSavings ? "Income $"
                    : _graphShowLosses && !_graphShowIncome && !_graphShowSavings ? "Losses $"
                    : _graphShowSavings && !_graphShowIncome && !_graphShowLosses ? "Savings $"
                    : "$";
            }
            else if (valueSeries == 1 && _graphShowPopulation)
            {
                kind = "pop";
                max = MaxOf(history, s => s.Population);
                axisTitle = "Pop";
            }
            else if (valueSeries == 1 && _graphShowClimate)
            {
                kind = "climate";
                max = 1f;
                axisTitle = "Climate";
            }
            else if (valueSeries == 1 && _graphShowSpend)
            {
                kind = "spend";
                max = 1f;
                axisTitle = "Spend";
            }
            else if (valueSeries == 1 && _graphShowVacancy)
            {
                kind = "vacancy";
                max = 1f;
                axisTitle = "Vacancy";
            }
            else if (moneyOn > 0 && otherCount == 0)
            {
                // Multiple money series still self-normalize per line; show relative + note.
                kind = "rel";
                max = 1f;
                axisTitle = "Rel %";
            }
            else
            {
                kind = "rel";
                max = 1f;
                axisTitle = "Rel %";
            }

            for (var g = 0; g <= 4; g++)
            {
                var t = 1f - g / 4f; // top = max
                var gy = chart.y + chart.height * (g / 4f) - 7f;
                string label;
                if (kind == "rel")
                    label = $"{Mathf.RoundToInt(t * 100f)}%";
                else
                    label = FormatY(t, Mathf.Max(0.0001f, max), kind);

                GUI.Label(new Rect(chart.x - 56f, gy, 54f, 14f), label, tiny);
            }

            GUI.Label(new Rect(chart.x - 56f, chart.y - 14f, 54f, 14f), axisTitle, tiny);

            if (kind == "rel")
            {
                GUI.Label(
                    new Rect(chart.x, chart.y - 14f, chart.width, 14f),
                    BuildRelativeScaleNote(history),
                    tiny);
            }
        }

        string BuildRelativeScaleNote(System.Collections.Generic.IReadOnlyList<TowerDaySample> history)
        {
            var parts = new System.Collections.Generic.List<string>(6);
            if (_graphShowClimate) parts.Add("Climate 0–4");
            if (_graphShowSpend) parts.Add("Spend 0.6–1.4×");
            if (_graphShowVacancy) parts.Add($"Vacancy max {MaxOf(history, s => s.Vacancy) * 100f:0}%");
            if (_graphShowPopulation) parts.Add($"Pop max {Mathf.RoundToInt(MaxOf(history, s => s.Population))}");
            if (_graphShowIncome) parts.Add($"In max {AbbreviateAxisMoney(MaxOf(history, s => s.DailyIncome))}");
            if (_graphShowLosses) parts.Add($"Loss max {AbbreviateAxisMoney(MaxOf(history, s => s.DailyExpense))}");
            if (_graphShowSavings) parts.Add($"Cash max {AbbreviateAxisMoney(MaxOf(history, s => s.Savings))}");
            if (parts.Count == 0) return string.Empty;
            return "Each line = own max · " + string.Join(" · ", parts);
        }

        float MaxOfEnabledMoney(System.Collections.Generic.IReadOnlyList<TowerDaySample> history)
        {
            var max = 0.0001f;
            if (_graphShowIncome) max = Mathf.Max(max, MaxOf(history, s => s.DailyIncome));
            if (_graphShowLosses) max = Mathf.Max(max, MaxOf(history, s => s.DailyExpense));
            if (_graphShowSavings) max = Mathf.Max(max, MaxOf(history, s => s.Savings));
            return max;
        }

        static float MaxOf(
            System.Collections.Generic.IReadOnlyList<TowerDaySample> history,
            System.Func<TowerDaySample, float> pick)
        {
            var max = 0.0001f;
            if (history == null) return max;
            for (var i = 0; i < history.Count; i++)
            {
                var v = pick(history[i]);
                if (v > max) max = v;
            }

            return max;
        }

        static string AbbreviateAxisMoney(float v)
        {
            var n = Mathf.Abs(v);
            if (n >= 1_000_000f) return $"${v / 1_000_000f:0.#}M";
            if (n >= 10_000f) return $"${v / 1000f:0.#}k";
            return $"${Mathf.RoundToInt(v):N0}";
        }

        static string ClimateAxisLabel(float t01)
        {
            var step = Mathf.Clamp(Mathf.RoundToInt(t01 * 4f), 0, 4);
            return step switch
            {
                0 => "Rec",
                1 => "Slow",
                2 => "Norm",
                3 => "Str",
                _ => "Boom"
            };
        }

        void DrawNormalizedSeries(
            Rect chart,
            System.Collections.Generic.IReadOnlyList<TowerDaySample> history,
            System.Func<TowerDaySample, float> pick,
            Color color)
        {
            if (history == null || history.Count == 0) return;
            var n = history.Count;
            var max = 0.0001f;
            for (var i = 0; i < n; i++)
            {
                var v = pick(history[i]);
                if (v > max) max = v;
            }

            var step = chart.width / Mathf.Max(1, n - 1);
            float X(int i) => chart.x + (n == 1 ? chart.width * 0.5f : i * step);
            float Y(float raw) => chart.yMax - 2f - Mathf.Clamp01(raw / max) * (chart.height - 4f);

            EnsureWhiteTex();
            for (var i = 0; i < n; i++)
            {
                var py = Y(pick(history[i]));
                var px = X(i);
                GUI.DrawTexture(
                    new Rect(px - 1.5f, py - 1.5f, 3f, 3f),
                    _whiteTex,
                    ScaleMode.StretchToFill,
                    false,
                    0f,
                    color,
                    0f,
                    0f);
                if (i > 0)
                {
                    var px0 = X(i - 1);
                    var py0 = Y(pick(history[i - 1]));
                    DrawChartSegment(px0, py0, px, py, color);
                }
            }
        }

        void DrawChartSegment(float x0, float y0, float x1, float y1, Color color)
        {
            EnsureWhiteTex();
            var dx = x1 - x0;
            var dy = y1 - y0;
            var len = Mathf.Sqrt(dx * dx + dy * dy);
            if (len < 0.5f) return;
            var steps = Mathf.Max(1, Mathf.CeilToInt(len / 2f));
            for (var s = 0; s <= steps; s++)
            {
                var t = s / (float)steps;
                var px = Mathf.Lerp(x0, x1, t);
                var py = Mathf.Lerp(y0, y1, t);
                GUI.DrawTexture(
                    new Rect(px - 1f, py - 1f, 2f, 2f),
                    _whiteTex,
                    ScaleMode.StretchToFill,
                    false,
                    0f,
                    color,
                    0f,
                    0f);
            }
        }

        void DrawStarMarkers(
            Rect chart,
            System.Collections.Generic.IReadOnlyList<TowerDaySample> history,
            System.Collections.Generic.IReadOnlyList<StarEarnEvent> events,
            GUIStyle wrapLabel)
        {
            if (history == null || history.Count == 0 || events == null || events.Count == 0)
                return;

            var firstDay = history[0].DayIndex;
            var lastDay = history[history.Count - 1].DayIndex;
            var span = Mathf.Max(1, lastDay - firstDay);
            EnsureWhiteTex();
            var markerColor = new Color(1f, 0.95f, 0.55f, 0.85f);

            foreach (var ev in events)
            {
                if (ev.DayIndex < firstDay || ev.DayIndex > lastDay) continue;
                var t = (ev.DayIndex - firstDay) / (float)span;
                var px = chart.x + t * chart.width;
                GUI.DrawTexture(
                    new Rect(px - 1f, chart.y, 2f, chart.height),
                    _whiteTex,
                    ScaleMode.StretchToFill,
                    false,
                    0f,
                    markerColor,
                    0f,
                    0f);
                GUI.Label(
                    new Rect(px + 2f, chart.y + 2f, 36f, 16f),
                    $"{ev.Stars}★",
                    wrapLabel);
            }
        }

        void DrawMapsLegend(float gap, float barTopY, float barH, GUIStyle wrapLabel, TowerMapController maps)
        {
            var isProfit = maps.Mode == TowerMapMode.Economic &&
                           maps.EconomicView == EconomicMapView.Profit;

            var title = maps.Mode switch
            {
                TowerMapMode.Crime => "Crime",
                TowerMapMode.Noise => "Noise",
                TowerMapMode.Traffic => maps.TrafficWindow == TrafficMapWindow.Today
                    ? "Traffic · Today"
                    : "Traffic · 30-day Avg",
                TowerMapMode.Economic => maps.EconomicView switch
                {
                    EconomicMapView.Profit => "Economic · Profit",
                    EconomicMapView.Demand => "Economic · Demand",
                    _ => "Economic · Blend"
                },
                _ => maps.Mode.ToString()
            };

            var meaning = isProfit
                ? "Red = loss · grey = break-even · green = profit (scaled to today’s tower)"
                : maps.Mode switch
                {
                    TowerMapMode.Crime => "Blue = low floor crime · red = high (matches HUD)",
                    TowerMapMode.Noise => "Blue = quiet · red = louder / bother",
                    TowerMapMode.Traffic => "Green = clear · yellow = waiting · red = jammed",
                    TowerMapMode.Economic => "Blue = low stress · red = high stress",
                    TowerMapMode.Maintenance => "Blue = sound · red = dirty, dark, or broken",
                    _ => "Blue = low · red = high"
                };

            var panelH = 68f;
            var w = 320f;
            var legendY = barTopY + barH + 4f;
            var maxX = Mathf.Max(gap, Screen.width - gap - w);
            var legendX = Mathf.Clamp(Mathf.Max(gap, _infoRect.xMax + 8f), gap, maxX);
            _mapsLegendRect = new Rect(legendX, legendY, w, panelH);
            var collidesWithInfo = _infoRect.width > 0f && _mapsLegendRect.Overlaps(_infoRect);
            var collidesWithRightDock = _dockRect.width > 0f &&
                                        _dockRect.x > Screen.width * 0.5f &&
                                        _mapsLegendRect.Overlaps(_dockRect);
            if (collidesWithInfo || collidesWithRightDock)
            {
                var belowX = Mathf.Clamp(_infoRect.width > 0f ? _infoRect.x : gap, gap, maxX);
                var belowY = _infoRect.width > 0f ? _infoRect.yMax + 4f : legendY;
                _mapsLegendRect = HudFloatingPanel.SoftClamp(
                    new Rect(belowX, belowY, w, panelH),
                    Screen.width,
                    Screen.height);
            }
            GUI.Box(_mapsLegendRect, GUIContent.none);

            var pad = 8f;
            var y = _mapsLegendRect.y + 4f;
            GUI.Label(
                new Rect(_mapsLegendRect.x + pad, y, w - pad * 2f, 16f),
                title,
                wrapLabel);
            y += 16f;
            GUI.Label(
                new Rect(_mapsLegendRect.x + pad, y, w - pad * 2f, 14f),
                meaning,
                wrapLabel);
            y += 15f;

            const int swatches = 20;
            var barX = _mapsLegendRect.x + pad;
            var barW = w - pad * 2f;
            var swW = barW / swatches;
            var barY = y;
            var barHgt = 10f;
            for (var i = 0; i < swatches; i++)
            {
                Color c;
                if (isProfit)
                {
                    // −1 … 0 … +1 across the bar
                    var signed = (i / (float)(swatches - 1)) * 2f - 1f;
                    if (!HeatmapColors.TryProfitColor(signed, out c))
                        c = HeatmapColors.Grey;
                }
                else
                {
                    var t = i / (float)(swatches - 1);
                    c = t <= 0.001f ? HeatmapColors.Grey : HeatmapColors.RiskColor(t);
                }

                var prev = GUI.color;
                GUI.color = new Color(c.r, c.g, c.b, 1f);
                GUI.DrawTexture(new Rect(barX + i * swW, barY, swW + 0.5f, barHgt), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            y = barY + barHgt + 2f;
            var labelStyle = wrapLabel;
            if (isProfit)
            {
                GUI.Label(new Rect(barX, y, barW * 0.4f, 14f), "−100 loss", labelStyle);
                GUI.Label(new Rect(barX + barW * 0.42f, y, barW * 0.16f, 14f), "0", labelStyle);
                GUI.Label(new Rect(barX + barW * 0.55f, y, barW * 0.45f, 14f), "+100 profit", labelStyle);
            }
            else
            {
                GUI.Label(new Rect(barX, y, 40f, 14f), "0", labelStyle);
                GUI.Label(new Rect(barX + barW - 36f, y, 36f, 14f), "100", labelStyle);
            }
        }

        void DrawInfoDropdown(
            float right,
            float gap,
            float barTopY,
            float barH,
            float barWidth,
            GUIStyle wrapLabel,
            AgentSystem agents,
            int population,
            float averageStress)
        {
            var lines = new List<string>();
            switch (_infoPanel)
            {
                case TopInfoPanel.Shops:
                {
                    var economy = simulation?.Economy;
                    if (economy != null)
                    {
                        lines.Add($"Shops yday {economy.LastShopVisitsYesterday}");
                        lines.Add($"Shops ~{economy.AverageShopVisitsLast7Days:0.#}/d");
                    }
                    var demand = simulation?.ShopDemand;
                    if (demand != null)
                    {
                        var snapshot = demand.Snapshot;
                        var families = new[]
                        {
                            ShopDemandFamily.Food,
                            ShopDemandFamily.Retail
                        };
                        var tiers = new[]
                        {
                            ShopDemandTier.Budget,
                            ShopDemandTier.Mid,
                            ShopDemandTier.Premium
                        };
                        foreach (var family in families)
                        foreach (var tier in tiers)
                            lines.Add(ShopDemandFormat.PoolLine(
                                family,
                                tier,
                                snapshot.Pool(family, tier)));
                    }
                    break;
                }
                case TopInfoPanel.Elev:
                {
                    var elev = simulation?.Elevators;
                    if (elev != null)
                    {
                        lines.Add($"El yday {elev.PassengersYesterday}");
                        lines.Add($"El ~{elev.AveragePassengersLast7Days:0.#}/d");
                        lines.Add($"Wait yday {elev.AvgWaitYesterday:0.#}m");
                        lines.Add($"Wait ~{elev.AverageWaitLast7Days:0.#}m");
                    }
                    break;
                }
                case TopInfoPanel.Tower:
                {
                    var pop = agents != null ? agents.Population : population;
                    var stress = agents != null ? agents.AverageStress : averageStress;
                    lines.Add($"Pop {pop}");
                    lines.Add($"Stress {stress:0}");
                    lines.Add($"Crime {simulation?.Crime?.AverageCrime ?? 0f:0}");
                    lines.Add(FormatHealthBarText());
                    if (agents?.Agents != null)
                    {
                        var inTower = 0;
                        var outside = 0;
                        foreach (var agent in agents.Agents)
                        {
                            if (agent == null || agent.Role != AgentRole.CondoResident || !agent.HasMovedIn)
                                continue;
                            if (agent.JobKind == CondoJobKind.InTower) inTower++;
                            else if (agent.JobKind == CondoJobKind.Outside) outside++;
                        }

                        if (inTower + outside > 0)
                            lines.Add($"Condo jobs: {inTower} in-tower / {outside} outside");
                    }
                    break;
                }
            }

            if (lines.Count == 0)
            {
                _infoPanel = TopInfoPanel.None;
                return;
            }

            var dropW = Mathf.Min(280f, barWidth);
            var dropH = 8f + lines.Count * 18f + 8f;
            _infoDropdownRect = new Rect(right - dropW, barTopY + barH, dropW, dropH);
            GUI.Box(_infoDropdownRect, GUIContent.none);
            var ly = _infoDropdownRect.y + 6f;
            foreach (var line in lines)
            {
                GUI.Label(
                    new Rect(_infoDropdownRect.x + 8f, ly, dropW - 16f, 18f),
                    line,
                    wrapLabel);
                ly += 18f;
            }
        }

        /// <summary>
        /// Draws all <see cref="StarSystem.StarSlots"/> stars: grey until earned, gold when earned.
        /// Returns the next x after the track (+ trailing gap).
        /// </summary>
        static float DrawStarTrack(float x, float y, float lineH, int earnedStars)
        {
            const float starW = 16f;
            var gold = new Color(1f, 0.84f, 0.2f, 1f);
            var grey = new Color(0.42f, 0.42f, 0.42f, 1f);
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };

            var filled = Mathf.Clamp(earnedStars, 0, StarSystem.StarSlots);
            for (var i = 1; i <= StarSystem.StarSlots; i++)
            {
                style.normal.textColor = i <= filled ? gold : grey;
                GUI.Label(new Rect(x, y - 1f, starW, lineH), "★", style);
                x += starW;
            }

            return x + 10f;
        }

        void DrawBuildDock(GUIStyle iconStyle, GUIStyle title, GUIStyle label)
        {
            FitDockHeightToContent();
            _dockRect = HudFloatingPanel.SoftClamp(_dockRect, Screen.width, Screen.height);
            _panelRect = _dockRect;
            GUI.Box(_dockRect, GUIContent.none);

            var grip = new Rect(_dockRect.x, _dockRect.y, _dockRect.width, BuildDockGripHeight);
            var resetW = 48f;
            var dragGrip = new Rect(grip.x, grip.y, Mathf.Max(24f, grip.width - resetW - 6f), grip.height);
            var wasDragging = _dockDragging;
            if (HudFloatingPanel.DragGrip(
                    dragGrip,
                    ref _dockRect,
                    Screen.width,
                    Screen.height,
                    ref _dockDragging,
                    ref _dockDragOffset) &&
                wasDragging &&
                !_dockDragging)
                HudFloatingPanel.SaveRect(BuildDockPrefsKey, _dockRect);

            EnsureWhiteTex();
            GUI.DrawTexture(
                grip,
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                new Color(0.18f, 0.16f, 0.13f, 0.92f),
                0f,
                0f);
            GUI.Label(new Rect(grip.x + 8f, grip.y + 3f, grip.width - resetW - 56f, 18f), "Build", title);
            if (GUI.Button(new Rect(grip.xMax - resetW - 52f, grip.y + 3f, 44f, 18f), "Tiers"))
                ToggleClassTierDock();
            if (GUI.Button(new Rect(grip.xMax - resetW - 4f, grip.y + 3f, resetW, 18f), "Reset"))
                ResetBuildMenuLayout();

            var cx = _dockRect.x + BuildPanelPad;
            var cy = _dockRect.y + BuildDockGripHeight + BuildPanelPad;
            cy = DrawToolIcons(cx, cy, iconStyle);
            cy += 2f;
            cy = DrawFamilyIcons(cx, cy, iconStyle);
            cy += TowerBulkOpsHudLayout.SectionGap;
            DrawBulkOpsStrip(cx, cy, _dockRect.width - BuildPanelPad * 2f, label);
        }

        void DrawBulkOpsStrip(float cx, float cy, float inner, GUIStyle label)
        {
            if (build?.Grid == null)
                return;

            var enabled = GUI.enabled;
            GUI.enabled = build.Grid.HasLobby;

            const float gap = 3f;
            var labels = new[] { "Staff", "Repair", "Off Hi", "Hot Hi", "Con Hi" };
            var bw = (inner - gap * (labels.Length - 1)) / labels.Length;
            for (var i = 0; i < labels.Length; i++)
            {
                var rect = new Rect(cx + i * (bw + gap), cy, bw, TowerBulkOpsHudLayout.ButtonRowHeight);
                if (!GUI.Button(rect, labels[i]))
                    continue;

                TowerBulkOpsHudResult result = i switch
                {
                    0 => TowerBulkOpsHudActions.AutoStaff(build.Grid),
                    1 => TowerBulkOpsHudActions.RepairAll(build.Grid, build.Wallet),
                    2 => TowerBulkOpsHudActions.SetCategoryHigh(build.Grid, RoomCategory.Office),
                    3 => TowerBulkOpsHudActions.SetCategoryHigh(build.Grid, RoomCategory.Hotel),
                    4 => TowerBulkOpsHudActions.SetCategoryHigh(build.Grid, RoomCategory.Condo),
                    _ => TowerBulkOpsHudResult.Empty(string.Empty)
                };

                if (result.RoomsAffected > 0 || result.DollarsSpent > 0)
                    build.NotifyHudBulkMutation();

                ShowBulkOpsStatus(result.Summary);
            }

            GUI.enabled = enabled;

            if (string.IsNullOrEmpty(_bulkOpsStatus) || Time.realtimeSinceStartup > _bulkOpsStatusUntil)
                return;

            cy += TowerBulkOpsHudLayout.ButtonRowHeight + 2f;
            var statusStyle = new GUIStyle(label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = new Color(0.75f, 0.72f, 0.65f, 1f) }
            };
            GUI.Label(new Rect(cx, cy, inner, TowerBulkOpsHudLayout.StatusRowHeight), _bulkOpsStatus, statusStyle);
        }

        void ShowBulkOpsStatus(string message)
        {
            if (string.IsNullOrEmpty(message))
                return;
            _bulkOpsStatus = message;
            _bulkOpsStatusUntil = Time.realtimeSinceStartup + BulkOpsStatusSeconds;
        }

        void DrawFamilyPopout(GUIStyle iconStyle, GUIStyle title, GUIStyle label, StarSystem stars)
        {
            var active = ActiveCatalogFamily();
            if (active == null)
            {
                _popoutRect = Rect.zero;
                return;
            }

            if (FamilyUsesSubgroups(active.Family))
                _expandedShopSubgroup = ResolveBuildMenuSubgroup(active, _expandedShopSubgroup);

            var popoutSize = PopoutSize(active);
            var side = BuildMenuPopoutLayout.ChooseSide(_dockRect, popoutSize, Screen.width, BuildPopoutGap);
            _popoutRect = HudFloatingPanel.SoftClamp(
                BuildMenuPopoutLayout.Place(_dockRect, popoutSize, side, BuildPopoutGap),
                Screen.width,
                Screen.height);

            GUI.Box(_popoutRect, GUIContent.none);
            var cx = _popoutRect.x + BuildPanelPad;
            var cy = _popoutRect.y + BuildPanelPad;
            var inner = _popoutRect.width - BuildPanelPad * 2f;
            GUI.Label(new Rect(cx, cy, inner, 20f), active.Label, title);
            cy += 24f;

            if (FamilyUsesSubgroups(active.Family))
            {
                cy = DrawIconRow(
                    cy,
                    active.Subgroups.Count,
                    MenuStripColumns,
                    i =>
                    {
                        var subgroup = active.Subgroups[i];
                        var selected = _expandedShopSubgroup == subgroup.Subgroup;
                        var tip =
                            $"Folder · {subgroup.Label}\nOpens this category — then click a room icon below to build.";
                        if (DrawFolderPictureButton(
                                IconRect(cx, cy, i, MenuStripColumns),
                                MenuIconIdForSubgroup(subgroup.Subgroup),
                                SubgroupGlyph(subgroup.Subgroup),
                                tip,
                                FamilyColor(active.Family),
                                selected,
                                iconStyle))
                            _expandedShopSubgroup = subgroup.Subgroup;
                    });

                cy = DrawSubgroupRoomSpacer(cx, cy, inner, label);

                foreach (var subgroup in active.Subgroups)
                {
                    if (subgroup.Subgroup != _expandedShopSubgroup) continue;
                    DrawRoomIconGrid(cx, cy, iconStyle, subgroup.Rooms, stars);
                    return;
                }
            }
            else
            {
                DrawRoomIconGrid(cx, cy, iconStyle, active.Rooms, stars);
            }
        }

        ClassTierBuildDock _classTierDock;
        RoomTypeSO[] _cachedTierRooms;

        void SyncClassTierBuildDock()
        {
            if (_classTierDock == null) return;

            if (_pauseUi != PauseUiState.Playing)
            {
                if (_classTierDock.Visible)
                    _classTierDock.Visible = false;
                return;
            }

            if (!_classTierDock.Visible)
                return;

            var rect = BuildChromeLayout.PlaceTierDock(
                _dockRect,
                ClassTierBuildDock.PreferredPanelSize,
                new Vector2(Screen.width, Screen.height),
                BuildPopoutGap);
            _classTierDock.SetPanelScreenRect(rect);
            _classTierDock.SyncSelection(build?.SelectedRoomType);
        }

        void ToggleClassTierDock()
        {
            if (_pauseUi != PauseUiState.Playing)
                return;

            if (_classTierDock == null)
            {
                var go = new GameObject("ClassTierBuildDock");
                go.transform.SetParent(transform, false);
                _classTierDock = go.AddComponent<ClassTierBuildDock>();
                _classTierDock.RoomSelected += room =>
                {
                    if (build != null && room != null)
                        build.SetRoomType(room);
                };
            }

            _cachedTierRooms ??= Resources.LoadAll<RoomTypeSO>("Rooms");
            _classTierDock.SetRooms(_cachedTierRooms);
            _classTierDock.SyncSelection(build?.SelectedRoomType);
            _classTierDock.Visible = !_classTierDock.Visible;
            if (_classTierDock.Visible)
                SyncClassTierBuildDock();
        }

        static bool FamilyUsesSubgroups(BuildFamily family) =>
            family == BuildFamily.Shops || family == BuildFamily.Utility || family == BuildFamily.Leisure;

        void DrawBuildInfoPanel(
            GUIStyle title,
            GUIStyle label,
            StarSystem stars,
            AgentSystem agents,
            float row,
            float btnH)
        {
            if (build.SelectedRoom != null)
                return;

            _infoRect = HudFloatingPanel.SoftClamp(_infoRect, Screen.width, Screen.height);
            GUI.Box(_infoRect, GUIContent.none);

            var grip = new Rect(_infoRect.x, _infoRect.y, _infoRect.width, BuildDockGripHeight);
            var wasDragging = _infoDragging;
            if (HudFloatingPanel.DragGrip(
                    grip,
                    ref _infoRect,
                    Screen.width,
                    Screen.height,
                    ref _infoDragging,
                    ref _infoDragOffset) &&
                wasDragging &&
                !_infoDragging)
                HudFloatingPanel.SaveRect(BuildInfoPrefsKey, _infoRect);

            EnsureWhiteTex();
            GUI.DrawTexture(
                grip,
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                new Color(0.18f, 0.16f, 0.13f, 0.92f),
                0f,
                0f);
            GUI.Label(new Rect(grip.x + 8f, grip.y + 3f, grip.width - 16f, 18f), "Info", title);

            var cx = _infoRect.x + BuildPanelPad;
            var cy = _infoRect.y + BuildDockGripHeight + BuildPanelPad;
            var inner = _infoRect.width - BuildPanelPad * 2f;
            var bodyInner = Mathf.Max(1f, inner - 18f);
            DrawCatalogPickInfo(cx, cy, bodyInner, row, label);
        }

        void DrawSelectedRoomBubble(
            GUIStyle label,
            StarSystem stars,
            AgentSystem agents,
            float row,
            float btnH)
        {
            _roomBubbleRect = default;
            var room = build.SelectedRoom;
            _roomBubbleDrag.Sync(room?.InstanceId);
            if (room == null)
                return;

            // Shaft edge-drag / place-extend must reach the tower; hide the bubble while resizing.
            var isElevator = room.Type != null && room.Type.isElevatorShaft;
            if (isElevator && build.IsElevatorResizeInProgress)
                return;

            var cam = Camera.main;
            if (cam == null)
                return;

            const float margin = 8f;
            const float bubblePad = BuildPanelPad;
            const float bubbleWidth = 280f;
            const float tailGap = 6f;
            const float barH = BuildDockGripHeight;
            var bubbleBtnH = Mathf.Max(btnH, RoomBubbleLayout.MinButtonHeight);

            var roomGui = SelectedRoomGuiBounds(cam, room);
            if (roomGui.width <= 0f || roomGui.height <= 0f)
                return;

            var statusLines = CollectSelectedRoomStatusLines(stars, agents);
            var barTitle = statusLines.Count > 0 ? statusLines[0] : string.Empty;
            if (statusLines.Count > 0)
                statusLines.RemoveAt(0);
            var controlsH = EstimateSelectedRoomBubbleControlsHeight(row, bubbleBtnH);
            var reserved = controlsH + bubblePad * 2f + barH;
            var maxContentH = Screen.height - margin * 2f;
            var budget = RoomBubbleLayout.StatusLineBudget(maxContentH, row, reserved);
            var shown = RoomBubbleLayout.VisibleStatusLines(statusLines, budget);

            var statusH = shown.Count * row;
            var contentH = statusH + controlsH + (shown.Count > 0 && controlsH > 0f ? 4f : 0f);
            var bubbleH = barH + bubblePad * 2f + contentH;
            var roomCenterX = roomGui.x + roomGui.width * 0.5f;

            float bubbleX;
            float bubbleY;
            var placeBelow = false;
            var drawTail = true;
            if (isElevator)
            {
                // Park elevator info to the side of the shaft so edge handles stay free.
                bubbleX = roomCenterX < Screen.width * 0.5f
                    ? Screen.width - bubbleWidth - margin
                    : margin;
                var topClear = _topBarRect.height > 0f ? _topBarRect.yMax + margin : margin + 40f;
                bubbleY = Mathf.Clamp(topClear, margin, Screen.height - margin - bubbleH);
                drawTail = false;
            }
            else
            {
                bubbleX = Mathf.Clamp(
                    roomCenterX - bubbleWidth * 0.5f,
                    margin,
                    Screen.width - bubbleWidth - margin);

                placeBelow = roomGui.y - bubbleH - tailGap < margin;
                if (placeBelow)
                    bubbleY = Mathf.Min(roomGui.yMax + tailGap, Screen.height - margin - bubbleH);
                else
                    bubbleY = Mathf.Max(margin, roomGui.y - bubbleH - tailGap);

                bubbleY = Mathf.Clamp(bubbleY, margin, Screen.height - margin - bubbleH);
            }

            var defaultRect = new Rect(bubbleX, bubbleY, bubbleWidth, bubbleH);
            _roomBubbleRect = _roomBubbleDrag.Place(defaultRect, Screen.width, Screen.height);

            // Hide pointer events over the coach chrome so the coach, drawn later, receives them.
            EventType? coachType = null;
            var pointer = Event.current;
            if (GUIUtility.hotControl == 0 &&
                pointer.type is EventType.MouseDown or EventType.MouseUp or EventType.MouseDrag or EventType.ScrollWheel &&
                TutorialChromeContains(pointer.mousePosition))
            {
                coachType = pointer.type;
                pointer.type = EventType.Ignore;
            }

            var blocked = BlocksWorldInput;
            var wasEnabled = GUI.enabled;
            if (blocked)
                GUI.enabled = false;

            if (drawTail && !_roomBubbleDrag.IsMoved)
                DrawRoomBubbleChrome(_roomBubbleRect, roomGui, placeBelow);
            else
                DrawRoomBubbleChromeParked(_roomBubbleRect);

            DrawRoomBubbleBar(RoomBubbleBarRect(_roomBubbleRect), barTitle, label);

            var cx = _roomBubbleRect.x + bubblePad;
            var cy = _roomBubbleRect.y + barH + bubblePad;
            var inner = _roomBubbleRect.width - bubblePad * 2f;
            foreach (var line in shown)
            {
                GUI.Label(new Rect(cx, cy, inner, row), line, label);
                cy += row;
            }

            if (shown.Count > 0 && controlsH > 0f)
                cy += 4f;

            DrawSelectedRoomBubbleControls(cx, ref cy, inner, row, bubbleBtnH, label, stars);

            GUI.enabled = wasEnabled;
            if (coachType.HasValue)
                Event.current.type = coachType.Value;

            if (!blocked &&
                !coachType.HasValue &&
                Event.current.type == EventType.MouseDown &&
                _roomBubbleRect.Contains(Event.current.mousePosition))
                Event.current.Use();
        }

        static Rect RoomBubbleBarRect(Rect popup) =>
            new(popup.x, popup.y, popup.width, BuildDockGripHeight);

        /// <summary>
        /// Bar press, drag and release against the previous frame's popup rect. Must run on every
        /// event before other HUD controls. Returns the event type to restore before the popup draws
        /// when the event was hidden from the controls underneath it.
        /// </summary>
        EventType? HandleRoomBubbleInput()
        {
            var room = build.SelectedRoom;
            _roomBubbleDrag.Sync(room?.InstanceId);
            var id = GUIUtility.GetControlID(FocusType.Passive);

            var blocked = BlocksWorldInput;
            if (blocked)
                _roomBubbleDrag.Release();
            ReleaseRoomBubbleHotControl();
            if (blocked || room == null || _roomBubbleRect.width <= 0f)
                return null;

            var e = Event.current;
            // The coach card paints over the popup, so it keeps the input where they overlap.
            if (!_roomBubbleDrag.IsPressed && TutorialChromeContains(e.mousePosition))
                return null;

            if (_roomBubbleDrag.IsPressed && GUIUtility.hotControl == _roomBubbleHotId)
            {
                if (e.type == EventType.MouseDrag)
                {
                    _roomBubbleDrag.Move(e.mousePosition);
                    e.Use();
                }
                else if (e.rawType == EventType.MouseUp && e.button == 0)
                {
                    _roomBubbleDrag.Release();
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseDown && e.button == 0 &&
                     RoomBubbleBarRect(_roomBubbleRect).Contains(e.mousePosition))
            {
                GUIUtility.hotControl = id;
                _roomBubbleHotId = id;
                _roomBubbleDrag.Press(e.mousePosition, _roomBubbleRect.position);
                e.Use();
            }

            ReleaseRoomBubbleHotControl();

            var type = e.type;
            if (GUIUtility.hotControl != 0 ||
                type is not (EventType.MouseDown or EventType.MouseUp or EventType.MouseDrag or EventType.ScrollWheel) ||
                !_roomBubbleRect.Contains(e.mousePosition))
                return null;

            e.type = EventType.Ignore;
            return type;
        }

        void ReleaseRoomBubbleHotControl()
        {
            if (_roomBubbleHotId == 0 || _roomBubbleDrag.IsPressed)
                return;
            if (GUIUtility.hotControl == _roomBubbleHotId)
                GUIUtility.hotControl = 0;
            _roomBubbleHotId = 0;
        }

        void DrawRoomBubbleBar(Rect bar, string title, GUIStyle label)
        {
            EnsureWhiteTex();
            var edge = new Color(0.42f, 0.38f, 0.32f, 0.95f);
            GUI.DrawTexture(bar, _whiteTex, ScaleMode.StretchToFill, false, 0f, new Color(0.26f, 0.23f, 0.19f, 0.98f), 0f, 0f);
            DrawRoomBubbleOutline(bar, edge);

            var style = new GUIStyle(label)
            {
                wordWrap = false,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            GUI.Label(new Rect(bar.x + 8f, bar.y, bar.width - 40f, bar.height), title, style);

            var gripX = bar.xMax - 22f;
            for (var i = 0; i < 3; i++)
                GUI.DrawTexture(new Rect(gripX, bar.y + 7f + i * 4f, 12f, 2f), _whiteTex, ScaleMode.StretchToFill, false, 0f, edge, 0f, 0f);
        }

        void DrawRoomBubbleChromeParked(Rect bubble)
        {
            EnsureWhiteTex();
            var edge = new Color(0.42f, 0.38f, 0.32f, 0.95f);
            GUI.DrawTexture(
                bubble,
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                RoomBubbleLayout.PanelColor,
                0f,
                0f);
            DrawRoomBubbleOutline(bubble, edge);
        }

        static Rect SelectedRoomGuiBounds(Camera cam, RoomInstance room)
        {
            var size = room.Size.x > 0 && room.Size.y > 0 ? room.Size : room.Type.size;
            var bl = TrophyRoomDisplay.WorldToGuiPoint(cam, new Vector3(room.Origin.x, room.Origin.y, 0f));
            var tr = TrophyRoomDisplay.WorldToGuiPoint(
                cam,
                new Vector3(room.Origin.x + size.x, room.Origin.y + size.y, 0f));
            var xMin = Mathf.Min(bl.x, tr.x);
            var xMax = Mathf.Max(bl.x, tr.x);
            var yMin = Mathf.Min(bl.y, tr.y);
            var yMax = Mathf.Max(bl.y, tr.y);
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        void DrawRoomBubbleChrome(Rect bubble, Rect roomGui, bool tailBelowBubble)
        {
            EnsureWhiteTex();
            var edge = new Color(0.42f, 0.38f, 0.32f, 0.95f);
            GUI.DrawTexture(
                bubble,
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                RoomBubbleLayout.PanelColor,
                0f,
                0f);

            DrawRoomBubbleOutline(bubble, edge);

            var roomCenter = new Vector2(roomGui.x + roomGui.width * 0.5f, roomGui.y + roomGui.height * 0.5f);
            var tailW = 14f;
            var tailH = 8f;
            Rect tail;
            if (tailBelowBubble)
                tail = new Rect(
                    Mathf.Clamp(roomCenter.x - tailW * 0.5f, bubble.x + 8f, bubble.xMax - tailW - 8f),
                    bubble.y - tailH,
                    tailW,
                    tailH);
            else
                tail = new Rect(
                    Mathf.Clamp(roomCenter.x - tailW * 0.5f, bubble.x + 8f, bubble.xMax - tailW - 8f),
                    bubble.yMax,
                    tailW,
                    tailH);
            GUI.DrawTexture(tail, _whiteTex, ScaleMode.StretchToFill, false, 0f, RoomBubbleLayout.PanelColor, 0f, 0f);
        }

        void DrawRoomBubbleOutline(Rect r, Color edge)
        {
            var t = 1f;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), _whiteTex, ScaleMode.StretchToFill, false, 0f, edge, 0f, 0f);
            GUI.DrawTexture(
                new Rect(r.x, r.yMax - t, r.width, t),
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                edge,
                0f,
                0f);
            GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), _whiteTex, ScaleMode.StretchToFill, false, 0f, edge, 0f, 0f);
            GUI.DrawTexture(
                new Rect(r.xMax - t, r.y, t, r.height),
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                edge,
                0f,
                0f);
        }

        List<string> CollectSelectedRoomStatusLines(StarSystem stars, AgentSystem agents)
        {
            var lines = new List<string>();
            var selection = build.GetSelectionSummary();
            if (selection != null)
            {
                foreach (var line in selection.Split('\n'))
                {
                    if (!string.IsNullOrEmpty(line))
                        lines.Add(line);
                }
            }

            var starsNow = stars?.CurrentStars ?? simulation?.Stars?.CurrentStars ?? 0;
            foreach (var line in RoomEconomyFormat.SelectedUnitLines(
                         build.SelectedRoom,
                         agents?.Agents,
                         simulation?.Economy,
                         simulation?.ShopDemand,
                         ShopDemandFormat.CountOpenShopsInPool(
                             build.Grid?.Rooms,
                             build.SelectedRoom?.Type),
                         starsNow,
                         simulation?.Climate?.SpendMultiplier ?? 1f,
                         simulation?.MacroEconomy?.LivingPulseMult ?? 1f,
                         simulation?.MacroEconomy?.CommercialPulseMult ?? 1f))
                lines.Add(line);

            var fitWarn = RoomEconomyFormat.FloorFitWarningOrNull(
                build.SelectedRoom?.Type,
                build.SelectedRoom?.Origin.y ?? 0,
                starsNow);
            if (fitWarn != null)
                lines.Add(fitWarn);

            foreach (var line in ConferenceSelectionLines(build.SelectedRoom))
                lines.Add(line);

            return lines;
        }

        float EstimateSelectedRoomBubbleControlsHeight(float row, float btnH)
        {
            var room = build.SelectedRoom;
            if (room == null)
                return 0f;

            var h = 0f;

            if (BuildController.IsStaffedServiceRoom(room.Type))
                h += EstimateStaffStepperHeight(row, btnH);

            if (PricePricing.IsPricedRoom(room.Type))
                h += row + btnH + 2f + row + 4f;

            h += EstimatePowerSelectionLinesHeight(row, btnH);

            var elevStatus = build.GetElevatorStatusText();
            if (elevStatus != null)
            {
                h += row;
                var simElev = simulation?.Elevators?.FindByRoomId(room.InstanceId);
                if (simElev != null)
                {
                    foreach (var _ in ElevatorTrafficLines(simElev))
                        h += row;
                    h += btnH;
                }
            }

            if (room.Type?.id == TrophyRoomDisplay.RoomTypeId)
                h += btnH + 4f;

            if (room.Sick)
                h += row;

            if (room.Type?.id == EconomySystem.ResearchId)
                h += row * 2f;

            return h;
        }

        float EstimateStaffStepperHeight(float row, float btnH)
        {
            var room = build.SelectedRoom;
            var maxStaff = RoomInstance.MaxStaffForType(room.Type);
            const float gap = 4f;
            var perRow = maxStaff > 5 ? 6 : maxStaff + 1;
            var totalRows = (maxStaff / perRow) + 1;
            return row + totalRows * btnH + (totalRows - 1) * gap + 4f;
        }

        float EstimatePowerSelectionLinesHeight(float row, float btnH)
        {
            var room = build.SelectedRoom;
            if (room?.Type == null)
                return 0f;

            var typeId = room.Type.id;
            if (typeId == "service_power")
            {
                var h = row;
                if (room.UtilityLevel < 6)
                    h += btnH + 4f;
                return h;
            }

            if (typeId == "service_pump" || typeId == "service_treatment")
            {
                var h = row;
                if (room.UtilityLevel < 3)
                    h += btnH + 4f;
                return h;
            }

            var cost = PowerSystem.Cost(room.Type);
            return cost > 0 ? row : 0f;
        }

        void DrawSelectedRoomBubbleControls(
            float cx,
            ref float cy,
            float inner,
            float row,
            float btnH,
            GUIStyle label,
            StarSystem stars)
        {
            if (BuildController.IsStaffedServiceRoom(build.SelectedRoom?.Type))
                cy = DrawStaffStepper(cx, cy, inner, btnH, row, label);

            if (PricePricing.IsPricedRoom(build.SelectedRoom?.Type))
                cy = DrawPriceTierButtons(cx, cy, inner, btnH, row, label, stars);

            cy = DrawPowerSelectionLines(cx, cy, inner, btnH, row, label);

            var elevStatus = build.GetElevatorStatusText();
            if (elevStatus != null)
            {
                GUI.Label(new Rect(cx, cy, inner, row), $"Elevator: {elevStatus}", label);
                cy += row;
                var simElev = simulation?.Elevators?.FindByRoomId(build.SelectedRoom.InstanceId);
                if (simElev != null)
                {
                    foreach (var line in ElevatorTrafficLines(simElev))
                    {
                        GUI.Label(new Rect(cx, cy, inner, row), line, label);
                        cy += row;
                    }

                    var inMaint = simElev.InMaintenance;
                    var maintLabel = inMaint ? "Exit Maintenance" : "Enter Maintenance";
                    if (GUI.Button(new Rect(cx, cy, inner, btnH), maintLabel))
                        build.TrySetSelectedElevatorMaintenance(!inMaint);
                    cy += btnH;
                }
            }

            if (build.SelectedRoom?.Type?.id == TrophyRoomDisplay.RoomTypeId)
            {
                if (GUI.Button(new Rect(cx, cy, inner, btnH), "View trophies"))
                    OpenTrophyGallery();
                cy += btnH + 4f;
            }

            if (build.SelectedRoom?.Sick == true)
            {
                GUI.Label(new Rect(cx, cy, inner, row), HealthHudFormat.WaitingOnDoctor, label);
                cy += row;
            }

            if (build.SelectedRoom?.Type?.id == EconomySystem.ResearchId)
            {
                GUI.Label(
                    new Rect(cx, cy, inner, row * 2f),
                    "Use Research in the top bar to start or pause projects.",
                    label);
                cy += row * 2f;
            }
        }

        void DrawCatalogPickInfo(float cx, float cy, float inner, float row, GUIStyle label)
        {
            var room = build.CurrentTool == BuildTool.PlaceRoom ? build.SelectedRoomType : null;
            var starsNow = simulation?.Stars?.CurrentStars ?? 0;
            if (room != null)
            {
                GUI.Label(new Rect(cx, cy, inner, row), room.displayName, label);
                cy += row;
                foreach (var economyLine in SelectedEconomyLines(room))
                {
                    GUI.Label(new Rect(cx, cy, inner, row), economyLine, label);
                    cy += row;
                }

                if (build.HoverCell.HasValue)
                {
                    var ghostWarn = RoomEconomyFormat.FloorFitWarningOrNull(
                        room, build.HoverCell.Value.y, starsNow);
                    if (ghostWarn != null)
                    {
                        GUI.Label(new Rect(cx, cy, inner, row), ghostWarn, label);
                        cy += row;
                    }
                }

                GUI.Label(new Rect(cx, cy, inner, row), $"Size {room.size.x}x{room.size.y}", label);
                cy += row;
            }
            else if (build.CurrentTool != BuildTool.Select)
            {
                GUI.Label(new Rect(cx, cy, inner, row), build.CurrentTool.ToString(), label);
                cy += row;
            }
            else
            {
                GUI.Label(new Rect(cx, cy, inner, row), "Select a tool or room.", label);
                cy += row;
            }

            var help = string.IsNullOrEmpty(build.HelpText) ? "Pick an icon to start building." : build.HelpText;
            var helpHeight = Mathf.Clamp(label.CalcHeight(new GUIContent(help), inner), row, row * 4f);
            GUI.Label(new Rect(cx, cy + 4f, inner, helpHeight), help, label);

            var belowHelpY = cy + helpHeight + 8f;
            if (build.HasLandSelection)
            {
                if (GUI.Button(new Rect(cx, belowHelpY, 80f, row), "Buy"))
                    build.TryBuySelectedLand();
                belowHelpY += row + 8f;
            }

            if (!build.HoverCell.HasValue) return;
            var c = build.HoverCell.Value;
            var floorLabel = c.y > 0 ? c.y.ToString() : c.y < 0 ? $"B{-c.y}" : "G";
            GUI.Label(new Rect(cx, belowHelpY, inner, row), $"Cell: ({c.x}, floor {floorLabel})", label);
        }

        float DrawFamilyIcons(float cx, float cy, GUIStyle iconStyle)
        {
            return DrawIconRow(
                cy,
                VisibleCatalog.Count,
                MenuStripColumns,
                i =>
                {
                    var family = VisibleCatalog[i];
                    var selected = _expandedFamily == family.Family;
                    var tip = $"{family.Label}\nClick to {(selected ? "collapse" : "expand")}";
                    var iconRect = IconRect(cx, cy, i, MenuStripColumns);
                    RememberTutorialFamilyRect(family.Family, iconRect);
                    if (DrawPictureButton(
                            iconRect,
                            MenuIconIdForFamily(family.Family),
                            FamilyGlyph(family.Family),
                            tip,
                            FamilyColor(family.Family),
                            selected,
                            enabled: true,
                            iconStyle))
                    {
                        _expandedFamily = selected ? null : family.Family;
                        _expandedShopSubgroup = null;
                    }
                });
        }

        BuildCatalogFamily ActiveCatalogFamily()
        {
            if (!_expandedFamily.HasValue)
                return null;

            foreach (var family in VisibleCatalog)
                if (family.Family == _expandedFamily)
                    return family;
            return null;
        }

        static Vector2 PopoutSize(BuildCatalogFamily active)
        {
            var usesSubgroups = FamilyUsesSubgroups(active.Family);
            var count = usesSubgroups
                ? active.Subgroups.Count
                : active.Rooms.Count;
            if (usesSubgroups)
            {
                var maxRooms = 0;
                foreach (var subgroup in active.Subgroups)
                    maxRooms = Mathf.Max(maxRooms, subgroup.Rooms.Count);
                count += maxRooms;
            }

            var rows = Mathf.Max(1, Mathf.CeilToInt(count / (float)MenuStripColumns));
            var width = BuildPanelPad * 2f
                        + MenuStripColumns * MenuIconSize
                        + (MenuStripColumns - 1) * MenuIconGap;
            var height = BuildPanelPad * 2f
                         + 24f
                         + rows * MenuIconSize
                         + Mathf.Max(0, rows - 1) * MenuIconGap
                         + 8f;
            if (usesSubgroups)
                height += SubgroupRoomSpacerHeight;
            return new Vector2(width, height);
        }

        void ClearTutorialHighlightRects()
        {
            _tutorialHasLobbyTool = false;
            _tutorialHasLivingOffice = false;
            _tutorialHasLivingHotel = false;
            _tutorialHasLivingCondo = false;
            _tutorialHasTransitFamily = false;
            _tutorialHasStairsTool = false;
            _tutorialHasElevatorTool = false;
        }

        void RememberTutorialFamilyRect(BuildFamily family, Rect rect)
        {
            switch (family)
            {
                case BuildFamily.Office:
                    _tutorialLivingOfficeRect = rect;
                    _tutorialHasLivingOffice = true;
                    break;
                case BuildFamily.Hotel:
                    _tutorialLivingHotelRect = rect;
                    _tutorialHasLivingHotel = true;
                    break;
                case BuildFamily.Condo:
                    _tutorialLivingCondoRect = rect;
                    _tutorialHasLivingCondo = true;
                    break;
                case BuildFamily.Transit:
                    _tutorialTransitFamilyRect = rect;
                    _tutorialHasTransitFamily = true;
                    break;
            }
        }

        void RememberTutorialRoomRect(RoomTypeSO room, Rect rect)
        {
            if (room == null) return;
            if (room.isStairs)
            {
                _tutorialStairsToolRect = rect;
                _tutorialHasStairsTool = true;
                return;
            }

            if (!room.isElevatorShaft) return;

            // Prefer the starter (non-express/service) shaft for the coach pulse.
            var id = room.id ?? string.Empty;
            var isSpecial = id.Contains("express") || id.Contains("service");
            if (!_tutorialHasElevatorTool || !isSpecial)
            {
                _tutorialElevatorToolRect = rect;
                _tutorialHasElevatorTool = true;
            }
        }

        void DrawTutorialCoach(GUIStyle title, GUIStyle label)
        {
            var director = TutorialDirector;
            if (director == null || !director.IsActive)
            {
                _tutorialCoachPinned = false;
                _tutorialDragging = false;
                _tutorialCardStepSeen = TutorialStep.Inactive;
                _tutorialCoachRect = default;
                _tutorialWorldHintRect = default;
                return;
            }

            if (_pauseUi != PauseUiState.Playing) return;
            if (GameSession.HasRestoreFallbackNotice) return;
            if (_rewardTutorialGate.IsModalOpen) return;
            if (_trophyGalleryModal.IsOpen) return;

            var highlight = director.GetHighlight();
            var intro = director.AwaitingContinue;
            var step = director.CurrentStep;
            if (step != _tutorialCardStepSeen)
            {
                if (intro)
                {
                    _tutorialCardDockBlend = 0f;
                    _tutorialCoachPinned = false;
                }
                else if (!_tutorialCoachPinned &&
                         HudFloatingPanel.TryLoadRect(TutorialCoachPrefsKey, out var saved))
                {
                    _tutorialCoachRect = saved;
                    _tutorialCoachPinned = true;
                    _tutorialCardDockBlend = 1f;
                }

                _tutorialCardStepSeen = step;
            }

            var dockTarget = intro ? 0f : 1f;
            if (!_tutorialCoachPinned)
            {
                var slideSpeed = 1f / Mathf.Max(0.05f, TutorialHudChrome.DockSlideSeconds);
                _tutorialCardDockBlend = Mathf.MoveTowards(
                    _tutorialCardDockBlend,
                    dockTarget,
                    Time.unscaledDeltaTime * slideSpeed);
            }
            else if (!intro)
            {
                _tutorialCardDockBlend = 1f;
            }

            if (!intro)
            {
                DrawTutorialTargetPulses(highlight.Target);
                DrawTutorialWorldHint(highlight.Target, label);
            }

            if (string.IsNullOrEmpty(highlight.Title) && string.IsNullOrEmpty(highlight.Body))
                return;

            EnsureWhiteTex();
            var introRect = TutorialHudChrome.IntroCardRect(Screen.width, Screen.height);
            var dockRect = TutorialHudChrome.DockedCardRect(Screen.width, Screen.height);
            var defaultCard = TutorialHudChrome.LerpCardRect(introRect, dockRect, _tutorialCardDockBlend);
            // Extra height for the drag grip strip (like Build / Info panels).
            defaultCard.height += TutorialCoachGripHeight;

            if (!_tutorialCoachPinned)
            {
                _tutorialCoachRect = defaultCard;
            }
            else
            {
                _tutorialCoachRect.width = defaultCard.width;
                _tutorialCoachRect.height = defaultCard.height;
            }

            _tutorialCoachRect = HudFloatingPanel.SoftClamp(
                _tutorialCoachRect,
                Screen.width,
                Screen.height);

            var card = _tutorialCoachRect;
            var grip = new Rect(card.x, card.y, card.width, TutorialCoachGripHeight);
            var wasDragging = _tutorialDragging;
            if (HudFloatingPanel.DragGrip(
                    grip,
                    ref _tutorialCoachRect,
                    Screen.width,
                    Screen.height,
                    ref _tutorialDragging,
                    ref _tutorialDragOffset))
            {
                _tutorialCoachPinned = true;
                card = _tutorialCoachRect;
                grip = new Rect(card.x, card.y, card.width, TutorialCoachGripHeight);
                if (wasDragging && !_tutorialDragging)
                    HudFloatingPanel.SaveRect(TutorialCoachPrefsKey, _tutorialCoachRect);
            }

            var compact = _tutorialCardDockBlend > 0.55f;
            var body = new Rect(card.x, card.y + TutorialCoachGripHeight, card.width, card.height - TutorialCoachGripHeight);

            GUI.DrawTexture(
                card,
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                TutorialHudChrome.CardFill,
                0f,
                0f);
            GUI.DrawTexture(
                grip,
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                new Color(0.18f, 0.16f, 0.13f, 0.92f),
                0f,
                0f);
            DrawTutorialRectOutline(card, TutorialHudChrome.CardBorder, 2f);

            var gripLabel = new GUIStyle(title)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft
            };
            gripLabel.normal.textColor = TutorialHudChrome.TitleText;
            GUI.Label(new Rect(grip.x + 8f, grip.y, grip.width - 56f, grip.height), "Tutorial · drag", gripLabel);
            if (GUI.Button(new Rect(grip.xMax - 52f, grip.y + 2f, 48f, grip.height - 4f), "Reset"))
            {
                HudFloatingPanel.ClearRect(TutorialCoachPrefsKey);
                _tutorialCoachPinned = false;
                _tutorialCardDockBlend = intro ? 0f : 1f;
                _tutorialCoachRect = defaultCard;
            }

            var titleStyle = new GUIStyle(title)
            {
                fontSize = compact ? 13 : 16,
                wordWrap = true
            };
            titleStyle.normal.textColor = TutorialHudChrome.TitleText;
            var bodyStyle = new GUIStyle(label)
            {
                fontSize = compact ? 11 : 13,
                wordWrap = true
            };
            bodyStyle.normal.textColor = TutorialHudChrome.BodyText;

            var pad = compact ? 10f : 16f;
            var inner = body.width - pad * 2f;
            var cy = body.y + (compact ? 8f : 14f);
            GUI.Label(new Rect(body.x + pad, cy, inner, compact ? 20f : 26f), highlight.Title ?? string.Empty, titleStyle);
            cy += compact ? 22f : 30f;
            var bodyH = compact ? 40f : 58f;
            GUI.Label(new Rect(body.x + pad, cy, inner, bodyH), highlight.Body ?? string.Empty, bodyStyle);

            var btnH = compact ? 24f : 30f;
            var btnY = body.yMax - btnH - (compact ? 8f : 12f);
            if (intro)
            {
                var gap = 8f;
                var btnW = (inner - gap) * 0.5f;
                if (GUI.Button(new Rect(body.x + pad, btnY, btnW, btnH), "Skip"))
                {
                    _tutorialCardDockBlend = 0f;
                    _tutorialCoachPinned = false;
                    director.Skip();
                }

                if (GUI.Button(new Rect(body.x + pad + btnW + gap, btnY, btnW, btnH), "Continue…"))
                    director.Continue();
            }
            else
            {
                if (GUI.Button(new Rect(body.x + pad, btnY, inner, btnH), "Skip tutorial"))
                {
                    _tutorialCardDockBlend = 0f;
                    _tutorialCoachPinned = false;
                    director.Skip();
                }
            }
        }

        void DrawTutorialTargetPulses(TutorialHighlightTarget target)
        {
            switch (target)
            {
                case TutorialHighlightTarget.LobbyTool:
                    if (_tutorialHasLobbyTool)
                        DrawTutorialPulseWithArrow(_tutorialLobbyToolRect);
                    break;
                case TutorialHighlightTarget.LivingFamily:
                    if (_tutorialHasLivingOffice)
                        DrawTutorialPulseWithArrow(_tutorialLivingOfficeRect);
                    if (_tutorialHasLivingHotel)
                        DrawTutorialPulseWithArrow(_tutorialLivingHotelRect);
                    if (_tutorialHasLivingCondo)
                        DrawTutorialPulseWithArrow(_tutorialLivingCondoRect);
                    break;
                case TutorialHighlightTarget.StairsTool:
                    if (_tutorialHasStairsTool)
                        DrawTutorialPulseWithArrow(_tutorialStairsToolRect);
                    else if (_tutorialHasTransitFamily)
                        DrawTutorialPulseWithArrow(_tutorialTransitFamilyRect);
                    break;
                case TutorialHighlightTarget.ElevatorTool:
                    if (_tutorialHasElevatorTool)
                        DrawTutorialPulseWithArrow(_tutorialElevatorToolRect);
                    else if (_tutorialHasTransitFamily)
                        DrawTutorialPulseWithArrow(_tutorialTransitFamilyRect);
                    break;
            }
        }

        void DrawTutorialWorldHint(TutorialHighlightTarget target, GUIStyle label)
        {
            string hint = target switch
            {
                TutorialHighlightTarget.LobbyFloorBand =>
                    "↓ Drag a lobby band across the ground floor",
                TutorialHighlightTarget.ElevatorShaft =>
                    "↓ Extend the elevator shaft to serve more floors",
                _ => null
            };
            if (hint == null)
            {
                _tutorialWorldHintRect = default;
                return;
            }

            var style = new GUIStyle(label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            style.normal.textColor = TutorialHudChrome.TitleText;
            var hintAboveStatus = _statusBarRect.height > 1f
                ? _statusBarRect.y - 36f
                : Screen.height - 56f;
            var rect = new Rect(Screen.width * 0.5f - 220f, hintAboveStatus, 440f, 28f);
            _tutorialWorldHintRect = rect;
            EnsureWhiteTex();
            GUI.DrawTexture(
                rect,
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                new Color(0.14f, 0.12f, 0.09f, 0.75f),
                0f,
                0f);
            GUI.Label(rect, hint, style);
        }

        void DrawTutorialPulseWithArrow(Rect target)
        {
            if (target.width <= 0f || target.height <= 0f) return;
            EnsureWhiteTex();
            var outline = TutorialHudChrome.PulseOutlineColor(Time.unscaledTime);
            var pad = 3f + 2f * (outline.a - 0.35f);
            var pulse = new Rect(
                target.x - pad,
                target.y - pad,
                target.width + pad * 2f,
                target.height + pad * 2f);
            DrawTutorialRectOutline(pulse, outline, 2f);

            // Soft arrow above the control (warm industrial, no neon).
            var arrowStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            arrowStyle.normal.textColor = outline;
            var arrow = new Rect(target.x + target.width * 0.5f - 10f, target.y - 18f, 20f, 16f);
            GUI.Label(arrow, "▼", arrowStyle);
        }

        void DrawTutorialRectOutline(Rect rect, Color color, float thickness)
        {
            EnsureWhiteTex();
            var t = Mathf.Max(1f, thickness);
            GUI.DrawTexture(
                new Rect(rect.x, rect.y, rect.width, t),
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                color,
                0f,
                0f);
            GUI.DrawTexture(
                new Rect(rect.x, rect.yMax - t, rect.width, t),
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                color,
                0f,
                0f);
            GUI.DrawTexture(
                new Rect(rect.x, rect.y, t, rect.height),
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                color,
                0f,
                0f);
            GUI.DrawTexture(
                new Rect(rect.xMax - t, rect.y, t, rect.height),
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                color,
                0f,
                0f);
        }

        void DrawHoverTooltip(GUIStyle label)
        {
            var tip = TutorialHudChrome.ResolveHoverTip(
                _hoverTooltip,
                GUI.tooltip,
                TutorialPrefs.HoverTipsEnabled);
            if (string.IsNullOrEmpty(tip)) return;

            var mouse = Event.current.mousePosition;
            var width = 220f;
            var height = label.CalcHeight(new GUIContent(tip), width - 12f) + 10f;
            var tipX = Mathf.Min(mouse.x + 14f, Screen.width - width - 8f);
            var tipY = Mathf.Min(mouse.y + 18f, Screen.height - height - 8f);
            var rect = new Rect(tipX, tipY, width, height);
            GUI.Box(rect, GUIContent.none);
            GUI.Label(new Rect(rect.x + 6f, rect.y + 4f, rect.width - 12f, rect.height - 8f), tip, label);
        }

        float DrawRoomIconGrid(
            float cx,
            float cy,
            GUIStyle iconStyle,
            List<RoomTypeSO> rooms,
            StarSystem stars)
        {
            var count = 0;
            foreach (var room in rooms)
            {
                if (room != null) count++;
            }

            return DrawIconRow(
                cy,
                count,
                MenuStripColumns,
                i =>
                {
                    RoomTypeSO room = null;
                    var n = 0;
                    foreach (var candidate in rooms)
                    {
                        if (candidate == null) continue;
                        if (n == i)
                        {
                            room = candidate;
                            break;
                        }

                        n++;
                    }

                    if (room == null) return;

                    var iconRect = IconRect(cx, cy, i, MenuStripColumns);
                    RememberTutorialRoomRect(room, iconRect);

                    var canBuild = stars == null || stars.CanBuild(room);
                    var tip = RoomTooltip(room, canBuild);
                    var color = room.placeholderColor;
                    if (!canBuild)
                        color = Color.Lerp(color, Color.gray, 0.55f);

                    var wasEnabled = GUI.enabled;
                    GUI.enabled = wasEnabled && canBuild;
                    if (DrawPictureButton(
                            iconRect,
                            MenuIconIdForRoom(room),
                            RoomGlyph(room),
                            tip,
                            color,
                            selected: build.SelectedRoomType == room &&
                                      build.CurrentTool == BuildTool.PlaceRoom,
                            enabled: canBuild,
                            iconStyle))
                        build.SetRoomType(room);
                    GUI.enabled = wasEnabled;
                });
        }

        float DrawToolIcons(float cx, float cy, GUIStyle iconStyle)
        {
            var tools = new (BuildMenuTool id, string glyph, string tip, System.Action onClick, bool selected, Color color)[]
            {
                (BuildMenuTool.Select, "Sel", "Selector\nClick rooms on the tower to inspect them.",
                    () => build.SelectTool(),
                    build.CurrentTool == BuildTool.Select,
                    new Color(0.55f, 0.55f, 0.6f)),
                (BuildMenuTool.Lobby, "Lob",
                    "Lobby\nDrag on Floor G to extend the ground lobby.\nDrag on floors above for a sky lobby (≥15 up, spaced apart).",
                    () => build.SelectLobbyTool(),
                    build.CurrentTool == BuildTool.PlaceRoom &&
                    build.SelectedRoomType != null &&
                    (build.SelectedRoomType.isLobby || build.SelectedRoomType.isSkyLobby),
                    new Color(0.75f, 0.65f, 0.35f)),
                (BuildMenuTool.Scaffold, "Sc", "Scaffold ($750)\nClick or drag to place walkable structural fill.",
                    () => build.SelectScaffoldTool(),
                    build.CurrentTool == BuildTool.Scaffold,
                    new Color(0.76f, 0.62f, 0.40f)),
                (BuildMenuTool.Bulldoze, "X", "Bulldoze\nDemolish a non-lobby room (grace refund if eligible).",
                    () => build.SetTool(BuildTool.Bulldoze),
                    build.CurrentTool == BuildTool.Bulldoze,
                    new Color(0.75f, 0.3f, 0.28f))
            };

            return DrawIconRow(
                cy,
                tools.Length,
                MenuStripColumns,
                i =>
                {
                    var tool = tools[i];
                    var iconRect = IconRect(cx, cy, i, MenuStripColumns);
                    if (tool.id == BuildMenuTool.Lobby)
                    {
                        _tutorialLobbyToolRect = iconRect;
                        _tutorialHasLobbyTool = true;
                    }

                    if (DrawPictureButton(
                            iconRect,
                            MenuIconIdForTool(tool.id),
                            tool.glyph,
                            tool.tip,
                            tool.color,
                            tool.selected,
                            enabled: true,
                            iconStyle))
                    {
                        _expandedFamily = null;
                        _expandedShopSubgroup = null;
                        tool.onClick();
                    }
                });
        }

        float DrawIconRow(
            float cy,
            int count,
            int columns,
            System.Action<int> drawIndex)
        {
            if (count <= 0) return cy;
            var cols = Mathf.Max(1, columns);
            for (var i = 0; i < count; i++)
                drawIndex(i);

            var rows = Mathf.CeilToInt(count / (float)cols);
            return cy + rows * (IconSize + IconGap) + 4f;
        }

        static Rect IconRect(float cx, float cy, int index, int columns)
        {
            var cols = Mathf.Max(1, columns);
            var col = index % cols;
            var row = index / cols;
            return new Rect(
                cx + col * (IconSize + IconGap),
                cy + row * (IconSize + IconGap),
                IconSize,
                IconSize);
        }

        float DrawSubgroupRoomSpacer(float cx, float cy, float inner, GUIStyle label)
        {
            EnsureWhiteTex();
            var ruleY = cy + 4f;
            GUI.DrawTexture(
                new Rect(cx, ruleY, inner, 1f),
                _whiteTex,
                ScaleMode.StretchToFill,
                false,
                0f,
                new Color(0.55f, 0.48f, 0.36f, 0.85f),
                0f,
                0f);
            GUI.Label(
                new Rect(cx, ruleY + 2f, inner, 16f),
                "Rooms — click to build",
                label);
            return cy + SubgroupRoomSpacerHeight;
        }

        bool DrawFolderPictureButton(
            Rect rect,
            string iconId,
            string fallbackGlyph,
            string tooltip,
            Color color,
            bool selected,
            GUIStyle style)
        {
            var clicked = DrawPictureButton(
                rect,
                iconId,
                fallbackGlyph,
                tooltip,
                color,
                selected,
                enabled: true,
                style);

            EnsureWhiteTex();
            // Folder tab + cool outline so subgroup folders read apart from room tiles.
            var tab = new Rect(rect.x + 3f, rect.y - 3f, Mathf.Max(12f, rect.width * 0.38f), 5f);
            var tabFill = selected
                ? new Color(0.92f, 0.78f, 0.42f, 1f)
                : new Color(0.62f, 0.72f, 0.82f, 0.95f);
            GUI.DrawTexture(tab, _whiteTex, ScaleMode.StretchToFill, false, 0f, tabFill, 0f, 0f);

            var folderOutline = selected
                ? new Color(0.95f, 0.82f, 0.35f, 1f)
                : new Color(0.55f, 0.72f, 0.88f, 0.95f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), _whiteTex, ScaleMode.StretchToFill, false, 0f, folderOutline, 0f, 0f);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), _whiteTex, ScaleMode.StretchToFill, false, 0f, folderOutline, 0f, 0f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), _whiteTex, ScaleMode.StretchToFill, false, 0f, folderOutline, 0f, 0f);
            GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), _whiteTex, ScaleMode.StretchToFill, false, 0f, folderOutline, 0f, 0f);

            return clicked;
        }

        bool DrawPictureButton(
            Rect rect,
            string iconId,
            string fallbackGlyph,
            string tooltip,
            Color color,
            bool selected,
            bool enabled,
            GUIStyle style)
        {
            EnsureWhiteTex();
            var prevBg = GUI.backgroundColor;
            var prevContent = GUI.contentColor;

            var fill = color;
            fill.a = enabled ? 0.85f : 0.35f;
            if (selected)
                fill = Color.Lerp(fill, Color.white, 0.25f);

            // Peek whether an icon exists so we can use a neutral plate (not loud family tint)
            // behind transparent keyed corners.
            Texture2D preview = null;
            var willDrawIcon = !string.IsNullOrEmpty(iconId) &&
                               MenuIconArt.TryGetTexture(iconId, out preview) &&
                               preview != null;
            if (willDrawIcon)
            {
                fill = selected
                    ? new Color(0.22f, 0.22f, 0.24f, enabled ? 1f : 0.45f)
                    : new Color(0.16f, 0.16f, 0.18f, enabled ? 1f : 0.45f);
            }

            GUI.DrawTexture(rect, _whiteTex, ScaleMode.StretchToFill, false, 0f, fill, 0f, 0f);

            var hasTex = TryDrawMenuIcon(rect, iconId, enabled);
            if (selected)
            {
                var outline = new Color(1f, 0.9f, 0.4f, 1f);
                GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), _whiteTex, ScaleMode.StretchToFill, false, 0f, outline, 0f, 0f);
                GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), _whiteTex, ScaleMode.StretchToFill, false, 0f, outline, 0f, 0f);
                GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), _whiteTex, ScaleMode.StretchToFill, false, 0f, outline, 0f, 0f);
                GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), _whiteTex, ScaleMode.StretchToFill, false, 0f, outline, 0f, 0f);
            }

            GUI.backgroundColor = new Color(1f, 1f, 1f, 0f);
            GUI.contentColor = Luminance(color) > 0.55f ? Color.black : Color.white;
            var label = hasTex ? string.Empty : fallbackGlyph ?? string.Empty;
            var tipForGui = TutorialHudChrome.GateHoverTip(tooltip, TutorialPrefs.HoverTipsEnabled);
            var clicked = GUI.Button(rect, new GUIContent(label, tipForGui), style);
            GUI.backgroundColor = prevBg;
            GUI.contentColor = prevContent;

            if (rect.Contains(Event.current.mousePosition) && !string.IsNullOrEmpty(tipForGui))
                _hoverTooltip = tipForGui;

            return clicked;
        }

        static bool TryDrawMenuIcon(Rect rect, string iconId, bool enabled)
        {
            if (string.IsNullOrEmpty(iconId))
                return false;

            Texture2D tex = null;
            var hasTex = false;
            try
            {
                hasTex = MenuIconArt.TryGetTexture(iconId, out tex) && tex != null;
            }
            catch
            {
                return false;
            }

            if (!hasTex)
                return false;

            // Full-bleed cover texture — stretch into the button square.
            var inset = new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f);
            var tint = enabled ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            GUI.DrawTexture(inset, tex, ScaleMode.StretchToFill, true, 0f, tint, 0f, 0f);
            return true;
        }

        void EnsureWhiteTex()
        {
            if (_whiteTex != null) return;
            _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _whiteTex.SetPixel(0, 0, Color.white);
            _whiteTex.Apply();
            _whiteTex.hideFlags = HideFlags.HideAndDontSave;
        }

        static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        string RoomTooltip(RoomTypeSO room, bool canBuild)
        {
            var lines = $"{room.displayName}";
            if (!canBuild)
                lines += $"\nLocked — needs {room.requiredStars}★";
            lines += $"\n{RoomEconomyFormat.CostLine(room)}";
            lines += $"\n{RoomEconomyFormat.IncomeLine(room)}";
            var upkeep = RoomEconomyFormat.UpkeepLine(room);
            if (upkeep != null)
                lines += $"\n{upkeep}";
            var hotelLines = new List<string>();
            RoomEconomyFormat.AppendHotelSelectionLines(hotelLines, room);
            RoomEconomyFormat.AppendOfficeSelectionLines(hotelLines, room);
            RoomEconomyFormat.AppendCondoSelectionLines(hotelLines, room);
            foreach (var line in hotelLines)
                lines += $"\n{line}";
            lines += $"\nSize {room.size.x}×{room.size.y}";
            lines += $"\nNoise {room.noiseOutput:0.00} · {room.ResolvedBuildFamily()} · {room.requiredStars}★";
            var floorY = build != null && build.HoverCell.HasValue
                ? build.HoverCell.Value.y
                : 0;
            var starsNow = simulation?.Stars?.CurrentStars ?? 0;
            var fitWarn = RoomEconomyFormat.FloorFitWarningOrNull(room, floorY, starsNow);
            if (fitWarn != null)
                lines += $"\n{fitWarn}";
            return lines;
        }

        static string FamilyGlyph(BuildFamily family) => family switch
        {
            BuildFamily.Office => "Of",
            BuildFamily.Hotel => "Ht",
            BuildFamily.Condo => "Co",
            BuildFamily.Shops => "Sh",
            BuildFamily.Leisure => "Le",
            BuildFamily.Utility => "Ut",
            BuildFamily.Transit => "Tr",
            _ => "?"
        };

        static string SubgroupGlyph(BuildSubgroup subgroup) => subgroup switch
        {
            BuildSubgroup.Food => "Fd",
            BuildSubgroup.Retail => "Rt",
            BuildSubgroup.HealthSanitation => "HS",
            BuildSubgroup.Power => "Pw",
            BuildSubgroup.Water => "Wa",
            BuildSubgroup.BusinessSupport => "Bs",
            BuildSubgroup.Services => "Sv",
            BuildSubgroup.Amenities => "Am",
            BuildSubgroup.Venues => "Ve",
            BuildSubgroup.Atrium => "At",
            _ => "?"
        };

        static Color FamilyColor(BuildFamily family) => BuildFamilyColors.For(family);

        static string RoomGlyph(RoomTypeSO room)
        {
            if (room == null) return "?";
            if (room.isElevatorShaft)
            {
                return room.id switch
                {
                    "elevator_express" => "Ex",
                    "elevator_service" => "Sv",
                    _ => "El"
                };
            }
            if (room.isStairs) return "St";
            if (room.isParkingRamp) return "Rm";
            if (!string.IsNullOrEmpty(room.id))
            {
                if (room.id.Contains("premium")) return "P" + FamilyGlyph(room.ResolvedBuildFamily())[0];
                if (room.id == "hotel_base") return "Ba";
                if (room.id == "hotel_accessible") return "Ac";
                if (room.id == "hotel_mid_standard") return "MS";
                if (room.id == "hotel_mid_extended") return "ME";
                if (room.id == "hotel_studio") return "Su";
                if (room.id == "hotel_junior_suite") return "Jr";
                if (room.id == "hotel_upper_standard") return "US";
                if (room.id == "hotel_upper_king") return "UK";
                if (room.id == "hotel_upper_suite") return "Up";
                if (room.id == "office_micro") return "Om";
                if (room.id == "office_studio") return "Os";
                if (room.id == "office_base") return "Ob";
                if (room.id == "office") return "Of";
                if (room.id == "office_premium") return "Op";
                if (room.id == "office_mid_standard") return "Mo";
                if (room.id == "office_mid_clinic") return "Cl";
                if (room.id == "office_mid_team") return "Tb";
                if (room.id == "office_upper_standard") return "Uo";
                if (room.id == "office_upper_corner") return "Uc";
                if (room.id == "office_upper_floor") return "Fl";
                if (room.id.Contains("housekeeping")) return "Hk";
                if (room.id.Contains("maintenance")) return "Mn";
                if (room.id.Contains("security")) return "Sc";
                if (room.id.Contains("restaurant")) return "Rn";
                if (room.id.Contains("research")) return "Lb";
                if (room.id.Contains("conference")) return "Cf";
                if (room.id.Contains("fine")) return "Fn";
                if (room.id.Contains("fast")) return "FF";
                if (room.id.Contains("retail")) return "Rt";
                if (room.id.Contains("parking_ramp") || room.id == ParkingStalls.RampId) return "Rm";
                if (room.id.Contains("parking")) return "Pk";
                if (room.id.Contains("valet")) return "Va";
            }

            var shortName = ShortLabel(room.displayName);
            if (shortName.Length <= 2) return shortName;
            if (shortName.StartsWith("Prem")) return "P" + shortName[shortName.Length - 1];
            return shortName.Substring(0, 2);
        }

        float DrawPriceTierButtons(
            float cx,
            float cy,
            float inner,
            float btnH,
            float row,
            GUIStyle label,
            StarSystem stars)
        {
            var room = build.SelectedRoom;
            var currentStars = stars?.CurrentStars ?? 0;
            var climateOffset = simulation?.Climate?.ComfortTierOffset ?? 0;
            GUI.Label(new Rect(cx, cy, inner, row), "Price", label);
            cy += row;

            const float gap = 4f;
            var count = PricePricing.Labels.Length;
            var bw = (inner - gap * (count - 1)) / count;
            for (var i = 0; i < count; i++)
            {
                var tier = i;
                var active = room.PriceTier == tier;
                var rect = new Rect(cx + i * (bw + gap), cy, bw, btnH);
                if (GUI.Toggle(rect, active, PricePricing.Labels[i], GUI.skin.button) && !active)
                    build.TrySetSelectedPriceTier(tier);
            }

            cy += btnH + 2f;
            GUI.Label(
                new Rect(cx, cy, inner, row),
                PricePricing.MarketHint(room.PriceTier, currentStars, climateOffset),
                label);
            cy += row + 4f;
            return cy;
        }

        static IEnumerable<string> ElevatorTrafficLines(ElevatorShaftRuntime shaft)
        {
            if (shaft == null) yield break;
            yield return $"Passengers today: {shaft.PassengersToday} (avg wait {shaft.AvgWaitToday:0.#}m)";
            yield return $"Passengers yesterday: {shaft.PassengersYesterday} (avg wait {shaft.AvgWaitYesterday:0.#}m)";
            yield return $"Avg passengers (7d): {shaft.AveragePassengersLast7Days:0.#}";
            yield return $"Avg wait (7d): {shaft.AverageWaitLast7Days:0.#}m";
        }

        IEnumerable<string> ConferenceSelectionLines(RoomInstance room)
        {
            if (room?.Type == null)
                yield break;

            var id = room.Type.id;
            if (id != ConferenceSystem.ConferenceId && id != ConferenceSystem.EventHallId)
                yield break;

            var conference = simulation?.Conference;
            if (conference == null)
                yield break;

            if (id == ConferenceSystem.ConferenceId)
            {
                var officeWorkers = EconomySystem.CountOfficeWorkers(simulation?.Agents?.Agents);
                var stars = simulation?.Stars?.CurrentStars ?? 0;
                var climateMult = simulation?.Climate?.SpendMultiplier ?? 1f;
                var estimate = conference.ComputeDailyMeetingsForHall(
                    room,
                    build.Grid,
                    officeWorkers,
                    stars,
                    climateMult);
                yield return $"Est. daily meetings: ${estimate:N0}";
                yield return $"Office workers counted: {officeWorkers}";
            }

            if (room.Dirty || room.CleanWorkRemaining > 0f)
            {
                yield return $"Needs cleaning: ~{room.CleanWorkRemaining:0} maid-min left";
            }

            if (room.RepairJobsRemaining > 0)
            {
                var mins = room.RepairJobMinutes > 0f
                    ? room.RepairJobMinutes
                    : RoomConditionRules.RepairMinutesPerChunk;
                yield return room.RepairJobsRemaining > 1
                    ? $"Needs repair: {room.RepairJobsRemaining} shifts × {mins:0}m"
                    : $"Needs repair: 1 handyman × {mins:0}m";
            }

            if (id == ConferenceSystem.EventHallId)
            {
                yield return $"Open hours: 8:00–22:00";
                var capacity = room.Type.eventCapacity > 0
                    ? room.Type.eventCapacity
                    : room.Size.x * room.Size.y * 5;
                var hotelGuests = 0;
                if (simulation?.Agents?.Agents != null)
                {
                    foreach (var agent in simulation.Agents.Agents)
                    {
                        if (agent != null &&
                            agent.Role == AgentRole.HotelGuest &&
                            agent.Phase != AgentPhase.Outside)
                            hotelGuests++;
                    }
                }

                var stars = simulation?.Stars?.CurrentStars ?? 0;
                var climateMult = simulation?.Climate?.SpendMultiplier ?? 1f;
                var estLump = ConferenceSystem.MajorEventLumpPayout(
                    hotelGuests,
                    stars,
                    capacity,
                    climateMult);
                yield return $"Est. event booking (if hosted): ${estLump:N0}";
                if (conference.Active?.Phase == MajorEventPhase.Live && conference.IsHallBooked(room))
                {
                    yield return $"Live event credit (start): ${conference.LiveLumpPayout:N0}";
                    var daily = Mathf.RoundToInt(
                        conference.LiveLumpPayout * ConferenceSystem.EventDailyWhileLiveMult);
                    yield return $"While live (+/day after start): ${daily:N0}";
                }
            }

            if (conference.IsHallBooked(room))
            {
                var active = conference.Active;
                var name = string.IsNullOrEmpty(active?.Name) ? "Event" : active.Name;
                var endDay = active != null ? active.EndDayIndex : -1;
                yield return endDay >= 0
                    ? $"Booked: {name} through day {endDay}"
                    : $"Booked: {name}";
            }
        }

        float DrawStaffStepper(
            float cx,
            float cy,
            float inner,
            float btnH,
            float row,
            GUIStyle label)
        {
            var room = build.SelectedRoom;
            if (room == null) return cy;

            GUI.Label(
                new Rect(cx, cy, inner, row),
                HealthHudFormat.StaffLabel(room.Type?.id, room.StaffedWorkers),
                label);
            cy += row;

            const float gap = 4f;
            var maxStaff = RoomInstance.MaxStaffForType(room.Type);
            var perRow = maxStaff > 5 ? 6 : maxStaff + 1;
            var bw = (inner - gap * (perRow - 1)) / perRow;
            for (var i = 0; i <= maxStaff; i++)
            {
                var count = i;
                var col = i % perRow;
                var rowIndex = i / perRow;
                var active = room.StaffedWorkers == count;
                var rect = new Rect(cx + col * (bw + gap), cy + rowIndex * (btnH + gap), bw, btnH);
                if (GUI.Toggle(rect, active, count.ToString(), GUI.skin.button) && !active)
                    build.TrySetStaffedWorkers(count);
            }

            var totalRows = (maxStaff / perRow) + 1;
            cy += totalRows * btnH + (totalRows - 1) * gap + 4f;
            return cy;
        }

        string FormatHealthBarText()
        {
            var health = simulation?.Health;
            if (health == null)
                return HealthHudFormat.FormatBar(0f, 0f, false);

            var rooms = build.Grid?.Rooms;
            var tenants = HealthSystem.CountTenants(rooms, out var sick);
            var share = HealthSystem.SickShare(sick, tenants);
            return HealthHudFormat.FormatBar(health.AverageIllness, share, health.Quarantined);
        }

        string FormatPowerBarText()
        {
            QueryPowerTotals(out var use, out var capacity);
            return PowerHudFormat.FormatPower(use, capacity);
        }

        string FormatWaterBarText() =>
            PowerHudFormat.FormatWater(simulation?.Water.PressurePercent ?? 0f);

        string FormatCleanBarText() =>
            PowerHudFormat.FormatClean(simulation?.Cleanliness ?? 100f);

        void QueryPowerTotals(out int use, out int capacity)
        {
            use = 0;
            capacity = PowerSystem.FreeCapacity;
            var grid = build?.Grid;
            if (grid == null)
                return;

            var plantLevels = new List<int>();
            var plantBroken = new List<bool>();
            foreach (var room in grid.Rooms)
            {
                if (room?.Type == null)
                    continue;
                if (room.Type.id == "service_power")
                {
                    plantLevels.Add(room.UtilityLevel);
                    plantBroken.Add(room.IsBroken);
                    continue;
                }

                if (room.IsBroken)
                    continue;
                var cost = PowerSystem.Cost(room.Type);
                if (cost <= 0)
                    continue;
                use += cost;
            }

            capacity = PowerSystem.Capacity(plantLevels.ToArray(), plantBroken.ToArray());
        }

        float DrawPowerSelectionLines(
            float cx,
            float cy,
            float inner,
            float btnH,
            float row,
            GUIStyle label)
        {
            var room = build.SelectedRoom;
            if (room?.Type == null)
                return cy;

            var typeId = room.Type.id;
            if (typeId == "service_power")
            {
                GUI.Label(
                    new Rect(cx, cy, inner, row),
                    PowerHudFormat.FormatPlant(room.UtilityLevel, PowerSystem.PlantOutput(room.UtilityLevel)),
                    label);
                cy += row;
                return DrawPlantUpgradeButton(cx, cy, inner, btnH, room);
            }

            if (typeId == "service_pump")
            {
                var level = Mathf.Clamp(room.UtilityLevel, 0, 3);
                var supply = WaterSystem.PumpSupply(level);
                GUI.Label(new Rect(cx, cy, inner, row), PowerHudFormat.FormatPump(level, supply), label);
                cy += row;
                return DrawPumpUpgradeButton(cx, cy, inner, btnH, room);
            }

            if (typeId == "service_treatment")
            {
                var level = Mathf.Clamp(room.UtilityLevel, 0, 3);
                var output = CleanlinessSystem.TreatmentSupply(level);
                GUI.Label(new Rect(cx, cy, inner, row), PowerHudFormat.FormatTreatment(level, output), label);
                cy += row;
                return DrawTreatmentUpgradeButton(cx, cy, inner, btnH, room);
            }

            var cost = PowerSystem.Cost(room.Type);
            if (cost > 0)
            {
                GUI.Label(new Rect(cx, cy, inner, row), PowerHudFormat.FormatRoomCost(cost), label);
                cy += row;
            }

            return cy;
        }

        float DrawPumpUpgradeButton(float cx, float cy, float inner, float btnH, RoomInstance room)
        {
            const int maxLevel = 3;
            if (room.UtilityLevel >= maxLevel)
                return cy;

            var nextLevel = room.UtilityLevel + 1;
            if (room.UpgradeRunning)
            {
                GUI.Label(
                    new Rect(cx, cy, inner, btnH),
                    PowerHudFormat.FormatUpgradeProgress(nextLevel, room.UpgradeMinutesRemaining));
                cy += btnH + 4f;
                return cy;
            }

            var fee = WaterSystem.PumpUpgradeFee(nextLevel);
            var days = WaterSystem.PumpUpgradeMinutes(nextLevel) / 1440;
            var text = PowerHudFormat.FormatUpgrade(nextLevel, days, fee);
            if (GUI.Button(new Rect(cx, cy, inner, btnH), text))
                TryBeginUtilityUpgrade(
                    room,
                    maxLevel,
                    fee,
                    WaterSystem.PumpUpgradeMinutes(nextLevel));

            cy += btnH + 4f;
            return cy;
        }

        float DrawTreatmentUpgradeButton(float cx, float cy, float inner, float btnH, RoomInstance room)
        {
            const int maxLevel = 3;
            if (room.UtilityLevel >= maxLevel)
                return cy;

            var nextLevel = room.UtilityLevel + 1;
            if (room.UpgradeRunning)
            {
                GUI.Label(
                    new Rect(cx, cy, inner, btnH),
                    PowerHudFormat.FormatUpgradeProgress(nextLevel, room.UpgradeMinutesRemaining));
                cy += btnH + 4f;
                return cy;
            }

            var fee = CleanlinessSystem.TreatmentUpgradeFee(nextLevel);
            var days = CleanlinessSystem.TreatmentUpgradeMinutes(nextLevel) / 1440;
            var text = PowerHudFormat.FormatUpgrade(nextLevel, days, fee);
            if (GUI.Button(new Rect(cx, cy, inner, btnH), text))
                TryBeginUtilityUpgrade(
                    room,
                    maxLevel,
                    fee,
                    CleanlinessSystem.TreatmentUpgradeMinutes(nextLevel));

            cy += btnH + 4f;
            return cy;
        }

        float DrawPlantUpgradeButton(float cx, float cy, float inner, float btnH, RoomInstance room)
        {
            const int maxLevel = 6;
            if (room.UtilityLevel >= maxLevel)
                return cy;

            var nextLevel = room.UtilityLevel + 1;
            if (room.UpgradeRunning)
            {
                GUI.Label(
                    new Rect(cx, cy, inner, btnH),
                    PowerHudFormat.FormatUpgradeProgress(nextLevel, room.UpgradeMinutesRemaining));
                cy += btnH + 4f;
                return cy;
            }

            var fee = PowerSystem.PlantUpgradeFee(nextLevel);
            var days = PowerSystem.PlantUpgradeMinutes(nextLevel) / 1440;
            var text = PowerHudFormat.FormatUpgrade(nextLevel, days, fee);
            if (GUI.Button(new Rect(cx, cy, inner, btnH), text))
                TryBeginUtilityUpgrade(
                    room,
                    maxLevel,
                    fee,
                    PowerSystem.PlantUpgradeMinutes(nextLevel));

            cy += btnH + 4f;
            return cy;
        }

        void TryBeginUtilityUpgrade(RoomInstance room, int maxLevel, int fee, int minutesForNext)
        {
            if (room == null || build?.Wallet == null)
                return;

            var level = room.UtilityLevel;
            var minutes = room.UpgradeMinutesRemaining;
            var running = room.UpgradeRunning;
            var wallet = build.Wallet.Balance;
            if (!PowerSystem.TryBeginUpgrade(
                    ref level,
                    ref minutes,
                    ref running,
                    maxLevel,
                    fee,
                    wallet,
                    out _))
                return;

            minutes = minutesForNext;
            room.UtilityLevel = level;
            room.UpgradeMinutesRemaining = minutes;
            room.UpgradeRunning = running;
            build.Wallet.TrySpend(fee);
            GameSession.MarkGameplaySaveDirty();
        }

        void DrawTimeSpeedButtons(float x, float y, float width, float height)
        {
            if (simulation?.Clock == null) return;
            if (_pauseUi != PauseUiState.Playing) return;
            // Celebration pause snapshot must stay intact until Continue.
            if (ResolveCelebration()?.IsModalOpen == true) return;
            if (_rewardTutorialGate.IsModalOpen) return;
            if (_trophyGalleryModal.IsOpen) return;

            // minutesPerRealSecond: 360x ≈ 6 game hours/sec; 1d = 1440 = one game day/sec.
            var labels = new[] { "||", "1x", "5x", "60x", "360x", "1d" };
            var speeds = new[] { 0f, 1f, 5f, 60f, 360f, 1440f };
            const float gap = 3f;
            // Weight later buttons wider so "360x" / "1d" are not clipped.
            var weights = new[] { 0.8f, 0.85f, 0.85f, 1.05f, 1.25f, 1.0f };
            var weightSum = 0f;
            foreach (var w in weights)
                weightSum += w;
            var unit = (width - gap * (labels.Length - 1)) / weightSum;
            var clock = simulation.Clock;
            var style = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(1, 1, 1, 1)
            };

            var cursor = x;
            for (var i = 0; i < labels.Length; i++)
            {
                var active = i == 0
                    ? clock.Paused
                    : !clock.Paused && Mathf.Approximately(clock.MinutesPerRealSecond, speeds[i]);
                var buttonWidth = unit * weights[i];
                var rect = new Rect(cursor, y, buttonWidth, height);
                if (GUI.Toggle(rect, active, labels[i], style) && !active)
                    simulation.SetSpeedPreset(speeds[i], paused: i == 0);
                cursor += buttonWidth + gap;
            }
        }

        static List<string> SelectedEconomyLines(RoomTypeSO type)
        {
            var lines = new List<string>();
            if (type == null) return lines;

            lines.Add(RoomEconomyFormat.CostLine(type));
            lines.Add(RoomEconomyFormat.IncomeLine(type));

            var powerCost = PowerSystem.Cost(type);
            if (powerCost > 0)
                lines.Add(PowerHudFormat.FormatRoomCost(powerCost));

            var upkeep = RoomEconomyFormat.UpkeepLine(type);
            if (upkeep != null)
                lines.Add(upkeep);

            RoomEconomyFormat.AppendHotelSelectionLines(lines, type);
            RoomEconomyFormat.AppendOfficeSelectionLines(lines, type);
            RoomEconomyFormat.AppendCondoSelectionLines(lines, type);

            return lines;
        }

        static string ShortLabel(string displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName)) return "Room";
            if (displayName == "Hotel" || displayName == "Premium Hotel") return "Hotel";
            if (displayName.StartsWith("Retail")) return "Retail";
            if (displayName.StartsWith("Stairs")) return "Stairs";
            if (displayName.StartsWith("Elevator")) return "Elevator";
            if (displayName.StartsWith("Office") || displayName.EndsWith("Office") ||
                displayName.Contains("Suite") && displayName.Contains("Professional") ||
                displayName == "Team Bay" || displayName == "Corner Suite" || displayName == "Corporate Floor" ||
                displayName == "Micro Office" || displayName == "Studio Office" || displayName == "Small Office" ||
                displayName == "Mid Office" || displayName == "Upper Office")
            {
                if (displayName == "Micro Office") return "Micro";
                if (displayName == "Studio Office") return "Studio";
                if (displayName == "Small Office") return "Small";
                if (displayName == "Mid Office") return "Mid Ofc";
                if (displayName == "Professional Suite") return "Clinic";
                if (displayName == "Team Bay") return "Team";
                if (displayName == "Upper Office") return "Upper";
                if (displayName == "Corner Suite") return "Corner";
                if (displayName == "Corporate Floor") return "Corp";
                if (displayName.Contains("Premium")) return "Prem. Office";
                return "Office";
            }
            if (displayName.StartsWith("Condo") || displayName == "Studio" || displayName == "Alcove Studio" ||
                displayName == "One Bedroom" || displayName == "Mid Condo" || displayName == "Loft" ||
                displayName == "Family Condo" || displayName == "Upper Condo" || displayName == "Corner Condo" ||
                displayName == "Penthouse")
            {
                if (displayName == "Studio") return "Studio";
                if (displayName == "Alcove Studio") return "Alcove";
                if (displayName == "One Bedroom") return "1-Bed";
                if (displayName == "Mid Condo") return "Mid Condo";
                if (displayName == "Loft") return "Loft";
                if (displayName == "Family Condo") return "Family";
                if (displayName == "Upper Condo") return "Upper";
                if (displayName == "Corner Condo") return "Corner";
                if (displayName == "Penthouse") return "Penthouse";
                if (displayName.Contains("Premium")) return "Prem. Condo";
                return "Condo";
            }
            return displayName;
        }
    }
}
