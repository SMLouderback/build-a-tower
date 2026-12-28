using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace BuildATower
{
    public sealed partial class TilemapTowerView : MonoBehaviour
    {
        const int TilePixels = 16;
        const int BorderThickness = 2;
        const int LightingBucketMinutes = 15;
        const string DirtArtRoot = "Art/Dirt/";
        const int RoomsTilemapSort = 15;
        const int StairsOverlaySort = 20;
        /// <summary>Opaque elevator shaft front — hides agents/rooms behind the shaft column.</summary>
        const int TransitOcclusionSort = 22;
        /// <summary>Ghost preview, selection wash, and elevator edge handles.</summary>
        const int GhostOverlaySort = 25;

        [SerializeField] Tilemap structureTilemap;
        [SerializeField] Tilemap roomsTilemap;
        [SerializeField] Tilemap transitForegroundTilemap;
        [SerializeField] Tilemap ghostTilemap;
        [SerializeField] Tilemap heatmapTilemap;
        [SerializeField] BuildController build;
        [SerializeField] TowerSimulation simulation;

        readonly Dictionary<(Color color, byte edges), Tile> _tiles = new();
        readonly Dictionary<string, Tile> _dirtArtTiles = new();
        Tile _dirtColorFallback;
        readonly Dictionary<int, SpriteRenderer> _stairsOverlays = new();
        readonly Dictionary<int, SpriteRenderer> _rampOverlays = new();
        readonly Dictionary<int, SpriteRenderer> _dollhouseOverlays = new();
        readonly Dictionary<int, SpriteRenderer> _dollhouseInfraOverlays = new();
        readonly Dictionary<int, SpriteRenderer> _condemnedOverlays = new();
        readonly List<Vector3Int> _ghostCells = new();
        readonly List<Vector3Int> _selectionCells = new();
        readonly List<Vector3Int> _handleCells = new();
        readonly List<Vector3Int> _heatmapCells = new();
        readonly List<Vector3Int> _shellCells = new();
        Tile _buildingShellTile;
        Transform _stairsOverlayRoot;
        Transform _rampOverlayRoot;
        Transform _dollhouseOverlayRoot;
        Transform _condemnedOverlayRoot;
        TrophyRoomChipLayer _trophyChips;
        RoomIssueBadgeLayer _issueBadges;
        ProblemOverlayLayer _problemOverlayRooms;
        int _lastLightingBucket = int.MinValue;
        bool _suppressDollhouseNeighborRepaint;
        int _paintedDirtMinX = int.MaxValue;
        int _paintedDirtMaxX = int.MinValue;
        bool _hasPaintedDirtSpan;

        void Awake()
        {
            if (build == null)
                build = FindAnyObjectByType<BuildController>();
            if (simulation == null)
            {
                simulation = build != null
                    ? build.GetComponent<TowerSimulation>()
                    : null;
                if (simulation == null)
                    simulation = FindAnyObjectByType<TowerSimulation>();
            }

            // Built-in RP: keep Sprites/Default on tilemaps (pink = missing/incompatible shader).
            EnsureSpritesDefaultMaterial(structureTilemap);
            EnsureSpritesDefaultMaterial(roomsTilemap);
            EnsureTransitForegroundTilemap();
            EnsureSpritesDefaultMaterial(transitForegroundTilemap);
            EnsureSpritesDefaultMaterial(ghostTilemap);
            // Rooms layer only — structure keeps default order so basement dirt stays
            // below dollhouse overlays (5) while transit tiles on rooms stay above them.
            ApplyTilemapSortOrder(roomsTilemap, RoomsTilemapSort);
            ApplyTilemapSortOrder(transitForegroundTilemap, TransitOcclusionSort);
            ApplyTilemapSortOrder(ghostTilemap, GhostOverlaySort);
        }

        void EnsureTransitForegroundTilemap()
        {
            if (transitForegroundTilemap != null) return;
            if (roomsTilemap == null) return;

            var parentTransform = roomsTilemap.GetComponentInParent<Grid>()?.transform
                                  ?? roomsTilemap.transform.parent
                                  ?? roomsTilemap.transform;
            var go = new GameObject("TransitForeground");
            go.transform.SetParent(parentTransform, false);
            transitForegroundTilemap = go.AddComponent<Tilemap>();

            if (roomsTilemap.TryGetComponent<TilemapRenderer>(out var roomsRenderer) &&
                go.TryGetComponent<TilemapRenderer>(out var fgRenderer))
            {
                fgRenderer.sortingLayerID = roomsRenderer.sortingLayerID;
                fgRenderer.sortingOrder = TransitOcclusionSort;
            }
        }

        static void ApplyTilemapSortOrder(Tilemap map, int order)
        {
            if (map == null) return;
            if (!map.TryGetComponent<TilemapRenderer>(out var renderer)) return;
            renderer.sortingOrder = order;
        }

        static void EnsureSpritesDefaultMaterial(Tilemap map)
        {
            if (map == null) return;
            if (!map.TryGetComponent<TilemapRenderer>(out var renderer)) return;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            if (renderer.sharedMaterial != null &&
                renderer.sharedMaterial.shader == shader)
                return;
            renderer.sharedMaterial = new Material(shader);
        }

        void Update()
        {
            SyncIssueBadges();
            if (build == null || simulation?.Clock == null) return;
            var bucket = simulation.Clock.MinuteOfDay / LightingBucketMinutes;
            if (bucket == _lastLightingBucket) return;
            _lastLightingBucket = bucket;
            RefreshChangedRooms();
        }

        void SyncIssueBadges()
        {
            if (build?.Grid == null)
                return;
            if (_issueBadges == null)
                _issueBadges = new RoomIssueBadgeLayer(transform);

            var pressure = simulation != null && simulation.Water.Demand > 0
                ? simulation.Water.PressurePercent
                : 100f;
            _issueBadges.Sync(
                build.Grid.Rooms,
                simulation?.Agents,
                simulation?.Stars?.CurrentStars ?? 0,
                simulation?.Climate?.ComfortTierOffset ?? 0,
                pressure,
                CurrentViewport());
            var ortho = Camera.main != null ? Camera.main.orthographicSize : 12f;
            _issueBadges.Pulse(Time.time, ortho);
            _problemOverlayRooms ??= new ProblemOverlayLayer(transform);
            var now = simulation?.Clock != null
                ? simulation.Clock.DayIndex * GameClock.MinutesPerDay + simulation.Clock.MinuteOfDay
                : 0f;
            _problemOverlayRooms.SyncRooms(build.Grid.Rooms, pressure, now, CurrentViewport());
            _problemOverlayRooms.Pulse(Time.time);
            PulseRoomReadability();
        }

        /// <param name="skipCell">
        /// When painting a non-transit room, skip these logic cells (e.g. stairs/elevator
        /// still own the cell in the grid). Prevents underlay rooms from erasing transit tiles.
        /// </param>
        public void PaintRoom(RoomInstance room, System.Func<Vector2Int, bool> skipCell = null)
        {
            _paintDepth++;
            try
            {
                PaintRoomCore(room, skipCell);
            }
            finally
            {
                EndPaint();
            }
        }

        void PaintRoomCore(RoomInstance room, System.Func<Vector2Int, bool> skipCell)
        {
            if (room?.Type == null) return;
            if (!RoomInView(room))
            {
                var repaintVisibleNeighbors = !_suppressDollhouseNeighborRepaint;
                ReleaseOffscreenRoom(room);
                if (repaintVisibleNeighbors)
                    RepaintDollhouseEdgeNeighbors(room, skipCell);
                return;
            }
            TrackPaintedRoom(room);

            var repaintNeighbors = !_suppressDollhouseNeighborRepaint;
            try
            {
            var color = RoomPaintColor(room);
            var occupied = CollectOccupied(room);
            if (IsVisibleTransit(room))
            {
                if (room.Type.isStairs)
                {
                    PaintStairsRoom(room, occupied, color);
                    return;
                }

                if (room.Type.isParkingRamp)
                {
                    PaintRampRoom(room, occupied, color);
                    return;
                }

                if (room.Type.isElevatorShaft && TryPaintElevatorArt(room, occupied))
                    return;

                // Transit draws on the rooms layer so it stays visible over rooms.
                foreach (var cell in occupied)
                {
                    var tile = GetTile(color, EdgeMaskFor(cell, occupied));
                    var tc = ToTileCell(cell);
                    roomsTilemap.SetTile(tc, tile);
                    roomsTilemap.SetColor(tc, Color.white);
                }

                return;
            }

            if (room.Type.isLobby && TryPaintLobbyArt(room, occupied, skipCell))
                return;

            if (room.Type.isSkyLobby && TryPaintLobbyArt(room, occupied, skipCell, new Color(0.88f, 0.92f, 1f, 1f)))
                return;

            if (TryPaintDollhouseArt(room, occupied, skipCell))
            {
                if (OfficeCutawayArt.IsOffice(room.Type))
                    FinishOfficeBrokenVisuals(room, occupied, skipCell, artTilesPainted: false);
                else if (HotelCutawayArt.IsHotel(room.Type))
                    FinishHotelConditionVisuals(room, occupied, skipCell, artTilesPainted: false);
                return;
            }

            if (OfficeCutawayArt.IsOffice(room.Type) && TryPaintOfficeArt(room, occupied, skipCell))
            {
                FinishOfficeBrokenVisuals(room, occupied, skipCell, artTilesPainted: true);
                return;
            }

            if (HotelCutawayArt.IsHotel(room.Type) && TryPaintHotelArt(room, occupied, skipCell))
            {
                FinishHotelConditionVisuals(room, occupied, skipCell, artTilesPainted: true);
                return;
            }

            var map = UsesStructureMap(room) ? structureTilemap : roomsTilemap;
            foreach (var cell in occupied)
            {
                if (skipCell != null && skipCell(cell)) continue;
                var tile = ResolvePaintTile(room, cell, occupied, color);
                var tc = ToTileCell(cell);
                map.SetTile(tc, tile);
                map.SetColor(tc, Color.white);
            }

            if (OfficeCutawayArt.IsOffice(room.Type))
                FinishOfficeBrokenVisuals(room, occupied, skipCell, artTilesPainted: false);
            else if (HotelCutawayArt.IsHotel(room.Type))
                FinishHotelConditionVisuals(room, occupied, skipCell, artTilesPainted: false);
            }
            finally
            {
                RecordSnapshot(room);
                if (repaintNeighbors)
                    RepaintDollhouseEdgeNeighbors(room, skipCell);
            }
        }

        public void PaintCell(Vector2Int cell, RoomInstance room)
        {
            _paintDepth++;
            try
            {
                PaintCellCore(cell, room);
            }
            finally
            {
                EndPaint();
            }
        }

        void PaintCellCore(Vector2Int cell, RoomInstance room)
        {
            if (room?.Type == null) return;
            if (!RoomInView(room))
            {
                var repaintVisibleNeighbors = !_suppressDollhouseNeighborRepaint;
                ReleaseOffscreenRoom(room);
                if (repaintVisibleNeighbors)
                    RepaintDollhouseEdgeNeighbors(room, IsOpaqueTransitOwnedCell);
                return;
            }
            if (CurrentViewport().Enabled && !IsRoomPainted(room))
            {
                PaintRoom(room, IsOpaqueTransitOwnedCell);
                return;
            }
            TrackPaintedRoom(room);
            _snapshots.Remove(room.InstanceId);
            var occupied = CollectOccupied(room);
            var color = RoomPaintColor(room);

            if (IsVisibleTransit(room))
            {
                if (room.Type.isStairs)
                {
                    PaintStairsRoom(room, occupied, color);
                    return;
                }

                if (room.Type.isParkingRamp)
                {
                    PaintRampRoom(room, occupied, color);
                    return;
                }

                if (room.Type.isElevatorShaft)
                {
                    var kind = room.Type.ResolvedElevatorKind();
                    if (StructureCutawayArt.TryElevatorTile(
                            cell.y,
                            room.Origin.y,
                            room.Origin.y + room.Size.y - 1,
                            kind,
                            out var elevTile))
                    {
                        var tc = ToTileCell(cell);
                        roomsTilemap.SetTile(tc, elevTile);
                        var tint = kind == ElevatorShaftKind.Express
                            ? new Color(0.82f, 0.9f, 1f)
                            : Color.white;
                        roomsTilemap.SetColor(tc, tint);
                        PaintElevatorOcclusion(
                            cell,
                            room.Origin.y,
                            room.Origin.y + room.Size.y - 1,
                            kind,
                            elevTile,
                            tint);
                        return;
                    }
                }

                var transitTc = ToTileCell(cell);
                roomsTilemap.SetTile(transitTc, GetTile(color, EdgeMaskFor(cell, occupied)));
                roomsTilemap.SetColor(transitTc, Color.white);
                return;
            }

            if ((room.Type.isLobby || room.Type.isSkyLobby) &&
                StructureCutawayArt.TryLobbyTile(cell.x, out var lobbyTile))
            {
                var tc = ToTileCell(cell);
                structureTilemap.SetTile(tc, lobbyTile);
                structureTilemap.SetColor(
                    tc,
                    room.Type.isSkyLobby ? new Color(0.88f, 0.92f, 1f, 1f) : Color.white);
                return;
            }

            if (TryPaintDollhouseArt(room, occupied, skipCell: null))
            {
                if (OfficeCutawayArt.IsOffice(room.Type))
                    SyncOfficeCondemnedOverlay(room);
                else if (HotelCutawayArt.IsHotel(room.Type))
                    SyncHotelCautionOverlay(room);
                build?.RepaintTransitOnTop();
                return;
            }

            if (OfficeCutawayArt.IsOffice(room.Type) &&
                OfficeCutawayArt.TryOfficeTile(room, cell.x, out var officeTile))
            {
                var tc = ToTileCell(cell);
                roomsTilemap.SetTile(tc, officeTile);
                roomsTilemap.SetColor(
                    tc,
                    room.IsBroken ? OfficeCondemnedOverlay.BrokenTileTint : Color.white);
                SyncOfficeCondemnedOverlay(room);
                return;
            }

            if (HotelCutawayArt.IsHotel(room.Type) &&
                HotelCutawayArt.TryHotelTile(room, cell.x, out var hotelTile))
            {
                var tc = ToTileCell(cell);
                roomsTilemap.SetTile(tc, hotelTile);
                roomsTilemap.SetColor(tc, HotelRoomOverlays.CutawayTileTint(room));
                SyncHotelCautionOverlay(room);
                return;
            }

            var map = UsesStructureMap(room) ? structureTilemap : roomsTilemap;
            var fallbackTc = ToTileCell(cell);
            map.SetTile(fallbackTc, ResolvePaintTile(room, cell, occupied, color));
            map.SetColor(fallbackTc, Color.white);
            if (OfficeCutawayArt.IsOffice(room.Type))
                SyncOfficeCondemnedOverlay(room);
            else if (HotelCutawayArt.IsHotel(room.Type))
                SyncHotelCautionOverlay(room);
        }

        /// <summary>Repaint every stairs/elevator room (call after underlay paints).</summary>
        public void PaintTransitRooms(IEnumerable<RoomInstance> rooms)
        {
            if (rooms == null) return;
            foreach (var room in rooms)
            {
                if (IsVisibleTransit(room))
                    PaintRoom(room);
            }
        }

        public void ClearRoom(RoomInstance room)
        {
            if (room != null)
                _snapshots.Remove(room.InstanceId);
            if (IsRoomPainted(room))
                _paintedRooms.Remove(room.InstanceId);
            var repaintNeighbors = room != null && !_suppressDollhouseNeighborRepaint;
            try
            {
            if (room != null)
            {
                ClearCondemnedOverlay(room.InstanceId);
                ClearDollhouseOverlay(room.InstanceId);
            }

            if (room?.Type != null && room.Type.isStairs)
            {
                ClearStairsOverlay(room.InstanceId);
                // Art stairs are overlay-only; underlay rooms keep their tiles.
                // Palette fallback wrote rooms-layer tiles — clear those.
                if (!StructureCutawayArt.TryStairsSprite(out _))
                {
                    foreach (var cell in room.OccupiedCells())
                        roomsTilemap.SetTile(ToTileCell(cell), null);
                }

                return;
            }

            if (room?.Type != null && room.Type.isParkingRamp)
            {
                ClearRampOverlay(room.InstanceId);
                foreach (var cell in room.OccupiedCells())
                    roomsTilemap.SetTile(ToTileCell(cell), null);
                return;
            }

            if (IsVisibleTransit(room))
            {
                foreach (var cell in room.OccupiedCells())
                {
                    var tc = ToTileCell(cell);
                    roomsTilemap.SetTile(tc, null);
                    if (room.Type.isElevatorShaft)
                        transitForegroundTilemap?.SetTile(tc, null);
                }

                return;
            }

            var map = UsesStructureMap(room) ? structureTilemap : roomsTilemap;
            foreach (var cell in room.OccupiedCells())
                map.SetTile(ToTileCell(cell), null);
            }
            finally
            {
                if (repaintNeighbors)
                    RepaintDollhouseEdgeNeighbors(room, skipCell: null);
            }
        }

        public void ClearCell(Vector2Int cell, bool structureMap)
        {
            var map = structureMap ? structureTilemap : roomsTilemap;
            map.SetTile(ToTileCell(cell), null);
            foreach (var painted in _paintedRooms)
            {
                var room = painted.Value;
                if (cell.x >= room.Origin.x && cell.x < room.Origin.x + room.Size.x &&
                    cell.y >= room.Origin.y && cell.y < room.Origin.y + room.Size.y)
                    _snapshots.Remove(painted.Key);
            }
        }

        public void SetGhost(Vector2Int origin, Vector2Int size, Color color, bool valid)
        {
            ClearGhost();
            // Keep selection/handles from fighting the ghost preview occupancy list.
            var c = valid ? color : Color.Lerp(color, Color.red, 0.65f);
            c.a = 0.45f;
            var occupied = new HashSet<Vector2Int>();
            for (var dy = 0; dy < size.y; dy++)
            for (var dx = 0; dx < size.x; dx++)
                occupied.Add(new Vector2Int(origin.x + dx, origin.y + dy));

            foreach (var logic in occupied)
            {
                var cell = ToTileCell(logic);
                ghostTilemap.SetTile(cell, GetTile(c, EdgeMaskFor(logic, occupied)));
                _ghostCells.Add(cell);
            }
        }

        public void ClearGhost()
        {
            foreach (var cell in _ghostCells)
                ghostTilemap.SetTile(cell, null);
            _ghostCells.Clear();
        }

        public void SetSelection(RoomInstance room)
        {
            ClearSelection();
            if (room == null || ghostTilemap == null) return;
            var color = new Color(1f, 1f, 1f, 0.28f);
            var occupied = CollectOccupied(room);
            foreach (var logic in occupied)
            {
                var tc = ToTileCell(logic);
                ghostTilemap.SetTile(tc, GetTile(color, EdgeMaskFor(logic, occupied)));
                _selectionCells.Add(tc);
            }
        }

        public void ClearSelection()
        {
            if (ghostTilemap == null) return;
            foreach (var cell in _selectionCells)
                ghostTilemap.SetTile(cell, null);
            _selectionCells.Clear();
        }

        public void EnsureHeatmapTilemap()
        {
            if (heatmapTilemap == null)
            {
                if (roomsTilemap == null) return;
                var parent = roomsTilemap.transform.parent;
                if (parent == null) return;

                var go = new GameObject("Heatmap");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = Vector3.zero;
                heatmapTilemap = go.AddComponent<Tilemap>();
                go.AddComponent<TilemapRenderer>();
            }

            ApplyHeatmapSorting();
        }

        void ApplyHeatmapSorting()
        {
            if (heatmapTilemap == null ||
                !heatmapTilemap.TryGetComponent<TilemapRenderer>(out var heatmapRenderer))
                return;

            var roomsOrder = 0;
            if (roomsTilemap != null &&
                roomsTilemap.TryGetComponent<TilemapRenderer>(out var roomsRenderer))
                roomsOrder = roomsRenderer.sortingOrder;

            var order = roomsOrder + 1;

            if (ghostTilemap != null &&
                ghostTilemap.TryGetComponent<TilemapRenderer>(out var ghostRenderer))
            {
                // Keep ghosts/selection/handles above heatmap and room art.
                if (ghostRenderer.sortingOrder <= order)
                    ghostRenderer.sortingOrder = Mathf.Max(order + 1, GhostOverlaySort);
                order = Mathf.Min(order, ghostRenderer.sortingOrder - 1);
            }

            heatmapRenderer.sortingOrder = Mathf.Max(order, roomsOrder + 1);
        }

        public void PaintHeatmap(
            IEnumerable<Vector2Int> roomCells,
            IEnumerable<KeyValuePair<Vector2Int, float>> scores,
            HeatmapColorScale scale)
        {
            EnsureHeatmapTilemap();
            ClearHeatmap();
            if (heatmapTilemap == null) return;

            // Grey-wash all tower room cells so room colors do not show through.
            if (roomCells != null)
            {
                foreach (var cell in roomCells)
                {
                    var tc = ToTileCell(cell);
                    heatmapTilemap.SetTile(tc, GetTile(HeatmapColors.Grey, EdgeMask.All));
                    _heatmapCells.Add(tc);
                }
            }

            if (scores == null) return;

            foreach (var kv in scores)
            {
                Color c;
                if (scale == HeatmapColorScale.Profit)
                {
                    if (!HeatmapColors.TryProfitColor(kv.Value, out c)) continue;
                }
                else if (scale == HeatmapColorScale.Traffic)
                {
                    if (kv.Value <= 0.02f) continue;
                    c = CutawayPresentation.TrafficColor(kv.Value);
                }
                else
                {
                    // Score exactly 0 = grey only (no blue tint).
                    if (kv.Value <= 0.02f) continue;
                    c = HeatmapColors.RiskColor(kv.Value);
                }

                var tc = ToTileCell(kv.Key);
                heatmapTilemap.SetTile(tc, GetTile(c, EdgeMask.All));
                _heatmapCells.Add(tc);
            }
        }

        public void ClearHeatmap()
        {
            if (heatmapTilemap == null) return;
            foreach (var cell in _heatmapCells)
                heatmapTilemap.SetTile(cell, null);
            _heatmapCells.Clear();
        }

        public void SetElevatorEdgeHandles(RoomInstance shaft)
        {
            ClearEdgeHandles();
            if (shaft?.Type == null || !shaft.Type.isElevatorShaft || ghostTilemap == null)
                return;

            var color = new Color(1f, 0.85f, 0.2f, 0.75f);
            var tile = GetTile(color, EdgeMask.All);
            var minY = shaft.Origin.y;
            var maxY = minY + shaft.Size.y - 1;
            for (var dx = 0; dx < shaft.Size.x; dx++)
            {
                var col = shaft.Origin.x + dx;
                var top = ToTileCell(new Vector2Int(col, maxY));
                var bottom = ToTileCell(new Vector2Int(col, minY));
                ghostTilemap.SetTile(top, tile);
                ghostTilemap.SetTile(bottom, tile);
                _handleCells.Add(top);
                if (top != bottom)
                    _handleCells.Add(bottom);
            }
        }

        public void ClearEdgeHandles()
        {
            if (ghostTilemap == null) return;
            foreach (var cell in _handleCells)
                ghostTilemap.SetTile(cell, null);
            _handleCells.Clear();
        }

        /// <summary>
        /// Visual-only starter band: yellow Floor G lobby drag hint, and a wide dirt fill
        /// under ground for basement context. Does not occupy TowerGrid cells.
        /// </summary>
        /// <param name="lobbyMinX">Inclusive left of lobby guide strip.</param>
        /// <param name="lobbyMaxX">Inclusive right of lobby guide strip.</param>
        /// <param name="dirtMinX">Inclusive left of underground dirt.</param>
        /// <param name="dirtMaxX">Inclusive right of underground dirt.</param>
        /// <param name="dirtDepth">How many floors below G to paint dirt (default 10).</param>
        public void ClearStructureDirtOutsideOwnedSpan(int ownedMinX, int ownedMaxX, int depth)
        {
            if (structureTilemap == null || !_hasPaintedDirtSpan) return;
            var d = Mathf.Max(1, depth);
            for (var x = _paintedDirtMinX; x <= _paintedDirtMaxX; x++)
            {
                if (x >= ownedMinX && x <= ownedMaxX) continue;
                for (var y = -1; y >= -d; y--)
                    structureTilemap.SetTile(new Vector3Int(x, y, 0), null);
            }
        }

        void ClearLegacyStarterDirtOutsideOwnedSpan(int ownedMinX, int ownedMaxX, int depth)
        {
            if (structureTilemap == null) return;
            const int legacyMinX = -80;
            const int legacyMaxX = 100;
            var d = Mathf.Max(1, depth);
            for (var x = legacyMinX; x <= legacyMaxX; x++)
            {
                if (x >= ownedMinX && x <= ownedMaxX) continue;
                for (var y = -1; y >= -d; y--)
                    structureTilemap.SetTile(new Vector3Int(x, y, 0), null);
            }
        }

        public void PaintStarterGuides(
            int lobbyMinX,
            int lobbyMaxX,
            int dirtMinX,
            int dirtMaxX,
            int dirtDepth = 10)
        {
            var depth = Mathf.Max(1, dirtDepth);
            if (!_hasPaintedDirtSpan)
                ClearLegacyStarterDirtOutsideOwnedSpan(dirtMinX, dirtMaxX, depth);
            ClearStructureDirtOutsideOwnedSpan(dirtMinX, dirtMaxX, depth);
            var lobbyGuide = GetTile(new Color(0.95f, 0.82f, 0.28f, 1f), EdgeMask.None);

            for (var x = lobbyMinX; x <= lobbyMaxX; x++)
                structureTilemap.SetTile(new Vector3Int(x, TowerGrid.LobbyFloor, 0), lobbyGuide);

            for (var x = dirtMinX; x <= dirtMaxX; x++)
            {
                for (var y = -1; y >= -depth; y--)
                    structureTilemap.SetTile(new Vector3Int(x, y, 0), GetDirtTile(y, x));
            }

            _paintedDirtDepth = _hasPaintedDirtSpan ? Mathf.Max(_paintedDirtDepth, depth) : depth;
            if (!_hasPaintedDirtSpan)
            {
                _paintedDirtMinX = dirtMinX;
                _paintedDirtMaxX = dirtMaxX;
                _hasPaintedDirtSpan = true;
            }
            else
            {
                _paintedDirtMinX = Mathf.Min(_paintedDirtMinX, dirtMinX);
                _paintedDirtMaxX = Mathf.Max(_paintedDirtMaxX, dirtMaxX);
            }
        }

        /// <summary>Repaints brown dirt on the structure layer (basement empty cells).</summary>
        public void PaintDirtCell(Vector2Int cell)
        {
            if (structureTilemap == null) return;
            structureTilemap.SetTile(ToTileCell(cell), GetDirtTile(cell.y, cell.x));
        }

        /// <summary>
        /// Paints grey/dirt structure filler in the tower silhouette gaps (empty cells).
        /// Dollhouse-mapped room cells are skipped so transparent window panes show
        /// sky/parallax; floors/ceilings in the art must stay opaque.
        /// Must not erase lobby/scaffolding/transit tiles that live on the structure map —
        /// otherwise scaffolding becomes invisible while still walkable (agents in "dirt").
        /// </summary>
        public void RepaintBuildingShell(TowerGrid grid)
        {
            if (structureTilemap == null || grid == null) return;

            ClearBuildingShell(grid);

            foreach (var cell in BuildingShellEnvelope.ComputeCells(grid.Rooms))
            {
                if (BuildingShellEnvelope.ShouldSkipShellCell(cell, grid)) continue;

                var tc = ToTileCell(cell);
                if (cell.y < TowerGrid.LobbyFloor)
                    structureTilemap.SetTile(tc, GetDirtTile(cell.y, cell.x));
                else
                    structureTilemap.SetTile(tc, GetBuildingShellTile());

                structureTilemap.SetColor(tc, Color.white);
                _shellCells.Add(tc);
            }

            // Restore any structure-owned paint that an older shell clear may have wiped,
            // and keep scaffolding visible after future shell refreshes.
            RepaintStructureOwnedRooms(grid);
        }

        void ClearBuildingShell(TowerGrid grid)
        {
            if (structureTilemap == null) return;
            foreach (var tc in _shellCells)
            {
                var logic = new Vector2Int(tc.x, tc.y);
                if (grid != null &&
                    grid.TryGetRoomAt(logic, out var room) &&
                    BuildingShellEnvelope.OwnsStructurePaint(room?.Type))
                    continue;

                structureTilemap.SetTile(tc, null);
            }

            _shellCells.Clear();
        }

        void RepaintStructureOwnedRooms(TowerGrid grid)
        {
            if (grid?.Rooms == null) return;
            foreach (var room in grid.Rooms)
            {
                if (room?.Type == null) continue;
                if (!room.Type.isScaffolding && !room.Type.isLobby && !room.Type.isSkyLobby)
                    continue;
                PaintRoom(room);
            }
        }

        Tile GetBuildingShellTile()
        {
            if (_buildingShellTile == null)
                _buildingShellTile = GetTile(TowerLookPalette.BuildingShell, EdgeMask.None);
            return _buildingShellTile;
        }

        public void ClearStructureRow(int floor, int minX, int maxX)
        {
            for (var x = minX; x <= maxX; x++)
                structureTilemap.SetTile(new Vector3Int(x, floor, 0), null);
        }

        bool TryPaintOfficeArt(
            RoomInstance room,
            HashSet<Vector2Int> occupied,
            System.Func<Vector2Int, bool> skipCell)
        {
            foreach (var cell in occupied)
            {
                if (skipCell != null && skipCell(cell)) continue;
                if (!OfficeCutawayArt.TryOfficeTile(room, cell.x, out _))
                    return false;
            }

            foreach (var cell in occupied)
            {
                if (skipCell != null && skipCell(cell)) continue;
                OfficeCutawayArt.TryOfficeTile(room, cell.x, out var tile);
                var tc = ToTileCell(cell);
                roomsTilemap.SetTile(tc, tile);
                roomsTilemap.SetColor(tc, Color.white);
            }

            return true;
        }

        bool TryPaintHotelArt(
            RoomInstance room,
            HashSet<Vector2Int> occupied,
            System.Func<Vector2Int, bool> skipCell)
        {
            foreach (var cell in occupied)
            {
                if (skipCell != null && skipCell(cell)) continue;
                if (!HotelCutawayArt.TryHotelTile(room, cell.x, out _))
                    return false;
            }

            foreach (var cell in occupied)
            {
                if (skipCell != null && skipCell(cell)) continue;
                HotelCutawayArt.TryHotelTile(room, cell.x, out var tile);
                var tc = ToTileCell(cell);
                roomsTilemap.SetTile(tc, tile);
                roomsTilemap.SetColor(tc, Color.white);
            }

            return true;
        }

        bool TryPaintLobbyArt(
            RoomInstance room,
            HashSet<Vector2Int> occupied,
            System.Func<Vector2Int, bool> skipCell,
            Color? tintOverride = null)
        {
            foreach (var cell in occupied)
            {
                if (skipCell != null && skipCell(cell)) continue;
                if (!StructureCutawayArt.TryLobbyTile(cell.x, out _))
                    return false;
            }

            var tint = tintOverride ?? Color.white;
            foreach (var cell in occupied)
            {
                if (skipCell != null && skipCell(cell)) continue;
                StructureCutawayArt.TryLobbyTile(cell.x, out var tile);
                var tc = ToTileCell(cell);
                structureTilemap.SetTile(tc, tile);
                structureTilemap.SetColor(tc, tint);
            }

            return true;
        }

        bool TryPaintElevatorArt(RoomInstance room, HashSet<Vector2Int> occupied)
        {
            var minY = room.Origin.y;
            var maxY = room.Origin.y + room.Size.y - 1;
            var kind = room.Type.ResolvedElevatorKind();
            foreach (var cell in occupied)
            {
                if (!StructureCutawayArt.TryElevatorTile(cell.y, minY, maxY, kind, out _))
                    return false;
            }

            var tint = kind switch
            {
                ElevatorShaftKind.Express => new Color(0.82f, 0.9f, 1f),
                ElevatorShaftKind.Service => Color.white,
                _ => Color.white
            };
            foreach (var cell in occupied)
            {
                StructureCutawayArt.TryElevatorTile(cell.y, minY, maxY, kind, out var tile);
                var tc = ToTileCell(cell);
                roomsTilemap.SetTile(tc, tile);
                roomsTilemap.SetColor(tc, tint);
                PaintElevatorOcclusion(cell, minY, maxY, kind, tile, tint);
            }

            return true;
        }

        void PaintElevatorOcclusion(
            Vector2Int cell,
            int minY,
            int maxY,
            ElevatorShaftKind kind,
            Tile tile,
            Color tint)
        {
            EnsureTransitForegroundTilemap();
            if (transitForegroundTilemap == null) return;

            var occluder = StructureCutawayArt.ElevatorOccluderTile();
            if (occluder == null) return;

            var tc = ToTileCell(cell);
            transitForegroundTilemap.SetTile(tc, occluder);
            transitForegroundTilemap.SetColor(tc, Color.white);
        }

        void RepaintAllElevatorOcclusion()
        {
            if (build?.Grid == null) return;
            PaintTransitRooms(build.Grid.Rooms);
        }

        void Start() => RepaintAllElevatorOcclusion();

        void PaintStairsRoom(RoomInstance room, HashSet<Vector2Int> occupied, Color paletteColor)
        {
            if (StructureCutawayArt.TryStairsSprite(out var sprite))
            {
                // Floating overlay: do not own rooms-layer tiles so underlay rooms show
                // through transparent UL/LR corners of the continuous BL→TR flight.
                SetStairsOverlay(room, sprite, Color.white);
                return;
            }

            ClearStairsOverlay(room.InstanceId);
            foreach (var cell in occupied)
            {
                var tile = GetTile(paletteColor, EdgeMaskFor(cell, occupied));
                roomsTilemap.SetTile(ToTileCell(cell), tile);
            }
        }

        void PaintRampRoom(RoomInstance room, HashSet<Vector2Int> occupied, Color paletteColor)
        {
            if (StructureCutawayArt.TryRampSprite(out var sprite))
            {
                // Overlay-only: drop leftover procedural transit tiles so keyed
                // magenta shows dirt/sky instead of an opaque rooms-layer fill.
                if (roomsTilemap != null)
                {
                    foreach (var cell in occupied)
                        roomsTilemap.SetTile(ToTileCell(cell), null);
                }

                SetRampOverlay(room, sprite, Color.white);
                return;
            }

            ClearRampOverlay(room.InstanceId);
            foreach (var cell in occupied)
            {
                var tile = GetTile(paletteColor, EdgeMaskFor(cell, occupied));
                roomsTilemap.SetTile(ToTileCell(cell), tile);
            }
        }

        void SetStairsOverlay(RoomInstance room, Sprite sprite, Color tint)
        {
            var root = StairsOverlayRoot();
            if (!_stairsOverlays.TryGetValue(room.InstanceId, out var sr) || sr == null)
            {
                sr = RentOverlay(StairsOverlayRoot(), $"StairsOverlay_{room.InstanceId}", StairsOverlaySort);
                _stairsOverlays[room.InstanceId] = sr;
            }

            sr.enabled = true;
            sr.sprite = sprite;
            sr.color = tint;
            // Bottom-left on the lower floor; scale slightly under the 2×2 box so
            // the upper-right meets the underside of the floor above.
            const float stairsFit = 0.90f;
            sr.transform.position = new Vector3(room.Origin.x, room.Origin.y, 0f);
            var b = sprite.bounds.size;
            var sx = b.x > 0.01f ? room.Size.x * stairsFit / b.x : 1f;
            var sy = b.y > 0.01f ? room.Size.y * stairsFit / b.y : 1f;
            sr.transform.localScale = new Vector3(sx, sy, 1f);
        }

        /// <summary>Swap stairs overlays after star-tier art changes.</summary>
        public void RefreshStairsOverlays(IEnumerable<RoomInstance> rooms)
        {
            _paintDepth++;
            try
            {
                RefreshStairsOverlaysCore(rooms);
            }
            finally
            {
                EndPaint();
            }
        }

        void RefreshStairsOverlaysCore(IEnumerable<RoomInstance> rooms)
        {
            if (rooms == null) return;
            foreach (var room in rooms)
            {
                if (room?.Type == null || !room.Type.isStairs) continue;
                if (!StructureCutawayArt.TryStairsSprite(out var sprite)) continue;
                if (!RoomInView(room)) continue;
                TrackPaintedRoom(room);
                SetStairsOverlay(room, sprite, Color.white);
            }
        }

        public void RefreshRampOverlays(IEnumerable<RoomInstance> rooms)
        {
            _paintDepth++;
            try
            {
                RefreshRampOverlaysCore(rooms);
            }
            finally
            {
                EndPaint();
            }
        }

        void RefreshRampOverlaysCore(IEnumerable<RoomInstance> rooms)
        {
            if (rooms == null) return;
            foreach (var room in rooms)
            {
                if (room?.Type == null || !room.Type.isParkingRamp) continue;
                if (!StructureCutawayArt.TryRampSprite(out var sprite)) continue;
                if (!RoomInView(room)) continue;
                TrackPaintedRoom(room);
                SetRampOverlay(room, sprite, Color.white);
            }
        }

        void SetRampOverlay(RoomInstance room, Sprite sprite, Color tint)
        {
            var root = RampOverlayRoot();
            if (!_rampOverlays.TryGetValue(room.InstanceId, out var sr) || sr == null)
            {
                sr = RentOverlay(RampOverlayRoot(), $"RampOverlay_{room.InstanceId}", StairsOverlaySort + room.Origin.y);
                _rampOverlays[room.InstanceId] = sr;
            }

            sr.enabled = true;
            sr.sprite = sprite;
            sr.color = tint;
            sr.sortingOrder = StairsOverlaySort + room.Origin.y;
            sr.transform.position = new Vector3(room.Origin.x, room.Origin.y, 0f);
            var b = sprite.bounds.size;
            var sx = b.x > 0.01f ? room.Size.x / b.x : 1f;
            var sy = b.y > 0.01f ? room.Size.y / b.y : 1f;
            sr.transform.localScale = new Vector3(sx, sy, 1f);
        }

        void ClearStairsOverlay(int instanceId)
        {
            if (!_stairsOverlays.TryGetValue(instanceId, out var sr)) return;
            if (sr != null)
                _overlayPool.Release(sr);
            _stairsOverlays.Remove(instanceId);
        }

        void ClearRampOverlay(int instanceId)
        {
            if (!_rampOverlays.TryGetValue(instanceId, out var sr)) return;
            if (sr != null)
                _overlayPool.Release(sr);
            _rampOverlays.Remove(instanceId);
        }

        Tile ResolvePaintTile(
            RoomInstance room,
            Vector2Int cell,
            HashSet<Vector2Int> occupied,
            Color color)
        {
            if (room?.Type != null &&
                room.Type.isScaffolding &&
                StructureCutawayArt.TryScaffoldTile(out var scaffold))
                return scaffold;
            return GetTile(color, EdgeMaskFor(cell, occupied));
        }

        bool TryPaintDollhouseArt(
            RoomInstance room,
            HashSet<Vector2Int> occupied,
            System.Func<Vector2Int, bool> skipCell)
        {
            if (!RoomDollhouseArt.TrySprite(room, out var baseSprite))
                return false;

            var grid = ResolveTowerGrid();
            var leftExterior = true;
            var rightExterior = true;
            if (grid != null)
                RoomExteriorFaces.Evaluate(grid, room, out leftExterior, out rightExterior);
            var atriumRole = AtriumStackRoles.RoleFor(grid, room);
            var family = room.Type.ResolvedBuildFamily();
            var sprite = DollhouseContextArt.GetSprite(
                room.Type,
                leftExterior,
                rightExterior,
                atriumRole,
                family,
                baseSprite);
            if (sprite == null)
                return false;

            // Overlay-only: leave rooms-layer tiles empty so transparent edges
            // show the sky/dirt, and stairs/elevator keep their own paint.
            if (roomsTilemap != null)
            {
                foreach (var cell in occupied)
                {
                    if (skipCell != null && skipCell(cell)) continue;
                    roomsTilemap.SetTile(ToTileCell(cell), null);
                }
            }

            SetDollhouseOverlay(room, sprite, DollhouseTint(room));
            SetDollhouseInfrastructureOverlay(room, leftExterior, rightExterior);
            SyncTrophyRoomChips(room);
            return true;
        }

        TowerGrid ResolveTowerGrid()
        {
            if (build == null)
                build = FindAnyObjectByType<BuildController>();
            return build?.Grid;
        }

        void RepaintDollhouseEdgeNeighbors(
            RoomInstance changedRoom,
            System.Func<Vector2Int, bool> skipCell)
        {
            _paintDepth++;
            try
            {
                RepaintDollhouseEdgeNeighborsCore(changedRoom, skipCell);
            }
            finally
            {
                EndPaint();
            }
        }

        void RepaintDollhouseEdgeNeighborsCore(RoomInstance changedRoom, System.Func<Vector2Int, bool> skipCell)
        {
            var grid = ResolveTowerGrid();
            var neighbors = DollhouseRepaintSet.Collect(grid, changedRoom);
            if (neighbors.Count == 0)
                return;

            _suppressDollhouseNeighborRepaint = true;
            try
            {
                foreach (var neighbor in neighbors)
                {
                    if (neighbor?.Type == null || !RoomInView(neighbor))
                        continue;
                    if (!IsRoomPainted(neighbor))
                    {
                        PaintRoom(neighbor, skipCell ?? IsOpaqueTransitOwnedCell);
                        continue;
                    }
                    if (HasPendingVisualChange(neighbor))
                    {
                        PaintRoom(neighbor, skipCell ?? IsOpaqueTransitOwnedCell);
                        continue;
                    }
                    var occupied = CollectOccupied(neighbor);
                    TryPaintDollhouseArt(
                        neighbor,
                        occupied,
                        skipCell ?? IsOpaqueTransitOwnedCell);
                    RecordSnapshot(neighbor);
                }
            }
            finally
            {
                _suppressDollhouseNeighborRepaint = false;
            }
        }

        bool IsOpaqueTransitOwnedCell(Vector2Int cell)
        {
            var grid = ResolveTowerGrid();
            return grid != null &&
                   grid.TryGetRoomAt(cell, out var at) &&
                   IsVisibleTransit(at);
        }

        void SetDollhouseOverlay(RoomInstance room, Sprite sprite, Color tint)
        {
            var root = DollhouseOverlayRoot();
            if (!_dollhouseOverlays.TryGetValue(room.InstanceId, out var sr) || sr == null)
            {
                sr = RentOverlay(DollhouseOverlayRoot(), $"DollhouseOverlay_{room.InstanceId}", RoomDollhouseArt.SortingOrder);
                _dollhouseOverlays[room.InstanceId] = sr;
            }

            sr.enabled = true;
            sr.sprite = sprite;
            sr.color = tint;
            TrackCrimeTint(room);
            sr.transform.position = new Vector3(room.Origin.x, room.Origin.y, CutawayPresentation.FurnitureZ);
            var b = sprite.bounds.size;
            // Normalized cell canvases should already be cells×PPU → identity scale.
            // Still OverlayScale as a safety net if a leaf missed normalize.
            var scale = RoomDollhouseArt.OverlayScale(new Vector2(b.x, b.y), room.Size);
            if (Mathf.Abs(scale.x - 1f) < 0.02f && Mathf.Abs(scale.y - 1f) < 0.02f)
                scale = Vector3.one;
            sr.transform.localScale = scale;
        }

        Color DollhouseTint(RoomInstance room, HashSet<int> occupiedIds = null)
        {
            Color tint;
            if (HotelCutawayArt.IsHotel(room?.Type))
                tint = HotelRoomOverlays.CutawayTileTint(room);
            else if (room != null && room.IsBroken)
                tint = OfficeCondemnedOverlay.BrokenTileTint;
            else if (room != null && room.Dirty)
                tint = HotelRoomOverlays.DirtyOnlyTint;
            else
                tint = Color.white;

            var known = occupiedIds ?? CollectOccupiedRoomIds();
            var occupied = known == null || (room != null && known.Contains(room.InstanceId));
            tint = CutawayPresentation.ApplyVacant(tint, occupied);
            tint = CutawayPresentation.ApplyStressPulse(
                tint,
                simulation != null && simulation.Crime != null
                    ? simulation.Crime.GetCrime(room.Origin.y)
                    : 0f,
                Time.time);
            if (_roomStateVisuals == null)
                _roomStateVisuals = GetComponent<RoomStateVisualController>();
            if (_roomStateVisuals == null)
                _roomStateVisuals = gameObject.AddComponent<RoomStateVisualController>();
            tint = _roomStateVisuals.Apply(room, tint, occupied);
            return InteriorLighting.Apply(
                tint,
                CurrentMinuteOfDay(),
                IsSubterranean(room));
        }

        readonly HashSet<int> _occupiedRoomIds = new();

        HashSet<int> CollectOccupiedRoomIds()
        {
            var agents = simulation?.Agents?.Agents;
            if (agents == null) return null;
            _occupiedRoomIds.Clear();
            for (var i = 0; i < agents.Count; i++)
            {
                var home = agents[i]?.HomeRoom;
                if (home != null) _occupiedRoomIds.Add(home.InstanceId);
            }
            return _occupiedRoomIds;
        }

        void PulseRoomReadability()
        {
            if (build?.Grid == null) return;
            var occupied = CollectOccupiedRoomIds();
            var viewport = CurrentViewport();
            foreach (var room in build.Grid.Rooms)
            {
                if (room == null || !viewport.Intersects(room)) continue;
                if (!_dollhouseOverlays.TryGetValue(room.InstanceId, out var sr) || sr == null)
                    continue;
                var crime = simulation != null && simulation.Crime != null
                    ? simulation.Crime.GetCrime(room.Origin.y)
                    : 0f;
                var occupiedRoom = occupied == null || occupied.Contains(room.InstanceId);
                var crimeSubsided = crime < CutawayPresentation.StressCrimeStart &&
                    _crimeTintedRooms.Contains(room.InstanceId);
                if (!crimeSubsided && crime < CutawayPresentation.StressCrimeStart && occupiedRoom && !room.Dirty && !room.IsBroken)
                    continue;
                sr.color = DollhouseTint(room, occupied);
                TrackCrimeTint(room);
            }
        }

        void SetDollhouseInfrastructureOverlay(
            RoomInstance room,
            bool leftExterior,
            bool rightExterior)
        {
            // Single-plate dollhouse: no adjacency party-wall underlay (always open sides).
            var skipCeiling = AtriumStackRules.IsCap(room.Type);
            var infra = DollhouseInfrastructureArt.GetSprite(room.Size, leftExterior: true, rightExterior: true, skipCeiling);
            if (infra == null)
            {
                ClearDollhouseInfrastructureOverlay(room.InstanceId);
                return;
            }

            var root = DollhouseOverlayRoot();
            if (!_dollhouseInfraOverlays.TryGetValue(room.InstanceId, out var sr) || sr == null)
            {
                sr = RentOverlay(DollhouseOverlayRoot(), $"DollhouseInfra_{room.InstanceId}", DollhouseInfrastructureArt.SortingOrder);
                _dollhouseInfraOverlays[room.InstanceId] = sr;
            }

            sr.enabled = true;
            sr.sprite = infra;
            sr.color = Color.white;
            sr.transform.position = new Vector3(room.Origin.x, room.Origin.y, 0f);
            var b = infra.bounds.size;
            sr.transform.localScale = RoomDollhouseArt.OverlayScale(
                new Vector2(b.x, b.y),
                room.Size);
        }

        void ClearDollhouseInfrastructureOverlay(int instanceId)
        {
            if (!_dollhouseInfraOverlays.TryGetValue(instanceId, out var sr)) return;
            if (sr != null)
                _overlayPool.Release(sr);
            _dollhouseInfraOverlays.Remove(instanceId);
        }

        TrophyCase ResolveTrophyCase()
        {
            if (TrophyRoomDisplay.CutawayPaintCase != null)
                return TrophyRoomDisplay.CutawayPaintCase;

            if (simulation == null)
            {
                simulation = build != null
                    ? build.GetComponent<TowerSimulation>()
                    : null;
                if (simulation == null)
                    simulation = FindAnyObjectByType<TowerSimulation>();
            }

            return simulation?.Rewards?.TrophyCase;
        }

        void SyncTrophyRoomChips(RoomInstance room)
        {
            if (room?.Type == null || room.Type.id != TrophyRoomDisplay.RoomTypeId)
                return;
            if (_trophyChips == null)
                _trophyChips = new TrophyRoomChipLayer(transform);
            _trophyChips.Apply(room, ResolveTrophyCase());
        }

        void ClearTrophyRoomChips(int instanceId)
        {
            _trophyChips?.Clear(instanceId);
        }

        void ClearDollhouseOverlay(int instanceId)
        {
            _crimeTintedRooms.Remove(instanceId);
            ClearDollhouseInfrastructureOverlay(instanceId);
            ClearTrophyRoomChips(instanceId);
            if (!_dollhouseOverlays.TryGetValue(instanceId, out var sr)) return;
            if (sr != null)
                _overlayPool.Release(sr);
            _dollhouseOverlays.Remove(instanceId);
        }

        void FinishOfficeBrokenVisuals(
            RoomInstance room,
            HashSet<Vector2Int> occupied,
            System.Func<Vector2Int, bool> skipCell,
            bool artTilesPainted)
        {
            if (!OfficeCutawayArt.IsOffice(room.Type)) return;

            if (room.IsBroken)
            {
                if (artTilesPainted)
                    ApplyOfficeBrokenWash(occupied, skipCell);
                SetCondemnedOverlay(room);
                return;
            }

            ClearCondemnedOverlay(room.InstanceId);
            if (artTilesPainted)
                ResetOfficeTileColors(occupied, skipCell);
        }

        void FinishHotelConditionVisuals(
            RoomInstance room,
            HashSet<Vector2Int> occupied,
            System.Func<Vector2Int, bool> skipCell,
            bool artTilesPainted)
        {
            if (!HotelCutawayArt.IsHotel(room.Type)) return;

            if (artTilesPainted)
                ApplyHotelCutawayTints(room, occupied, skipCell);

            if (room.IsBroken)
                SetCondemnedOverlay(room);
            else
                ClearCondemnedOverlay(room.InstanceId);
        }

        void SyncOfficeCondemnedOverlay(RoomInstance room)
        {
            if (room == null || !OfficeCutawayArt.IsOffice(room.Type)) return;
            if (room.IsBroken)
                SetCondemnedOverlay(room);
            else
                ClearCondemnedOverlay(room.InstanceId);
        }

        void SyncHotelCautionOverlay(RoomInstance room)
        {
            if (room == null || !HotelCutawayArt.IsHotel(room.Type)) return;
            if (room.IsBroken)
                SetCondemnedOverlay(room);
            else
                ClearCondemnedOverlay(room.InstanceId);
        }

        void ApplyHotelCutawayTints(
            RoomInstance room,
            HashSet<Vector2Int> occupied,
            System.Func<Vector2Int, bool> skipCell)
        {
            var tint = HotelRoomOverlays.CutawayTileTint(room);
            foreach (var cell in occupied)
            {
                if (skipCell != null && skipCell(cell)) continue;
                roomsTilemap.SetColor(ToTileCell(cell), tint);
            }
        }

        void ApplyOfficeBrokenWash(
            HashSet<Vector2Int> occupied,
            System.Func<Vector2Int, bool> skipCell)
        {
            var tint = OfficeCondemnedOverlay.BrokenTileTint;
            foreach (var cell in occupied)
            {
                if (skipCell != null && skipCell(cell)) continue;
                roomsTilemap.SetColor(ToTileCell(cell), tint);
            }
        }

        void ResetOfficeTileColors(
            HashSet<Vector2Int> occupied,
            System.Func<Vector2Int, bool> skipCell)
        {
            foreach (var cell in occupied)
            {
                if (skipCell != null && skipCell(cell)) continue;
                roomsTilemap.SetColor(ToTileCell(cell), Color.white);
            }
        }

        void SetCondemnedOverlay(RoomInstance room)
        {
            var root = CondemnedOverlayRoot();
            if (!_condemnedOverlays.TryGetValue(room.InstanceId, out var sr) || sr == null)
            {
                sr = RentOverlay(CondemnedOverlayRoot(), $"CondemnedOverlay_{room.InstanceId}", OfficeCondemnedOverlay.SortingOrder);
                _condemnedOverlays[room.InstanceId] = sr;
            }

            var sprite = OfficeCondemnedOverlay.GetSprite(room.Size.x, room.Size.y);
            sr.enabled = true;
            sr.sprite = sprite;
            sr.color = Color.white;
            sr.transform.position = new Vector3(
                room.Origin.x + room.Size.x * 0.5f,
                room.Origin.y + room.Size.y * 0.5f,
                0f);
            sr.transform.localScale = Vector3.one;
        }

        void ClearCondemnedOverlay(int instanceId)
        {
            if (!_condemnedOverlays.TryGetValue(instanceId, out var sr)) return;
            if (sr != null)
                _overlayPool.Release(sr);
            _condemnedOverlays.Remove(instanceId);
        }

        Transform CondemnedOverlayRoot()
        {
            if (_condemnedOverlayRoot != null) return _condemnedOverlayRoot;
            var go = new GameObject("CondemnedOverlays");
            go.transform.SetParent(transform, false);
            _condemnedOverlayRoot = go.transform;
            return _condemnedOverlayRoot;
        }

        Transform StairsOverlayRoot()
        {
            if (_stairsOverlayRoot != null) return _stairsOverlayRoot;
            var go = new GameObject("StairsOverlays");
            go.transform.SetParent(transform, false);
            _stairsOverlayRoot = go.transform;
            return _stairsOverlayRoot;
        }

        Transform RampOverlayRoot()
        {
            if (_rampOverlayRoot != null) return _rampOverlayRoot;
            var go = new GameObject("RampOverlays");
            go.transform.SetParent(transform, false);
            _rampOverlayRoot = go.transform;
            return _rampOverlayRoot;
        }

        Transform DollhouseOverlayRoot()
        {
            if (_dollhouseOverlayRoot != null) return _dollhouseOverlayRoot;
            var go = new GameObject("DollhouseOverlays");
            go.transform.SetParent(transform, false);
            _dollhouseOverlayRoot = go.transform;
            return _dollhouseOverlayRoot;
        }

        Tile GetDirtTile(int cellY, int cellX)
        {
            var leaf = DirtBand.DirtTileResource(cellY, cellX);
            if (_dirtArtTiles.TryGetValue(leaf, out var cached))
                return cached;

            var tile = TryLoadDirtArtTile(leaf) ?? GetDirtColorFallback();
            _dirtArtTiles[leaf] = tile;
            return tile;
        }

        Tile GetDirtColorFallback()
        {
            if (_dirtColorFallback == null)
                _dirtColorFallback = GetTile(DirtBand.Color, EdgeMask.None);
            return _dirtColorFallback;
        }

        static Tile TryLoadDirtArtTile(string leafName)
        {
            var path = DirtArtRoot + leafName;
            byte[] png = null;
            var ta = Resources.Load<TextAsset>(path);
            if (ta != null) png = ta.bytes;
            if (png == null || png.Length < 32)
            {
                var srcTex = Resources.Load<Texture2D>(path);
                if (srcTex == null) return null;
                try { png = srcTex.EncodeToPNG(); }
                catch (UnityException) { return null; }
            }

            if (png == null || png.Length < 32) return null;

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = leafName
            };
            if (!tex.LoadImage(png, false)) return null;

            var tile = ScriptableObject.CreateInstance<Tile>();
            var ppu = tex.width > 0 ? (float)tex.width : TilePixels;
            tile.sprite = Sprite.Create(
                tex,
                new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                ppu);
            tile.color = Color.white;
            tile.name = leafName;
            return tile;
        }

        Tile GetTile(Color color, byte edges)
        {
            var key = (color, edges);
            if (_tiles.TryGetValue(key, out var existing)) return existing;

            var tile = ScriptableObject.CreateInstance<Tile>();
            var tex = new Texture2D(TilePixels, TilePixels, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var border = Color.Lerp(color, Color.black, 0.55f);
            border.a = color.a;

            for (var y = 0; y < TilePixels; y++)
            for (var x = 0; x < TilePixels; x++)
            {
                var onBorder =
                    ((edges & EdgeMask.Left) != 0 && x < BorderThickness) ||
                    ((edges & EdgeMask.Right) != 0 && x >= TilePixels - BorderThickness) ||
                    ((edges & EdgeMask.Bottom) != 0 && y < BorderThickness) ||
                    ((edges & EdgeMask.Top) != 0 && y >= TilePixels - BorderThickness);
                tex.SetPixel(x, y, onBorder ? border : color);
            }

            tex.Apply();
            tile.sprite = Sprite.Create(
                tex,
                new Rect(0, 0, TilePixels, TilePixels),
                new Vector2(0.5f, 0.5f),
                TilePixels);
            tile.color = Color.white;
            _tiles[key] = tile;
            return tile;
        }

        static HashSet<Vector2Int> CollectOccupied(RoomInstance room)
        {
            var occupied = new HashSet<Vector2Int>();
            foreach (var cell in room.OccupiedCells())
                occupied.Add(cell);
            return occupied;
        }

        static byte EdgeMaskFor(Vector2Int cell, HashSet<Vector2Int> occupied)
        {
            byte edges = EdgeMask.None;
            if (!occupied.Contains(new Vector2Int(cell.x - 1, cell.y))) edges |= EdgeMask.Left;
            if (!occupied.Contains(new Vector2Int(cell.x + 1, cell.y))) edges |= EdgeMask.Right;
            if (!occupied.Contains(new Vector2Int(cell.x, cell.y - 1))) edges |= EdgeMask.Bottom;
            if (!occupied.Contains(new Vector2Int(cell.x, cell.y + 1))) edges |= EdgeMask.Top;
            return edges;
        }

        static Vector3Int ToTileCell(Vector2Int logic) =>
            new(logic.x, logic.y, 0);

        /// <summary>
        /// Palette → broken/dirty wash → interior lighting by time of day.
        /// </summary>
        public Color RoomPaintColor(RoomInstance room) =>
            RoomPaintColor(room, CurrentMinuteOfDay());

        public static Color RoomPaintColor(RoomInstance room, int minuteOfDay)
        {
            var baseColor = room?.Type != null
                ? TowerLookPalette.ForRoom(room.Type)
                : Color.magenta;
            if (room == null) return baseColor;

            if (room.IsBroken)
            {
                var gray = baseColor.grayscale;
                var c = Color.Lerp(baseColor, new Color(gray, gray, gray, baseColor.a), 0.75f);
                baseColor = new Color(c.r * 0.45f, c.g * 0.45f, c.b * 0.45f, baseColor.a);
            }
            else if (room.Dirty)
            {
                baseColor = Color.Lerp(baseColor, new Color(0.45f, 0.28f, 0.12f, baseColor.a), 0.55f);
            }

            return InteriorLighting.Apply(baseColor, minuteOfDay, IsSubterranean(room));
        }

        int CurrentMinuteOfDay()
        {
            if (simulation == null)
                simulation = FindAnyObjectByType<TowerSimulation>();
            return simulation?.Clock != null ? simulation.Clock.MinuteOfDay : DayNightSky.DayStart;
        }

        static bool IsSubterranean(RoomInstance room)
        {
            if (room?.Type == null) return false;
            if (room.Origin.y < TowerGrid.LobbyFloor) return true;
            return room.Type.category == RoomCategory.Parking ||
                   ParkingStalls.IsParking(room.Type) ||
                   ParkingStalls.IsRamp(room.Type);
        }

        static bool UsesStructureMap(RoomInstance room) =>
            room.Type != null && (room.Type.isLobby || room.Type.isScaffolding);

        static bool IsVisibleTransit(RoomInstance room) =>
            room?.Type != null &&
            (room.Type.isStairs || room.Type.isElevatorShaft || room.Type.isParkingRamp);

        static class EdgeMask
        {
            public const byte None = 0;
            public const byte Left = 1;
            public const byte Right = 2;
            public const byte Bottom = 4;
            public const byte Top = 8;
            public const byte All = Left | Right | Bottom | Top;
        }
    }
}
