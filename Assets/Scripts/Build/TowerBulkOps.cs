using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Power-user bulk tower management actions: auto-staff services, batch price-tier
    /// updates by room category, and emergency repair of all broken rooms.
    /// </summary>
    public static class TowerBulkOps
    {
        /// <summary>
        /// Staffs every intact, staffed-service room that currently has fewer than
        /// <paramref name="minStaff"/> workers (or its default auto-hire count when &lt;= 0).
        /// Returns the number of rooms updated.
        /// </summary>
        public static int AutoStaffServices(TowerGrid grid, int minStaff = 0)
        {
            if (grid?.Rooms == null) return 0;
            var updated = 0;
            foreach (var room in grid.Rooms)
            {
                if (room?.Type == null || room.IsBroken) continue;
                if (!BuildController.IsStaffedServiceRoom(room.Type)) continue;
                var max = RoomInstance.MaxStaffForType(room.Type);
                var desired = minStaff > 0
                    ? Mathf.Clamp(minStaff, 1, max)
                    : room.Type.id == CrimeSystem.FireStationId ? 2 : 1;
                if (room.StaffedWorkers >= desired) continue;
                room.SetStaffedWorkers(desired);
                updated++;
            }

            return updated;
        }

        /// <summary>
        /// Sets the price tier across all rooms of <paramref name="category"/>.
        /// Returns the number of rooms whose tier changed.
        /// </summary>
        public static int SetCategoryPriceTier(TowerGrid grid, RoomCategory category, int priceTier)
        {
            if (grid?.Rooms == null) return 0;
            var clamped = Mathf.Clamp(priceTier, PricePricing.TierLow, PricePricing.TierMax);
            var changed = 0;
            foreach (var room in grid.Rooms)
            {
                if (room?.Type == null || room.Type.category != category) continue;
                if (room.PriceTier == clamped) continue;
                room.PriceTier = clamped;
                changed++;
            }

            return changed;
        }

        /// <summary>
        /// Repairs all broken rooms the wallet can afford (free in Sandbox).
        /// Returns the number of rooms repaired and outputs total dollars spent.
        /// </summary>
        public static int RepairAllBroken(
            TowerGrid grid,
            FundsWallet wallet,
            out int totalSpent,
            int costPerRoom = TowerBalance.EmergencyRepairCostPerRoom)
        {
            totalSpent = 0;
            if (grid?.Rooms == null) return 0;
            var unitCost = GameSession.IsSandbox ? 0 : Mathf.Max(0, costPerRoom);
            var repaired = 0;
            foreach (var room in grid.Rooms)
            {
                if (room == null || !room.IsBroken) continue;
                if (unitCost > 0)
                {
                    if (wallet == null || !wallet.TrySpend(unitCost))
                        break;
                    totalSpent += unitCost;
                }

                room.Condition = 100;
                repaired++;
            }

            return repaired;
        }
    }
}
