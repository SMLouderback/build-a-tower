using UnityEngine;

namespace BuildATower
{
    public static class AmenitySystem
    {
        public const int MaxFloorDelta = 2;
        public const int MaxHorizontalCells = 12;
        public const int AtriumMaxFloorDelta = 6;
        public const int AtriumMaxHorizontalCells = 24;
        public const float HotelDemandBonusAmount = 0.08f;
        public const float LoadingDockDemandBonusAmount = 0.05f;

        public static float ReliefForId(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0f;
            if (id.StartsWith("leisure_spa", System.StringComparison.Ordinal)) return 5f;
            if (id.StartsWith("leisure_pool", System.StringComparison.Ordinal)) return 4f;
            if (id.StartsWith("leisure_gym", System.StringComparison.Ordinal)) return 3f;
            if (id.StartsWith("leisure_theater", System.StringComparison.Ordinal)) return 3f;
            if (id.StartsWith("leisure_bowling", System.StringComparison.Ordinal)) return 2f;
            if (id.StartsWith("leisure_casino", System.StringComparison.Ordinal)) return 3f;
            if (id.StartsWith("leisure_arcade", System.StringComparison.Ordinal)) return 2f;
            if (id.StartsWith("leisure_rec", System.StringComparison.Ordinal)) return 3f;
            if (id.StartsWith("leisure_observation", System.StringComparison.Ordinal)) return 4f;
            if (id.StartsWith("leisure_sky_lounge", System.StringComparison.Ordinal)) return 4f;
            if (id.StartsWith("leisure_nightclub", System.StringComparison.Ordinal)) return 2f;
            if (id.StartsWith("leisure_cathedral", System.StringComparison.Ordinal)) return 6f;
            if (id.StartsWith("leisure_chapel", System.StringComparison.Ordinal)) return 4f;
            if (id.StartsWith("leisure_atrium", System.StringComparison.Ordinal)) return 5f;
            if (id == DaycareMarketing.DaycareId) return 2f;
            if (id == ParkingStalls.MailId) return 1f;
            if (id == ParkingStalls.RecyclingId) return 2f;
            return 0f;
        }

        public static float MaxReliefInRange(TowerGrid grid, RoomInstance home) =>
            MaxReliefInRange(grid, home, null, DaycareMarketing.Noon);

        public static bool SharesServiceRange(RoomInstance amenity, RoomInstance home) =>
            home != null && amenity?.Type != null && IsInRange(amenity, home.Origin);

        static float MaxReliefInRange(TowerGrid grid, RoomInstance home, AgentRole? role, int minuteOfDay)
        {
            if (grid == null || home == null) return 0f;
            var max = 0f;
            foreach (var room in grid.Rooms)
            {
                if (!IsEligibleReliefAmenity(grid, room, home, role, minuteOfDay)) continue;
                var relief = ScaledRelief(grid, room, home, minuteOfDay);
                if (relief > max) max = relief;
            }

            return max;
        }

        public static bool TryApplyDailyRelief(Agent agent, TowerGrid grid, int dayIndex, int minuteOfDay = DaycareMarketing.Noon)
        {
            if (agent == null || grid == null) return false;
            if (agent.Role is not (AgentRole.HotelGuest or AgentRole.CondoResident or AgentRole.OfficeWorker))
                return false;
            if (agent.HomeRoom == null) return false;
            if (agent.AmenityReliefDay == dayIndex) return false;

            var relief = MaxReliefInRange(grid, agent.HomeRoom, agent.Role, minuteOfDay);
            if (relief <= 0f) return false;

            agent.RelieveStress(relief);
            agent.AmenityReliefDay = dayIndex;
            return true;
        }

        public static bool TryApplyDailyRelief(
            Agent agent, TowerGrid grid, int dayIndex, int minuteOfDay, AmenityReliefCache cache)
        {
            if (cache == null) return TryApplyDailyRelief(agent, grid, dayIndex, minuteOfDay);
            if (agent == null || grid == null) return false;
            if (agent.Role is not (AgentRole.HotelGuest or AgentRole.CondoResident or AgentRole.OfficeWorker))
                return false;
            if (agent.HomeRoom == null) return false;
            if (agent.AmenityReliefDay == dayIndex) return false;

            var relief = cache.Get(grid, agent.HomeRoom, agent.Role, minuteOfDay);
            if (relief <= 0f) return false;
            agent.RelieveStress(relief);
            agent.AmenityReliefDay = dayIndex;
            return true;
        }

