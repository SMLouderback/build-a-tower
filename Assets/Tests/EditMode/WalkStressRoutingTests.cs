using System.Collections.Generic;
using System.Linq;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class WalkStressRoutingTests
    {
        RoomTypeSO Lobby()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "lobby";
            so.isLobby = true;
            so.allowAboveGround = true;
            so.size = Vector2Int.one;
            return so;
        }

        RoomTypeSO Office(string id = "office")
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = id;
            so.category = RoomCategory.Office;
            so.size = new Vector2Int(9, 1);
            so.allowAboveGround = true;
            so.maxOccupants = 1;
            return so;
        }

        RoomTypeSO Elevator()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "elevator_normal";
            so.category = RoomCategory.Transit;
            so.size = new Vector2Int(1, 2);
            so.isElevatorShaft = true;
            so.allowAboveGround = true;
            so.allowBasement = true;
            return so;
        }

        RoomTypeSO Stairs()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "stairs";
            so.category = RoomCategory.Transit;
            so.isStairs = true;
            so.size = new Vector2Int(2, 2);
            so.allowAboveGround = true;
            so.allowBasement = true;
            return so;
        }

        void PlaceOfficeRow(TowerGrid grid, int floor, string id = "office")
        {
            for (var x = 0; x <= 36; x += 9)
                Assert.IsTrue(grid.TryPlace(Office(id), new Vector2Int(x, floor), out _));
            TestPower.Energize(grid);
        }

        TowerGrid WideOfficeTowerWithOneShaft(out ElevatorSystem elevators)
        {
            var grid = new TowerGrid();
            // maxX 44 so 9-wide office at x=36 fits; cell (39, floor) stays walkable inside that room.
            grid.TryPlaceLobby(Lobby(), 0, 44, 0, out _);
            TestPower.Energize(grid);
            for (var floor = 1; floor <= 4; floor++)
                PlaceOfficeRow(grid, floor);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var shaft));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(shaft, 0, 4, out _));
            TestPower.Energize(grid);
            elevators = new ElevatorSystem();
            elevators.SyncFromGrid(grid);
            return grid;
        }

        TowerGrid WideOfficeTowerWithTwoShafts(out ElevatorSystem elevators, int farX, int nearX)
        {
            var grid = WideOfficeTowerWithOneShaft(out elevators);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(nearX, 0), out var near));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(near, 0, 4, out _));
            TestPower.Energize(grid);
            elevators.SyncFromGrid(grid);
            Assert.AreEqual(farX, 0);
            return grid;
        }

        [Test]
        public void Lower_refuses_long_exit_walk_when_no_closer_shaft()
        {
            var grid = WideOfficeTowerWithOneShaft(out var elevators);
            var router = new TransitRouter(new StairsPathfinder(), elevators);
            router.Rebuild(grid);

            Assert.IsFalse(router.TryPlanTrip(
                new Vector2Int(0, 0),
                new Vector2Int(39, 4),
                agentStress: 0f,
                AgentRole.StreetVisitor,
                WalkBand.Lower,
                out _));
        }

        [Test]
        public void Staff_accept_the_same_long_exit_walk()
        {
            var grid = WideOfficeTowerWithOneShaft(out var elevators);
            var router = new TransitRouter(new StairsPathfinder(), elevators);
            router.Rebuild(grid);

            Assert.IsTrue(router.TryPlanTrip(
                new Vector2Int(0, 0),
                new Vector2Int(39, 4),
                agentStress: 0f,
                AgentRole.Maid,
                WalkBand.Exempt,
                out var legs));
            Assert.IsTrue(legs.Exists(leg => leg.Kind == TransitLegKind.Elevator));
        }

        [Test]
        public void Lower_uses_closer_shaft_when_near_walk_is_legal()
        {
            var grid = WideOfficeTowerWithTwoShafts(out var elevators, farX: 0, nearX: 36);
            var router = new TransitRouter(new StairsPathfinder(), elevators);
            router.Rebuild(grid);

            Assert.IsTrue(router.TryPlanTrip(
                new Vector2Int(39, 0),
                new Vector2Int(39, 4),
                agentStress: 0f,
                AgentRole.StreetVisitor,
                WalkBand.Lower,
                out var legs));
            Assert.AreEqual(36, legs.Find(leg => leg.Kind == TransitLegKind.Elevator).ElevatorX);
        }

        [Test]
        public void Short_trip_with_stairs_stays_stairs_only_for_lower()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 44, 0, out _);
            Assert.IsTrue(grid.TryPlace(Office(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(grid.TryPlace(Stairs(), new Vector2Int(0, 0), out _));
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(5, 0), out var elevator));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 2, out _));
            TestPower.Energize(grid);
            var elevators = new ElevatorSystem();
            elevators.SyncFromGrid(grid);
            var router = new TransitRouter(new StairsPathfinder(), elevators);
            router.Rebuild(grid);

            Assert.IsTrue(router.TryPlanTrip(
                new Vector2Int(8, 0),
                new Vector2Int(8, 1),
                0f,
                AgentRole.StreetVisitor,
                WalkBand.Lower,
                out var legs));
            Assert.AreEqual(1, legs.Count);
            Assert.AreEqual(TransitLegKind.Stairs, legs[0].Kind);
        }

        RoomInstance UpperHome(TowerGrid grid)
        {
            var home = grid.Rooms.First(r => r.Origin == new Vector2Int(0, 4));
            home.Type.luxuryBand = LuxuryBand.Upper;
            home.Type.id = OfficeLuxury.UpperStandardId;
            return home;
        }

        [Test]
        public void Upper_begin_trip_adds_55_stress_for_27_cell_exit_walk()
        {
            var grid = WideOfficeTowerWithOneShaft(out var elevators);
            var home = UpperHome(grid);
            var router = new TransitRouter(new StairsPathfinder(), elevators);
            router.Rebuild(grid);
            var agents = new AgentSystem(router);
            var agent = new Agent(1, AgentRole.OfficeWorker, home, new Vector2Int(0, 0))
            {
                Phase = AgentPhase.Moving,
                Visible = true,
                Stress = 0f
            };
            agents.AddAgentForTests(agent);

            Assert.IsTrue(router.TryShaftWalkPaths(
                new Vector2Int(0, 0), new Vector2Int(26, 4),
                elevators.Shafts[0], out _, out var fromShaft));
            Assert.AreEqual(27, fromShaft.Count);

            Assert.IsTrue(agents.BeginTripForTests(
                agent, agent.Cell, new Vector2Int(26, 4), AgentPhase.Working, grid));
            Assert.AreEqual(0f, agent.Stress);
            Assert.Greater(agent.TripLegs.Count, 2);
            Assert.AreEqual(TransitLegKind.Walk, agent.TripLegs[0].Kind);
            Assert.AreEqual(TransitLegKind.Elevator, agent.TripLegs[1].Kind);

            var exitWalkIndex = -1;
            for (var i = 1; i < agent.TripLegs.Count; i++)
            {
                var leg = agent.TripLegs[i];
                if (leg.Kind != TransitLegKind.Walk)
                    continue;
                if (agent.TripLegs[i - 1].Kind != TransitLegKind.Elevator)
                    continue;
                if (leg.Cells == null || leg.Cells.Count != 27)
                    continue;
                exitWalkIndex = i;
                break;
            }

            Assert.GreaterOrEqual(exitWalkIndex, 0);
            Assert.IsTrue(agents.StartTripLegForTests(agent, exitWalkIndex));
            Assert.AreEqual(55f, agent.Stress);
        }

        [Test]
        public void Upper_refuses_28_cell_exit_walk_and_stalls_on_current_cell()
        {
            var grid = WideOfficeTowerWithOneShaft(out var elevators);
            var home = UpperHome(grid);
            var router = new TransitRouter(new StairsPathfinder(), elevators);
            router.Rebuild(grid);
            var agents = new AgentSystem(router);
            var start = new Vector2Int(0, 0);
            var agent = new Agent(1, AgentRole.OfficeWorker, home, start)
            {
                Phase = AgentPhase.Moving,
                Visible = true
            };
            agents.AddAgentForTests(agent);

            Assert.IsFalse(agents.BeginTripForTests(
                agent, start, new Vector2Int(27, 4), AgentPhase.Working, grid));
            Assert.AreEqual(start, agent.Cell);
            Assert.AreEqual(new Vector2Int(27, 4), agent.GoalCell);
            Assert.AreEqual(0, agent.Path.Count);
            Assert.AreEqual(AgentPhase.Moving, agent.Phase);
            Assert.IsTrue(AgentSystem.IsMovementStuck(agent));
            Assert.IsTrue(agent.StallElevatorSign);
        }

        [Test]
        public void Stalled_agent_retries_after_five_minutes_and_moves_when_closer_shaft_exists()
        {
            var grid = WideOfficeTowerWithOneShaft(out var elevators);
            var router = new TransitRouter(new StairsPathfinder(), elevators);
            router.Rebuild(grid);
            var agents = new AgentSystem(router);
            var start = new Vector2Int(39, 0);
            var goal = new Vector2Int(39, 4);
            var agent = new Agent(1, AgentRole.StreetVisitor, null, start)
            {
                Phase = AgentPhase.Moving,
                Visible = true
            };
            agents.AddAgentForTests(agent);
            Assert.IsFalse(agents.BeginTripForTests(
                agent, start, goal, AgentPhase.VisitingShop, grid));

            var clock = new GameClock(1f, 12 * 60);
            agents.Tick(5f, clock, grid);
            Assert.IsTrue(AgentSystem.IsMovementStuck(agent));
            Assert.AreEqual(start, agent.Cell);

            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(36, 0), out var near));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(near, 0, 4, out _));
            TestPower.Energize(grid);
            router.Rebuild(grid);

            agents.Tick(5f, clock, grid);
            Assert.IsFalse(AgentSystem.IsMovementStuck(agent));
        }

        [Test]
        public void TryRescoreElevatorWait_skips_idle_neighbor_whose_walk_upper_refuses()
        {
            var grid = WideOfficeTowerWithTwoShafts(out var elevators, farX: 0, nearX: 36);
            var home = UpperHome(grid);
            var router = new TransitRouter(new StairsPathfinder(), elevators);
            router.Rebuild(grid);
            var agents = new AgentSystem(router);
            var agent = new Agent(1, AgentRole.OfficeWorker, home, new Vector2Int(0, 0))
            {
                Visible = true
            };
            agents.AddAgentForTests(agent);
            var goal = new Vector2Int(39, 4);
            var crowded = elevators.Shafts.Single(s => s.X == 0);
            var empty = elevators.Shafts.Single(s => s.X == 36);

            Assert.IsTrue(router.TryShaftWalkPaths(
                new Vector2Int(0, 0), goal, empty, out var toEmpty, out _));
            Assert.IsTrue(WalkStressRules.ElevatorRelatedWalkRefused(WalkBand.Upper, toEmpty));

            for (var id = 1000; id < 1000 + 20; id++)
                Assert.IsTrue(elevators.TryEnqueue(id, crowded.X, 0, ElevatorDirection.Up));

            agent.GoalCell = goal;
            agent.PhaseAfterMove = AgentPhase.Working;
            agent.Cell = new Vector2Int(crowded.X, 0);
            agent.WorldPosition = new Vector2(crowded.X + 0.5f, 0.5f);
            agent.ElevatorEntryFloor = 0;
            agent.ElevatorDestFloor = goal.y;
            agent.ElevatorShaftId = crowded.RoomInstanceId;
            agent.ElevatorQueueSide = 1;
            agent.TripLegs = new List<TransitLeg>
            {
                new TransitLeg
                {
                    Kind = TransitLegKind.Elevator,
                    ElevatorX = crowded.X,
                    EntryFloor = 0,
                    ExitFloor = goal.y
                }
            };
            agent.TripLegIndex = 0;
            Assert.IsTrue(elevators.TryEnqueue(agent.Id, crowded.X, 0, ElevatorDirection.Up));
            elevators.SetPassengerDestination(agent.Id, goal.y);
            agent.Phase = AgentPhase.WaitingAtElevator;
            agent.NextElevatorRescoreTotalMinutes = 0f;
            agent.LastElevatorSwitchTotalMinutes = float.NegativeInfinity;

            Assert.IsFalse(
                agents.TryRescoreElevatorWait(agent, totalMinutes: 100f),
                "Must not switch to a shaft whose entry walk this person refuses.");
            Assert.GreaterOrEqual(
                elevators.GetQueueIndex(crowded, 0, ElevatorDirection.Up, agent.Id),
                0);
            Assert.AreNotEqual(empty.RoomInstanceId, agent.ElevatorShaftId);
        }

        [Test]
        public void Maid_begin_trip_takes_long_walk_without_walk_stress()
        {
            var grid = WideOfficeTowerWithOneShaft(out var elevators);
            var router = new TransitRouter(new StairsPathfinder(), elevators);
            router.Rebuild(grid);
            var agents = new AgentSystem(router);
            var agent = new Agent(1, AgentRole.Maid, null, new Vector2Int(0, 0))
            {
                Phase = AgentPhase.Moving,
                Visible = true,
                Stress = 7f
            };
            agents.AddAgentForTests(agent);

            Assert.IsTrue(router.TryShaftWalkPaths(
                new Vector2Int(0, 0), new Vector2Int(39, 4),
                elevators.Shafts[0], out _, out var fromShaft));
            Assert.AreEqual(40, fromShaft.Count);

            Assert.IsTrue(agents.BeginTripForTests(
                agent, agent.Cell, new Vector2Int(39, 4), AgentPhase.Working, grid));
            Assert.AreEqual(7f, agent.Stress);
            Assert.Greater(agent.TripLegs.Count, 2);

            var exitWalkIndex = -1;
            for (var i = 1; i < agent.TripLegs.Count; i++)
            {
                var leg = agent.TripLegs[i];
                if (leg.Kind != TransitLegKind.Walk)
                    continue;
                if (agent.TripLegs[i - 1].Kind != TransitLegKind.Elevator)
                    continue;
                if (leg.Cells == null || leg.Cells.Count != 40)
                    continue;
                exitWalkIndex = i;
                break;
            }

            Assert.GreaterOrEqual(exitWalkIndex, 0);
            Assert.IsTrue(agents.StartTripLegForTests(agent, exitWalkIndex));
            Assert.AreEqual(7f, agent.Stress);
        }
    }
}
