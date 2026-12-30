using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class AtriumTransitTests
    {
        // Layout: lobby G (0). Atrium 8x3 at (0,1) -> x 0..7, y 1..3.
        // Stairs A (8,3) covers y 3..4; stairs B (10,4) covers y 4..5; floor 4 bridges them.
        static TowerGrid BuildGrid()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(LobbySo(), 0, 40, 0, out _));
            for (var y = 1; y <= 2; y++)
            for (var x = 8; x <= 11; x++)
                Assert.IsTrue(grid.TryPlace(PadSo(), new Vector2Int(x, y), out _), $"pad {x},{y}");
            Assert.IsTrue(grid.TryPlace(PadSo(), new Vector2Int(10, 3), out _), "pad 10,3");
            Assert.IsTrue(grid.TryPlace(PadSo(), new Vector2Int(11, 3), out _), "pad 11,3");
            Assert.IsTrue(grid.TryPlace(AtriumSo(), new Vector2Int(0, 1), out _), "atrium");
            Assert.IsTrue(grid.TryPlace(StairsSo(), new Vector2Int(8, 3), out _), "stairs A");
            Assert.IsTrue(grid.TryPlace(StairsSo(), new Vector2Int(10, 4), out _), "stairs B");
            return grid;
        }

        static TowerGrid TallAtriumGrid()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(LobbySo(), 0, 40, 0, out _));
            Assert.IsTrue(grid.TryPlace(AtriumSo(), new Vector2Int(0, 1), out _), "base");
            Assert.IsTrue(grid.TryPlace(AtriumMidSo(), new Vector2Int(0, 4), out _), "mid");
            return grid;
        }

        static void Climb(Agent agent, TowerGrid grid, int fromY, int toY, int x)
        {
            var step = toY > fromY ? 1 : -1;
            for (var y = fromY; y != toY; y += step)
            {
                Assert.IsTrue(AgentSystem.TryApplyStairStep(
                    agent, grid, new Vector2Int(x, y), new Vector2Int(x, y + step), out _));
            }
        }

        [Test]
        public void Path_atrium_bottom_to_top_without_external_stairs()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(LobbySo(), 0, 40, 0, out _));
            Assert.IsTrue(grid.TryPlace(AtriumSo(), new Vector2Int(0, 1), out _));

            var pf = new StairsPathfinder();
            pf.Rebuild(grid);

            Assert.IsTrue(pf.TryFindPath(new Vector2Int(3, 1), new Vector2Int(3, 3), out var path));
            Assert.AreEqual(3, path.Count);
            Assert.AreEqual(new Vector2Int(3, 2), path[1]);
        }

        [Test]
        public void Atrium_does_not_link_to_non_atrium_cells_vertically()
        {
            var grid = BuildGrid();
            var pf = new StairsPathfinder();
            pf.Rebuild(grid);

            // Pads at x=9 are not stairs/atrium: no direct vertical edge. The only route
            // between them detours through the atrium shaft (x<=7).
            Assert.IsTrue(pf.TryFindPath(new Vector2Int(9, 1), new Vector2Int(9, 2), -1, out var path));
            Assert.Greater(path.Count, 2);
            Assert.IsTrue(pf.IsAtriumCell(path[path.Count / 2]) || path.Exists(c => pf.IsAtriumCell(c)));
        }

        [Test]
        public void Atrium_floors_are_not_lobby_floors()
        {
            var grid = BuildGrid();

            // Lobby floors drive sky-lobby spacing and Express stops; atrium is neither.
            CollectionAssert.AreEqual(new[] { 0 }, grid.GetLobbyFloors());
            Assert.IsTrue(grid.IsLobbyFloor(0));
            Assert.IsFalse(grid.IsLobbyFloor(2));
            Assert.IsFalse(grid.IsTransferLobbyFloor(2));
        }

        [Test]
        public void Atrium_does_not_block_sky_lobby_spacing()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(LobbySo(), 0, 10, 0, out _));
            Assert.IsTrue(grid.TryPlace(AtriumSo(), new Vector2Int(0, 1), out _));
            for (var y = 4; y <= 14; y++)
            for (var x = 0; x <= 5; x++)
                Assert.IsTrue(grid.TryPlaceScaffold(new Vector2Int(x, y), out _), $"scaffold {x},{y}");

            // Atrium tops out at floor 3; floor 15 is 12 away but only the ground lobby counts.
            Assert.IsTrue(grid.CanPlaceSkyLobby(0, 5, 15));
        }

        [Test]
        public void Four_atrium_floors_add_6_25_stress()
        {
            var grid = TallAtriumGrid();
            var agent = new Agent(1, AgentRole.OfficeWorker, null, Vector2Int.zero);
            agent.Stress = 0f;
            Climb(agent, grid, 1, 5, 3);
            Assert.AreEqual(4, agent.StairsFloorsCrossedThisLeg);
            Assert.AreEqual(ElevatorRouting.AtriumOverCapStressPerFloor, agent.Stress);
        }

        [Test]
        public void Four_stair_floors_still_add_25_stress()
        {
            var grid = BuildGrid();
            var agent = new Agent(1, AgentRole.OfficeWorker, null, Vector2Int.zero);
            agent.Stress = 0f;
            agent.StairsFloorsCrossedThisLeg = 3;
            Assert.IsTrue(AgentSystem.TryApplyStairStep(
                agent, grid, new Vector2Int(8, 3), new Vector2Int(8, 4), out _));
            Assert.AreEqual(ElevatorRouting.StairsOverCapStressPerFloor, agent.Stress);
        }

        [Test]
        public void Mixed_fourth_step_uses_atrium_rate()
        {
            var grid = BuildGrid();
            var agent = new Agent(1, AgentRole.OfficeWorker, null, Vector2Int.zero);
            agent.Stress = 0f;
            agent.StairsFloorsCrossedThisLeg = 3;
            Assert.IsTrue(AgentSystem.TryApplyStairStep(
                agent, grid, new Vector2Int(3, 1), new Vector2Int(3, 2), out _));
            Assert.AreEqual(ElevatorRouting.AtriumOverCapStressPerFloor, agent.Stress);
        }

        [Test]
        public void Lobby_resets_chain_atrium_floor_does_not()
        {
            var grid = BuildGrid();
            var agent = new Agent(1, AgentRole.OfficeWorker, null, Vector2Int.zero);
            agent.StairsFloorsCrossedThisLeg = 3;
            Assert.IsTrue(AgentSystem.TryApplyStairStep(
                agent, grid, new Vector2Int(3, 2), new Vector2Int(3, 3), out _));
            Assert.AreEqual(4, agent.StairsFloorsCrossedThisLeg);

            agent.StairsFloorsCrossedThisLeg = 3;
            Assert.IsTrue(AgentSystem.TryApplyStairStep(
                agent, grid, new Vector2Int(8, 1), new Vector2Int(8, 0), out _));
            Assert.AreEqual(0, agent.StairsFloorsCrossedThisLeg);
        }

        [Test]
        public void Atrium_step_in_elevator_column_uses_atrium_rate()
        {
            var grid = TallAtriumGrid();
            Assert.IsTrue(grid.TryPlace(ElevatorSo(), new Vector2Int(0, 1), out var shaft));
            Assert.IsTrue(grid.TryExtendElevator(shaft, 1, 5, out _));
            var agent = new Agent(1, AgentRole.OfficeWorker, null, Vector2Int.zero);
            agent.Stress = 0f;
            Climb(agent, grid, 1, 5, 0);
            Assert.AreEqual(4, agent.StairsFloorsCrossedThisLeg);
            Assert.AreEqual(ElevatorRouting.AtriumOverCapStressPerFloor, agent.Stress);
        }

        [Test]
        public void Transfer_floors_omit_atrium()
        {
            var grid = BuildGrid();
            CollectionAssert.AreEqual(new[] { 0 }, grid.GetTransferFloors());
            CollectionAssert.AreEqual(new[] { 0 }, TransferFloorProvider.GetSortedTransferFloors(grid));
            Assert.IsFalse(grid.IsTransferLobbyFloor(2));
            Assert.IsTrue(grid.IsAtriumFloor(2));
        }

        [Test]
        public void Stair_span_through_atrium_is_unsplit()
        {
            var grid = BuildGrid();
            var transfers = TransferFloorProvider.GetSortedTransferFloors(grid);
            Assert.AreEqual(4, StairSpanMath.MaxSegmentSpan(1, 5, transfers));
        }

        [Test]
        public void Router_does_not_split_atrium_for_stressed_agent()
        {
            var grid = BuildGrid();
            var router = new TransitRouter(new StairsPathfinder(), new ElevatorSystem());
            router.Rebuild(grid);

            // Raw |dy| = 4 is over the comfort band. Atrium floors no longer reset the
            // chain, so a stressed agent cannot take this as a stairs-only trip.
            Assert.IsFalse(router.TryPlanTrip(
                new Vector2Int(7, 1),
                new Vector2Int(10, 5),
                agentStress: 100f,
                agentRole: AgentRole.OfficeWorker,
                out _));
        }

        static RoomTypeSO LobbySo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "lobby";
            so.isLobby = true;
            so.allowAboveGround = true;
            so.size = Vector2Int.one;
            return so;
        }

        static RoomTypeSO PadSo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "pad";
            so.category = RoomCategory.Office;
            so.size = Vector2Int.one;
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO StairsSo()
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

        static RoomTypeSO AtriumSo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "leisure_atrium_base";
            so.category = RoomCategory.Commercial;
            so.buildFamily = BuildFamily.Leisure;
            so.size = new Vector2Int(8, 3);
            so.allowAboveGround = true;
            so.isAtrium = true;
            return so;
        }

        static RoomTypeSO AtriumMidSo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "leisure_atrium_mid";
            so.category = RoomCategory.Commercial;
            so.buildFamily = BuildFamily.Leisure;
            so.size = new Vector2Int(8, 3);
            so.allowAboveGround = true;
            so.isAtrium = true;
            return so;
        }

        static RoomTypeSO ElevatorSo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "elevator_normal";
            so.isElevatorShaft = true;
            so.size = new Vector2Int(1, 2);
            so.allowAboveGround = true;
            so.allowBasement = true;
            return so;
        }
    }
}
