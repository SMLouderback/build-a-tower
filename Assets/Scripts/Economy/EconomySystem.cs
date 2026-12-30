using System;
using System.Collections.Generic;

namespace BuildATower
{
    public sealed class EconomySystem
    {
        public const int ElevatorDailyUpkeep = 3_000;
        public const int MaidWagePerDay = 200;
        public const int HandymanWagePerDay = 300;
        public const int SecurityGuardWagePerDay = 250;
        public const int ResearchWagePerDay = 350;
        public const int DoctorWagePerDay = 400;
        public const int FirefighterWagePerDay = 280;
        public const int DaycareWagePerDay = 180;
        public const int MailClerkWagePerDay = 160;
        public const int RecyclerWagePerDay = 190;
        public const int DockhandWagePerDay = 210;
        public const string ResearchId = "service_research";

        const string HousekeepingId = "service_housekeeping";
        const string MaintenanceId = "service_maintenance";
        const string SecurityId = "service_security";
        const string ClinicId = "service_clinic";

        readonly Dictionary<int, int> _lastIncomeByRoom = new();
        readonly Dictionary<int, int> _lastExpenseByRoom = new();
        readonly VisitHistoryRing _towerShopVisits = new();
        System.Random _rng;
        int _midnightCount;
        long _netSum;

        public int LastIncome { get; private set; }
        public int LastExpense { get; private set; }
        public int LastWageExpense { get; private set; }
        public int LastResearchBurn { get; private set; }
        public int LastNet { get; private set; }
        /// <summary>Running average of <see cref="LastNet"/> across completed midnights.</summary>
        public float AverageDailyProfit { get; private set; }
        public bool HasRecordedEconomyEvent { get; private set; }

        /// <summary>Total shop visits across all shops archived at the last midnight.</summary>
        public int LastShopVisitsYesterday => _towerShopVisits.Yesterday;

        /// <summary>Mean tower-wide shop visits over up to the last 7 recorded midnights.</summary>
        public float AverageShopVisitsLast7Days => _towerShopVisits.Average();

        public EconomySystem(int? seed = null)
        {
            _rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
        }

