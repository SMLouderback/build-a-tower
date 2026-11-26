using System.Collections.Generic;
using System.Linq;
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
            Assert.AreEqual(9.52f, medical.GetIllness(0), 0.0001f);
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

            Assert.AreEqual(9.28f, health.GetIllness(0), 0.0001f);
        }

        [Test]
        public void Tower_health_tick_uses_medical_center_origin_floor_for_proximity()
        {
            var sim = CreateSimulation();
            var grid = sim.GetComponent<BuildController>().Grid;
            Assert.IsTrue(grid.TryPlace(MedicalType(), new Vector2Int(0, 1), out var medical));
            medical.Powered = true;
            sim.Health.SetIllness(13, 10f);

            sim.TickHealth(1f);

            Assert.AreEqual(9.87f, sim.Health.GetIllness(13), 0.0001f);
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

        static IReadOnlyDictionary<int, int> EmptyGuests() => new Dictionary<int, int>();
        static IReadOnlyDictionary<int, bool> EmptyTrash() => new Dictionary<int, bool>();
        static IReadOnlyDictionary<int, int> EmptySickRooms() => new Dictionary<int, int>();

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
    }
}
