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
                _suppressDollhouseNeighborRepaint = previous;
            }
        }

        static bool TouchesAny(RoomInstance room, HashSet<RoomInstance> others)
        {
            foreach (var other in others)
                if (Overlaps(room, other)) return true;
            return false;
        }

        void ReleaseRoomVisuals(RoomInstance room)
        {
            if (room == null) return;
            var id = room.InstanceId;
            _paintedRooms.Remove(id);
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
    }
}