        public void OnNewDay(
            TowerGrid grid,
            IReadOnlyList<Agent> agents,
            FundsWallet wallet,
            int currentStars = 0,
            int climateOffset = 0,
            ResearchSystem research = null,
            float climateSpendMult = 1f,
            ConferenceSystem conference = null,
            float livingPulseMult = 1f,
            float commercialPulseMult = 1f,
            float nowTotalMinutes = 0f)
        {
            LastIncome = 0;
            LastExpense = 0;
            LastWageExpense = 0;
            LastResearchBurn = 0;
            _lastIncomeByRoom.Clear();
            _lastExpenseByRoom.Clear();
            var towerShopVisits = 0;
            var difficulty = GameSession.Difficulty;

            foreach (var room in grid.Rooms)
            {
                if (room.Type.isElevatorShaft)
                {
                    LastExpense += ElevatorDailyUpkeep;
                    _lastExpenseByRoom[room.InstanceId] = ElevatorDailyUpkeep;
                    room.RecordLifetimeExpense(ElevatorDailyUpkeep);
                }
                else if (ParkingStalls.IsParking(room.Type))
                {
                    LastExpense += ParkingStalls.ParkingDailyUpkeep;
                    _lastExpenseByRoom[room.InstanceId] = ParkingStalls.ParkingDailyUpkeep;
                    room.RecordLifetimeExpense(ParkingStalls.ParkingDailyUpkeep);
                }
                else if (ParkingStalls.IsValet(room.Type))
                {
                    LastExpense += ParkingStalls.ValetDailyUpkeep;
                    _lastExpenseByRoom[room.InstanceId] = ParkingStalls.ValetDailyUpkeep;
                    room.RecordLifetimeExpense(ParkingStalls.ValetDailyUpkeep);
                }
                else if (ParkingStalls.IsRamp(room.Type))
                {
                    LastExpense += ParkingStalls.RampDailyUpkeep;
                    _lastExpenseByRoom[room.InstanceId] = ParkingStalls.RampDailyUpkeep;
                    room.RecordLifetimeExpense(ParkingStalls.RampDailyUpkeep);
                }

                var incomeBlocked = RoomConditionRules.IncomePaused(room) || room.IsBroken || !room.Powered;
                var pulse = PulseFor(room.Type, livingPulseMult, commercialPulseMult);
                var floorFit = FloorFitFor(room, currentStars);

                if (!incomeBlocked &&
                    IsRecurringIncomeRoom(room) &&
                    HasHomeAgent(room, agents) &&
                    PassesDemand(room, currentStars, climateOffset))
                {
                    var amount = EconomicBalancingManager.PeriodIncome(
                        room.Type,
                        room.PriceTier,
                        difficulty,
                        climateSpendMult,
                        pulse,
                        floorFit);
                    LastIncome += amount;
                    _lastIncomeByRoom[room.InstanceId] = amount;
                    room.RecordLifetimeIncome(amount);
                }

                if (ShopVisitRules.IsTrafficVenue(room.Type))
                {
                    var creditedRevenue = 0;
                    if (!incomeBlocked && room.ShopEarningsToday > 0)
                    {
                        // Visit spend is catalog list price; difficulty scales at credit time.
                        creditedRevenue = BuildEconomy.ApplyIncome(room.ShopEarningsToday);
                        AddRoomIncome(room, creditedRevenue);
                    }

                    var upkeep = EconomicBalancingManager.PeriodUpkeep(
                        room.Type, difficulty, commercialPulseMult);
                    AddRoomExpense(room, upkeep);
                    towerShopVisits += room.VisitsToday;
                    room.ArchiveShopDay(creditedRevenue, upkeep);
                }
                else if (IsLivingVpsfUpkeepRoom(room))
                {
                    var upkeep = EconomicBalancingManager.PeriodUpkeep(
                        room.Type, difficulty, livingPulseMult);
                    AddRoomExpense(room, upkeep);
                }

                var wage = WageForRoom(room);
                if (wage > 0)
                {
                    LastWageExpense += wage;
                    LastExpense += wage;
                    if (_lastExpenseByRoom.TryGetValue(room.InstanceId, out var existingExpense))
                        _lastExpenseByRoom[room.InstanceId] = existingExpense + wage;
                    else
                        _lastExpenseByRoom[room.InstanceId] = wage;
                    room.RecordLifetimeExpense(wage);
                }
            }

            _towerShopVisits.Push(towerShopVisits);

            if (conference != null)
            {
                var officeWorkers = CountOfficeWorkers(agents);
                foreach (var room in grid.Rooms)
                {
                    if (room?.Type == null) continue;
                    if (room.Type.id != ConferenceSystem.ConferenceId) continue;

                    var amount = conference.ComputeDailyMeetingsForHall(
                        room,
                        grid,
                        officeWorkers,
                        currentStars,
                        climateSpendMult);
                    if (amount <= 0) continue;

                    amount = BuildEconomy.ApplyIncome(amount);
                    LastIncome += amount;
                    if (_lastIncomeByRoom.TryGetValue(room.InstanceId, out var existingMeetings))
                        _lastIncomeByRoom[room.InstanceId] = existingMeetings + amount;
                    else
                        _lastIncomeByRoom[room.InstanceId] = amount;
                    room.RecordLifetimeIncome(amount);
                    room.QueueCleaning(
                        ConferenceSystem.ConferenceDailyCleanJobs,
                        ConferenceSystem.ConferenceDailyCleanMinutes,
                        nowTotalMinutes);
                }

                var eventAmount = conference.TakePendingEventIncome(out var eventHallId);
                if (eventAmount > 0)
                {
                    var eventHall = FindRoomByInstanceId(grid, eventHallId);
                    if (eventHall == null || eventHall.Powered)
                    {
                        eventAmount = BuildEconomy.ApplyIncome(eventAmount);
                        LastIncome += eventAmount;
                        if (eventHall != null)
                        {
                            if (_lastIncomeByRoom.TryGetValue(eventHall.InstanceId, out var existingEvent))
                                _lastIncomeByRoom[eventHall.InstanceId] = existingEvent + eventAmount;
                            else
                                _lastIncomeByRoom[eventHall.InstanceId] = eventAmount;
                            eventHall.RecordLifetimeIncome(eventAmount);
                        }
                    }
                }
            }

            wallet.Add(LastIncome);
            wallet.Subtract(LastExpense);

            var burn = ComputeResearchBurn(grid, research, climateSpendMult);
            if (burn > 0)
            {
                if (wallet.TrySpend(burn))
                {
                    LastResearchBurn = burn;
                    LastExpense += burn;
                }
                else
                {
                    research?.Pause();
                    LastResearchBurn = 0;
                }
            }

            LastNet = LastIncome - LastExpense;
            _midnightCount++;
            _netSum += LastNet;
            AverageDailyProfit = (float)_netSum / _midnightCount;
            if (LastIncome > 0 || LastExpense > 0)
                HasRecordedEconomyEvent = true;
        }

