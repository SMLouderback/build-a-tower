using System;
using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    public sealed class BuildController : MonoBehaviour
    {
        [SerializeField] TilemapTowerView view;
        [SerializeField] Camera worldCamera;
        [SerializeField] TowerHudController hud;
        [SerializeField] RoomTypeSO lobbyType;
        [SerializeField] RoomTypeSO skyLobbyType;
        [SerializeField] int startingFunds = 2_000_000;

        public TowerGrid Grid { get; private set; }
        public FundsWallet Wallet { get; private set; }
        public BuildTool CurrentTool { get; private set; } = BuildTool.PlaceRoom;
        public RoomTypeSO SelectedRoomType { get; private set; }
        public RoomInstance SelectedRoom { get; private set; }
        public Vector2Int? HoverCell { get; private set; }
        public string HelpText { get; private set; }
        public RoomTypeSO LobbyType => lobbyType;
        public RoomTypeSO SkyLobbyType => ResolveSkyLobbyType();
        public IEnumerable<RoomTypeSO> CatalogRoomTypes =>
            hud == null ? Array.Empty<RoomTypeSO>() : hud.EnumerateKnownRoomTypes();
        public ElevatorCorrectionWindow ActiveCorrectionWindow { get; private set; }
        /// <summary>True while the player is dragging to place-extend or edge-resize an elevator shaft.</summary>
        public bool IsElevatorResizeInProgress => _draggingElevator || _draggingElevatorEdge;
        public LandSide? SelectedLandSide { get; private set; }
        public bool HasLandSelection => SelectedLandSide.HasValue;
        public int NextLandPrice => LandPurchaseEconomy.ChargedPrice(LandParcel.Current.PurchaseCount);
        public event Action StateChanged;
        public event Action GridChanged;

        const string AtriumOpenStackWarning =
            "Placing this room prevents a later Atrium Cap on this stack.";
        const string AtriumDemolishBlockedHelp =
            "Remove the atrium pieces above first.";

        const int GuideMinX = -5;
        const int GuideMaxX = 40;
        /// <summary>Full-width underground dirt band (wider than lobby guides).</summary>
        static int DirtMinX => DirtBand.MinX;
        static int DirtMaxX => DirtBand.MaxX;
        const int DirtDepth = DirtBand.Depth;

        bool _draggingLobby;
        bool _draggingSkyLobby;
        int _dragSkyFloor;
        int _dragStartX;
        bool _draggingElevator;
        int _dragStartY;
        RoomInstance _elevatorToExtend;
        bool _draggingElevatorEdge;
        bool _dragTopEdge;
        RoomInstance _elevatorEdgeShaft;
        bool _draggingScaffold;
        readonly HashSet<Vector2Int> _scaffoldPaintedThisDrag = new();
        bool _clearedFloorOneHint;
        bool _gridChangedBound;
        readonly Dictionary<int, (bool dirty, bool broken)> _roomVisualState = new();

        void Awake()
        {
            InitializeTower();
        }

        public void InitializeTower()
        {
            GameSession.EnsureDefault();
            Grid = new TowerGrid();

            var pending = GameSession.PendingLoad;
            if (pending != null)
                TryRestorePendingTower(pending);
            else
                ApplyCleanNewGameTower(reuseExistingGrid: true);

            SelectedRoomType = lobbyType;
            RefreshHelpText();
            if (GetComponent<TowerSimulation>() == null)
                gameObject.AddComponent<TowerSimulation>();
            if (GetComponent<TowerMapController>() == null)
                gameObject.AddComponent<TowerMapController>();
            if (Application.isPlaying)
                TowerAudioDriver.Ensure(this);
            EnsureDayNightSkyOnMainCamera();
            ParallaxBackdrop.EnsureInScene();
            if (!_gridChangedBound)
            {
                GridChanged += RefreshBuildingShell;
                _gridChangedBound = true;
            }
        }

        void TryRestorePendingTower(TowerSnapshotV1 pending)
        {
            RoomTypeRegistry registry;
            try
            {
                registry = RoomTypeRegistry.Create(this, Grid);
            }
            catch (InvalidOperationException)
            {
                FallBackToCleanTower(
                    SessionLoadError.RoomTypeRegistryFailed,
                    "The room type registry could not be built.");
                return;
            }

            var restore = Grid.RestoreRooms(
                pending.rooms,
                registry,
                Time.realtimeSinceStartup,
                RestoreNowTotalMinutes(pending));
            if (!restore.Success)
            {
                GameSession.FailLoad(restore.ErrorCode, "The tower could not be restored from the save.");
                ApplyCleanNewGameTower(reuseExistingGrid: false);
                return;
            }

            Wallet = new FundsWallet(DifficultyProfile.StartingFunds(GameSession.Difficulty));
            try
            {
                Wallet.RestoreBalance(pending.walletBalance);
            }
            catch (ArgumentOutOfRangeException)
            {
                FallBackToCleanTower(
                    SessionLoadError.WalletRestoreFailed,
                    "The saved wallet could not be restored.");
                return;
            }

            LandParcel.RestoreFromSave(
                pending.landPresent,
                pending.landMinX,
                pending.landMaxX,
                pending.landPurchaseCount);
            RefreshOwnedLandVisuals();
        }

        void FallBackToCleanTower(SessionLoadError error, string errorMessage)
        {
            GameSession.FailLoad(error, errorMessage);
            ApplyCleanNewGameTower(reuseExistingGrid: false);
        }

        void ApplyCleanNewGameTower(bool reuseExistingGrid)
        {
            LandParcel.ResetToStarter();
            GameSession.EnsureDefault();
            if (!reuseExistingGrid || Grid == null)
                Grid = new TowerGrid();
            Wallet = new FundsWallet(DifficultyProfile.StartingFunds(GameSession.Difficulty));
        }

        static void PlayBuildPlaceSfx()
        {
            if (!Application.isPlaying) return;
            TowerAudio.Ensure().PlayBuildSfx();
        }

        int ApplyRewardBuildCreditAfterPlacement(TowerSimulation simulation, int chargedCost)
        {
            var recordedCost = BuildEconomy.RecordedChargedSpend(chargedCost);
            var discount = simulation?.Rewards?.Extras.ConsumeBuildCreditForSuccessfulPlacement(recordedCost) ?? 0;
            if (discount <= 0)
                return chargedCost;

            Wallet?.Add(discount);
            return Math.Max(0, chargedCost - discount);
        }

        static void EnsureDayNightSkyOnMainCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (cam.GetComponent<DayNightSkyController>() != null) return;
            cam.gameObject.AddComponent<DayNightSkyController>();
        }

        void EnsureUndergroundVoidFill()
        {
            var fill = GetComponent<UndergroundVoidFill>();
            if (fill == null)
                fill = gameObject.AddComponent<UndergroundVoidFill>();
            var cam = worldCamera != null ? worldCamera : Camera.main;
            fill.Bind(cam);
        }

        void EnsureLandEdgeMarkers()
        {
            var markers = GetComponent<LandEdgeMarkers>();
            if (markers == null)
                markers = gameObject.AddComponent<LandEdgeMarkers>();
            markers.EnsureSigns();
        }

        void RefreshOwnedLandVisuals()
        {
            if (view != null)
                view.PaintStarterGuides(GuideMinX, GuideMaxX, DirtMinX, DirtMaxX, DirtDepth);

            GetComponent<LandEdgeMarkers>()?.RefreshPositions();
        }

        static bool OwnsLobbySpan(int minX, int maxX) => LandParcel.Current.ContainsSpan(minX, maxX);

        public void SelectLandSide(LandSide side)
        {
            SelectedLandSide = side;
            HelpText = $"Land section: ${NextLandPrice:N0}. Click again or Buy.";
            StateChanged?.Invoke();
        }

        public void ClearLandSelection()
        {
            if (!HasLandSelection) return;
            SelectedLandSide = null;
            RefreshHelpText();
            StateChanged?.Invoke();
        }

        public bool TryBuySelectedLand()
        {
            if (!SelectedLandSide.HasValue) return false;
            var price = NextLandPrice;
            if (!BuildEconomy.CanAffordCharged(Wallet, price))
            {
                HelpText = "Not enough cash to buy this land.";
                StateChanged?.Invoke();
                return false;
            }

            if (!BuildEconomy.TrySpendCharged(Wallet, price))
                return false;
            if (SelectedLandSide.Value == LandSide.Left)
                LandParcel.Current.ExpandLeft();
            else
                LandParcel.Current.ExpandRight();

            SelectedLandSide = null;
            RefreshOwnedLandVisuals();
            RefreshHelpText();
            StateChanged?.Invoke();
            return true;
        }

        void Start()
        {
            if (view != null)
                view.PaintStarterGuides(GuideMinX, GuideMaxX, DirtMinX, DirtMaxX, DirtDepth);

            EnsureUndergroundVoidFill();
            EnsureLandEdgeMarkers();

            if (worldCamera != null)
            {
                var camTransform = worldCamera.transform;
                camTransform.position = new Vector3(12f, 3f, -10f);
                worldCamera.orthographic = true;
                worldCamera.orthographicSize = 8f;
            }

            StateChanged?.Invoke();
        }

        void Update()
        {
            SyncConditionVisuals();
            if (Input.GetKeyDown(KeyCode.Escape))
                ClearLandSelection();
            if (worldCamera == null) return;

            // Scaffold paints while dragging; mouse-up over the dock/info is otherwise missed
            // and leaves _draggingScaffold sticky, which blocks all later placement.
            if (ScaffoldDragRules.ShouldEndDrag(_draggingScaffold, Input.GetMouseButton(0)))
                EndScaffoldDrag();

            if (hud != null && hud.BlocksWorldInput)
            {
                if (!_draggingLobby && !_draggingSkyLobby && !_draggingElevator && !_draggingElevatorEdge && !_draggingScaffold)
                    view.ClearGhost();
                HoverCell = null;
                return;
            }
            if (IsPointerOverHud(Input.mousePosition))
            {
                if (!_draggingLobby && !_draggingSkyLobby && !_draggingElevator && !_draggingElevatorEdge && !_draggingScaffold)
                    view.ClearGhost();
                HoverCell = null;
                return;
            }

            var cell = ScreenToCell(Input.mousePosition);
            HoverCell = cell;
            HandleLobbyDrag(cell);
            HandleSkyLobbyDrag(cell);
            HandleElevatorDrag(cell);
            HandleElevatorEdgeDrag(cell);
            HandleScaffoldDrag(cell);
            HandleHoverGhost(cell);
            HandleClicks(cell);
            if (!_draggingElevatorEdge)
                RefreshSelectionVisuals();
        }

        void EndScaffoldDrag()
        {
            if (!_draggingScaffold) return;
            _draggingScaffold = false;
            _scaffoldPaintedThisDrag.Clear();
            view.ClearGhost();
            RefreshHelpText();
            StateChanged?.Invoke();
        }

        void ClearScaffoldDrag()
        {
            _draggingScaffold = false;
            _scaffoldPaintedThisDrag.Clear();
        }

        public void SetTool(BuildTool tool)
        {
            CurrentTool = tool;
            if (tool != BuildTool.PlaceRoom)
                SelectedRoomType = null;
            if (tool != BuildTool.Select)
                ClearSelection();
            ClearLandSelection();
            ClearScaffoldDrag();
            view.ClearGhost();
            RefreshHelpText();
            StateChanged?.Invoke();
        }

        /// <summary>
        /// Staffed services start with a crew on place. Fire stations start with two
        /// firefighters so the crime cap is reachable without an extra click.
        /// </summary>
        public static void ApplyAutoHireOnPlace(RoomInstance room)
        {
            if (room?.Type == null) return;
            var count = room.Type.id == CrimeSystem.FireStationId ? 2 : IsStaffedServiceRoom(room.Type) ? 1 : 0;
            if (count > 0)
                room.SetStaffedWorkers(count);
        }

        public void SetRoomType(RoomTypeSO type)
        {
            SelectedRoomType = type;
            CurrentTool = BuildTool.PlaceRoom;
            ClearSelection();
            ClearLandSelection();
            ClearScaffoldDrag();
            RefreshHelpText();
            StateChanged?.Invoke();
        }

        public void SelectLobbyTool()
        {
            if (lobbyType == null) return;
            SelectedRoomType = lobbyType;
            CurrentTool = BuildTool.PlaceRoom;
            ClearSelection();
            ClearLandSelection();
            ClearScaffoldDrag();
            RefreshHelpText();
            StateChanged?.Invoke();
        }

        public void SelectSkyLobbyTool()
        {
            if (ResolveSkyLobbyType() == null) return;
            SelectedRoomType = ResolveSkyLobbyType();
            CurrentTool = BuildTool.PlaceRoom;
            ClearSelection();
            ClearLandSelection();
            ClearScaffoldDrag();
            RefreshHelpText();
            StateChanged?.Invoke();
        }

        public void SelectTool()
        {
            CurrentTool = BuildTool.Select;
            SelectedRoomType = null;
            ClearLandSelection();
            ClearScaffoldDrag();
            view.ClearGhost();
            RefreshHelpText();
            StateChanged?.Invoke();
        }

        public void SelectScaffoldTool()
        {
            CurrentTool = BuildTool.Scaffold;
            SelectedRoomType = null;
            ClearSelection();
            ClearLandSelection();
            ClearScaffoldDrag();
            view.ClearGhost();
            RefreshHelpText();
            StateChanged?.Invoke();
        }

        public bool TryPlaceScaffoldAt(Vector2Int cell)
        {
            if (CurrentTool != BuildTool.Scaffold || !Grid.HasLobby) return false;
            if (!Grid.CanPlaceScaffold(cell)) return false;
            var scaffoldCost = BuildEconomy.PlacementCost(Grid.ScaffoldingType, 1);
            if (!BuildEconomy.TrySpendCharged(Wallet, scaffoldCost)) return false;
            if (!Grid.TryPlaceScaffold(cell, out var room))
            {
                BuildEconomy.RefundCharged(Wallet, scaffoldCost);
                return false;
            }

            if (view != null)
                view.PaintRoom(room);
            var simulation = GetComponent<TowerSimulation>();
            ApplyRewardBuildCreditAfterPlacement(simulation, scaffoldCost);
            simulation?.RecordBuildRewardProgress();
            PlayBuildPlaceSfx();
            NotifyGridChanged();
            StateChanged?.Invoke();
            return true;
        }

        public void ClearSelection()
        {
            SelectedRoom = null;
            _draggingElevatorEdge = false;
            _elevatorEdgeShaft = null;
            if (view != null)
            {
                view.ClearSelection();
                view.ClearEdgeHandles();
            }
        }

        public bool TrySelectAt(Vector2Int cell)
        {
            if (!Grid.TryGetRoomAt(cell, out var room) || room?.Type == null)
            {
                ClearSelection();
                RefreshHelpText();
                StateChanged?.Invoke();
                return false;
            }

            SelectedRoom = room;
            RefreshSelectionVisuals();
            RefreshHelpText();
            StateChanged?.Invoke();
            return true;
        }

        public bool TrySetSelectedPriceTier(int tier)
        {
            if (SelectedRoom?.Type == null || !PricePricing.IsPricedRoom(SelectedRoom.Type))
                return false;

            SelectedRoom.PriceTier = PricePricing.ClampTier(tier);
            GameSession.MarkGameplaySaveDirty();
            RefreshHelpText();
            StateChanged?.Invoke();
            return true;
        }

        public bool TrySetStaffedWorkers(int count)
        {
            if (SelectedRoom?.Type == null || !IsStaffedServiceRoom(SelectedRoom.Type))
                return false;

            SelectedRoom.SetStaffedWorkers(count);
            GameSession.MarkGameplaySaveDirty();
            if (view != null)
                PaintRoomKeepingTransitOnTop(SelectedRoom);
            NotifyGridChanged();
            RefreshHelpText();
            StateChanged?.Invoke();
            return true;
        }

        /// <summary>Persistence + view refresh after HUD bulk ops mutate the grid.</summary>
        public void NotifyHudBulkMutation()
        {
            GameSession.MarkGameplaySaveDirty();
            NotifyGridChanged();
            RefreshHelpText();
            StateChanged?.Invoke();
        }

        public bool TrySetSelectedElevatorMaintenance(bool inMaintenance)
        {
            if (SelectedRoom?.Type == null || !SelectedRoom.Type.isElevatorShaft)
                return false;
            var sim = GetComponent<TowerSimulation>();
            if (sim?.Elevators == null) return false;
            var shaft = sim.Elevators.FindByRoomId(SelectedRoom.InstanceId);
            if (shaft == null) return false;
            SelectedRoom.PlayerMaintenance = inMaintenance;
            ElevatorShaftRuntime.SyncMaintenanceFromRoom(SelectedRoom, shaft);

            // Re-route anyone the shaft can no longer serve so nobody is left queued.
            sim.Agents?.OnElevatorServiceChanged(SelectedRoom.InstanceId);
            RefreshHelpText();
            StateChanged?.Invoke();
            return true;
        }

        public string GetSelectionSummary()
        {
            if (SelectedRoom?.Type == null) return null;
            var room = SelectedRoom;
            var minY = room.Origin.y;
            var maxY = minY + room.Size.y - 1;
            var floors = minY == maxY
                ? FloorLabel(minY)
                : $"{FloorLabel(minY)}–{FloorLabel(maxY)}";
            var flags = room.IsBroken
                ? "Broken"
                : room.Dirty
                    ? "Dirty"
                    : "OK";
            var summary =
                $"{room.Type.displayName} #{room.InstanceId}\n" +
                $"Origin ({room.Origin.x}, {FloorLabel(room.Origin.y)})  " +
                $"Size {room.Size.x}×{room.Size.y}  Floors {floors}\n" +
                $"Condition {room.Condition}  {flags}";
            if (IsStaffedServiceRoom(room.Type))
            {
                summary += $"\n{HealthHudFormat.StaffLabel(room.Type.id, room.StaffedWorkers)}";
                if (room.StaffedWorkers <= 0 || room.IsBroken || !room.Powered)
                    summary += "\nCoverage: off until it is staffed, powered, and intact.";
            }
            if (room.Type.id == "service_security")
                summary += $"\nGuards on patrol: {CountSecurityAgentsForHome(room)}";
            if (room.Type.id == EconomySystem.ResearchId)
            {
                var sim = GetComponent<TowerSimulation>();
                var research = sim?.Research;
                var pool = EconomySystem.CountResearcherPool(Grid);
                summary += $"\nResearchers in pool: {pool}";
                if (research != null && research.IsRunning && research.ActiveBranch.HasValue)
                {
                    var branch = research.ActiveBranch.Value;
                    var roman = research.ActiveLevel switch
                    {
                        1 => "I",
                        2 => "II",
                        3 => "III",
                        _ => research.ActiveLevel.ToString()
                    };
                    var pct = research.GetProgressPercent(branch, research.ActiveLevel);
                    var state = research.IsPaused ? "Paused" : "Active";
                    summary +=
                        $"\nResearch: {ResearchCatalog.BranchDisplayName(branch)} {roman} " +
                        $"{pct:0}% ({state})";
                }
            }
            var now = Time.realtimeSinceStartup;
            if (RoomInstance.IsGraceRefundEligible(room.Type) && room.IsInBuildGrace(now))
            {
                var secs = room.PlacedAtRealtime + RoomInstance.BuildGraceSeconds - now;
                summary += $"\nUndo refund {secs:0.0}s (${room.GraceRefundAmount():N0})";
            }
            return summary;
        }

        public static bool IsStaffedServiceRoom(RoomTypeSO type) =>
            type != null && type.id is "service_housekeeping" or "service_maintenance" or "service_security"
                or "service_research" or AgentSystem.ClinicId or AgentSystem.MedicalCenterId
                or CrimeSystem.FireStationId or DaycareMarketing.DaycareId
                or ParkingStalls.MailId or ParkingStalls.RecyclingId or ParkingStalls.LoadingDockId;

        public string GetElevatorStatusText()
        {
            if (SelectedRoom?.Type == null || !SelectedRoom.Type.isElevatorShaft)
                return null;

            var now = Time.realtimeSinceStartup;
            if (ActiveCorrectionWindow != null &&
                ActiveCorrectionWindow.ShaftInstanceId == SelectedRoom.InstanceId &&
                ActiveCorrectionWindow.IsActive(now))
            {
                return $"Correction {ActiveCorrectionWindow.SecondsRemaining(now):0.0}s";
            }

            var sim = GetComponent<TowerSimulation>();
            var shaft = sim?.Elevators?.FindByRoomId(SelectedRoom.InstanceId);
            if (shaft == null) return "Service";
            if (!shaft.InMaintenance) return "Service";
            return sim.Elevators.IsDrained(shaft) ? "Ready to shorten" : "Draining";
        }

        int CountSecurityAgentsForHome(RoomInstance home)
        {
            var agents = GetComponent<TowerSimulation>()?.Agents?.Agents;
            if (agents == null || home == null) return 0;
            var count = 0;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent != null &&
                    agent.Role == AgentRole.Security &&
                    ReferenceEquals(agent.HomeRoom, home) &&
                    agent.Phase is not (AgentPhase.AtHome or AgentPhase.Outside))
                    count++;
            }
            return count;
        }

        static string FloorLabel(int y) =>
            y > 0 ? y.ToString() : y < 0 ? $"B{-y}" : "G";

        public bool TryPlaceLobby(int minX, int maxX)
        {
            if (lobbyType == null || maxX < minX) return false;
            if (!OwnsLobbySpan(minX, maxX))
            {
                HelpText = "Buy the adjacent land first.";
                StateChanged?.Invoke();
                return false;
            }

            var cost = BuildEconomy.PlacementCost(lobbyType, maxX - minX + 1);
            if (!Grid.CanPlaceLobby(minX, maxX, TowerGrid.LobbyFloor) ||
                !BuildEconomy.TrySpendCharged(Wallet, cost))
                return false;
            if (!Grid.TryPlaceLobby(lobbyType, minX, maxX, TowerGrid.LobbyFloor, out var room))
            {
                BuildEconomy.RefundCharged(Wallet, cost);
                return false;
            }

            ClearFloorOneHintIfNeeded();
            view.PaintRoom(room);
            // Keep Lobby tool selected so the next section/extend does not require re-click.
            var simulation = GetComponent<TowerSimulation>();
            ApplyRewardBuildCreditAfterPlacement(simulation, cost);
            simulation?.RecordBuildRewardProgress();
            PlayBuildPlaceSfx();
            RefreshHelpText();
            NotifyGridChanged();
            StateChanged?.Invoke();
            return true;
        }

        public bool TryExtendLobby(int newMinX, int newMaxX)
        {
            if (lobbyType == null || newMaxX < newMinX) return false;
            if (!OwnsLobbySpan(newMinX, newMaxX))
            {
                HelpText = "Buy the adjacent land first.";
                StateChanged?.Invoke();
                return false;
            }

            if (!Grid.CanExtendLobby(newMinX, newMaxX)) return false;

            var added = (newMaxX - newMinX + 1) - (Grid.MaxX - Grid.MinX + 1);
            var cost = BuildEconomy.PlacementCost(lobbyType, added);
            if (!BuildEconomy.TrySpendCharged(Wallet, cost)) return false;

            RoomInstance oldLobby = null;
            foreach (var room in Grid.Rooms)
            {
                if (room.Type != null && room.Type.isLobby)
                {
                    oldLobby = room;
                    break;
                }
            }

            if (!Grid.TryExtendLobby(lobbyType, newMinX, newMaxX, out var lobby, out _))
            {
                BuildEconomy.RefundCharged(Wallet, cost);
                return false;
            }

            if (oldLobby != null)
                view.ClearRoom(oldLobby);
            view.PaintRoom(lobby);
            var simulation = GetComponent<TowerSimulation>();
            ApplyRewardBuildCreditAfterPlacement(simulation, cost);
            simulation?.RecordBuildRewardProgress();
            RefreshHelpText();
            NotifyGridChanged();
            StateChanged?.Invoke();
            return true;
        }

        RoomTypeSO ResolveSkyLobbyType()
        {
            if (skyLobbyType != null) return skyLobbyType;
            skyLobbyType = ScriptableObject.CreateInstance<RoomTypeSO>();
            skyLobbyType.id = "sky_lobby";
            skyLobbyType.displayName = "Sky Lobby";
            skyLobbyType.category = RoomCategory.Structure;
            skyLobbyType.isSkyLobby = true;
            skyLobbyType.allowAboveGround = true;
            skyLobbyType.requiredStars = 2;
            skyLobbyType.size = Vector2Int.one;
            skyLobbyType.placeholderColor = new Color(0.72f, 0.78f, 0.92f, 1f);
            return skyLobbyType;
        }

        public bool TryPlaceSkyLobby(int minX, int maxX, int floor)
        {
            var type = ResolveSkyLobbyType();
            if (type == null || maxX < minX) return false;

            var cost = BuildEconomy.PlacementCost(type, maxX - minX + 1);
            if (!Grid.CanPlaceSkyLobby(minX, maxX, floor) ||
                !BuildEconomy.TrySpendCharged(Wallet, cost))
                return false;
            if (!Grid.TryPlaceSkyLobby(type, minX, maxX, floor, out var room))
            {
                BuildEconomy.RefundCharged(Wallet, cost);
                return false;
            }

            view.PaintRoom(room);
            // Keep Lobby/Sky Lobby tool selected (same sticky behavior as room place).
            var simulation = GetComponent<TowerSimulation>();
            ApplyRewardBuildCreditAfterPlacement(simulation, cost);
            simulation?.RecordBuildRewardProgress();
            PlayBuildPlaceSfx();
            RefreshHelpText();
            NotifyGridChanged();
            StateChanged?.Invoke();
            return true;
        }

        public bool TryExtendSkyLobby(int floor, int newMinX, int newMaxX)
        {
            var type = ResolveSkyLobbyType();
            if (type == null || newMaxX < newMinX) return false;
            if (!Grid.CanExtendSkyLobby(floor, newMinX, newMaxX)) return false;

            if (!Grid.TryGetSkyLobbyOnFloor(floor, out var oldSkyLobby))
                return false;

            var added = (newMaxX - newMinX + 1) - oldSkyLobby.Size.x;
            var cost = BuildEconomy.PlacementCost(type, added);
            if (!BuildEconomy.TrySpendCharged(Wallet, cost)) return false;

            if (!Grid.TryExtendSkyLobby(type, floor, newMinX, newMaxX, out var skyLobby, out _))
            {
                BuildEconomy.RefundCharged(Wallet, cost);
                return false;
            }

            view.ClearRoom(oldSkyLobby);
            view.PaintRoom(skyLobby);
            var simulation = GetComponent<TowerSimulation>();
            ApplyRewardBuildCreditAfterPlacement(simulation, cost);
            simulation?.RecordBuildRewardProgress();
            RefreshHelpText();
            NotifyGridChanged();
            StateChanged?.Invoke();
            return true;
        }

        public bool TryPlaceSelected(Vector2Int cell)
        {
            if (!Grid.HasLobby ||
                CurrentTool != BuildTool.PlaceRoom ||
                SelectedRoomType == null ||
                SelectedRoomType.isLobby ||
                SelectedRoomType.isSkyLobby)
            {
                return false;
            }

            var simulation = GetComponent<TowerSimulation>();
            if (simulation?.Stars != null && !simulation.Stars.CanBuild(SelectedRoomType))
            {
                HelpText = $"Needs {SelectedRoomType.requiredStars}★.";
                StateChanged?.Invoke();
                return false;
            }

            if (!CanPlaceMetroStation(SelectedRoomType, cell, simulation, out var metroReason))
            {
                HelpText = metroReason;
                StateChanged?.Invoke();
                return false;
            }

            if (!CanPlaceCathedral(SelectedRoomType, cell, out var cathedralReason))
            {
                HelpText = cathedralReason;
                StateChanged?.Invoke();
                return false;
            }

            var cost = SelectedRoomType.isElevatorShaft
                ? BuildEconomy.PlacementCost(SelectedRoomType, SelectedRoomType.size.y)
                : BuildEconomy.PlacementCost(SelectedRoomType);
            if (!Grid.CanPlace(SelectedRoomType, cell))
            {
                SetAtriumRefusalHelp(SelectedRoomType, cell);
                return false;
            }

            var warnOpenStack = AtriumStackRules.BlocksNonCapOnOpenStack(
                Grid, SelectedRoomType, cell);
            if (!BuildEconomy.TrySpendCharged(Wallet, cost))
                return false;
            if (!Grid.TryPlace(SelectedRoomType, cell, out var room, out var clearedScaffolding))
            {
                BuildEconomy.RefundCharged(Wallet, cost);
                return false;
            }

            var chargedCost = ApplyRewardBuildCreditAfterPlacement(simulation, cost);
            room.RecordConstructionSpend(
                BuildEconomy.RecordedChargedSpend(chargedCost),
                Time.realtimeSinceStartup,
                isInitialPlace: true);
            ApplyAutoHireOnPlace(room);

            foreach (var scaffold in clearedScaffolding)
                view.ClearRoom(scaffold);
            // Transit sits on the rooms layer; keep it visible over rooms built behind.
            PaintRoomKeepingTransitOnTop(room);
            simulation?.RegisterMetroStation(room);
            simulation?.RecordBuildRewardProgress();

            PlayBuildPlaceSfx();
            RefreshHelpText();
            if (warnOpenStack)
                HelpText = AtriumOpenStackWarning;
            NotifyGridChanged();
            StateChanged?.Invoke();
            return true;
        }

        public bool TryExtendElevator(RoomInstance shaft, int newMinY, int newMaxY)
        {
            if (shaft?.Type == null || !shaft.Type.isElevatorShaft) return false;
            var simulation = GetComponent<TowerSimulation>();
            if (simulation?.Stars != null && !simulation.Stars.CanBuild(shaft.Type))
                return false;

            var oldMin = shaft.Origin.y;
            var oldMax = oldMin + shaft.Size.y - 1;
            var added = newMaxY - newMinY + 1 - shaft.Size.y;
            var cost = BuildEconomy.PlacementCost(shaft.Type, added);
            if (added <= 0 ||
                !Grid.CanExtendElevator(shaft, newMinY, newMaxY) ||
                !BuildEconomy.TrySpendCharged(Wallet, cost))
                return false;

            var instanceId = shaft.InstanceId;
            if (!Grid.TryExtendElevator(shaft, newMinY, newMaxY, out _))
            {
                BuildEconomy.RefundCharged(Wallet, cost);
                return false;
            }

            var chargedCost = ApplyRewardBuildCreditAfterPlacement(simulation, cost);
            if (TryFindRoomById(instanceId, out var currentShaft))
                currentShaft.RecordConstructionSpend(
                    BuildEconomy.RecordedChargedSpend(chargedCost),
                    Time.realtimeSinceStartup,
                    isInitialPlace: false);

            BeginOrRefreshCorrectionWindow(instanceId, oldMin, oldMax);
            RepaintAfterElevatorResize(shaft, instanceId);
            if (SelectedRoom != null && SelectedRoom.InstanceId == instanceId)
                ReselectById(instanceId);

            simulation?.RecordBuildRewardProgress();
            PlayBuildPlaceSfx();
            RefreshHelpText();
            NotifyGridChanged();
            StateChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Resize under UX policy: extend always; shorten via correction window or drained maintenance.
        /// </summary>
        public bool TryResizeSelectedElevator(int newMinY, int newMaxY)
        {
            if (SelectedRoom?.Type == null || !SelectedRoom.Type.isElevatorShaft)
                return false;
            return TryResizeElevator(SelectedRoom, newMinY, newMaxY);
        }

        public bool TryResizeElevator(RoomInstance shaft, int newMinY, int newMaxY)
        {
            if (shaft?.Type == null || !shaft.Type.isElevatorShaft) return false;
            if (!Grid.CanResizeElevator(shaft, newMinY, newMaxY)) return false;

            var oldMin = shaft.Origin.y;
            var oldMax = oldMin + shaft.Size.y - 1;
            var growing = newMinY < oldMin || newMaxY > oldMax;
            var shrinking = newMinY > oldMin || newMaxY < oldMax;
            var delta = (newMaxY - newMinY + 1) - shaft.Size.y;
            var now = Time.realtimeSinceStartup;

            if (shrinking)
            {
                if (!CanShortenElevator(shaft, oldMin, oldMax, newMinY, newMaxY, now))
                    return false;
            }

            var growCost = growing ? BuildEconomy.PlacementCost(shaft.Type, delta) : 0;
            if (growing)
            {
                if (!BuildEconomy.TrySpendCharged(Wallet, growCost)) return false;
            }

            var instanceId = shaft.InstanceId;
            if (!Grid.TryResizeElevator(shaft, newMinY, newMaxY, out _))
            {
                if (growing)
                    BuildEconomy.RefundCharged(Wallet, growCost);
                return false;
            }

            if (growing)
            {
                var chargedCost = ApplyRewardBuildCreditAfterPlacement(GetComponent<TowerSimulation>(), growCost);
                if (TryFindRoomById(instanceId, out var currentShaft))
                    currentShaft.RecordConstructionSpend(
                        BuildEconomy.RecordedChargedSpend(chargedCost),
                        Time.realtimeSinceStartup,
                        isInitialPlace: false);
                BeginOrRefreshCorrectionWindow(instanceId, oldMin, oldMax);
            }
            else if (ActiveCorrectionWindow != null &&
                     ActiveCorrectionWindow.ShaftInstanceId == instanceId &&
                     newMinY == ActiveCorrectionWindow.PreviousMinY &&
                     newMaxY == ActiveCorrectionWindow.PreviousMaxY)
            {
                ActiveCorrectionWindow = null;
            }

            RepaintAfterElevatorResize(shaft, instanceId);
            ReselectById(instanceId);
            if (growing)
                GetComponent<TowerSimulation>()?.RecordBuildRewardProgress();
            RefreshHelpText();
            NotifyGridChanged();
            StateChanged?.Invoke();
            return true;
        }

        bool CanShortenElevator(
            RoomInstance shaft,
            int oldMin,
            int oldMax,
            int newMinY,
            int newMaxY,
            float now)
        {
            var sim = GetComponent<TowerSimulation>();
            var runtime = sim?.Elevators?.FindByRoomId(shaft.InstanceId);

            if (ActiveCorrectionWindow != null &&
                ActiveCorrectionWindow.ShaftInstanceId == shaft.InstanceId &&
                ActiveCorrectionWindow.AllowsResize(oldMin, oldMax, newMinY, newMaxY, now))
            {
                // Quick undo: only if no agents depend on the floors being removed.
                return runtime == null || sim.Elevators.CanVacateFloors(runtime, newMinY, newMaxY);
            }

            return runtime != null &&
                   runtime.InMaintenance &&
                   sim.Elevators.IsDrained(runtime);
        }

        void BeginOrRefreshCorrectionWindow(int instanceId, int previousMin, int previousMax)
        {
            var now = Time.realtimeSinceStartup;
            if (ActiveCorrectionWindow != null &&
                ActiveCorrectionWindow.ShaftInstanceId == instanceId)
            {
                // Keep the original pre-extension bounds; only refresh the timer.
                ActiveCorrectionWindow.RefreshDeadline(now);
                return;
            }

            ActiveCorrectionWindow = new ElevatorCorrectionWindow(
                instanceId,
                previousMin,
                previousMax,
                now);
        }

        void RepaintAfterElevatorResize(RoomInstance oldShaft, int instanceId)
        {
            foreach (var c in oldShaft.OccupiedCells())
            {
                view.ClearCell(c, structureMap: false);
                view.ClearCell(c, structureMap: true);
                if (Grid.TryGetRoomAt(c, out var at))
                    view.PaintCell(c, at);
                else
                    RestoreStructureBackground(c);
            }

            foreach (var room in Grid.Rooms)
            {
                if (room.InstanceId != instanceId) continue;
                PaintRoomKeepingTransitOnTop(room);
                break;
            }
        }

        /// <summary>
        /// After clearing both tilemaps, restore visual dirt on empty basement cells.
        /// </summary>
        void RestoreStructureBackground(Vector2Int cell)
        {
            if (view == null) return;
            if (DirtBand.ShouldRestore(cell, Grid))
                view.PaintDirtCell(cell);
        }

        void ReselectById(int instanceId)
        {
            if (TryFindRoomById(instanceId, out var room))
            {
                SelectedRoom = room;
                RefreshSelectionVisuals();
                return;
            }

            ClearSelection();
        }

        bool TryFindRoomById(int instanceId, out RoomInstance room)
        {
            foreach (var candidate in Grid.Rooms)
            {
                if (candidate.InstanceId != instanceId) continue;
                room = candidate;
                return true;
            }

            room = null;
            return false;
        }

        public bool TryDemolishAt(Vector2Int cell)
        {
            if (Grid.TryGetRoomAt(cell, out var blocked) &&
                AtriumStackRules.DemolishBlockedByAtriumAbove(Grid, blocked))
            {
                HelpText = AtriumDemolishBlockedHelp;
                StateChanged?.Invoke();
                return false;
            }

            if (!Grid.TryDemolishAt(cell, out var removed, out var scaffoldsPlaced, out _))
                return false;
            var simulation = GetComponent<TowerSimulation>();
            simulation?.UnregisterMetroStation(removed);
            simulation?.RecordDemolishRewardProgress();

            var refundDelta = BuildGraceRefund.WalletDelta(removed, Time.realtimeSinceStartup);
            if (refundDelta > 0) Wallet.Add(refundDelta);
            else if (refundDelta < 0) Wallet.Subtract(-refundDelta);

            // Stairs (and other transit) may use SpriteRenderer overlays that ClearCell
            // does not touch — drop those before repainting underlays.
            if (view != null)
                view.ClearRoom(removed);

            // Always clear vacated cells first. Scaffolding paints on the structure
            // layer; leaving the old rooms-layer tile made demolished rooms look present.
            foreach (var c in removed.OccupiedCells())
            {
                view.ClearCell(c, structureMap: false);
                view.ClearCell(c, structureMap: true);
                if (Grid.TryGetRoomAt(c, out var at))
                    view.PaintCell(c, at);
                else
                    RestoreStructureBackground(c);
            }

            foreach (var scaffold in scaffoldsPlaced)
                view.PaintRoom(scaffold);
            RefreshHelpText();
            NotifyGridChanged();
            StateChanged?.Invoke();
            return true;
        }

        bool CanPlaceMetroStation(
            RoomTypeSO type,
            Vector2Int origin,
            TowerSimulation simulation,
            out string reason)
        {
            reason = string.Empty;
            if (type == null || type.id != "metro_station")
                return true;

            var metro = simulation?.Metro;
            if (metro == null)
                return true;

            var existing = new List<RectInt>();
            if (Grid != null)
            {
                foreach (var room in Grid.Rooms)
                {
                    if (room?.Type == null || room.Type.id != "metro_station") continue;
                    existing.Add(new RectInt(room.Origin.x, room.Origin.y, room.Size.x, room.Size.y));
                }
            }

            var candidate = new RectInt(origin.x, origin.y, type.size.x, type.size.y);
            var stars = simulation.Stars?.CurrentStars ?? 0;
            return metro.CanPlace(existing, candidate, stars, out reason);
        }

        bool CanPlaceCathedral(RoomTypeSO type, Vector2Int origin, out string reason)
        {
            reason = string.Empty;
            if (type == null || type.id != "leisure_cathedral")
                return true;

            var existing = new List<RectInt>();
            if (Grid != null)
            {
                foreach (var room in Grid.Rooms)
                {
                    if (room?.Type == null || room.Type.id != "leisure_cathedral") continue;
                    existing.Add(new RectInt(room.Origin.x, room.Origin.y, room.Size.x, room.Size.y));
                }
            }

            var candidate = new RectInt(origin.x, origin.y, type.size.x, type.size.y);
            return CathedralPlacement.CanPlace(existing, candidate, out reason);
        }

        void HandleScaffoldDrag(Vector2Int cell)
        {
            if (CurrentTool != BuildTool.Scaffold || !Grid.HasLobby) return;

            if (Input.GetMouseButtonDown(0))
            {
                _draggingScaffold = true;
                _scaffoldPaintedThisDrag.Clear();
            }

            if (!_draggingScaffold) return;

            // Only paint while the button is held — a stale drag flag must not place on hover.
            if (ScaffoldDragRules.ShouldPaintCell(_draggingScaffold, Input.GetMouseButton(0)) &&
                !_scaffoldPaintedThisDrag.Contains(cell) &&
                TryPlaceScaffoldAt(cell))
                _scaffoldPaintedThisDrag.Add(cell);

            var showValid =
                (Grid.TryGetRoomAt(cell, out var existing) &&
                 existing?.Type != null &&
                 existing.Type.isScaffolding) ||
                (Grid.CanPlaceScaffold(cell) && BuildEconomy.CanAffordCharged(Wallet, BuildEconomy.PlacementCost(Grid.ScaffoldingType, 1)));

            view.SetGhost(
                cell,
                Vector2Int.one,
                TowerLookPalette.Scaffold,
                showValid);

            if (Input.GetMouseButtonUp(0))
                EndScaffoldDrag();
        }

        bool IsLobbyToolActive() =>
            CurrentTool == BuildTool.PlaceRoom &&
            SelectedRoomType != null &&
            (SelectedRoomType.isLobby || SelectedRoomType.isSkyLobby);

        void HandleLobbyDrag(Vector2Int cell)
        {
            if (lobbyType == null) return;

            // Initial place: always lobby tool (default at start) or explicit lobby selection.
            var placingNew = !Grid.HasLobby;
            var extending = Grid.HasLobby && IsLobbyToolActive() && !LobbyPlacement.UsesSkyLobby(cell.y);
            if (!placingNew && !extending) return;
            // While the merged Lobby tool is on an upper floor, sky-lobby drag owns the gesture.
            if (placingNew == false && LobbyPlacement.UsesSkyLobby(cell.y) && IsLobbyToolActive())
                return;

            if (Input.GetMouseButtonDown(0))
            {
                _draggingLobby = true;
                _dragStartX = cell.x;
            }

            if (!_draggingLobby) return;

            if (placingNew)
            {
                var minX = Mathf.Min(_dragStartX, cell.x);
                var maxX = Mathf.Max(_dragStartX, cell.x);
                var width = maxX - minX + 1;
                var cost = BuildEconomy.PlacementCost(lobbyType, width);
                var valid = Grid.CanPlaceLobby(minX, maxX, TowerGrid.LobbyFloor) &&
                            BuildEconomy.CanAffordCharged(Wallet, cost) &&
                            OwnsLobbySpan(minX, maxX);
                view.SetGhost(
                    new Vector2Int(minX, TowerGrid.LobbyFloor),
                    new Vector2Int(width, 1),
                    TowerLookPalette.ForRoom(lobbyType),
                    valid);

                if (Input.GetMouseButtonUp(0))
                {
                    _draggingLobby = false;
                    if (valid) TryPlaceLobby(minX, maxX);
                    view.ClearGhost();
                }

                return;
            }

            // Extend: drag defines a span that must contain the existing lobby.
            var dragMin = Mathf.Min(_dragStartX, cell.x);
            var dragMax = Mathf.Max(_dragStartX, cell.x);
            var newMin = Mathf.Min(Grid.MinX, dragMin);
            var newMax = Mathf.Max(Grid.MaxX, dragMax);
            var added = (newMax - newMin + 1) - (Grid.MaxX - Grid.MinX + 1);
            var extendCost = BuildEconomy.PlacementCost(lobbyType, added);
            var extendValid = added > 0 &&
                              Grid.CanExtendLobby(newMin, newMax) &&
                              BuildEconomy.CanAffordCharged(Wallet, extendCost) &&
                              OwnsLobbySpan(newMin, newMax);

            view.SetGhost(
                new Vector2Int(newMin, TowerGrid.LobbyFloor),
                new Vector2Int(newMax - newMin + 1, 1),
                TowerLookPalette.ForRoom(lobbyType),
                extendValid);

            if (Input.GetMouseButtonUp(0))
            {
                _draggingLobby = false;
                if (extendValid) TryExtendLobby(newMin, newMax);
                view.ClearGhost();
            }
        }

        bool IsSkyLobbyToolActive() =>
            IsLobbyToolActive() && LobbyPlacement.UsesSkyLobby(
                _draggingSkyLobby ? _dragSkyFloor : (HoverCell?.y ?? TowerGrid.LobbyFloor));

        void HandleSkyLobbyDrag(Vector2Int cell)
        {
            // Merged Lobby tool: sky only when the cursor/drag is above ground lobby floor.
            if (!IsLobbyToolActive()) return;
            if (!_draggingSkyLobby && !LobbyPlacement.UsesSkyLobby(cell.y)) return;
            var type = ResolveSkyLobbyType();
            if (type == null || cell.y < TowerGrid.MinSkyLobbyHeight) return;

            if (Input.GetMouseButtonDown(0))
            {
                _draggingSkyLobby = true;
                _dragStartX = cell.x;
                _dragSkyFloor = cell.y;
            }

            if (!_draggingSkyLobby) return;

            if (!Grid.TryGetSkyLobbyOnFloor(_dragSkyFloor, out var existing))
            {
                var minX = Mathf.Min(_dragStartX, cell.x);
                var maxX = Mathf.Max(_dragStartX, cell.x);
                var width = maxX - minX + 1;
                var cost = BuildEconomy.PlacementCost(type, width);
                var valid = Grid.CanPlaceSkyLobby(minX, maxX, _dragSkyFloor) &&
                            BuildEconomy.CanAffordCharged(Wallet, cost);
                view.SetGhost(
                    new Vector2Int(minX, _dragSkyFloor),
                    new Vector2Int(width, 1),
                    TowerLookPalette.ForRoom(type),
                    valid);

                if (Input.GetMouseButtonUp(0))
                {
                    _draggingSkyLobby = false;
                    if (valid) TryPlaceSkyLobby(minX, maxX, _dragSkyFloor);
                    view.ClearGhost();
                }

                return;
            }

            var dragMin = Mathf.Min(_dragStartX, cell.x);
            var dragMax = Mathf.Max(_dragStartX, cell.x);
            var newMin = Mathf.Min(existing.Origin.x, dragMin);
            var newMax = Mathf.Max(existing.Origin.x + existing.Size.x - 1, dragMax);
            var added = (newMax - newMin + 1) - existing.Size.x;
            var extendCost = BuildEconomy.PlacementCost(type, added);
            var extendValid = added > 0 &&
                              Grid.CanExtendSkyLobby(_dragSkyFloor, newMin, newMax) &&
                              BuildEconomy.CanAffordCharged(Wallet, extendCost);

            view.SetGhost(
                new Vector2Int(newMin, _dragSkyFloor),
                new Vector2Int(newMax - newMin + 1, 1),
                TowerLookPalette.ForRoom(type),
                extendValid);

            if (Input.GetMouseButtonUp(0))
            {
                _draggingSkyLobby = false;
                if (extendValid) TryExtendSkyLobby(_dragSkyFloor, newMin, newMax);
                view.ClearGhost();
            }
        }

        void HandleElevatorDrag(Vector2Int cell)
        {
            if (!IsElevatorToolActive()) return;

            if (Input.GetMouseButtonDown(0) &&
                Grid.TryGetRoomAt(cell, out var room) &&
                room.Type != null &&
                room.Type.isElevatorShaft)
            {
                _draggingElevator = true;
                _dragStartY = cell.y;
                _elevatorToExtend = room;
            }

            if (!_draggingElevator || _elevatorToExtend == null) return;

            var oldMin = _elevatorToExtend.Origin.y;
            var oldMax = oldMin + _elevatorToExtend.Size.y - 1;
            var dragMin = Mathf.Min(_dragStartY, cell.y);
            var dragMax = Mathf.Max(_dragStartY, cell.y);
            var newMin = Mathf.Min(oldMin, dragMin);
            var newMax = Mathf.Max(oldMax, dragMax);
            var added = newMax - newMin + 1 - _elevatorToExtend.Size.y;
            var cost = BuildEconomy.PlacementCost(_elevatorToExtend.Type, added);
            var valid = added > 0 &&
                        Grid.CanExtendElevator(_elevatorToExtend, newMin, newMax) &&
                        BuildEconomy.CanAffordCharged(Wallet, cost);

            view.SetGhost(
                new Vector2Int(_elevatorToExtend.Origin.x, newMin),
                new Vector2Int(_elevatorToExtend.Size.x, newMax - newMin + 1),
                TowerLookPalette.ForRoom(_elevatorToExtend.Type),
                valid);

            if (!Input.GetMouseButtonUp(0)) return;

            var shaft = _elevatorToExtend;
            _draggingElevator = false;
            _elevatorToExtend = null;
            if (valid) TryExtendElevator(shaft, newMin, newMax);
            view.ClearGhost();
        }

        void HandleElevatorEdgeDrag(Vector2Int cell)
        {
            if (CurrentTool != BuildTool.Select ||
                SelectedRoom?.Type == null ||
                !SelectedRoom.Type.isElevatorShaft)
                return;

            var shaft = SelectedRoom;
            var oldMin = shaft.Origin.y;
            var oldMax = oldMin + shaft.Size.y - 1;
            var x = shaft.Origin.x;

            if (Input.GetMouseButtonDown(0) &&
                (cell.x == x || cell.x == x + shaft.Size.x - 1))
            {
                if (cell.y == oldMax)
                {
                    _draggingElevatorEdge = true;
                    _dragTopEdge = true;
                    _elevatorEdgeShaft = shaft;
                    _dragStartY = cell.y;
                }
                else if (cell.y == oldMin)
                {
                    _draggingElevatorEdge = true;
                    _dragTopEdge = false;
                    _elevatorEdgeShaft = shaft;
                    _dragStartY = cell.y;
                }
            }

            if (!_draggingElevatorEdge || _elevatorEdgeShaft == null) return;

            shaft = _elevatorEdgeShaft;
            oldMin = shaft.Origin.y;
            oldMax = oldMin + shaft.Size.y - 1;
            var newMin = oldMin;
            var newMax = oldMax;
            if (_dragTopEdge)
                newMax = Mathf.Max(oldMin + 1, cell.y);
            else
                newMin = Mathf.Min(oldMax - 1, cell.y);

            var now = Time.realtimeSinceStartup;
            var growing = newMin < oldMin || newMax > oldMax;
            var shrinking = newMin > oldMin || newMax < oldMax;
            var delta = (newMax - newMin + 1) - shaft.Size.y;
            var cost = growing ? BuildEconomy.PlacementCost(shaft.Type, delta) : 0;
            var geometricallyOk = Grid.CanResizeElevator(shaft, newMin, newMax);
            var policyOk = !shrinking ||
                           CanShortenElevator(shaft, oldMin, oldMax, newMin, newMax, now);
            var valid = geometricallyOk &&
                        policyOk &&
                        (!growing || BuildEconomy.CanAffordCharged(Wallet, cost));

            view.SetGhost(
                new Vector2Int(x, newMin),
                new Vector2Int(shaft.Size.x, newMax - newMin + 1),
                TowerLookPalette.ForRoom(shaft.Type),
                valid);

            if (!Input.GetMouseButtonUp(0)) return;

            _draggingElevatorEdge = false;
            _elevatorEdgeShaft = null;
            if (valid) TryResizeElevator(shaft, newMin, newMax);
            view.ClearGhost();
        }

        void RefreshSelectionVisuals()
        {
            if (view == null) return;
            if (SelectedRoom == null)
            {
                view.ClearSelection();
                view.ClearEdgeHandles();
                return;
            }

            view.SetSelection(SelectedRoom);
            if (SelectedRoom.Type != null && SelectedRoom.Type.isElevatorShaft)
                view.SetElevatorEdgeHandles(SelectedRoom);
            else
                view.ClearEdgeHandles();
        }

        void HandleHoverGhost(Vector2Int cell)
        {
            if (_draggingLobby || _draggingElevator || _draggingElevatorEdge || _draggingScaffold) return;

            if (CurrentTool == BuildTool.Select || CurrentTool == BuildTool.Bulldoze)
            {
                view.ClearGhost();
                return;
            }

            if (CurrentTool == BuildTool.Scaffold)
            {
                if (!Grid.HasLobby)
                {
                    view.ClearGhost();
                    return;
                }

                var valid = Grid.CanPlaceScaffold(cell) && BuildEconomy.CanAffordCharged(Wallet, BuildEconomy.PlacementCost(Grid.ScaffoldingType, 1));
                view.SetGhost(
                    cell,
                    Vector2Int.one,
                    TowerLookPalette.Scaffold,
                    valid);
                return;
            }

            if (!Grid.HasLobby)
            {
                if (lobbyType == null)
                {
                    view.ClearGhost();
                    return;
                }

                var onLobbyFloor = cell.y == TowerGrid.LobbyFloor;
                view.SetGhost(
                    new Vector2Int(cell.x, TowerGrid.LobbyFloor),
                    Vector2Int.one,
                    TowerLookPalette.ForRoom(lobbyType),
                    onLobbyFloor && BuildEconomy.CanAffordCharged(Wallet, BuildEconomy.PlacementCost(lobbyType, 1)));
                return;
            }

            if (IsLobbyToolActive())
            {
                // Preview one-cell extension toward cursor when outside current lobby.
                if (cell.y != TowerGrid.LobbyFloor)
                {
                    view.ClearGhost();
                    return;
                }

                var newMin = Mathf.Min(Grid.MinX, cell.x);
                var newMax = Mathf.Max(Grid.MaxX, cell.x);
                var added = (newMax - newMin + 1) - (Grid.MaxX - Grid.MinX + 1);
                if (added <= 0)
                {
                    view.ClearGhost();
                    return;
                }

                var cost = BuildEconomy.PlacementCost(lobbyType, added);
                var valid = Grid.CanExtendLobby(newMin, newMax) && BuildEconomy.CanAffordCharged(Wallet, cost);
                view.SetGhost(
                    new Vector2Int(newMin, TowerGrid.LobbyFloor),
                    new Vector2Int(newMax - newMin + 1, 1),
                    TowerLookPalette.ForRoom(lobbyType),
                    valid);
                return;
            }

            if (CurrentTool != BuildTool.PlaceRoom ||
                SelectedRoomType == null ||
                SelectedRoomType.isLobby ||
                SelectedRoomType.isSkyLobby)
            {
                view.ClearGhost();
                return;
            }

            var roomCost = SelectedRoomType.isElevatorShaft
                ? BuildEconomy.PlacementCost(SelectedRoomType, SelectedRoomType.size.y)
                : BuildEconomy.PlacementCost(SelectedRoomType);
            var roomValid = Grid.CanPlace(SelectedRoomType, cell) && BuildEconomy.CanAffordCharged(Wallet, roomCost);
            view.SetGhost(cell, SelectedRoomType.size, TowerLookPalette.ForRoom(SelectedRoomType), roomValid);
            if (AtriumStackRules.BlocksNonCapOnOpenStack(Grid, SelectedRoomType, cell))
                HelpText = AtriumOpenStackWarning;
            else if (HelpText == AtriumOpenStackWarning)
                RefreshHelpText();
        }

        void ClearFloorOneHintIfNeeded()
        {
            if (_clearedFloorOneHint || view == null) return;
            view.ClearStructureRow(TowerGrid.LobbyFloor, GuideMinX, GuideMaxX);
            _clearedFloorOneHint = true;
        }

        void RefreshHelpText()
        {
            if (!Grid.HasLobby)
            {
                HelpText =
                    "Drag LEFT→RIGHT on Floor G (lobby) to place the Lobby. RMB pan · Scroll zoom.";
                return;
            }

            if (CurrentTool == BuildTool.Select)
            {
                if (SelectedRoom?.Type != null && SelectedRoom.Type.isElevatorShaft)
                {
                    HelpText =
                        "Elevator selected: drag top/bottom edges to extend. " +
                        "Shorten within 10s of an extension, or use Maintenance then drain to shorten later.";
                    return;
                }

                HelpText = SelectedRoom != null
                    ? "Inspecting selection. Click empty space to clear, or pick another room."
                    : "Selector: click any built room to inspect. Elevators show edge handles when selected.";
                return;
            }

            if (CurrentTool == BuildTool.Bulldoze)
            {
                HelpText =
                    "Click a room to remove it. Under floors above, wood scaffolding stays so the tower does not float.";
                return;
            }

            if (CurrentTool == BuildTool.Scaffold)
            {
                HelpText =
                    $"Scaffold (${TowerGrid.ScaffoldBuildCost}): click or drag empty supported cells. " +
                    "Walkable fill; supports floors above. Cannot bulldoze studs that still hold something up.";
                return;
            }

            if (IsLobbyToolActive())
            {
                HelpText =
                    "Lobby: drag on Floor G to extend the ground lobby; drag on upper floors (≥15, spaced from other lobbies) for a sky lobby.";
                return;
            }

            HelpText =
                SelectedRoomType == null
                    ? "Pick Selector / Scaffold / Bulldoze, or Lobby / a build family (stairs and elevators under Transit)."
                    : SelectedRoomType.isStairs
                        ? "Stairs (2×2): BL→UR run. Stack next flight one floor up (share connecting floor). Roles 1+4 cannot overlap; 2+3 can."
                        : SelectedRoomType.isParkingRamp
                            ? "Parking Ramp (3×1): place on B1 (connects to Lobby) or exactly under another ramp with the same X span to continue the shaft downward."
                            : SelectedRoomType.isElevatorShaft
                                ? ElevatorHelpText(SelectedRoomType)
                                : $"Selected: {SelectedRoomType.displayName}. Build only on top of the floor below (no overhangs).";
        }

        void HandleClicks(Vector2Int cell)
        {
            if (!Input.GetMouseButtonDown(0) ||
                _draggingLobby ||
                _draggingSkyLobby ||
                _draggingElevator ||
                _draggingElevatorEdge ||
                _draggingScaffold)
                return;

            var world = worldCamera.ScreenToWorldPoint(Input.mousePosition);
            if (LandEdgeMarkers.TryHit(world, out var hitSide))
            {
                if (SelectedLandSide == hitSide)
                    TryBuySelectedLand();
                else
                    SelectLandSide(hitSide);
                return;
            }

            if (HasLandSelection)
                ClearLandSelection();

            if (CurrentTool == BuildTool.Select)
            {
                // Edge clicks start a drag; don't also re-select / clear.
                if (SelectedRoom?.Type != null &&
                    SelectedRoom.Type.isElevatorShaft &&
                    cell.x == SelectedRoom.Origin.x)
                {
                    var minY = SelectedRoom.Origin.y;
                    var maxY = minY + SelectedRoom.Size.y - 1;
                    if (cell.y == minY || cell.y == maxY)
                        return;
                }

                RoomInstance hit = null;
                if (Grid != null)
                    Grid.TryGetRoomAt(cell, out hit);

                var shouldOpen = TrophyRoomOpenPolicy.ShouldOpenGallery(
                    hit?.Type?.id,
                    hit?.InstanceId ?? 0,
                    SelectedRoom?.Type?.id,
                    SelectedRoom?.InstanceId ?? 0,
                    SelectedRoom != null);

                TrySelectAt(cell);

                if (shouldOpen && hud != null)
                    hud.OpenTrophyGallery();
                return;
            }

            if (CurrentTool == BuildTool.Bulldoze)
            {
                TryDemolishAt(cell);
                return;
            }

            if (CurrentTool == BuildTool.Scaffold)
                return; // handled by HandleScaffoldDrag

            if (IsLobbyToolActive()) return; // handled by drag extend
            TryPlaceSelected(cell);
        }

        bool IsPointerOverHud(Vector3 screen)
        {
            var guiPoint = new Vector2(screen.x, Screen.height - screen.y);
            // Full HUD hit-test (dock, info panel, popout, top bar, maps) — not only the dock.
            // Info-panel clicks (e.g. research Start) must not fall through to world selection.
            return (hud != null && hud.ContainsGuiPoint(guiPoint)) ||
                   CutawayCamera.HorizontalScrollbarScreenRect.Contains(guiPoint) ||
                   CutawayCamera.VerticalScrollbarScreenRect.Contains(guiPoint);
        }

        Vector2Int ScreenToCell(Vector3 screen)
        {
            var world = worldCamera.ScreenToWorldPoint(screen);
            return new Vector2Int(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y));
        }

        void NotifyGridChanged()
        {
            GridChanged?.Invoke();
        }

        void RefreshBuildingShell()
        {
            if (view == null || Grid == null || !Grid.HasLobby) return;
            view.RepaintBuildingShell(Grid);
        }

        void SyncConditionVisuals()
        {
            if (view == null || Grid == null) return;

            var selectedChanged = false;
            foreach (var room in Grid.Rooms)
            {
                if (room?.Type == null) continue;
                var dirty = room.Dirty;
                var broken = room.IsBroken;
                if (_roomVisualState.TryGetValue(room.InstanceId, out var prev) &&
                    prev.dirty == dirty &&
                    prev.broken == broken)
                    continue;

                _roomVisualState[room.InstanceId] = (dirty, broken);
                // Rooms behind stairs share cells; never erase transit tiles.
                PaintRoomKeepingTransitOnTop(room);
                if (ReferenceEquals(room, SelectedRoom))
                    selectedChanged = true;
            }

            // Batch underlay paints can still leave stacked transit stale — one final pass.
            RepaintAllVisibleTransit();

            if (selectedChanged)
            {
                RefreshHelpText();
                StateChanged?.Invoke();
            }
        }

        bool IsElevatorToolActive() =>
            CurrentTool == BuildTool.PlaceRoom &&
            SelectedRoomType != null &&
            SelectedRoomType.isElevatorShaft;

        void SetAtriumRefusalHelp(RoomTypeSO type, Vector2Int origin)
        {
            if (type == null) return;
            var cells = new List<Vector2Int>(Mathf.Max(1, type.size.x * type.size.y));
            for (var y = 0; y < type.size.y; y++)
            for (var x = 0; x < type.size.x; x++)
                cells.Add(new Vector2Int(origin.x + x, origin.y + y));

            if (AtriumStackRules.CanopyBlocks(Grid, cells))
                HelpText = "Cannot place on the Atrium Cap canopy.";
            else if (!AtriumStackRules.CanPlacePiece(Grid, type, origin))
                HelpText = "Atrium Middle and Cap need a matching Base or Middle below.";
            else
                return;
            StateChanged?.Invoke();
        }

        static string ElevatorHelpText(RoomTypeSO type)
        {
            if (type == null) return "Elevator: click to place.";
            return type.ResolvedElevatorKind() switch
            {
                ElevatorShaftKind.Express =>
                    $"Express elevator (2×2): click to place, drag to extend up to {TowerGrid.MaxExpressElevatorSpan} floors (lobby stops only).",
                ElevatorShaftKind.Service =>
                    $"Service elevator (1×2): click to place, drag to extend up to {TowerGrid.MaxNormalElevatorSpan} floors (basement allowed).",
                _ =>
                    $"Elevator (1×2): click to place, drag to extend up to {TowerGrid.MaxNormalElevatorSpan} floors."
            };
        }

        static bool IsVisibleTransit(RoomInstance room) =>
            room?.Type != null &&
            (room.Type.isStairs || room.Type.isElevatorShaft || room.Type.isParkingRamp);

        /// <summary>
        /// Paint a room without erasing stairs/elevators that own shared cells, then
        /// repaint all transit so stacked stairs/shafts stay fully visible.
        /// </summary>
        void PaintRoomKeepingTransitOnTop(RoomInstance room)
        {
            if (view == null || room?.Type == null) return;

            if (IsVisibleTransit(room))
            {
                view.PaintRoom(room);
                return;
            }

            // Skip stacked transit cells (stairs/elevator/ramp). Dollhouse is a full-room
            // overlay; transit is repainted on top so it stays visible over underlay rooms.
            view.PaintRoom(room, IsOpaqueTransitOwnedCell);
            RepaintAllVisibleTransit();
        }

        bool IsOpaqueTransitOwnedCell(Vector2Int cell) =>
            Grid != null &&
            Grid.TryGetRoomAt(cell, out var at) &&
            at?.Type != null &&
            (at.Type.isElevatorShaft || at.Type.isParkingRamp || at.Type.isStairs);

        /// <summary>Re-stacks stairs/elevator art above dollhouse room overlays.</summary>
        public void RepaintTransitOnTop() => RepaintAllVisibleTransit();

        /// <summary>
        /// Reapply the art that depends on the tower's star rating: stairs overlays and the
        /// lobby panorama tiles. Other room types are left alone.
        /// </summary>
        public void RefreshStarStructureArt()
        {
            if (view == null || Grid == null) return;
            view.RefreshStairsOverlays(Grid.Rooms);
            view.RefreshRampOverlays(Grid.Rooms);
            foreach (var room in Grid.Rooms)
            {
                if (room?.Type == null) continue;
                if (!room.Type.isLobby) continue;
                view.PaintRoom(room, IsOpaqueTransitOwnedCell);
            }
        }

        public void ResetRoomVisualSnapshots()
        {
            if (view != null) view.ResetVisualSnapshots();
        }

        public void RepaintAllRooms()
        {
            if (view == null || Grid == null) return;
            view.BeginSnapshotBatch();
            try
            {
                foreach (var room in Grid.Rooms)
                {
                    if (room?.Type == null) continue;
                    if (IsVisibleTransit(room)) continue;
                    view.PaintRoom(room, IsOpaqueTransitOwnedCell);
                }
                RepaintAllVisibleTransit();
            }
            finally
            {
                view.EndSnapshotBatch();
            }
        }

        void RepaintAllVisibleTransit()
        {
            if (view == null || Grid == null) return;
            view.PaintTransitRooms(Grid.Rooms);
        }

        static float RestoreNowTotalMinutes(TowerSnapshotV1 pending)
        {
            if (pending?.clock == null)
                return 6 * 60f;
            return pending.clock.dayIndex * GameClock.MinutesPerDay + pending.clock.minuteOfDay;
        }
    }
}
