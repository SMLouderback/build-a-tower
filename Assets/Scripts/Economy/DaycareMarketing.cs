namespace BuildATower
{
    /// <summary>
    /// Daycare is a staffed, powered room that is open during the work day.
    /// One operating room advertises the full condo bonus when nobody lives
    /// here yet. Once condos exist, the bonus scales with child capacity and
    /// never stacks past <see cref="CondoDemandBonus"/>.
    /// </summary>
    public static class DaycareMarketing
    {
        public const string DaycareId = "service_daycare";
        public const float CondoDemandBonus = TowerBalance.DaycareCondoDemandBonus;
        public const int OpenMinute = TowerBalance.DaycareOpenMinute;
        public const int CloseMinute = TowerBalance.DaycareCloseMinute;
        public const int ChildrenPerWorker = TowerBalance.DaycareChildrenPerWorker;
        public const int Noon = 12 * 60;

        public static int NormalizeMinute(int minuteOfDay)
        {
            const int day = 24 * 60;
            if (day <= 0) return 0;
            var wrapped = minuteOfDay % day;
            return wrapped < 0 ? wrapped + day : wrapped;
        }

        public static bool IsOpenHour(int minuteOfDay)
        {
            var minute = NormalizeMinute(minuteOfDay);
            return minute >= OpenMinute && minute < CloseMinute;
        }

        public static bool IsOperating(RoomInstance room, int minuteOfDay)
        {
            if (room?.Type == null || room.Type.id != DaycareId) return false;
            if (room.IsBroken || !room.Powered || room.StaffedWorkers <= 0) return false;
            return IsOpenHour(minuteOfDay);
        }

        public static int Capacity(RoomInstance room)
        {
            if (room == null || room.StaffedWorkers <= 0) return 0;
            var workers = room.StaffedWorkers > 4 ? 4 : room.StaffedWorkers;
            return workers * ChildrenPerWorker;
        }

        public static bool HasDaycare(TowerGrid grid) =>
            HasDaycare(grid, Noon);

        public static bool HasDaycare(TowerGrid grid, int minuteOfDay)
        {
            if (grid == null || !IsOpenHour(minuteOfDay)) return false;
            foreach (var room in grid.Rooms)
            {
                if (IsOperating(room, minuteOfDay)) return true;
            }

            return false;
        }

        public static float CondoDemandBonusFor(TowerGrid grid) =>
            CondoDemandBonusFor(grid, Noon);

        public static float CondoDemandBonusFor(TowerGrid grid, int minuteOfDay)
        {
            if (grid == null || !IsOpenHour(minuteOfDay)) return 0f;

            var capacity = 0;
            foreach (var room in grid.Rooms)
            {
                if (!IsOperating(room, minuteOfDay)) continue;
                capacity += Capacity(room);
            }

            if (capacity <= 0) return 0f;

            var children = CountCondoChildren(grid);
            if (children <= 0) return CondoDemandBonus;

            var coverage = capacity / (float)children;
            if (coverage > 1f) coverage = 1f;
            return CondoDemandBonus * coverage;
        }

        /// <summary>
        /// Share of this condo's children the daycare can take.
        /// 1 when the crew has spare seats.
        /// </summary>
        public static float CareCoverage(TowerGrid grid, RoomInstance daycare, RoomInstance home, int minuteOfDay)
        {
            if (!IsOperating(daycare, minuteOfDay) || home == null) return 0f;
            if (!AmenitySystem.SharesServiceRange(daycare, home)) return 0f;

            var seats = Capacity(daycare);
            if (seats <= 0) return 0f;

            var children = 0;
            if (grid != null)
            {
                foreach (var room in grid.Rooms)
                {
                    if (room?.Type == null || room.Type.category != RoomCategory.Condo) continue;
                    if (room.IsBroken) continue;
                    if (!AmenitySystem.SharesServiceRange(daycare, room)) continue;
                    children += ChildrenIn(room);
                }
            }

            if (children <= 0) children = ChildrenIn(home);
            return BuildingLogistics.Level(seats, children);
        }

        public static int CountCondoChildren(TowerGrid grid)
        {
            if (grid == null) return 0;
            var total = 0;
            foreach (var room in grid.Rooms)
            {
                if (room?.Type == null || room.IsBroken) continue;
                if (room.Type.category != RoomCategory.Condo) continue;
                total += ChildrenIn(room);
            }

            return total;
        }

        static int ChildrenIn(RoomInstance room)
        {
            var occupants = room?.Type == null ? 1 : room.Type.maxOccupants;
            return occupants < 1 ? 1 : occupants;
        }
    }
}
