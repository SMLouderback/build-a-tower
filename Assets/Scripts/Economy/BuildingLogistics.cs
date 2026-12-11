namespace BuildATower
{
    /// <summary>
    /// Staffed throughput for mail, recycling, and the loading dock.
    /// Coverage is capacity divided by rooms in service range. No trucks:
    /// a worker crew either keeps up with the neighborhood or it does not.
    /// </summary>
    public static class BuildingLogistics
    {
        public const int MailPerWorker = TowerBalance.MailPerWorker;
        public const int RecyclingPerWorker = TowerBalance.RecyclingPerWorker;
        public const int FreightPerWorker = TowerBalance.FreightPerWorker;
        public const int RecyclingSupplyPerWorker = TowerBalance.RecyclingSupplyPerWorker;

        public static bool IsOperating(RoomInstance room)
        {
            if (room?.Type == null) return false;
            if (room.IsBroken || !room.Powered) return false;
            return room.StaffedWorkers > 0;
        }

        /// <summary>1 when the crew can cover every client. 0 when nobody is working.</summary>
        public static float Level(int capacity, int demand)
        {
            if (capacity <= 0) return 0f;
            if (demand <= 0) return 1f;
            var level = capacity / (float)demand;
            return level > 1f ? 1f : level;
        }

        public static int MailCapacity(RoomInstance room) =>
            IsOperating(room) ? room.StaffedWorkers * MailPerWorker : 0;

        public static int RecyclingCapacity(RoomInstance room) =>
            IsOperating(room) ? room.StaffedWorkers * RecyclingPerWorker : 0;

        public static int FreightCapacity(RoomInstance room) =>
            IsOperating(room) ? room.StaffedWorkers * FreightPerWorker : 0;

        public static int RecyclingSupply(RoomInstance room) =>
            room?.Type?.id == ParkingStalls.RecyclingId && IsOperating(room)
                ? room.StaffedWorkers * RecyclingSupplyPerWorker
                : 0;
    }
}
