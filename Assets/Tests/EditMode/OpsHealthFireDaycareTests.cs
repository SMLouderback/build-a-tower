using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class OpsHealthFireDaycareTests
    {
        [TearDown]
        public void TearDown()
        {
            foreach (var build in Object.FindObjectsByType<BuildController>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
                Object.DestroyImmediate(build.gameObject);

            GameSession.ResetForTests();
        }

        [Test]
        public void Medical_center_floor_decays_faster_than_natural()
        {
            var natural = new HealthSystem();
            natural.SetIllness(0, 10f);
            natural.Tick(1f, EmptyGuests(), EmptyTrash(), EmptySickRooms(), new List<int>(), 1);

            var medical = new HealthSystem();
            medical.SetIllness(0, 10f);
            medical.Tick(
                1f,
                EmptyGuests(),
                EmptyTrash(),
                EmptySickRooms(),
                new List<int>(),
                1,
                workingMedicalFloors: new List<int> { 0 });

            Assert.AreEqual(9.95f, natural.GetIllness(0), 0.0001f);
            Assert.AreEqual(9.48f, medical.GetIllness(0), 0.0001f);
            Assert.Less(medical.GetIllness(0), natural.GetIllness(0));
        }

        [Test]
        public void Clinic_and_medical_center_decay_are_additive()
        {
            var health = new HealthSystem();
            health.SetIllness(0, 10f);

            health.Tick(
                1f,
                EmptyGuests(),
                EmptyTrash(),
                EmptySickRooms(),
                new List<int> { 0 },
                1,
                workingMedicalFloors: new List<int> { 0 });

            Assert.AreEqual(9.24f, health.GetIllness(0), 0.0001f);
        }

        [Test]
        public void Tower_health_tick_uses_medical_center_origin_floor_for_proximity()
        {
            var sim = CreateSimulation();
            var grid = sim.GetComponent<BuildController>().Grid;
            Assert.IsTrue(grid.TryPlace(MedicalType(), new Vector2Int(0, 1), out var medical));
            medical.Powered = true;
            medical.SetStaffedWorkers(1);
            sim.Health.SetIllness(13, 10f);

            sim.TickHealth(1f);

            Assert.AreEqual(9.83f, sim.Health.GetIllness(13), 0.0001f);
        }

        [Test]
        public void Broken_or_unpowered_medical_center_is_ignored_by_health_tick()
        {
            var brokenSim = CreateSimulation();
            var brokenGrid = brokenSim.GetComponent<BuildController>().Grid;
            Assert.IsTrue(brokenGrid.TryPlace(MedicalType(), new Vector2Int(0, 1), out var brokenMedical));
            brokenMedical.Powered = true;
            brokenMedical.Condition = 0;
            brokenSim.Health.SetIllness(1, 10f);

            brokenSim.TickHealth(1f);

            Assert.AreEqual(9.95f, brokenSim.Health.GetIllness(1), 0.0001f);

            var unpoweredSim = CreateSimulation();
            var unpoweredGrid = unpoweredSim.GetComponent<BuildController>().Grid;
            Assert.IsTrue(unpoweredGrid.TryPlace(MedicalType(), new Vector2Int(0, 1), out _));
            unpoweredSim.Health.SetIllness(1, 10f);

            unpoweredSim.TickHealth(1f);

            Assert.AreEqual(9.95f, unpoweredSim.Health.GetIllness(1), 0.0001f);
        }

        [Test]
        public void Medical_center_staff_spawn_doctors_like_clinics()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(LobbyType(), 0, 40, 0, out _));
            Assert.IsTrue(grid.TryPlace(MedicalType(), new Vector2Int(0, 1), out var medical));
            medical.Powered = true;
            medical.SetStaffedWorkers(2);
            var agents = CreateAgents(grid);
            agents.SetHealth(new HealthSystem());

            agents.SyncHomes(grid);

            Assert.AreEqual(2, agents.Agents.Count(a => a.Role == AgentRole.Doctor));
            Assert.IsFalse(agents.Agents.Where(a => a.Role == AgentRole.Doctor).Any(AgentSystem.CountsTowardPopulation));
        }

        [Test]
        public void Medical_center_is_staffed_service_and_auto_hires_one_doctor()
        {
            var medical = MedicalType();
            var medicalRoom = new RoomInstance(1, medical, Vector2Int.zero, medical.size);

            Assert.IsTrue(BuildController.IsStaffedServiceRoom(medical));

            BuildController.ApplyAutoHireOnPlace(medicalRoom);

            Assert.AreEqual(1, medicalRoom.StaffedWorkers);
        }

        [Test]
        public void Medical_center_staff_accrues_doctor_wages()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(LobbyType(), 0, 40, 0, out _));
            Assert.IsTrue(grid.TryPlace(MedicalType(), new Vector2Int(0, 1), out var medical));
            medical.SetStaffedWorkers(3);
            var wallet = new FundsWallet(100_000);
            var economy = new EconomySystem();

            economy.OnNewDay(grid, new List<Agent>(), wallet);

            const int expectedWages = 3 * EconomySystem.DoctorWagePerDay;
            Assert.AreEqual(expectedWages, economy.LastWageExpense);
            Assert.AreEqual(expectedWages, economy.GetLastRoomExpense(medical));
            Assert.AreEqual(100_000 - expectedWages, wallet.Balance);
        }

        [Test]
        public void Daycare_marketing_grants_non_stacking_condo_demand_bonus()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(LobbyType(), 0, 40, 0, out _));

            Assert.IsFalse(DaycareMarketing.HasDaycare(grid));
            Assert.AreEqual(0f, DaycareMarketing.CondoDemandBonusFor(grid));

            Assert.IsTrue(grid.TryPlace(DaycareType(), new Vector2Int(0, 1), out var first));
            Assert.IsTrue(grid.TryPlace(DaycareType(), new Vector2Int(7, 1), out var second));
            OpenDaycare(first);
            OpenDaycare(second);

            Assert.IsTrue(DaycareMarketing.HasDaycare(grid));
            Assert.AreEqual(0.04f, DaycareMarketing.CondoDemandBonusFor(grid), 0.0001f);
        }

        [Test]
        public void Broken_daycare_does_not_grant_condo_demand_bonus()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(LobbyType(), 0, 40, 0, out _));
            Assert.IsTrue(grid.TryPlace(DaycareType(), new Vector2Int(0, 1), out var daycare));
            daycare.Condition = 0;

            Assert.IsFalse(DaycareMarketing.HasDaycare(grid));
            Assert.AreEqual(0f, DaycareMarketing.CondoDemandBonusFor(grid));
        }

        [Test]
        public void Daycare_relief_is_two_for_condo_residents_only()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(LobbyType(), 0, 40, 0, out _));
            Assert.IsTrue(grid.TryPlace(DaycareType(), new Vector2Int(0, 1), out var daycare));
            OpenDaycare(daycare);
            Assert.IsTrue(grid.TryPlace(CondoType(), new Vector2Int(7, 1), out var condo));
            Assert.IsTrue(grid.TryPlace(HotelType(), new Vector2Int(14, 1), out var hotel));
            Assert.IsTrue(grid.TryPlace(OfficeType(), new Vector2Int(21, 1), out var office));

            Assert.AreEqual(2f, AmenitySystem.ReliefForId(DaycareMarketing.DaycareId));

            var condoAgent = new Agent(1, AgentRole.CondoResident, condo, condo.Origin) { Stress = 40f };
            var hotelAgent = new Agent(2, AgentRole.HotelGuest, hotel, hotel.Origin) { Stress = 40f };
            var officeAgent = new Agent(3, AgentRole.OfficeWorker, office, office.Origin) { Stress = 40f };

            Assert.IsTrue(AmenitySystem.TryApplyDailyRelief(condoAgent, grid, dayIndex: 1));
            Assert.AreEqual(38f, condoAgent.Stress, 0.0001f);
            Assert.IsFalse(AmenitySystem.TryApplyDailyRelief(hotelAgent, grid, dayIndex: 1));
            Assert.AreEqual(40f, hotelAgent.Stress, 0.0001f);
            Assert.IsFalse(AmenitySystem.TryApplyDailyRelief(officeAgent, grid, dayIndex: 1));
            Assert.AreEqual(40f, officeAgent.Stress, 0.0001f);
        }

        [Test]
        public void Role_less_daycare_relief_does_not_apply_to_hotel_or_office_homes()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(LobbyType(), 0, 40, 0, out _));
            Assert.IsTrue(grid.TryPlace(DaycareType(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(grid.TryPlace(HotelType(), new Vector2Int(7, 1), out var hotel));
            Assert.IsTrue(grid.TryPlace(OfficeType(), new Vector2Int(14, 1), out var office));

            Assert.AreEqual(0f, AmenitySystem.MaxReliefInRange(grid, hotel));
            Assert.AreEqual(0f, AmenitySystem.MaxReliefInRange(grid, office));
        }

        [Test]
        public void Fire_station_count_adds_baseline_crime_decay_and_ignores_broken_stations()
        {
            var crime = new CrimeSystem();
            crime.SetCrime(2, 10f);

            InvokeCrimeTickWithFireStationCount(crime, deltaGameMinutes: 1f, fireStationCount: 2);

            Assert.AreEqual(9.62f, crime.GetCrime(2), 0.0001f);

            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(LobbyType(), 0, 40, 0, out _));
            Assert.IsTrue(grid.TryPlace(FireStationType(), new Vector2Int(0, 1), out var working));
            Assert.IsTrue(grid.TryPlace(FireStationType(), new Vector2Int(9, 1), out var broken));
            working.Powered = true;
            broken.Powered = true;
            broken.Condition = 0;
            BuildController.ApplyAutoHireOnPlace(working);
            BuildController.ApplyAutoHireOnPlace(broken);

            Assert.AreEqual(2, InvokeCountWorkingFireStations(grid));
        }

        static TowerSimulation CreateSimulation()
        {
            var go = new GameObject("Ops health sim");
            go.SetActive(false);
            var build = go.AddComponent<BuildController>();
            build.InitializeTower();
            var sim = go.GetComponent<TowerSimulation>() ?? go.AddComponent<TowerSimulation>();
            sim.InitializeSimulation();
            var grid = build.Grid;
            Assert.IsTrue(grid.TryPlaceLobby(LobbyType(), 0, 40, 0, out _));
            sim.Router.Rebuild(grid);
            sim.Stars.ForceStars(4);
            return sim;
        }

        static AgentSystem CreateAgents(TowerGrid grid)
        {
            var router = new TransitRouter(new StairsPathfinder(), new ElevatorSystem());
            router.Rebuild(grid);
            return new AgentSystem(router);
        }

        static void InvokeCrimeTickWithFireStationCount(
            CrimeSystem crime,
            float deltaGameMinutes,
            int fireStationCount)
        {
            var method = typeof(CrimeSystem)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .SingleOrDefault(m => m.Name == "Tick" && m.GetParameters().Any(p => p.Name == "fireStationCount"));
            Assert.IsNotNull(method, "CrimeSystem.Tick should accept fireStationCount");

            method.Invoke(crime, new object[]
            {
                deltaGameMinutes,
                EmptyShopLoad(),
                EmptyShopLoad(),
                0,
                new List<int>(),
                new List<int>(),
                1f,
                0,
                fireStationCount
            });
        }

        static int InvokeCountWorkingFireStations(TowerGrid grid)
        {
            var method = typeof(TowerSimulation).GetMethod(
                "CountWorkingFireStations",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method, "TowerSimulation.CountWorkingFireStations should exist");
            return (int)method.Invoke(null, new object[] { grid });
        }

        static IReadOnlyDictionary<int, int> EmptyGuests() => new Dictionary<int, int>();
        static IReadOnlyDictionary<int, bool> EmptyTrash() => new Dictionary<int, bool>();
        static IReadOnlyDictionary<int, int> EmptySickRooms() => new Dictionary<int, int>();
        static IReadOnlyDictionary<int, float> EmptyShopLoad() => new Dictionary<int, float>();

        static void OpenDaycare(RoomInstance room)
        {
            room.Powered = true;
            BuildController.ApplyAutoHireOnPlace(room);
        }

        static RoomTypeSO LobbyType()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "lobby";
            so.isLobby = true;
            so.allowAboveGround = true;
            so.size = Vector2Int.one;
            return so;
        }

        static RoomTypeSO MedicalType()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "service_medical_center";
            so.category = RoomCategory.Service;
            so.buildFamily = BuildFamily.Utility;
            so.size = new Vector2Int(10, 2);
            so.maxOccupants = 0;
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO DaycareType()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = DaycareMarketing.DaycareId;
            so.category = RoomCategory.Service;
            so.buildFamily = BuildFamily.Utility;
            so.size = new Vector2Int(6, 1);
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO FireStationType()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = CrimeSystem.FireStationId;
            so.category = RoomCategory.Service;
            so.buildFamily = BuildFamily.Utility;
            so.size = new Vector2Int(8, 1);
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO CondoType()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "condo_test";
            so.category = RoomCategory.Condo;
            so.size = new Vector2Int(6, 1);
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO HotelType()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "hotel_test";
            so.category = RoomCategory.Hotel;
            so.size = new Vector2Int(6, 1);
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO OfficeType()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "office_test";
            so.category = RoomCategory.Office;
            so.size = new Vector2Int(6, 1);
            so.allowAboveGround = true;
            return so;
        }
    }
}