        internal static float ReliefFromCandidates(
            System.Collections.Generic.List<RoomInstance> candidates,
            TowerGrid grid, RoomInstance home, AgentRole role, int minuteOfDay)
        {
            var max = 0f;
            for (var i = 0; i < candidates.Count; i++)
            {
                var room = candidates[i];
                if (!IsEligibleReliefAmenity(grid, room, home, role, minuteOfDay)) continue;
                var relief = ScaledRelief(grid, room, home, minuteOfDay);
                if (relief > max) max = relief;
            }
            return max;
        }

        public static float HotelDemandBonus(TowerGrid grid, RoomInstance hotel)
        {
            if (grid == null || hotel == null) return 0f;
            var bonus = LoadingDockDemandBonus(grid, hotel);
            foreach (var room in grid.Rooms)
            {
                if (!IsEligibleReliefAmenity(grid, room, hotel, AgentRole.HotelGuest, DaycareMarketing.Noon)) continue;
                var id = room.Type.id;
                if (id != null &&
                    (id.StartsWith("leisure_spa", System.StringComparison.Ordinal) ||
                     id.StartsWith("leisure_gym", System.StringComparison.Ordinal)))
                {
                    bonus += HotelDemandBonusAmount;
                    break;
                }
            }

            return bonus;
        }

        public static float LoadingDockDemandBonus(TowerGrid grid, RoomInstance beneficiary)
        {
            if (grid == null || beneficiary == null) return 0f;
            var best = 0f;
            foreach (var room in grid.Rooms)
            {
                if (room?.Type?.id != ParkingStalls.LoadingDockId) continue;
                if (!BuildingLogistics.IsOperating(room)) continue;
                if (!ParkingStalls.IsVehicleAccessible(grid, room)) continue;
                if (!IsInRange(room, beneficiary.Origin)) continue;
                var level = FreightLevel(grid, room);
                if (level > best) best = level;
            }

            return LoadingDockDemandBonusAmount * best;
        }

        static float FreightLevel(TowerGrid grid, RoomInstance dock)
        {
            var clients = 0;
            foreach (var room in grid.Rooms)
            {
                if (room?.Type == null || ReferenceEquals(room, dock)) continue;
                var category = room.Type.category;
                var shop = room.Type.ResolvedBuildFamily() == BuildFamily.Shops;
                if (category != RoomCategory.Hotel && !shop) continue;
                if (!IsInRange(dock, room.Origin)) continue;
                clients++;
            }

            return BuildingLogistics.Level(BuildingLogistics.FreightCapacity(dock), clients);
        }

        static float ScaledRelief(TowerGrid grid, RoomInstance amenity, RoomInstance home, int minuteOfDay)
        {
            var full = ReliefForId(amenity.Type.id);
            if (full <= 0f) return 0f;
            var id = amenity.Type.id;
            if (id == DaycareMarketing.DaycareId)
                return full * DaycareMarketing.CareCoverage(grid, amenity, home, minuteOfDay);
            if (id == ParkingStalls.MailId)
                return full * ServiceLevel(grid, amenity, MailClient);
            if (id == ParkingStalls.RecyclingId)
                return full * ServiceLevel(grid, amenity, RecyclingClient);
            return full;
        }

        static bool MailClient(RoomInstance room) =>
            room?.Type != null &&
            room.Type.category is RoomCategory.Condo or RoomCategory.Office;

        static bool RecyclingClient(RoomInstance room) =>
            room?.Type != null &&
            room.Type.category is RoomCategory.Condo or RoomCategory.Hotel;

        static float ServiceLevel(TowerGrid grid, RoomInstance amenity, System.Func<RoomInstance, bool> client)
        {
            if (!BuildingLogistics.IsOperating(amenity)) return 0f;
            var demand = 0;
            foreach (var room in grid.Rooms)
            {
                if (!client(room) || ReferenceEquals(room, amenity)) continue;
                if (!IsInRange(amenity, room.Origin)) continue;
                demand++;
            }

            var capacity = amenity.Type.id == ParkingStalls.MailId
                ? BuildingLogistics.MailCapacity(amenity)
                : BuildingLogistics.RecyclingCapacity(amenity);
            return BuildingLogistics.Level(capacity, demand);
        }

