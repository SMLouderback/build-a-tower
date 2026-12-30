using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    public static class AtriumStackRules
    {
        public const string BaseId = "leisure_atrium_base";
        public const string MidId = "leisure_atrium_mid";
        public const string CapId = "leisure_atrium_cap";

        public static bool IsAtriumPiece(RoomTypeSO type) =>
            type != null && (type.id == BaseId || type.id == MidId || type.id == CapId || type.isAtrium);

        public static bool IsBaseOrMid(RoomTypeSO type) =>
            type != null && (type.id == BaseId || type.id == MidId);

        public static bool IsCap(RoomTypeSO type) =>
            type != null && type.id == CapId;

        public static bool CanPlacePiece(TowerGrid grid, RoomTypeSO type, Vector2Int origin)
        {
            if (grid == null || type == null) return false;
            if (CanopyBlocks(grid, Footprint(origin, type.size))) return false;
            if (type.id != MidId && type.id != CapId) return true;
            return HasMatchingSupport(grid, origin, type.size.x);
        }

        public static bool CanopyBlocks(TowerGrid grid, IEnumerable<Vector2Int> cells)
        {
            if (grid == null || cells == null) return false;
            foreach (var cell in cells)
            {
                if (!grid.TryGetRoomUnderTransit(new Vector2Int(cell.x, cell.y - 1), out var below))
                    continue;
                if (below?.Type == null || !IsCap(below.Type)) continue;
                var capTop = below.Origin.y + below.Size.y - 1;
                if (cell.y == capTop + 1 &&
                    cell.x >= below.Origin.x &&
                    cell.x < below.Origin.x + below.Size.x)
                    return true;
            }

            return false;
        }

        public static bool BlocksNonCapOnOpenStack(TowerGrid grid, RoomTypeSO type, Vector2Int origin)
        {
            if (grid == null || type == null) return false;
            if (IsCap(type) || type.id == MidId || type.isAtrium) return false;
            var width = Mathf.Max(1, type.size.x);
            for (var x = 0; x < width; x++)
            {
                if (!grid.TryGetRoomUnderTransit(new Vector2Int(origin.x + x, origin.y - 1), out var below) ||
                    below?.Type == null ||
                    !IsBaseOrMid(below.Type))
                    continue;
                var supportTop = below.Origin.y + below.Size.y - 1;
                if (origin.y == supportTop + 1)
                    return true;
            }

            return false;
        }

        public static bool DemolishBlockedByAtriumAbove(TowerGrid grid, RoomInstance room)
        {
            if (grid == null || room?.Type == null || !IsBaseOrMid(room.Type)) return false;
            var aboveY = room.Origin.y + room.Size.y;
            for (var x = room.Origin.x; x < room.Origin.x + room.Size.x; x++)
            {
                if (!grid.TryGetRoomUnderTransit(new Vector2Int(x, aboveY), out var above)) continue;
                if (above?.Type != null && IsAtriumPiece(above.Type)) return true;
            }

            return false;
        }

        static bool HasMatchingSupport(TowerGrid grid, Vector2Int origin, int width)
        {
            RoomInstance support = null;
            for (var i = 0; i < width; i++)
            {
                if (!grid.TryGetRoomUnderTransit(new Vector2Int(origin.x + i, origin.y - 1), out var below) ||
                    below?.Type == null ||
                    !IsBaseOrMid(below.Type))
                    return false;
                if (support == null) support = below;
                else if (support.InstanceId != below.InstanceId) return false;
            }

            return support != null &&
                   support.Origin.x == origin.x &&
                   support.Size.x == width &&
                   origin.y == support.Origin.y + support.Size.y;
        }

        static List<Vector2Int> Footprint(Vector2Int origin, Vector2Int size)
        {
            var cells = new List<Vector2Int>(size.x * size.y);
            for (var y = 0; y < size.y; y++)
            for (var x = 0; x < size.x; x++)
                cells.Add(new Vector2Int(origin.x + x, origin.y + y));
            return cells;
        }
    }
}
