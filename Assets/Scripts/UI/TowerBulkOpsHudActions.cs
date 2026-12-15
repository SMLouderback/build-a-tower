namespace BuildATower
{
    /// <summary>
    /// Testable wrappers around <see cref="TowerBulkOps"/> for the Build dock Ops strip.
    /// </summary>
    public readonly struct TowerBulkOpsHudResult
    {
        public int RoomsAffected { get; }
        public int DollarsSpent { get; }
        public string Summary { get; }

        public TowerBulkOpsHudResult(int roomsAffected, int dollarsSpent, string summary)
        {
            RoomsAffected = roomsAffected;
            DollarsSpent = dollarsSpent;
            Summary = summary ?? string.Empty;
        }

        public static TowerBulkOpsHudResult Empty(string summary) => new(0, 0, summary);
    }

    public static class TowerBulkOpsHudLayout
    {
        public const float SectionGap = 4f;
        public const float ButtonRowHeight = 20f;
        public const float StatusRowHeight = 14f;

        public static float ExtraDockHeight(bool showStatusLine) =>
            SectionGap + ButtonRowHeight + (showStatusLine ? 2f + StatusRowHeight : 0f);
    }

    public static class TowerBulkOpsHudActions
    {
        public static TowerBulkOpsHudResult AutoStaff(TowerGrid grid)
        {
            if (grid == null)
                return TowerBulkOpsHudResult.Empty("Tower not ready.");

            var count = TowerBulkOps.AutoStaffServices(grid);
            return new TowerBulkOpsHudResult(
                count,
                0,
                count > 0 ? $"Staffed {count} service room(s)." : "All services already staffed.");
        }

        public static TowerBulkOpsHudResult RepairAll(TowerGrid grid, FundsWallet wallet)
        {
            if (grid == null)
                return TowerBulkOpsHudResult.Empty("Tower not ready.");

            var repaired = TowerBulkOps.RepairAllBroken(grid, wallet, out var spent);
            if (repaired <= 0)
                return new TowerBulkOpsHudResult(0, 0, spent > 0 ? "Repair stopped — insufficient funds." : "No broken rooms.");

            var spendNote = spent > 0 ? $" ${spent:N0} spent." : string.Empty;
            return new TowerBulkOpsHudResult(
                repaired,
                spent,
                $"Repaired {repaired} room(s).{spendNote}");
        }

        public static TowerBulkOpsHudResult SetCategoryHigh(TowerGrid grid, RoomCategory category)
        {
            if (grid == null)
                return TowerBulkOpsHudResult.Empty("Tower not ready.");

            var label = category switch
            {
                RoomCategory.Office => "Office",
                RoomCategory.Hotel => "Hotel",
                RoomCategory.Condo => "Condo",
                _ => category.ToString()
            };

            var count = TowerBulkOps.SetCategoryPriceTier(grid, category, PricePricing.TierHigh);
            return new TowerBulkOpsHudResult(
                count,
                0,
                count > 0 ? $"{label} High: {count} room(s) updated." : $"{label} already High.");
        }
    }
}