        static bool IsEligibleReliefAmenity(
            TowerGrid grid,
            RoomInstance amenity,
            RoomInstance home,
            AgentRole? role,
            int minuteOfDay)
        {
            if (amenity?.Type == null || home == null) return false;
            if (amenity.IsBroken) return false;
            var id = amenity.Type.id;
            if (id == DaycareMarketing.DaycareId && !DaycareMarketing.IsOperating(amenity, minuteOfDay))
                return false;
            if ((id == ParkingStalls.MailId || id == ParkingStalls.RecyclingId) &&
                !BuildingLogistics.IsOperating(amenity))
                return false;
            if (amenity.Type.ResolvedBuildFamily() == BuildFamily.Leisure)
            {
                if (role == AgentRole.OfficeWorker) return false;
            }
            else if (id == ParkingStalls.MailId)
            {
                if (role.HasValue &&
                    role != AgentRole.CondoResident &&
                    role != AgentRole.OfficeWorker)
                    return false;
            }
            else if (id == ParkingStalls.RecyclingId)
            {
                if (role.HasValue &&
                    role != AgentRole.CondoResident &&
                    role != AgentRole.HotelGuest)
                    return false;
                if (!ParkingStalls.IsVehicleAccessible(grid, amenity))
                    return false;
            }
            else if (id == DaycareMarketing.DaycareId)
            {
                if (role != AgentRole.CondoResident)
                    return false;
            }
            else
            {
                return false;
            }

            return IsInRange(amenity, home.Origin);
        }

        /// <summary>Origin-to-origin: ±2 floors (±6 atrium), ≤12 cells horizontal (≤24 atrium).</summary>
        static bool IsInRange(RoomInstance amenity, Vector2Int homeOrigin)
        {
            var amenityOrigin = amenity.Origin;
            var atrium = amenity.Type != null &&
                (amenity.Type.isAtrium ||
                 amenity.Type.id.StartsWith("leisure_atrium", System.StringComparison.Ordinal));
            var maxFloor = atrium ? AtriumMaxFloorDelta : MaxFloorDelta;
            var maxHoriz = atrium ? AtriumMaxHorizontalCells : MaxHorizontalCells;
            if (Mathf.Abs(amenityOrigin.y - homeOrigin.y) > maxFloor) return false;
            return Mathf.Abs(amenityOrigin.x - homeOrigin.x) <= maxHoriz;
        }
    }

    public sealed class AmenityReliefCache
    {
        readonly System.Collections.Generic.List<RoomInstance> _candidates = new();
        readonly System.Collections.Generic.Dictionary<(RoomInstance, AgentRole, int), float> _results = new();
        TowerGrid _grid;
        int _gridRevision;
        int _roomRevision;
        bool _built;

        public int CalculationCount { get; private set; }

        public void Begin(TowerGrid grid)
        {
            End();
            _grid = grid;
            CalculationCount = 0;
        }

        public void End()
        {
            _candidates.Clear();
            _results.Clear();
            _grid = null;
            _built = false;
        }

        internal float Get(TowerGrid grid, RoomInstance home, AgentRole role, int minuteOfDay)
        {
            if (!_built || !ReferenceEquals(_grid, grid) ||
                _gridRevision != grid.Revision || _roomRevision != RoomInstance.AmenityRevision)
            {
                _candidates.Clear();
                _results.Clear();
                var rooms = grid.Rooms;
                for (var i = 0; i < rooms.Count; i++)
                {
                    var room = rooms[i];
                    if (room?.Type != null && AmenitySystem.ReliefForId(room.Type.id) > 0f)
                        _candidates.Add(room);
                }
                _grid = grid;
                _gridRevision = grid.Revision;
                _roomRevision = RoomInstance.AmenityRevision;
                _built = true;
            }

            var key = (home, role, minuteOfDay);
            if (_results.TryGetValue(key, out var cached)) return cached;
            CalculationCount++;
            var relief = _candidates.Count == 0
                ? 0f
                : AmenitySystem.ReliefFromCandidates(_candidates, grid, home, role, minuteOfDay);
            _results[key] = relief;
            return relief;
        }
    }
}
