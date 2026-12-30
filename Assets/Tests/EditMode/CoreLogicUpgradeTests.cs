using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class CoreLogicUpgradeTests
    {
        [Test]
        public void Fire_decay_caps_at_three_firefighters()
        {
            Assert.AreEqual(0f, CrimeSystem.FireDecayPerMinute(0), 0.0001f);
            Assert.AreEqual(0.30f, CrimeSystem.FireDecayPerMinute(2), 0.0001f);
            Assert.AreEqual(CrimeSystem.FireDecayCapPerMinute, CrimeSystem.FireDecayPerMinute(4), 0.0001f);
            Assert.AreEqual(CrimeSystem.FireDecayCapPerMinute, CrimeSystem.FireDecayPerMinute(12), 0.0001f);

            var crime = new CrimeSystem();
            crime.SetCrime(1, 10f);
            crime.Tick(1f, new Dictionary<int, float>(), new Dictionary<int, float>(), 0,
                new List<int>(), new List<int>(), 1f, 1, fireStationCount: 12);
            Assert.AreEqual(10f - 0.08f - CrimeSystem.FireDecayCapPerMinute, crime.GetCrime(1), 0.0001f);
        }

        [Test]
        public void Daycare_bonus_follows_hours_staff_and_child_capacity()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _));
            Assert.IsTrue(grid.TryPlace(Daycare(), new Vector2Int(0, 1), out var daycare));

            Assert.AreEqual(0f, DaycareMarketing.CondoDemandBonusFor(grid, DaycareMarketing.Noon));

            daycare.Powered = true;
            daycare.SetStaffedWorkers(1);
            Assert.AreEqual(0.04f, DaycareMarketing.CondoDemandBonusFor(grid, 8 * 60), 0.0001f);
            Assert.AreEqual(0f, DaycareMarketing.CondoDemandBonusFor(grid, 3 * 60), 0.0001f);
            Assert.AreEqual(0f, DaycareMarketing.CondoDemandBonusFor(grid, 18 * 60), 0.0001f);

            for (var i = 0; i < 10; i++)
                Assert.IsTrue(grid.TryPlace(Condo(), new Vector2Int(8 + i, 1), out _));

            // 6 seats / 10 children.
            Assert.AreEqual(0.024f, DaycareMarketing.CondoDemandBonusFor(grid, 12 * 60), 0.0001f);

            daycare.Powered = false;
            Assert.AreEqual(0f, DaycareMarketing.CondoDemandBonusFor(grid, 12 * 60));
        }

        [Test]
        public void Mail_relief_scales_down_when_the_crew_is_overloaded()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(Lobby(), 0, 80, 0, out _));
            Assert.IsTrue(grid.TryPlace(Service(ParkingStalls.MailId, 4), new Vector2Int(0, 1), out var mail));
            mail.Powered = true;
            Assert.IsTrue(grid.TryPlace(Office(), new Vector2Int(6, 1), out var office));
            var agent = new Agent(1, AgentRole.OfficeWorker, office, office.Origin) { Stress = 10f };

            Assert.IsFalse(AmenitySystem.TryApplyDailyRelief(agent, grid, 1));
            Assert.AreEqual(10f, agent.Stress, 0.001f);

            mail.SetStaffedWorkers(1);
            Assert.IsTrue(AmenitySystem.TryApplyDailyRelief(agent, grid, 1));
            Assert.AreEqual(9f, agent.Stress, 0.001f);

            var crowded = new TowerGrid();
            Assert.IsTrue(crowded.TryPlaceLobby(Lobby(), 0, 80, 0, out _));
            Assert.IsTrue(crowded.TryPlace(Service(ParkingStalls.MailId, 4), new Vector2Int(0, 1), out var busy));
            busy.Powered = true;
            busy.SetStaffedWorkers(1);
            RoomInstance first = null;
            for (var i = 0; i < 16; i++)
            {
                var cell = new Vector2Int(4 + i % 8, 1 + i / 8);
                Assert.IsTrue(crowded.TryPlace(Office(), cell, out var home));
                first ??= home;
            }

            var crowdedAgent = new Agent(2, AgentRole.OfficeWorker, first, first.Origin) { Stress = 10f };
            Assert.IsTrue(AmenitySystem.TryApplyDailyRelief(crowdedAgent, crowded, 2));
            // 8 seats / 16 offices → half of the 1-point mail relief.
            Assert.AreEqual(9.5f, crowdedAgent.Stress, 0.001f);
        }

        [Test]
        public void Unstaffed_medical_scale_does_not_treat()
        {
            Assert.AreEqual(0f, HealthSystem.MedicalStaffScale(0));
            Assert.AreEqual(1f, HealthSystem.MedicalStaffScale(1), 0.0001f);
            Assert.AreEqual(HealthSystem.MedicalStaffScaleCap, HealthSystem.MedicalStaffScale(10), 0.0001f);
            Assert.AreEqual(HealthSystem.MedicalStaffScaleCap, HealthSystem.MedicalStaffScale(14), 0.0001f);

            var health = new HealthSystem();
            health.SetIllness(0, 10f);
            health.Tick(
                1f,
                new Dictionary<int, int>(),
                new Dictionary<int, bool>(),
                new Dictionary<int, int>(),
                new List<int>(),
                1,
                workingMedicalFloors: new List<int> { 0 },
                medicalStaffScales: new List<float> { 0f });
            Assert.AreEqual(9.95f, health.GetIllness(0), 0.0001f);
        }

        [Test]
        public void Low_pressure_adds_illness_and_full_pressure_does_not()
        {
            Assert.AreEqual(0f, WaterSystem.LowPressureIllnessPerMinute(100f));
            Assert.AreEqual(0f, WaterSystem.LowPressureIllnessPerMinute(140f));
            Assert.AreEqual(0.03f, WaterSystem.LowPressureIllnessPerMinute(0f), 0.0001f);
            Assert.AreEqual(0f, WaterSystem.LowPressureIllnessPerMinute(-20f) - 0.03f, 0.0001f);
        }

        [Test]
        public void Street_condo_sale_clears_its_build_cost()
        {
            var condo = ScriptableObject.CreateInstance<RoomTypeSO>();
            condo.id = CondoLuxury.BaseId;
            condo.category = RoomCategory.Condo;
            condo.luxuryBand = LuxuryBand.Base;
            condo.size = Vector2Int.one;
            condo.incomeModel = IncomeModel.UpfrontSale;

            var build = EconomicBalancingManager.BuildCost(condo, GameDifficulty.Normal);
            var sale = EconomicBalancingManager.PeriodIncome(
                condo, PricePricing.TierNormal, GameDifficulty.Normal, 1f, 1f, VpsfCatalog.CondoStreetFit);
            Assert.Greater(sale, build);
            Assert.AreEqual(1.08f, sale / (float)build, 0.02f);
            Object.DestroyImmediate(condo);
        }

        [Test]
        public void Elevator_picture_tracks_the_sim_floor_during_a_leg()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _));
            var shaftType = ScriptableObject.CreateInstance<RoomTypeSO>();
            shaftType.id = "elevator_normal";
            shaftType.isElevatorShaft = true;
            shaftType.category = RoomCategory.Transit;
            shaftType.size = new Vector2Int(1, 2);
            shaftType.allowAboveGround = true;
            Assert.IsTrue(grid.TryPlace(shaftType, new Vector2Int(0, 0), out var shaftRoom));
            Assert.IsTrue(grid.TryExtendElevator(shaftRoom, 0, 2, out _));
            foreach (var room in grid.Rooms)
            {
                if (room?.Type != null && room.Type.isElevatorShaft)
                    room.Powered = true;
            }

            var system = new ElevatorSystem();
            system.SyncFromGrid(grid);
            var shaft = system.Shafts[0];
            Assert.AreEqual(shaft.Car.Floor, shaft.Car.ContinuousFloor, 0.0001f);

            system.SetPassengerDestination(1, 1);
            Assert.IsTrue(system.TryEnqueue(1, shaft.X, 0, ElevatorDirection.Up));
            system.Tick(ElevatorCar.DoorDwellMinutes);
            system.Tick(ElevatorCar.MinutesPerFloor * 0.25f);

            Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);
            Assert.AreEqual(0, shaft.Car.Floor);
            var easedQuarter = CutawayPresentation.EaseInOutQuad(0.25f);
            Assert.AreEqual(easedQuarter, shaft.Car.ContinuousFloor, 0.0001f);
            Assert.AreEqual(shaft.Car.ContinuousFloor, ElevatorTrafficAnimator.VisualFloor(shaft), 0.0001f);

            system.Tick(ElevatorCar.MinutesPerFloor * 0.25f);

            var eased = CutawayPresentation.EaseInOutQuad(0.5f);
            Assert.AreEqual(eased, shaft.Car.ContinuousFloor, 0.0001f);
            Assert.AreEqual(shaft.Car.ContinuousFloor, ElevatorTrafficAnimator.VisualFloor(shaft), 0.0001f);
            Assert.Less(
                ElevatorTrafficAnimator.TravelMinutes(ElevatorShaftKind.Express, nextIsStop: true),
                ElevatorTrafficAnimator.TravelMinutes(ElevatorShaftKind.Normal, nextIsStop: true));
        }

        static RoomTypeSO Lobby()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "lobby";
            so.isLobby = true;
            so.allowAboveGround = true;
            so.size = Vector2Int.one;
            return so;
        }

        static RoomTypeSO Daycare()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = DaycareMarketing.DaycareId;
            so.category = RoomCategory.Service;
            so.size = new Vector2Int(6, 1);
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO Condo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "condo_child";
            so.category = RoomCategory.Condo;
            so.size = Vector2Int.one;
            so.maxOccupants = 1;
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO Office()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "office_mail";
            so.category = RoomCategory.Office;
            so.size = Vector2Int.one;
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO Service(string id, int width)
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = id;
            so.category = RoomCategory.Service;
            so.size = new Vector2Int(width, 1);
            so.allowAboveGround = true;
            return so;
        }
    }
}
