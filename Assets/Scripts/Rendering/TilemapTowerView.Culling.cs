using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    public sealed partial class TilemapTowerView
    {
        readonly SpriteRendererPool _overlayPool = new();
        readonly Dictionary<int, RoomInstance> _paintedRooms = new();
        readonly List<RoomInstance> _hideRooms = new();
        readonly HashSet<RoomInstance> _restoreRooms = new();
        readonly HashSet<RoomInstance> _currentRooms = new();
        bool _hasTestViewport;
        ViewportCull _testViewport;
        ViewportCull _lastViewport;
        TowerGrid _lastGrid;
        int _lastGridRevision = -1;
        bool _viewportInitialized;
        Camera _cullCamera;

        public void SetViewportForTests(ViewportCull viewport)
        {
            _hasTestViewport = true;
            _testViewport = viewport;
            _viewportInitialized = false;
        }

        ViewportCull CurrentViewport()
        {
            if (_hasTestViewport) return _testViewport;
            if (!Application.isPlaying) return default;
            if (_cullCamera == null || !_cullCamera.isActiveAndEnabled || !_cullCamera.CompareTag("MainCamera"))
                _cullCamera = Camera.main;
            return ViewportCull.FromCamera(_cullCamera);
        }

        bool RoomInView(RoomInstance room) => CurrentViewport().Intersects(room);

        public bool IsRoomPainted(RoomInstance room) =>
            room != null && _paintedRooms.TryGetValue(room.InstanceId, out var painted) &&
            ReferenceEquals(painted, room);

        void LateUpdate()
        {
            var changed = !_viewportInitialized || !CurrentViewport().SameAs(_lastViewport);
            SyncViewport();
            if (changed && Application.isPlaying)
                SyncIssueBadges();
        }

        SpriteRenderer RentOverlay(Transform root, string name, int order) =>
            _overlayPool.Get(root, name, order);

        static bool Overlaps(RoomInstance a, RoomInstance b) =>
            a.Origin.x < b.Origin.x + b.Size.x && b.Origin.x < a.Origin.x + a.Size.x &&
            a.Origin.y < b.Origin.y + b.Size.y && b.Origin.y < a.Origin.y + a.Size.y;

        public void SyncViewport()
        {
            var grid = ResolveTowerGrid();
            if (grid == null) return;
            var viewport = CurrentViewport();
            if (_viewportInitialized && ReferenceEquals(grid, _lastGrid) &&
                grid.Revision == _lastGridRevision && viewport.SameAs(_lastViewport))
                return;

            _viewportInitialized = true;
            _lastViewport = viewport;
            _lastGrid = grid;
            _lastGridRevision = grid.Revision;

            _currentRooms.Clear();
            foreach (var room in grid.Rooms)
                if (room?.Type != null) _currentRooms.Add(room);

            _hideRooms.Clear();
            foreach (var painted in _paintedRooms.Values)
                if (!_currentRooms.Contains(painted) || !viewport.Intersects(painted))
                    _hideRooms.Add(painted);

            _restoreRooms.Clear();
            foreach (var room in _hideRooms)
            {
                ReleaseRoomVisuals(room);
                foreach (var other in _currentRooms)
                    if (!ReferenceEquals(other, room) && viewport.Intersects(other) && Overlaps(room, other))
                        _restoreRooms.Add(other);
            }

            var previous = _suppressDollhouseNeighborRepaint;
            BeginSnapshotBatch();
            _suppressDollhouseNeighborRepaint = true;
            try
            {
                foreach (var room in grid.Rooms)
                {
                    if (room?.Type == null || IsVisibleTransit(room) || !viewport.Intersects(room)) continue;
                    if (!IsRoomPainted(room) || _restoreRooms.Contains(room))
                        PaintRoom(room, IsOpaqueTransitOwnedCell);
                }
                foreach (var room in grid.Rooms)
                {
                    if (room?.Type == null || !IsVisibleTransit(room) || !viewport.Intersects(room)) continue;
                    if (!IsRoomPainted(room) || _restoreRooms.Contains(room) || TouchesAny(room, _restoreRooms))
                        PaintRoom(room);
                }
            }
            finally
            {
                EndSnapshotBatch();
                _suppressDollhouseNeighborRepaint = previous;
            }
        }

        static bool TouchesAny(RoomInstance room, HashSet<RoomInstance> others)
        {
            foreach (var other in others)
                if (Overlaps(room, other)) return true;
            return false;
        }

        void ReleaseOffscreenRoom(RoomInstance room)
        {
            if (_paintedRooms.TryGetValue(room.InstanceId, out var painted))
            {
                ReleaseRoomVisuals(painted);
                _viewportInitialized = false;
                _releasedReplacements.Add(painted);
            }
        }

        void ReleaseRoomVisuals(RoomInstance room)
        {
            if (room == null) return;
            var id = room.InstanceId;
            _paintedRooms.Remove(id);
            _snapshots.Remove(id);
            ClearCondemnedOverlay(id);
            ClearDollhouseOverlay(id);
            ClearStairsOverlay(id);
            ClearRampOverlay(id);
            if (room.Type == null) return;

            var structure = UsesStructureMap(room) ||
                (room.Type.isSkyLobby && StructureCutawayArt.TryLobbyTile(room.Origin.x, out _));
            var overlayOnly =
                (room.Type.isStairs && StructureCutawayArt.TryStairsSprite(out _)) ||
                (room.Type.isParkingRamp && StructureCutawayArt.TryRampSprite(out _));

            foreach (var cell in room.OccupiedCells())
            {
                var tc = ToTileCell(cell);
                if (structure)
                {
                    if (structureTilemap != null)
                    {
                        structureTilemap.SetTile(tc, null);
                        if (cell.y < TowerGrid.LobbyFloor && _hasPaintedDirtSpan &&
                            cell.y >= -_paintedDirtDepth &&
                            cell.x >= _paintedDirtMinX && cell.x <= _paintedDirtMaxX)
                            structureTilemap.SetTile(tc, GetDirtTile(cell.y, cell.x));
                    }
                }
                else if (!overlayOnly && roomsTilemap != null)
                    roomsTilemap.SetTile(tc, null);

                if (room.Type.isElevatorShaft && transitForegroundTilemap != null)
                    transitForegroundTilemap.SetTile(tc, null);
            }
        }

        int _paintedDirtDepth = DirtBand.Depth;
        int _paintDepth;
        bool _restoringReplacements;
        readonly List<RoomInstance> _releasedReplacements = new();

        void TrackPaintedRoom(RoomInstance room)
        {
            if (_paintedRooms.TryGetValue(room.InstanceId, out var old) && !ReferenceEquals(old, room))
            {
                ReleaseRoomVisuals(old);
                _paintedRooms[room.InstanceId] = room;
                _releasedReplacements.Add(old);
                if (_paintDepth == 0)
                    RestoreReplacementOverlaps();
                return;
            }
            _paintedRooms[room.InstanceId] = room;
        }

        void EndPaint()
        {
            _paintDepth--;
            if (_paintDepth == 0 && _releasedReplacements.Count > 0)
                RestoreReplacementOverlaps();
        }

        void RestoreReplacementOverlaps()
        {
            if (_restoringReplacements) return;
            _restoringReplacements = true;
            var previous = _suppressDollhouseNeighborRepaint;
            _suppressDollhouseNeighborRepaint = true;
            try
            {
                var grid = ResolveTowerGrid();
                if (grid == null) return;
                var viewport = CurrentViewport();
                var restore = new HashSet<RoomInstance>();
                var restoredRooms = new HashSet<RoomInstance>();
                var processed = 0;

                while (processed < _releasedReplacements.Count)
                {
                    while (processed < _releasedReplacements.Count)
                    {
                        var old = _releasedReplacements[processed++];
                        foreach (var other in grid.Rooms)
                        {
                            if (other?.Type != null && !ReferenceEquals(other, old) &&
                                viewport.Intersects(other) && Overlaps(old, other))
                                restore.Add(other);
                        }

                        foreach (var other in grid.Rooms)
                        {
                            if (other?.Type == null || IsVisibleTransit(other) ||
                                !restore.Contains(other) || !restoredRooms.Add(other))
                                continue;
                            PaintRoom(other, IsOpaqueTransitOwnedCell);
                        }
                    }

                    foreach (var other in grid.Rooms)
                    {
                        if (other?.Type == null || !IsVisibleTransit(other) || !viewport.Intersects(other))
                            continue;
                        if (restore.Contains(other) || TouchesAny(other, restore))
                            PaintRoom(other);
                    }
                }
            }
            finally
            {
                _releasedReplacements.Clear();
                _suppressDollhouseNeighborRepaint = previous;
                _restoringReplacements = false;
            }
        }

        RoomStateVisualController _roomStateVisuals;

        struct RoomVisualSnapshot : System.IEquatable<RoomVisualSnapshot>
        {
            public RoomInstance Room;
            public Color TileLight;
            public bool Occupied, Powered, Broken, Dirty, Sick, CrimeStressed;
            public int ArtVariant, Stars, GridRevision, Trophies;

            public bool Equals(RoomVisualSnapshot o) =>
                ReferenceEquals(Room, o.Room) &&
                TileLight.Equals(o.TileLight) &&
                Occupied == o.Occupied && Powered == o.Powered &&
                Broken == o.Broken && Dirty == o.Dirty && Sick == o.Sick &&
                CrimeStressed == o.CrimeStressed &&
                ArtVariant == o.ArtVariant && Stars == o.Stars &&
                GridRevision == o.GridRevision && Trophies == o.Trophies;
        }

        readonly Dictionary<int, RoomVisualSnapshot> _snapshots = new();
        readonly List<RoomInstance> _changedRooms = new();
        HashSet<int> _refreshOccupied;
        int _refreshMinute;

        RoomVisualSnapshot Snapshot(RoomInstance room, HashSet<int> occupied, int minute)
        {
            var grid = ResolveTowerGrid();
            var trophies = 0;
            if (room.Type.id == TrophyRoomDisplay.RoomTypeId)
            {
                var slots = TrophyRoomDisplay.BuildPedestals(ResolveTrophyCase());
                unchecked
                {
                    for (var i = 0; i < slots.Count; i++)
                        trophies = trophies * 31 + (int)slots[i].Metal;
                }
            }
            return new RoomVisualSnapshot
            {
                Room = room,
                TileLight = InteriorLighting.LightAtMinute(minute),
                Occupied = occupied == null || occupied.Contains(room.InstanceId),
                Powered = room.Powered,
                Broken = room.IsBroken,
                Dirty = room.Dirty,
                Sick = room.Sick,
                CrimeStressed = simulation != null && simulation.Crime != null &&
                    simulation.Crime.GetCrime(room.Origin.y) >= CutawayPresentation.StressCrimeStart,
                ArtVariant = room.ArtVariant,
                Stars = simulation != null && simulation.Stars != null ? simulation.Stars.CurrentStars : 0,
                GridRevision = grid != null ? grid.Revision : 0,
                Trophies = trophies
            };
        }

        readonly HashSet<int> _crimeTintedRooms = new();

        void TrackCrimeTint(RoomInstance room)
        {
            if (simulation != null && simulation.Crime != null &&
                simulation.Crime.GetCrime(room.Origin.y) >= CutawayPresentation.StressCrimeStart)
                _crimeTintedRooms.Add(room.InstanceId);
            else
                _crimeTintedRooms.Remove(room.InstanceId);
        }

        bool HasPendingVisualChange(RoomInstance room)
        {
            if (!_snapshots.TryGetValue(room.InstanceId, out var previous))
                return true;
            var current = _recordingRefresh
                ? Snapshot(room, _refreshOccupied, _refreshMinute)
                : Snapshot(room, CollectOccupiedRoomIds(), CurrentMinuteOfDay());
            return !previous.Equals(current);
        }

        public void ResetVisualSnapshots() => _snapshots.Clear();

        void RecordSnapshot(RoomInstance room)
        {
            if (_recordingRefresh)
            {
                _snapshots[room.InstanceId] = Snapshot(room, _refreshOccupied, _refreshMinute);
                return;
            }
            _snapshots[room.InstanceId] = Snapshot(room, CollectOccupiedRoomIds(), CurrentMinuteOfDay());
        }

        bool _recordingRefresh;

        public int RefreshChangedRooms()
        {
            var grid = ResolveTowerGrid();
            if (grid == null) return 0;
            SyncViewport();
            var viewport = CurrentViewport();
            _refreshOccupied = CollectOccupiedRoomIds();
            _refreshMinute = CurrentMinuteOfDay();
            _changedRooms.Clear();
            var count = 0;
            var previous = _suppressDollhouseNeighborRepaint;
            BeginSnapshotBatch();
            _suppressDollhouseNeighborRepaint = true;
            try
            {
                foreach (var room in grid.Rooms)
                {
                    if (room?.Type == null || !viewport.Intersects(room)) continue;
                    var next = Snapshot(room, _refreshOccupied, _refreshMinute);
                    if (IsRoomPainted(room) &&
                        _snapshots.TryGetValue(room.InstanceId, out var old) &&
                        old.Equals(next))
                        continue;

                    if (IsVisibleTransit(room))
                        PaintRoom(room);
                    else
                        PaintRoom(room, IsOpaqueTransitOwnedCell);
                    _changedRooms.Add(room);
                    count++;
                }

                if (_changedRooms.Count > 0)
                {
                    foreach (var transit in grid.Rooms)
                    {
                        if (!IsVisibleTransit(transit) || !viewport.Intersects(transit)) continue;
                        for (var i = 0; i < _changedRooms.Count; i++)
                        {
                            var changed = _changedRooms[i];
                            if (ReferenceEquals(changed, transit) || IsVisibleTransit(changed)) continue;
                            if (!Overlaps(transit, changed)) continue;
                            PaintRoom(transit);
                            count++;
                            break;
                        }
                    }
                }
            }
            finally
            {
                EndSnapshotBatch();
                _suppressDollhouseNeighborRepaint = previous;
            }
            return count;
        }

        public void BeginSnapshotBatch()
        {
            if (_snapshotBatchDepth++ > 0) return;
            _recordingRefresh = true;
            _refreshOccupied = CollectOccupiedRoomIds();
            _refreshMinute = CurrentMinuteOfDay();
        }

        public void EndSnapshotBatch()
        {
            if (_snapshotBatchDepth == 0 || --_snapshotBatchDepth > 0) return;
            _recordingRefresh = false;
            _refreshOccupied = null;
        }

        int _snapshotBatchDepth;
    }
}