        public static int CountNonBrokenResearchLabs(TowerGrid grid)
        {
            if (grid == null) return 0;
            var count = 0;
            foreach (var room in grid.Rooms)
            {
                if (room?.Type?.id == ResearchId && !room.IsBroken)
                    count++;
            }

            return count;
        }

        public static int CountResearchLabs(TowerGrid grid)
        {
            if (grid == null) return 0;
            var count = 0;
            foreach (var room in grid.Rooms)
            {
                if (room?.Type?.id == ResearchId)
                    count++;
            }

            return count;
        }

        public static int CountResearcherPool(TowerGrid grid)
        {
            if (grid == null) return 0;
            var total = 0;
            foreach (var room in grid.Rooms)
            {
                if (room?.Type?.id != ResearchId || room.IsBroken)
                    continue;
                total += room.StaffedWorkers;
            }

            return total;
        }

        static int ComputeResearchBurn(TowerGrid grid, ResearchSystem research, float climateSpendMult)
        {
            var labs = CountNonBrokenResearchLabs(grid);
            if (labs <= 0)
                return 0;

            var burn = ResearchCatalog.IdlePerLabPerDay * labs;
            if (research != null && research.IsRunning && !research.IsPaused)
                burn += ResearchCatalog.ActivePerDay;

            return (int)Math.Round(burn * climateSpendMult);
        }

        public bool TrySellCondo(
            RoomInstance room,
            FundsWallet wallet,
            float climateSpendMult = 1f,
            float livingPulseMult = 1f,
            int currentStars = 0)
        {
            if (room == null ||
                room.Type == null ||
                room.Type.incomeModel != IncomeModel.UpfrontSale ||
                room.CondoSold)
                return false;

            var amount = EconomicBalancingManager.PeriodIncome(
                room.Type,
                room.PriceTier,
                GameSession.Difficulty,
                climateSpendMult,
                livingPulseMult,
                FloorFitFor(room, currentStars));
            wallet.Add(amount);
            room.CondoSold = true;
            room.RecordLifetimeIncome(amount);
            _lastIncomeByRoom[room.InstanceId] = amount;
            HasRecordedEconomyEvent = true;
            GameSession.MarkGameplaySaveDirty();
            return true;
        }

        /// <summary>
        /// Climate offset fed into demand/overprice for a room. Hotels, offices, and condos add
        /// <see cref="LivingLuxury.LuxuryClimateBias"/> for the inferred climate step.
        /// </summary>
        public static int EffectiveDemandClimateOffset(RoomTypeSO type, int climateOffset)
        {
            var offset = climateOffset;
            if (type != null &&
                (type.category == RoomCategory.Hotel ||
                 type.category == RoomCategory.Office ||
                 type.category == RoomCategory.Condo))
            {
                var climateStep = Math.Clamp(
                    MarketClimate.Normal + climateOffset,
                    MarketClimate.Recession,
                    MarketClimate.Boom);
                offset += LivingLuxury.LuxuryClimateBias(type.luxuryBand, climateStep);
            }

            return offset;
        }

        public bool PassesDemand(
            RoomInstance room,
            int currentStars,
            int climateOffset = 0)
        {
            var offset = EffectiveDemandClimateOffset(room?.Type, climateOffset);
            var climateStep = Math.Clamp(
                MarketClimate.Normal + climateOffset,
                MarketClimate.Recession,
                MarketClimate.Boom);

            var chance = PricePricing.DemandChance(room.PriceTier, currentStars, offset);

            if (room?.Type != null &&
                (room.Type.category == RoomCategory.Hotel ||
                 room.Type.category == RoomCategory.Office ||
                 room.Type.category == RoomCategory.Condo))
            {
                var steps = PricePricing.OverpriceSteps(room.PriceTier, currentStars, offset);
                var floor = LivingLuxury.DemandChanceFloor(room.Type.luxuryBand, climateStep, steps);
                if (floor > chance)
                    chance = floor;
            }

            if (chance >= 1f) return true;
            if (chance <= 0f) return false;
            return _rng.NextDouble() < chance;
        }

        public int GetLastRoomIncome(RoomInstance room) =>
            room != null && _lastIncomeByRoom.TryGetValue(room.InstanceId, out var value) ? value : 0;

