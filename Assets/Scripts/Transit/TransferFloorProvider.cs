using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    /// <summary>Sorted transfer floors from <see cref="TowerGrid.GetTransferFloors"/> (lobby and sky lobby only).</summary>
    public static class TransferFloorProvider
    {
        public static List<int> GetSortedTransferFloors(TowerGrid grid)
        {
            if (grid == null) return new List<int>();
            return grid.GetTransferFloors();
        }

        public static IEnumerable<int> TransferFloorsBetween(int y0, int y1, TowerGrid grid)
        {
            var lo = Mathf.Min(y0, y1);
            var hi = Mathf.Max(y0, y1);
            foreach (var floor in GetSortedTransferFloors(grid))
            {
                if (floor >= lo && floor <= hi)
                    yield return floor;
            }
        }
    }
}
