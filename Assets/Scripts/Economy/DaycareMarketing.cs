namespace BuildATower
{
    public static class DaycareMarketing
    {
        public const string DaycareId = "service_daycare";
        public const float CondoDemandBonus = 0.04f;

        public static bool HasDaycare(TowerGrid grid)
        {
            if (grid == null) return false;

            foreach (var room in grid.Rooms)
            {
                if (room?.Type == null || room.IsBroken) continue;
                if (room.Type.id == DaycareId) return true;
            }

            return false;
        }

        public static float CondoDemandBonusFor(TowerGrid grid) =>
            HasDaycare(grid) ? CondoDemandBonus : 0f;
    }
}