        public int GetLastRoomExpense(RoomInstance room) =>
            room != null && _lastExpenseByRoom.TryGetValue(room.InstanceId, out var value) ? value : 0;

        public int GetLastRoomNet(RoomInstance room) =>
            GetLastRoomIncome(room) - GetLastRoomExpense(room);

        public static float FloorFitFor(RoomInstance room, int stars)
        {
            if (room?.Type == null) return 1f;
            if (!VpsfCatalog.TryIdentity(room.Type, out var family, out _, out var tenantClass))
                return 1f;
            return FloorValueRules.Fit01(family, tenantClass, room.Origin.y, stars);
        }

        public static float PulseFor(RoomTypeSO type, float livingPulseMult, float commercialPulseMult)
        {
            if (type != null &&
                VpsfCatalog.TryIdentity(type, out var family, out _, out _) &&
                VpsfCatalog.IsLivingFamily(family))
                return livingPulseMult;
            return commercialPulseMult;
        }

        void AddRoomIncome(RoomInstance room, int amount)
        {
            if (room == null || amount <= 0) return;
            LastIncome += amount;
            if (_lastIncomeByRoom.TryGetValue(room.InstanceId, out var existing))
                _lastIncomeByRoom[room.InstanceId] = existing + amount;
            else
                _lastIncomeByRoom[room.InstanceId] = amount;
            room.RecordLifetimeIncome(amount);
        }

        void AddRoomExpense(RoomInstance room, int amount)
        {
            if (room == null || amount <= 0) return;
            LastExpense += amount;
            if (_lastExpenseByRoom.TryGetValue(room.InstanceId, out var existing))
                _lastExpenseByRoom[room.InstanceId] = existing + amount;
            else
                _lastExpenseByRoom[room.InstanceId] = amount;
            room.RecordLifetimeExpense(amount);
        }

        static int WageForRoom(RoomInstance room)
        {
            if (room?.Type?.id == null || room.StaffedWorkers <= 0)
                return 0;
            return room.Type.id switch
            {
                HousekeepingId => room.StaffedWorkers * MaidWagePerDay,
                MaintenanceId => room.StaffedWorkers * HandymanWagePerDay,
                SecurityId => room.StaffedWorkers * SecurityGuardWagePerDay,
                ResearchId => room.StaffedWorkers * ResearchWagePerDay,
                ClinicId or AgentSystem.MedicalCenterId => room.StaffedWorkers * DoctorWagePerDay,
                CrimeSystem.FireStationId => room.StaffedWorkers * FirefighterWagePerDay,
                DaycareMarketing.DaycareId => room.StaffedWorkers * DaycareWagePerDay,
                ParkingStalls.MailId => room.StaffedWorkers * MailClerkWagePerDay,
                ParkingStalls.RecyclingId => room.StaffedWorkers * RecyclerWagePerDay,
                ParkingStalls.LoadingDockId => room.StaffedWorkers * DockhandWagePerDay,
                _ => 0
            };
        }

        static bool IsRecurringIncomeRoom(RoomInstance room)
        {
            if (room?.Type == null) return false;
            if (room.Type.incomeModel != IncomeModel.QuarterlyRent &&
                room.Type.incomeModel != IncomeModel.NightlyRate)
                return false;
            return VpsfCatalog.TryIdentity(room.Type, out _, out _, out _);
        }

        static bool IsLivingVpsfUpkeepRoom(RoomInstance room)
        {
            if (room?.Type == null) return false;
            if (!VpsfCatalog.TryIdentity(room.Type, out var family, out _, out _))
                return false;
            return VpsfCatalog.IsLivingFamily(family);
        }

        static bool HasHomeAgent(RoomInstance room, IReadOnlyList<Agent> agents)
        {
            foreach (var agent in agents)
            {
                if (agent.HomeRoom == room)
                    return true;
            }

            return false;
        }

        public static int CountOfficeWorkers(IReadOnlyList<Agent> agents)
        {
            if (agents == null)
                return 0;
            var count = 0;
            foreach (var agent in agents)
            {
                if (agent != null && agent.Role == AgentRole.OfficeWorker)
                    count++;
            }

            return count;
        }

        static RoomInstance FindRoomByInstanceId(TowerGrid grid, int instanceId)
        {
            if (grid == null || instanceId == 0) return null;
            foreach (var room in grid.Rooms)
            {
                if (room != null && room.InstanceId == instanceId)
                    return room;
            }

            return null;
        }
    }
}
