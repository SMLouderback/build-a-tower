using System;
using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    public sealed class TowerGrid
    {
        /// <summary>
        /// Ground / lobby floor. G and "1st floor" are the same level (no separate unused G).
        /// Floors above are 1, 2, â€¦; basements are -1, -2, â€¦.
        /// </summary>
        public const int LobbyFloor = 0;
        public const int MaxNormalElevatorSpan = 32;
        public const int MaxExpressElevatorSpan = 100;
        /// <summary>Alias for normal/service shafts (express uses <see cref="MaxExpressElevatorSpan"/>).</summary>
        public const int MaxElevatorSpan = MaxNormalElevatorSpan;
        public const int MinSkyLobbySpacing = 15;
        public const int MinSkyLobbyHeight = 15;
        public const int MaxRestoredCells = 1_000_000;

        readonly Dictionary<Vector2Int, RoomInstance> _cells = new();
        readonly TrackedList<RoomInstance> _rooms = new();
        public int Revision => _rooms.Revision;
        readonly Dictionary<Vector2Int, RoomInstance> _underStairs = new();
        readonly Dictionary<Vector2Int, RoomInstance> _underElevator = new();
        readonly RoomTypeSO _scaffoldingType;
        int _nextId = 1;

        public bool HasLobby { get; private set; }
        public int MinX { get; private set; }
        public int MaxX { get; private set; }
        public IReadOnlyList<RoomInstance> Rooms => _rooms;
        public RoomTypeSO ScaffoldingType => _scaffoldingType;

        public TowerGrid()
        {
            _scaffoldingType = CreateScaffoldingType();
        }

        public bool TryGetRoomAt(Vector2Int cell, out RoomInstance room) =>
            _cells.TryGetValue(cell, out room);

        /// <summary>
        /// Visible owner, or the room under stairs/elevator/ramp when transit covers the cell.
        /// </summary>
        public bool TryGetRoomUnderTransit(Vector2Int cell, out RoomInstance room)
        {
            if (!TryGetRoomAt(cell, out room) || room == null)
                return false;
            if (IsElevator(room) &&
                _underElevator.TryGetValue(cell, out var underEl) &&
                underEl != null)
            {
                room = underEl;
                return true;
            }

            if ((IsStairs(room) || IsParkingRamp(room)) &&
                _underStairs.TryGetValue(cell, out var underSt) &&
                underSt != null)
            {
                room = underSt;
                return true;
            }

            return true;
        }

        public bool IsElevatorCoveringCell(Vector2Int cell) => IsElevatorColumnAt(cell);

        readonly HashSet<Vector2Int> _cachedElevatorCells = new();
        bool _elevatorCacheValid;
        int _elevatorCacheRevision;

        internal bool IsElevatorCoveringCellCached(Vector2Int cell)
        {
            if (!_elevatorCacheValid || _elevatorCacheRevision != Revision)
            {
                _cachedElevatorCells.Clear();
                for (var i = 0; i < _rooms.Count; i++)
                {
                    var room = _rooms[i];
                    if (!IsElevator(room)) continue;
                    for (var dy = 0; dy < room.Size.y; dy++)
                    for (var dx = 0; dx < room.Size.x; dx++)
                        _cachedElevatorCells.Add(new Vector2Int(room.Origin.x + dx, room.Origin.y + dy));
                }
                _elevatorCacheRevision = Revision;
                _elevatorCacheValid = true;
            }
            return _cachedElevatorCells.Count > 0 && _cachedElevatorCells.Contains(cell);
        }

        public bool IsElevatorColumnAt(Vector2Int cell) => IsElevatorColumnAt(cell.x, cell.y);

        public bool IsElevatorColumnAt(int x, int floor)
        {
            foreach (var room in _rooms)
            {
                if (!IsElevator(room)) continue;
                var minY = room.Origin.y;
                var maxY = minY + room.Size.y - 1;
                if (floor < minY || floor > maxY) continue;
                if (x >= room.Origin.x && x < room.Origin.x + room.Size.x)
                    return true;
            }

            return false;
        }

        public static int MaxSpanFloors(RoomTypeSO type) =>
            type != null && type.ResolvedElevatorKind() == ElevatorShaftKind.Express
                ? MaxExpressElevatorSpan
                : MaxNormalElevatorSpan;

        public bool CanPlaceLobby(int minX, int maxX, int floor)
        {
            if (HasLobby) return false;
            if (floor != LobbyFloor) return false;
            if (maxX < minX) return false;
            for (var x = minX; x <= maxX; x++)
            {
                var cell = new Vector2Int(x, floor);
                if (_cells.ContainsKey(cell)) return false;
            }
            return true;
        }

        public bool TryPlaceLobby(RoomTypeSO lobbyType, int minX, int maxX, int floor, out RoomInstance room)
        {
            room = null;
            if (lobbyType == null || !lobbyType.isLobby) return false;
            if (!CanPlaceLobby(minX, maxX, floor)) return false;

            var width = maxX - minX + 1;
            room = new RoomInstance(_nextId++, lobbyType, new Vector2Int(minX, floor), new Vector2Int(width, 1));
            Register(room);
            HasLobby = true;
            MinX = minX;
            MaxX = maxX;
            return true;
        }

        public bool CanExtendLobby(int newMinX, int newMaxX)
        {
            if (!HasLobby) return false;
            if (newMaxX < newMinX) return false;
            if (newMinX > MinX || newMaxX < MaxX) return false;
            if (newMinX == MinX && newMaxX == MaxX) return false;

            for (var x = newMinX; x <= newMaxX; x++)
            {
                var cell = new Vector2Int(x, LobbyFloor);
                if (!_cells.TryGetValue(cell, out var occupant)) continue;
                if (IsLobbyOverlappingTransit(occupant)) continue;
                if (occupant.Type == null || !occupant.Type.isLobby) return false;
            }

            return true;
        }

        public bool TryExtendLobby(
            RoomTypeSO lobbyType,
            int newMinX,
            int newMaxX,
            out RoomInstance lobby,
            out int addedCells)
        {
            lobby = null;
            addedCells = 0;
            if (lobbyType == null || !lobbyType.isLobby) return false;
            if (!CanExtendLobby(newMinX, newMaxX)) return false;

            RoomInstance oldLobby = null;
            foreach (var room in _rooms)
            {
                if (room.Type != null && room.Type.isLobby)
                {
                    oldLobby = room;
                    break;
                }
            }

            if (oldLobby == null) return false;

            addedCells = (newMaxX - newMinX + 1) - oldLobby.Size.x;
            if (addedCells <= 0) return false;

            // Preserve transit rooms that punch through the lobby (stairs, elevators, parking ramps).
            var transitOnLobby = new List<RoomInstance>();
            foreach (var room in _rooms)
            {
                if (IsLobbyOverlappingTransit(room))
                    transitOnLobby.Add(room);
            }

            foreach (var c in oldLobby.OccupiedCells())
            {
                if (_cells.TryGetValue(c, out var occ) && IsLobbyOverlappingTransit(occ)) continue;
                _cells.Remove(c);
            }

            _rooms.Remove(oldLobby);

            lobby = new RoomInstance(
                oldLobby.InstanceId,
                lobbyType,
                new Vector2Int(newMinX, LobbyFloor),
                new Vector2Int(newMaxX - newMinX + 1, 1));
            Register(lobby);

            // Re-assert transit rooms on top of the new lobby span where they already existed.
            foreach (var transit in transitOnLobby)
            {
                foreach (var c in transit.OccupiedCells())
                {
                    if (c.y != LobbyFloor) continue;
                    if (_cells.TryGetValue(c, out var under) && !IsLobbyOverlappingTransit(under))
                    {
                        if (IsElevator(transit))
                            _underElevator[c] = under;
                        else
                            _underStairs[c] = under; // stairs + parking ramps share underlay map
                    }
                    _cells[c] = transit;
                }
            }

            MinX = newMinX;
            MaxX = newMaxX;
            return true;
        }

        /// <summary>Ground lobby + sky lobby floors only (sky-lobby spacing, Express stops).</summary>
        public List<int> GetLobbyFloors() => CollectFloors();

        /// <summary>Lobby and sky lobby only (stair comfort reset, router transfers).</summary>
        public List<int> GetTransferFloors() => GetLobbyFloors();

        List<int> CollectFloors()
        {
            var floors = new List<int>();
            if (HasLobby)
                floors.Add(LobbyFloor);
            foreach (var room in _rooms)
            {
                if (room?.Type != null && room.Type.isSkyLobby)
                {
                    if (!floors.Contains(room.Origin.y))
                        floors.Add(room.Origin.y);
                }
            }

            floors.Sort();
            return floors;
        }

        /// <summary>True for the ground lobby or a sky lobby floor (not atrium).</summary>
        public bool IsLobbyFloor(int floor)
        {
            if (floor == LobbyFloor && HasLobby)
                return true;
            return TryGetSkyLobbyOnFloor(floor, out _);
        }

        public bool IsTransferLobbyFloor(int floor) => IsLobbyFloor(floor);

        public bool IsAtriumFloor(int floor)
        {
            foreach (var room in _rooms)
            {
                if (room?.Type == null || !room.Type.isAtrium) continue;
                if (floor >= room.Origin.y && floor < room.Origin.y + room.Size.y)
                    return true;
            }

            return false;
        }

        public bool CanPlaceSkyLobby(int minX, int maxX, int floor)
        {
            if (!HasLobby || floor < MinSkyLobbyHeight) return false;
            if (maxX < minX) return false;
            if (minX < MinX || maxX > MaxX) return false;
            if (TryGetSkyLobbyOnFloor(floor, out _)) return false;
            if (!IsSkyLobbySpacingValid(floor)) return false;

            var footprint = BuildSkyLobbyFootprint(minX, maxX, floor);
            if (AtriumStackRules.CanopyBlocks(this, footprint)) return false;
            foreach (var cell in footprint)
            {
                if (_cells.TryGetValue(cell, out var occupant))
                {
                    if (IsLobbyOverlappingTransit(occupant)) continue;
                    if (IsScaffolding(occupant)) continue;
                    return false;
                }

                if (!HasSupportFromAdjacentLevel(cell, footprint)) return false;
            }

            return true;
        }

        public bool TryPlaceSkyLobby(
            RoomTypeSO skyLobbyType,
            int minX,
            int maxX,
            int floor,
            out RoomInstance room)
        {
            room = null;
            if (skyLobbyType == null || !skyLobbyType.isSkyLobby) return false;
            if (!CanPlaceSkyLobby(minX, maxX, floor)) return false;

            var footprint = BuildSkyLobbyFootprint(minX, maxX, floor);
            var transitOnFloor = new List<RoomInstance>();
            foreach (var existing in _rooms)
            {
                if (!IsLobbyOverlappingTransit(existing)) continue;
                foreach (var c in existing.OccupiedCells())
                {
                    if (c.y != floor) continue;
                    if (!footprint.Contains(c)) continue;
                    if (!transitOnFloor.Contains(existing))
                        transitOnFloor.Add(existing);
                }
            }

            var seenScaffold = new HashSet<RoomInstance>();
            foreach (var cell in footprint)
            {
                if (!_cells.TryGetValue(cell, out var occupant)) continue;
                if (!IsScaffolding(occupant)) continue;
                if (!seenScaffold.Add(occupant)) continue;
                RemoveRoom(occupant);
            }

            var width = maxX - minX + 1;
            room = new RoomInstance(
                _nextId++,
                skyLobbyType,
                new Vector2Int(minX, floor),
                new Vector2Int(width, 1));
            RegisterSkyLobby(room, footprint, transitOnFloor);
            return true;
        }

        public bool CanExtendSkyLobby(int floor, int newMinX, int newMaxX)
        {
            if (!TryGetSkyLobbyOnFloor(floor, out var skyLobby)) return false;
            if (newMaxX < newMinX) return false;
            if (newMinX > skyLobby.Origin.x ||
                newMaxX < skyLobby.Origin.x + skyLobby.Size.x - 1)
                return false;
            if (newMinX == skyLobby.Origin.x &&
                newMaxX == skyLobby.Origin.x + skyLobby.Size.x - 1)
                return false;

            var footprint = BuildSkyLobbyFootprint(newMinX, newMaxX, floor);
            if (AtriumStackRules.CanopyBlocks(this, footprint)) return false;
            foreach (var cell in footprint)
            {
                if (_cells.TryGetValue(cell, out var occupant))
                {
                    if (IsLobbyOverlappingTransit(occupant)) continue;
                    if (IsSkyLobby(occupant)) continue;
                    if (IsScaffolding(occupant)) continue;
                    return false;
                }

                if (!HasSupportFromAdjacentLevel(cell, footprint)) return false;
            }

            return true;
        }

        public bool TryExtendSkyLobby(
            RoomTypeSO skyLobbyType,
            int floor,
            int newMinX,
            int newMaxX,
            out RoomInstance skyLobby,
            out int addedCells)
        {
            skyLobby = null;
            addedCells = 0;
            if (skyLobbyType == null || !skyLobbyType.isSkyLobby) return false;
            if (!CanExtendSkyLobby(floor, newMinX, newMaxX)) return false;
            if (!TryGetSkyLobbyOnFloor(floor, out var oldSkyLobby)) return false;

            addedCells = (newMaxX - newMinX + 1) - oldSkyLobby.Size.x;
            if (addedCells <= 0) return false;

            var footprint = BuildSkyLobbyFootprint(newMinX, newMaxX, floor);
            var transitOnFloor = new List<RoomInstance>();
            foreach (var existing in _rooms)
            {
                if (!IsLobbyOverlappingTransit(existing)) continue;
                foreach (var c in existing.OccupiedCells())
                {
                    if (c.y != floor) continue;
                    if (!footprint.Contains(c)) continue;
                    if (!transitOnFloor.Contains(existing))
                        transitOnFloor.Add(existing);
                }
            }

            var seenScaffold = new HashSet<RoomInstance>();
            foreach (var cell in footprint)
            {
                if (!_cells.TryGetValue(cell, out var occupant)) continue;
                if (!IsScaffolding(occupant)) continue;
                if (!seenScaffold.Add(occupant)) continue;
                RemoveRoom(occupant);
            }

            foreach (var c in oldSkyLobby.OccupiedCells())
            {
                if (_cells.TryGetValue(c, out var occ) && IsLobbyOverlappingTransit(occ)) continue;
                _cells.Remove(c);
            }

            _rooms.Remove(oldSkyLobby);

            skyLobby = new RoomInstance(
                oldSkyLobby.InstanceId,
                skyLobbyType,
                new Vector2Int(newMinX, floor),
                new Vector2Int(newMaxX - newMinX + 1, 1));
            RegisterSkyLobby(skyLobby, footprint, transitOnFloor);
            return true;
        }

        public bool CanPlace(RoomTypeSO type, Vector2Int origin)
        {
            if (type == null || type.isLobby || type.isSkyLobby || type.isScaffolding) return false;
            if (!HasLobby) return false;
            if (type.size.x <= 0 || type.size.y <= 0) return false;

            var footprint = BuildFootprint(origin, type.size);
            if (type.isStairs)
                return CanPlaceStairs(type, origin, footprint);
            if (type.isElevatorShaft)
                return CanPlaceElevator(type, footprint, null);
            if (type.isParkingRamp)
                return CanPlaceParkingRamp(type, origin, footprint);

            if (!AtriumStackRules.CanPlacePiece(this, type, origin)) return false;

            foreach (var cell in footprint)
            {
                if (cell.y == LobbyFloor) return false;
                if (!IsFloorAllowed(type, cell.y)) return false;
                if (cell.x < MinX || cell.x > MaxX) return false;

                if (_cells.TryGetValue(cell, out var occupant))
                {
                    if (IsScaffolding(occupant))
                    {
                        // Rebuild over studs.
                    }
                    else if (IsStairs(occupant))
                    {
                        // Rooms may sit behind stairs (stairs stay the visible/path owner).
                        if (_underStairs.TryGetValue(cell, out var under) &&
                            under != null &&
                            !IsScaffolding(under))
                            return false;
                    }
                    else if (IsElevator(occupant))
                    {
                        // Rooms may sit behind elevators (elevators stay the visible owner).
                        if (_underElevator.TryGetValue(cell, out var under) &&
                            under != null &&
                            !IsScaffolding(under))
                            return false;
                    }
                    else
                    {
                        return false;
                    }
                }

                if (!HasSupportFromAdjacentLevel(cell, footprint)) return false;
            }

            if (ParkingStalls.RequiresVehicleAccess(type) &&
                !ParkingStalls.WouldBeVehicleAccessible(this, type, origin))
                return false;

            if (!AtriumStackRules.CanPlacePiece(this, type, origin)) return false;
            return true;
        }

        public bool TryPlace(RoomTypeSO type, Vector2Int origin, out RoomInstance room) =>
            TryPlace(type, origin, out room, out _);

        public bool TryPlace(
            RoomTypeSO type,
            Vector2Int origin,
            out RoomInstance room,
            out List<RoomInstance> clearedScaffolding)
        {
            room = null;
            clearedScaffolding = new List<RoomInstance>();
            if (!CanPlace(type, origin)) return false;

            var footprint = BuildFootprint(origin, type.size);

            if (type.isStairs)
            {
                room = PlaceStairs(type, origin, footprint, clearedScaffolding);
                return room != null;
            }
            if (type.isElevatorShaft)
            {
                room = PlaceElevator(type, origin, footprint, clearedScaffolding, _nextId++);
                return room != null;
            }
            if (type.isParkingRamp)
            {
                room = PlaceParkingRamp(type, origin, footprint, clearedScaffolding);
                return room != null;
            }

            var seen = new HashSet<RoomInstance>();
            foreach (var cell in footprint)
            {
                if (!_cells.TryGetValue(cell, out var occupant) || !IsScaffolding(occupant))
                    continue;
                if (!seen.Add(occupant)) continue;
                RemoveRoom(occupant);
                clearedScaffolding.Add(occupant);
            }

            room = new RoomInstance(_nextId++, type, origin, type.size);
            OfficeCutawayArt.AssignArtVariantIfUnset(room);
            RegisterBehindTransit(room, footprint);
            return true;
        }

        /// <summary>
        /// Claims empty cells for the room; where transit already owns a cell, bookmark the room
        /// as underlay so demolishing transit restores it and transit stays on top.
        /// </summary>
        void RegisterBehindTransit(RoomInstance room, HashSet<Vector2Int> footprint)
        {
            foreach (var cell in footprint)
            {
                if (_cells.TryGetValue(cell, out var occupant) && IsStairs(occupant))
                {
                    _underStairs[cell] = room;
                    continue;
                }
                if (_cells.TryGetValue(cell, out occupant) && IsElevator(occupant))
                {
                    _underElevator[cell] = room;
                    continue;
                }

                _cells[cell] = room;
            }

            if (!_rooms.Contains(room))
                _rooms.Add(room);
        }

        public bool TryDemolishAt(Vector2Int cell, out RoomInstance removed) =>
            TryDemolishAt(cell, out removed, out _, out _);

        public bool TryDemolishAt(
            Vector2Int cell,
            out RoomInstance removed,
            out List<RoomInstance> scaffoldsPlaced) =>
            TryDemolishAt(cell, out removed, out scaffoldsPlaced, out _);

        /// <summary>
        /// Removes a non-lobby room. Stairs restore whatever they covered (lobby/rooms).
        /// Other demolitions may leave scaffolding under floors that still need support.
        /// </summary>
        public bool TryDemolishAt(
            Vector2Int cell,
            out RoomInstance removed,
            out List<RoomInstance> scaffoldsPlaced,
            out List<RoomInstance> restoredUnderStairs)
        {
            removed = null;
            scaffoldsPlaced = new List<RoomInstance>();
            restoredUnderStairs = new List<RoomInstance>();
            if (!_cells.TryGetValue(cell, out var room)) return false;
            if (room.Type != null && room.Type.isLobby) return false;
            if (AtriumStackRules.DemolishBlockedByAtriumAbove(this, room)) return false;

            if (IsScaffolding(room) && IsLoadBearingCell(cell))
                return false;

            var vacated = new List<Vector2Int>(room.OccupiedCells());

            if (IsStairs(room) || IsElevator(room) || IsParkingRamp(room))
            {
                var underTransit = IsElevator(room) ? _underElevator : _underStairs;
                RemoveRoom(room);
                removed = room;
                var restoredSeen = new HashSet<RoomInstance>();
                foreach (var vacatedCell in vacated)
                {
                    // Stacked stairs/ramps may still cover this landing — keep the chain.
                    if (IsStairs(room))
                    {
                        var otherStairs = FindStairsCovering(vacatedCell);
                        if (otherStairs != null)
                        {
                            _cells[vacatedCell] = otherStairs;
                            continue;
                        }

                        // Stairs often sit on a ramp; prefer the live ramp room over a deeper underlay.
                        var rampUnderStairs = FindParkingRampCovering(vacatedCell);
                        if (rampUnderStairs != null)
                        {
                            _cells[vacatedCell] = rampUnderStairs;
                            continue;
                        }
                    }
                    else if (IsParkingRamp(room))
                    {
                        var otherRamp = FindParkingRampCovering(vacatedCell);
                        if (otherRamp != null)
                        {
                            _cells[vacatedCell] = otherRamp;
                            continue;
                        }
                    }

                    if (underTransit.TryGetValue(vacatedCell, out var under))
                    {
                        underTransit.Remove(vacatedCell);
                        _cells[vacatedCell] = under;
                        if (restoredSeen.Add(under))
                            restoredUnderStairs.Add(under);
                        continue;
                    }

                    if (!NeedsStructuralFill(vacatedCell)) continue;
                    var scaffold = new RoomInstance(
                        _nextId++,
                        _scaffoldingType,
                        vacatedCell,
                        Vector2Int.one);
                    Register(scaffold);
                    scaffoldsPlaced.Add(scaffold);
                }

                return true;
            }

            // Clear under-stairs bookmarks that pointed at this room.
            var underKeys = new List<Vector2Int>();
            foreach (var pair in _underStairs)
            {
                if (ReferenceEquals(pair.Value, room))
                    underKeys.Add(pair.Key);
            }

            foreach (var key in underKeys)
                _underStairs.Remove(key);

            underKeys.Clear();
            foreach (var pair in _underElevator)
            {
                if (ReferenceEquals(pair.Value, room))
                    underKeys.Add(pair.Key);
            }

            foreach (var key in underKeys)
                _underElevator.Remove(key);

            RemoveRoom(room);
            removed = room;

            if (IsScaffolding(room))
                return true;

            foreach (var vacatedCell in vacated)
            {
                // Stairs may still own this cell (punch-through); leave it alone.
                if (_cells.ContainsKey(vacatedCell)) continue;
                if (!NeedsStructuralFill(vacatedCell)) continue;
                var scaffold = new RoomInstance(
                    _nextId++,
                    _scaffoldingType,
                    vacatedCell,
                    Vector2Int.one);
                Register(scaffold);
                scaffoldsPlaced.Add(scaffold);
            }

            return true;
        }

        bool CanPlaceStairs(RoomTypeSO type, Vector2Int origin, HashSet<Vector2Int> footprint)
        {
            if (AtriumStackRules.CanopyBlocks(this, footprint)) return false;

            foreach (var cell in footprint)
            {
                if (!IsFloorAllowed(type, cell.y)) return false;
                if (cell.x < MinX || cell.x > MaxX) return false;

                if (_cells.TryGetValue(cell, out var occupant))
                {
                    if (IsElevator(occupant)) return false;
                    if (IsStairs(occupant))
                    {
                        var existingRole = StairsCornerRole(occupant.Origin, occupant.Size, cell);
                        var newRole = StairsCornerRole(origin, type.size, cell);
                        if (StairsRolesConflict(existingRole, newRole))
                            return false;
                        continue;
                    }

                    // Lobby, rooms, and scaffolding may be overlapped.
                    continue;
                }

                if (FindElevatorCovering(cell) != null) return false;
                if (!HasSupportForStairs(cell, footprint)) return false;
            }

            // Check every stairs room (stacked segments may not be the _cells owner).
            foreach (var existing in _rooms)
            {
                if (IsElevator(existing))
                {
                    foreach (var cell in footprint)
                    {
                        if (RoomContains(existing, cell)) return false;
                    }
                    continue;
                }
                if (!IsStairs(existing)) continue;
                foreach (var cell in footprint)
                {
                    if (!StairsContains(existing, cell)) continue;
                    var existingRole = StairsCornerRole(existing.Origin, existing.Size, cell);
                    var newRole = StairsCornerRole(origin, type.size, cell);
                    if (StairsRolesConflict(existingRole, newRole))
                        return false;
                }
            }

            return true;
        }

        bool CanPlaceParkingRamp(RoomTypeSO type, Vector2Int origin, HashSet<Vector2Int> footprint)
        {
            foreach (var cell in footprint)
            {
                // Ramps may use Lobby as upper landing, never floors above G.
                if (cell.y > LobbyFloor) return false;
                if (!IsFloorAllowed(type, cell.y)) return false;
                if (cell.x < MinX || cell.x > MaxX) return false;

                if (_cells.TryGetValue(cell, out var occupant))
                {
                    if (IsElevator(occupant)) return false;
                    if (IsParkingRamp(occupant)) return false;
                    if (IsStairs(occupant)) continue;
                    // Lobby, rooms, scaffolding may be overlapped / rebuilt.
                    continue;
                }

                if (FindElevatorCovering(cell) != null) return false;
                if (!HasSupportForStairs(cell, footprint)) return false;
            }

            // B1 attaches to lobby; deeper floors need an exact same-X ramp on y+1.
            if (!LobbyAttach(origin) && !ExactRampAbove(origin, type.size.x))
                return false;

            return true;
        }

        static bool LobbyAttach(Vector2Int origin) => origin.y == -1;

        bool ExactRampAbove(Vector2Int origin, int width)
        {
            var aboveY = origin.y + 1;
            foreach (var room in _rooms)
            {
                if (!IsParkingRamp(room) || room.IsBroken) continue;
                if (room.Origin.y != aboveY) continue;
                if (room.Origin.x == origin.x && room.Size.x == width) return true;
            }

            return false;
        }

        RoomInstance PlaceParkingRamp(
            RoomTypeSO type,
            Vector2Int origin,
            HashSet<Vector2Int> footprint,
            List<RoomInstance> clearedScaffolding)
        {
            var seenScaffold = new HashSet<RoomInstance>();
            foreach (var cell in footprint)
            {
                if (!_cells.TryGetValue(cell, out var occupant)) continue;
                if (IsScaffolding(occupant))
                {
                    if (!seenScaffold.Add(occupant)) continue;
                    RemoveRoom(occupant);
                    clearedScaffolding.Add(occupant);
                    continue;
                }

                // Keep the original underlay when punching through stairs.
                if (IsStairs(occupant))
                    continue;

                _underStairs[cell] = occupant;
            }

            var ramp = new RoomInstance(_nextId++, type, origin, type.size);
            Register(ramp);
            return ramp;
        }

        static bool IsParkingRamp(RoomInstance room) =>
            room?.Type != null && (room.Type.isParkingRamp || ParkingStalls.IsRamp(room.Type));

        RoomInstance FindParkingRampCovering(Vector2Int cell)
        {
            foreach (var room in _rooms)
            {
                if (!IsParkingRamp(room)) continue;
                if (RoomContains(room, cell)) return room;
            }

            return null;
        }

        /// <summary>
        /// Corner roles inside a stairs footprint:
        /// <code>
        /// [3,4] upper floor
        /// [1,2] lower floor
        /// </code>
        /// Stair run is 1 â†’ 4 (bottom-left to top-right). Role 0 = non-corner.
        /// </summary>
        static int StairsCornerRole(Vector2Int origin, Vector2Int size, Vector2Int cell)
        {
            var dx = cell.x - origin.x;
            var dy = cell.y - origin.y;
            if (dx < 0 || dy < 0 || dx >= size.x || dy >= size.y) return 0;

            var bottom = dy == 0;
            var top = dy == size.y - 1;
            var left = dx == 0;
            var right = dx == size.x - 1;

            if (bottom && left) return 1;
            if (bottom && right) return 2;
            if (top && left) return 3;
            if (top && right) return 4;
            return 0;
        }

        static bool StairsRolesConflict(int a, int b)
        {
            if (a == 0 || b == 0) return false;
            return (a == 1 && b == 4) || (a == 4 && b == 1);
        }

        static bool StairsContains(RoomInstance stairs, Vector2Int cell)
        {
            return RoomContains(stairs, cell);
        }

        static bool RoomContains(RoomInstance room, Vector2Int cell)
        {
            foreach (var c in room.OccupiedCells())
            {
                if (c == cell) return true;
            }

            return false;
        }

        RoomInstance PlaceStairs(
            RoomTypeSO type,
            Vector2Int origin,
            HashSet<Vector2Int> footprint,
            List<RoomInstance> clearedScaffolding)
        {
            var seenScaffold = new HashSet<RoomInstance>();
            foreach (var cell in footprint)
            {
                if (!_cells.TryGetValue(cell, out var occupant)) continue;
                if (IsScaffolding(occupant))
                {
                    if (!seenScaffold.Add(occupant)) continue;
                    RemoveRoom(occupant);
                    clearedScaffolding.Add(occupant);
                    continue;
                }

                // Keep the original underlay when stacking over another stairs segment.
                if (IsStairs(occupant))
                    continue;

                // Ramp already bookmarked parking (or lobby). Do not replace that deeper
                // underlay with the ramp itself — demolish uses FindParkingRampCovering
                // to resurface the ramp, then underStairs restores the room beneath.
                if (IsParkingRamp(occupant))
                {
                    if (!_underStairs.ContainsKey(cell))
                        _underStairs[cell] = occupant;
                    continue;
                }

                _underStairs[cell] = occupant;
            }

            var stairs = new RoomInstance(_nextId++, type, origin, type.size);
            Register(stairs);
            return stairs;
        }

        RoomInstance FindStairsCovering(Vector2Int cell)
        {
            foreach (var room in _rooms)
            {
                if (!IsStairs(room)) continue;
                if (StairsContains(room, cell)) return room;
            }

            return null;
        }

        RoomInstance FindElevatorCovering(Vector2Int cell)
        {
            foreach (var room in _rooms)
            {
                if (!IsElevator(room)) continue;
                if (RoomContains(room, cell)) return room;
            }

            return null;
        }

        bool CanPlaceElevator(
            RoomTypeSO type,
            HashSet<Vector2Int> footprint,
            RoomInstance extendingShaft)
        {
            if (AtriumStackRules.CanopyBlocks(this, footprint)) return false;

            var width = type.size.x;
            if (width < 1 || width > 2) return false;

            var kind = type.ResolvedElevatorKind();
            if (kind == ElevatorShaftKind.Express && width != 2) return false;
            if (kind != ElevatorShaftKind.Express && width != 1) return false;

            var floorSpan = footprint.Count / width;
            var maxSpan = MaxSpanFloors(type);
            if (floorSpan < 2 || floorSpan > maxSpan) return false;
            if (extendingShaft == null &&
                (type.size.y != 2 || floorSpan != 2))
                return false;

            foreach (var cell in footprint)
            {
                if (!IsFloorAllowed(type, cell.y)) return false;
                if (cell.x < MinX || cell.x > MaxX) return false;
                if (FindStairsCovering(cell) != null) return false;
                if (FindParkingRampCovering(cell) != null) return false;

                var coveringElevator = FindElevatorCovering(cell);
                if (coveringElevator != null &&
                    !ReferenceEquals(coveringElevator, extendingShaft))
                    return false;

                if (_cells.TryGetValue(cell, out var occupant))
                {
                    if (IsStairs(occupant) || IsParkingRamp(occupant)) return false;
                    if (IsElevator(occupant) &&
                        !ReferenceEquals(occupant, extendingShaft))
                        return false;

                    // Lobby, rooms, scaffolding, and the extending shaft may be overlapped.
                    continue;
                }

                if (!HasSupportForStairs(cell, footprint)) return false;
            }

            if (AtriumStackRules.CanopyBlocks(this, footprint)) return false;
            return true;
        }

        RoomInstance PlaceElevator(
            RoomTypeSO type,
            Vector2Int origin,
            HashSet<Vector2Int> footprint,
            List<RoomInstance> clearedScaffolding,
            int instanceId)
        {
            var seenScaffold = new HashSet<RoomInstance>();
            foreach (var cell in footprint)
            {
                if (!_cells.TryGetValue(cell, out var occupant)) continue;
                if (IsScaffolding(occupant))
                {
                    if (!seenScaffold.Add(occupant)) continue;
                    RemoveRoom(occupant);
                    clearedScaffolding.Add(occupant);
                    continue;
                }

                if (IsElevator(occupant)) continue;
                _underElevator[cell] = occupant;
            }

            var elevator = new RoomInstance(
                instanceId,
                type,
                origin,
                new Vector2Int(type.size.x, footprint.Count / type.size.x));
            Register(elevator);
            return elevator;
        }

        public bool CanExtendElevator(RoomInstance shaft, int newMinY, int newMaxY)
        {
            if (!IsElevator(shaft) || !_rooms.Contains(shaft)) return false;
            var oldMin = shaft.Origin.y;
            var oldMax = oldMin + shaft.Size.y - 1;
            if (newMinY > oldMin || newMaxY < oldMax) return false;
            return CanResizeElevator(shaft, newMinY, newMaxY);
        }

        public bool TryExtendElevator(
            RoomInstance shaft,
            int newMinY,
            int newMaxY,
            out int addedCells)
        {
            addedCells = 0;
            if (!CanExtendElevator(shaft, newMinY, newMaxY)) return false;
            if (!TryResizeElevator(shaft, newMinY, newMaxY, out var delta))
                return false;
            addedCells = delta;
            return true;
        }

        /// <summary>
        /// Geometric grow/shrink. Policy (maintenance / correction window) is enforced by callers.
        /// Mixed grow+shrink in one call is rejected.
        /// </summary>
        public bool CanResizeElevator(RoomInstance shaft, int newMinY, int newMaxY)
        {
            if (!IsElevator(shaft) || !_rooms.Contains(shaft)) return false;
            var span = newMaxY - newMinY + 1;
            var maxSpan = MaxSpanFloors(shaft.Type);
            if (span < 2 || span > maxSpan) return false;

            var oldMin = shaft.Origin.y;
            var oldMax = oldMin + shaft.Size.y - 1;
            if (newMinY == oldMin && newMaxY == oldMax) return false;

            var growing = newMinY < oldMin || newMaxY > oldMax;
            var shrinking = newMinY > oldMin || newMaxY < oldMax;
            if (growing && shrinking) return false;

            if (shrinking)
                return newMinY >= oldMin && newMaxY <= oldMax;

            var width = Mathf.Max(1, shaft.Size.x);
            var footprint = BuildFootprint(
                new Vector2Int(shaft.Origin.x, newMinY),
                new Vector2Int(width, span));
            return CanPlaceElevator(shaft.Type, footprint, shaft);
        }

        public bool TryResizeElevator(
            RoomInstance shaft,
            int newMinY,
            int newMaxY,
            out int deltaCells)
        {
            deltaCells = 0;
            if (!CanResizeElevator(shaft, newMinY, newMaxY)) return false;

            var previous = shaft;
            var oldSpan = shaft.Size.y;
            var oldCells = new List<Vector2Int>(shaft.OccupiedCells());
            var instanceId = shaft.InstanceId;
            var type = shaft.Type;
            var x = shaft.Origin.x;
            RemoveRoom(shaft);

            foreach (var cell in oldCells)
            {
                if (!_underElevator.TryGetValue(cell, out var under)) continue;
                _underElevator.Remove(cell);
                _cells[cell] = under;
            }

            var span = newMaxY - newMinY + 1;
            var width = Mathf.Max(1, type.size.x);
            var origin = new Vector2Int(x, newMinY);
            var footprint = BuildFootprint(origin, new Vector2Int(width, span));
            var elevator = PlaceElevator(type, origin, footprint, new List<RoomInstance>(), instanceId);
            elevator.CopyBuildGraceLedgerFrom(previous);

            // Vacated shaft cells with nothing under them may still need structural fill.
            foreach (var cell in oldCells)
            {
                if (footprint.Contains(cell)) continue;
                if (_cells.ContainsKey(cell)) continue;
                if (!NeedsStructuralFill(cell)) continue;
                var scaffold = new RoomInstance(
                    _nextId++,
                    _scaffoldingType,
                    cell,
                    Vector2Int.one);
                Register(scaffold);
            }

            deltaCells = span - oldSpan;
            return true;
        }

        bool HasSupportForStairs(Vector2Int cell, HashSet<Vector2Int> footprint)
        {
            if (cell.y == LobbyFloor)
                return HasLobby;

            if (cell.y > LobbyFloor)
            {
                var below = new Vector2Int(cell.x, cell.y - 1);
                return footprint.Contains(below) || _cells.ContainsKey(below);
            }

            // Basement: support from the level toward the surface (y + 1), including lobby at 0.
            var support = new Vector2Int(cell.x, cell.y + 1);
            return footprint.Contains(support) || _cells.ContainsKey(support);
        }

        bool HasSupportFromAdjacentLevel(Vector2Int cell, HashSet<Vector2Int> footprint)
        {
            if (cell.y > LobbyFloor)
            {
                var below = new Vector2Int(cell.x, cell.y - 1);
                return footprint.Contains(below) || _cells.ContainsKey(below);
            }

            if (cell.y == LobbyFloor)
                return false;

            var support = new Vector2Int(cell.x, cell.y + 1);
            return footprint.Contains(support) || _cells.ContainsKey(support);
        }

        bool NeedsStructuralFill(Vector2Int cell) => IsLoadBearingCell(cell);

        bool IsLoadBearingCell(Vector2Int cell)
        {
            if (cell.y > LobbyFloor)
                return _cells.ContainsKey(new Vector2Int(cell.x, cell.y + 1));

            if (cell.y < LobbyFloor)
                return _cells.ContainsKey(new Vector2Int(cell.x, cell.y - 1));

            return false;
        }

        static HashSet<Vector2Int> BuildFootprint(Vector2Int origin, Vector2Int size)
        {
            var footprint = new HashSet<Vector2Int>();
            for (var dy = 0; dy < size.y; dy++)
            for (var dx = 0; dx < size.x; dx++)
                footprint.Add(new Vector2Int(origin.x + dx, origin.y + dy));
            return footprint;
        }

        static bool IsScaffolding(RoomInstance room) =>
            room?.Type != null && room.Type.isScaffolding;

        static bool IsStairs(RoomInstance room) =>
            room?.Type != null && room.Type.isStairs;

        static bool IsElevator(RoomInstance room) =>
            room?.Type != null && room.Type.isElevatorShaft;

        /// <summary>Transit that may occupy lobby floor cells over the lobby underlay.</summary>
        static bool IsLobbyOverlappingTransit(RoomInstance room) =>
            IsStairs(room) || IsElevator(room) || IsParkingRamp(room);

        static bool IsSkyLobby(RoomInstance room) =>
            room?.Type != null && room.Type.isSkyLobby;

        public bool TryGetSkyLobbyOnFloor(int floor, out RoomInstance skyLobby)
        {
            foreach (var room in _rooms)
            {
                if (!IsSkyLobby(room) || room.Origin.y != floor) continue;
                skyLobby = room;
                return true;
            }

            skyLobby = null;
            return false;
        }

        bool IsSkyLobbySpacingValid(int floor)
        {
            foreach (var lobbyFloor in GetLobbyFloors())
            {
                if (Mathf.Abs(floor - lobbyFloor) < MinSkyLobbySpacing)
                    return false;
            }

            return true;
        }

        static HashSet<Vector2Int> BuildSkyLobbyFootprint(int minX, int maxX, int floor)
        {
            var footprint = new HashSet<Vector2Int>();
            for (var x = minX; x <= maxX; x++)
                footprint.Add(new Vector2Int(x, floor));
            return footprint;
        }

        void RegisterSkyLobby(
            RoomInstance room,
            HashSet<Vector2Int> footprint,
            List<RoomInstance> transitOnFloor)
        {
            foreach (var cell in footprint)
            {
                if (_cells.TryGetValue(cell, out var occupant) && IsLobbyOverlappingTransit(occupant))
                {
                    if (IsElevator(occupant))
                        _underElevator[cell] = room;
                    else
                        _underStairs[cell] = room;
                    continue;
                }

                _cells[cell] = room;
            }

            if (!_rooms.Contains(room))
                _rooms.Add(room);

            foreach (var transit in transitOnFloor)
            {
                foreach (var c in transit.OccupiedCells())
                {
                    if (c.y != room.Origin.y) continue;
                    if (!footprint.Contains(c)) continue;
                    if (_cells.TryGetValue(c, out var under) && !IsLobbyOverlappingTransit(under))
                    {
                        if (IsElevator(transit))
                            _underElevator[c] = under;
                        else
                            _underStairs[c] = under;
                    }

                    _cells[c] = transit;
                }
            }
        }

        static bool IsFloorAllowed(RoomTypeSO type, int floor)
        {
            if (floor == LobbyFloor)
                return (type.isStairs || type.isElevatorShaft || type.isParkingRamp) &&
                       (type.allowAboveGround || type.allowBasement || type.isParkingRamp);
            if (floor > LobbyFloor) return type.allowAboveGround;
            if (floor < LobbyFloor) return type.allowBasement;
            return false;
        }

        void Register(RoomInstance room)
        {
            foreach (var c in room.OccupiedCells())
                _cells[c] = room;
            if (!_rooms.Contains(room))
                _rooms.Add(room);
        }

        void RemoveRoom(RoomInstance room)
        {
            foreach (var c in room.OccupiedCells())
            {
                if (_cells.TryGetValue(c, out var occ) && ReferenceEquals(occ, room))
                    _cells.Remove(c);
            }

            _rooms.Remove(room);
        }

        public const int ScaffoldBuildCost = 750;

        /// <summary>
        /// Player-placed 1x1 scaffolding: empty supported cell, not lobby floor.
        /// </summary>
        public bool CanPlaceScaffold(Vector2Int cell)
        {
            if (!HasLobby) return false;
            if (cell.y == LobbyFloor) return false;
            if (cell.x < MinX || cell.x > MaxX) return false;
            if (_cells.ContainsKey(cell)) return false;
            // Match scaffolding type: above-ground and basement allowed.
            if (cell.y == LobbyFloor) return false;
            if (AtriumStackRules.CanopyBlocks(this, new[] { cell })) return false;
            return HasSupportFromAdjacentLevel(cell, new HashSet<Vector2Int> { cell });
        }

        public bool TryPlaceScaffold(Vector2Int cell, out RoomInstance room)
        {
            room = null;
            if (!CanPlaceScaffold(cell)) return false;
            if (_scaffoldingType != null)
                _scaffoldingType.buildCost = ScaffoldBuildCost;
            room = new RoomInstance(_nextId++, _scaffoldingType, cell, Vector2Int.one);
            Register(room);
            return true;
        }

        public List<RoomSnapshotV1> CaptureRooms(float nowRealtime)
        {
            var snapshots = new List<RoomSnapshotV1>(_rooms.Count);
            foreach (var room in _rooms)
                snapshots.Add(room.CaptureSnapshot(nowRealtime));
            return snapshots;
        }

        /// <summary>
        /// Rebuilds the whole grid from a save payload, keeping the exact instance IDs and
        /// geometry rather than replaying construction. Everything is staged in temporary
        /// collections, so a corrupt payload leaves this grid exactly as it was.
        /// </summary>
        public GridRestoreResult RestoreRooms(
            IReadOnlyList<RoomSnapshotV1> snapshots,
            RoomTypeRegistry registry,
            float nowRealtime,
            float nowTotalMinutes = 360f)
        {
            if (snapshots == null)
                return GridRestoreResult.Failure(
                    GridRestoreError.NullSnapshots,
                    "Restoring a tower grid requires a room snapshot list.");
            if (registry == null)
                return GridRestoreResult.Failure(
                    GridRestoreError.NullRegistry,
                    "Restoring a tower grid requires a room type registry.");

            var restored = new List<RoomInstance>(snapshots.Count);
            var usedIds = new HashSet<int>();
            var highestId = 0;
            var totalCells = 0L;

            for (var i = 0; i < snapshots.Count; i++)
            {
                var snapshot = snapshots[i];
                if (snapshot == null)
                    return GridRestoreResult.Failure(
                        GridRestoreError.NullRoom,
                        $"Room {i} is missing from the save.");
                if (snapshot.instanceId <= 0)
                    return GridRestoreResult.Failure(
                        GridRestoreError.InvalidInstanceId,
                        $"Room {i} has non-positive instance ID {snapshot.instanceId}.");
                if (!usedIds.Add(snapshot.instanceId))
                    return GridRestoreResult.Failure(
                        GridRestoreError.DuplicateInstanceId,
                        $"Instance ID {snapshot.instanceId} appears more than once.");
                if (string.IsNullOrWhiteSpace(snapshot.roomTypeId))
                    return GridRestoreResult.Failure(
                        GridRestoreError.BlankRoomTypeId,
                        $"Room {snapshot.instanceId} has a blank room type ID.");
                if (!registry.TryResolve(snapshot.roomTypeId, out var type) || type == null)
                    return GridRestoreResult.Failure(
                        GridRestoreError.UnknownRoomTypeId,
                        $"Room type '{snapshot.roomTypeId}' is not registered.");
                if (snapshot.width <= 0 || snapshot.height <= 0)
                    return GridRestoreResult.Failure(
                        GridRestoreError.InvalidRoomSize,
                        $"Room {snapshot.instanceId} has non-positive size " +
                        $"{snapshot.width}x{snapshot.height}.");

                // Widen before multiplying: 65_536x65_536 and int.MaxValue x 2 both look harmless
                // in 32-bit arithmetic, and this runs before any footprint is walked.
                var roomCells = checked((long)snapshot.width * snapshot.height);
                if (roomCells > MaxRestoredCells)
                    return GridRestoreResult.Failure(
                        GridRestoreError.RoomFootprintTooLarge,
                        $"Room {snapshot.instanceId} footprint {snapshot.width}x{snapshot.height} " +
                        $"exceeds the {MaxRestoredCells}-cell restore budget.");

                totalCells = checked(totalCells + roomCells);
                if (totalCells > MaxRestoredCells)
                    return GridRestoreResult.Failure(
                        GridRestoreError.RestoredFootprintTooLarge,
                        $"Restored rooms cover {totalCells} cells, over the " +
                        $"{MaxRestoredCells}-cell restore budget.");

                var size = new Vector2Int(snapshot.width, snapshot.height);
                if (!GeometryMatchesType(type, size))
                    return GridRestoreResult.Failure(
                        GridRestoreError.GeometryMismatch,
                        $"Room {snapshot.instanceId} size {size.x}x{size.y} is invalid for " +
                        $"room type '{snapshot.roomTypeId}'.");

                if (snapshot.instanceId > highestId)
                    highestId = snapshot.instanceId;

                restored.Add(new RoomInstance(
                    snapshot.instanceId,
                    type,
                    new Vector2Int(snapshot.originX, snapshot.originY),
                    size));
            }

            if (highestId == int.MaxValue)
                return GridRestoreResult.Failure(
                    GridRestoreError.InstanceIdOverflow,
                    "The highest restored instance ID leaves no room for new rooms.");

            for (var i = 0; i < restored.Count; i++)
            {
                try
                {
                    restored[i].RestoreSnapshot(snapshots[i], nowRealtime, nowTotalMinutes);
                }
                catch (ArgumentException error)
                {
                    return GridRestoreResult.Failure(
                        GridRestoreError.RoomStateRestoreFailed,
                        $"Room {restored[i].InstanceId} state could not be restored: {error.Message}");
                }
            }

            RoomInstance groundLobby = null;
            foreach (var room in restored)
            {
                if (room.Type == null || !room.Type.isLobby) continue;
                if (groundLobby != null)
                    return GridRestoreResult.Failure(
                        GridRestoreError.MultipleGroundLobbies,
                        "A tower may only have one ground lobby.");
                groundLobby = room;
            }

            if (groundLobby != null && groundLobby.Origin.y != LobbyFloor)
                return GridRestoreResult.Failure(
                    GridRestoreError.GroundLobbyFloorMismatch,
                    $"The ground lobby must sit on floor {LobbyFloor}, not {groundLobby.Origin.y}.");

            // Stacked flights are legal, but a hand-edited save must not reconstruct a stair run
            // that CanPlaceStairs would have rejected, so apply the same corner-role rule.
            //
            // StairsRolesConflict only ever pairs role 1 (bottom-left) with role 4 (top-right), and
            // StairsCornerRole can only return those two at a flight's origin and opposite corner.
            // Keying just those two cells keeps this linear in the number of flights instead of
            // comparing every flight against every other one.
            var bottomLeftCorners = new Dictionary<Vector2Int, RoomInstance>();
            var topRightCorners = new Dictionary<Vector2Int, RoomInstance>();
            foreach (var room in restored)
            {
                if (!IsStairs(room)) continue;

                var bottomLeft = room.Origin;
                var topRight = new Vector2Int(
                    room.Origin.x + room.Size.x - 1,
                    room.Origin.y + room.Size.y - 1);

                if (topRightCorners.TryGetValue(bottomLeft, out var below) &&
                    StairsRolesConflict(
                        StairsCornerRole(below.Origin, below.Size, bottomLeft),
                        StairsCornerRole(room.Origin, room.Size, bottomLeft)))
                    return StairsRoleFailure(below, room, bottomLeft);

                if (bottomLeftCorners.TryGetValue(topRight, out var above) &&
                    StairsRolesConflict(
                        StairsCornerRole(above.Origin, above.Size, topRight),
                        StairsCornerRole(room.Origin, room.Size, topRight)))
                    return StairsRoleFailure(above, room, topRight);

                bottomLeftCorners[bottomLeft] = room;
                topRightCorners[topRight] = room;
            }

            var cells = new Dictionary<Vector2Int, RoomInstance>();
            var underStairs = new Dictionary<Vector2Int, RoomInstance>();
            var underElevator = new Dictionary<Vector2Int, RoomInstance>();
            var elevatorCells = new HashSet<Vector2Int>();
            var stairsAndRampCells = new HashSet<Vector2Int>();

            foreach (var room in restored)
            {
                if (!IsElevator(room)) continue;
                foreach (var cell in room.OccupiedCells())
                {
                    if (!elevatorCells.Add(cell))
                        return GridRestoreResult.Failure(
                            GridRestoreError.TransitOverlap,
                            $"Two elevator shafts share cell ({cell.x}, {cell.y}).");
                }
            }

            foreach (var room in restored)
            {
                if (IsLobbyOverlappingTransit(room)) continue;
                foreach (var cell in room.OccupiedCells())
                {
                    if (cells.TryGetValue(cell, out var occupant))
                        return GridRestoreResult.Failure(
                            GridRestoreError.RoomOverlap,
                            $"Rooms {occupant.InstanceId} and {room.InstanceId} both occupy " +
                            $"cell ({cell.x}, {cell.y}).");
                    cells[cell] = room;
                }
            }

            // Stairs and parking ramps share the under-stairs map and may stack on each other.
            foreach (var room in restored)
            {
                if (!IsStairs(room) && !IsParkingRamp(room)) continue;
                foreach (var cell in room.OccupiedCells())
                {
                    if (elevatorCells.Contains(cell))
                        return GridRestoreResult.Failure(
                            GridRestoreError.TransitOverlap,
                            $"Room {room.InstanceId} overlaps an elevator at ({cell.x}, {cell.y}).");

                    // Stacking onto earlier transit keeps whatever that transit already covered.
                    // When stairs land on a ramp, keep the ramp's deeper underlay (parking/lobby)
                    // instead of bookmarking the ramp (FindParkingRampCovering resurfaces it).
                    if (cells.TryGetValue(cell, out var occupant))
                    {
                        if (!IsStairs(occupant) && !IsParkingRamp(occupant))
                            underStairs[cell] = occupant;
                        else if (IsParkingRamp(occupant) && !underStairs.ContainsKey(cell))
                            underStairs[cell] = occupant;
                    }

                    cells[cell] = room;
                    stairsAndRampCells.Add(cell);
                }
            }

            foreach (var room in restored)
            {
                if (!IsElevator(room)) continue;
                foreach (var cell in room.OccupiedCells())
                {
                    if (stairsAndRampCells.Contains(cell))
                        return GridRestoreResult.Failure(
                            GridRestoreError.TransitOverlap,
                            $"Elevator {room.InstanceId} overlaps stairs or a ramp at " +
                            $"({cell.x}, {cell.y}).");

                    if (cells.TryGetValue(cell, out var covered))
                        underElevator[cell] = covered;

                    cells[cell] = room;
                }
            }

            _rooms.Clear();
            _rooms.AddRange(restored);
            CopyInto(_cells, cells);
            CopyInto(_underStairs, underStairs);
            CopyInto(_underElevator, underElevator);
            HasLobby = groundLobby != null;
            MinX = groundLobby == null ? 0 : groundLobby.Origin.x;
            MaxX = groundLobby == null ? 0 : groundLobby.Origin.x + groundLobby.Size.x - 1;
            _nextId = highestId + 1;
            return GridRestoreResult.Succeeded();
        }

        static GridRestoreResult StairsRoleFailure(
            RoomInstance earlier,
            RoomInstance later,
            Vector2Int cell)
        {
            return GridRestoreResult.Failure(
                GridRestoreError.StairsRoleConflict,
                $"Stairs {earlier.InstanceId} and {later.InstanceId} form an incompatible " +
                $"run at ({cell.x}, {cell.y}).");
        }

        /// <summary>
        /// Saved geometry must match the room type, except for the spans the player controls:
        /// lobby / sky-lobby width and elevator height.
        /// </summary>
        static bool GeometryMatchesType(RoomTypeSO type, Vector2Int size)
        {
            if (type.isLobby || type.isSkyLobby)
                return size.y == 1;
            if (type.isElevatorShaft)
                return size.x == type.size.x && size.y >= 2 && size.y <= MaxSpanFloors(type);
            return size == type.size;
        }

        static void CopyInto(
            Dictionary<Vector2Int, RoomInstance> target,
            Dictionary<Vector2Int, RoomInstance> source)
        {
            target.Clear();
            foreach (var pair in source)
                target[pair.Key] = pair.Value;
        }

        static RoomTypeSO CreateScaffoldingType()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "scaffolding";
            so.displayName = "Scaffolding";
            so.category = RoomCategory.Structure;
            so.size = Vector2Int.one;
            so.buildCost = ScaffoldBuildCost;
            so.isScaffolding = true;
            so.allowAboveGround = true;
            so.allowBasement = true;
            so.placeholderColor = new Color(0.76f, 0.62f, 0.40f, 1f);
            return so;
        }
    }
}
