namespace BuildATower
{
    public static class PrestigeLeisureMarketing
    {
        public const float HotelFillBonus = 0.03f;
        public const float CondoDemandBonus = 0.03f;
        public const float StreetSpawnMultiplier = 1.08f;

        public static bool HasPrestigeVenue(TowerGrid grid)
        {
            if (grid == null) return false;

            foreach (var room in grid.Rooms)
            {
                if (room?.Type == null || room.IsBroken) continue;
                if (room.Type.id == "leisure_observation") return true;
                if (room.Type.id == "leisure_sky_lounge") return true;
            }

            return false;
        }

        public static float HotelFillBonusFor(TowerGrid grid) =>
            HasPrestigeVenue(grid) ? HotelFillBonus : 0f;

        public static float CondoDemandBonusFor(TowerGrid grid) =>
            HasPrestigeVenue(grid) ? CondoDemandBonus : 0f;

        public static float StreetSpawnMultiplierFor(TowerGrid grid) =>
            HasPrestigeVenue(grid) ? StreetSpawnMultiplier : 1f;
    }
}
