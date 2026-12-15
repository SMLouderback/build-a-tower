using System.Collections.Generic;
using System.Linq;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class AgentRoomSpreadTests
    {
        [Test]
        public void SpreadSlotAcrossCells_two_people_take_opposite_ends()
        {
            Assert.AreEqual(0, AgentSystem.SpreadSlotAcrossCells(0, capacity: 2, cells: 9));
            Assert.AreEqual(8, AgentSystem.SpreadSlotAcrossCells(1, capacity: 2, cells: 9));
        }

        [Test]
        public void SpreadSlotAcrossCells_full_office_fills_left_to_right()
        {
            var seen = new HashSet<int>();
            for (var slot = 0; slot < 9; slot++)
            {
                var index = AgentSystem.SpreadSlotAcrossCells(slot, capacity: 9, cells: 9);
                Assert.AreEqual(slot, index);
                Assert.IsTrue(seen.Add(index));
            }
        }

        [Test]
        public void HomeCell_spreads_slots_across_wide_room()
        {
            var type = Office(maxOccupants: 4, width: 9);
            var room = new RoomInstance(1, type, new Vector2Int(10, 3), type.size);

            var c0 = AgentSystem.HomeCell(room, 0);
            var c1 = AgentSystem.HomeCell(room, 1);
            var c2 = AgentSystem.HomeCell(room, 2);
            var c3 = AgentSystem.HomeCell(room, 3);

            // capacity 4 / 9 cells → indices 0, 3, 5, 8
            Assert.AreEqual(new Vector2Int(10, 3), c0);
            Assert.AreEqual(new Vector2Int(13, 3), c1);
            Assert.AreEqual(new Vector2Int(15, 3), c2);
            Assert.AreEqual(new Vector2Int(18, 3), c3);
            Assert.AreNotEqual(c0, c1);
            Assert.AreNotEqual(c1, c2);
            Assert.AreNotEqual(c2, c3);
        }

        [Test]
        public void HomeWorldPosition_applies_deterministic_in_cell_offset()
        {
            var type = Office(maxOccupants: 2, width: 9);
            var room = new RoomInstance(42, type, new Vector2Int(0, 1), type.size);

            var a = AgentSystem.HomeWorldPosition(room, 0);
            var b = AgentSystem.HomeWorldPosition(room, 1);
            var aAgain = AgentSystem.HomeWorldPosition(room, 0);

            Assert.AreEqual(a, aAgain);
            Assert.AreNotEqual(a, b);

            var cell0 = AgentSystem.HomeCell(room, 0);
            Assert.Less(Mathf.Abs(a.x - (cell0.x + 0.5f)), 0.3f);
            Assert.Less(Mathf.Abs(a.y - (cell0.y + 0.5f)), 0.3f);
        }

        [Test]
        public void SyncHomes_office_workers_do_not_clump_on_left_edge()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(Lobby(), 0, 20, 0, out _));
            Assert.IsTrue(grid.TryPlace(Office(maxOccupants: 4, width: 9), new Vector2Int(0, 1), out var office));
            Assert.IsTrue(grid.TryPlace(Stairs(), new Vector2Int(10, 0), out _));
            TestPower.Energize(grid);

            var router = new TransitRouter(new StairsPathfinder(), new ElevatorSystem());
            router.Rebuild(grid);
            var agents = new AgentSystem(router);
            agents.SyncHomes(grid, currentStars: 2, averageCrime: 0f);

            var workers = agents.Agents.Where(a => a.Role == AgentRole.OfficeWorker).ToList();
            Assume.That(workers.Count >= 2, "Need at least two office workers to assert spread.");

            var xs = new HashSet<int>();
            foreach (var w in workers)
                xs.Add(w.Cell.x);

            Assert.Greater(xs.Count, 1, "Multiple workers must not share one x column.");
            Assert.Greater(xs.Max() - xs.Min(), 1, "Workers should span more than adjacent left cells.");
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

        static RoomTypeSO Stairs()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "stairs";
            so.isStairs = true;
            so.allowAboveGround = true;
            so.allowBasement = true;
            so.size = new Vector2Int(2, 2);
            return so;
        }

        static RoomTypeSO Office(int maxOccupants, int width)
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "office";
            so.category = RoomCategory.Office;
            so.luxuryBand = LuxuryBand.Base;
            so.size = new Vector2Int(width, 1);
            so.maxOccupants = maxOccupants;
            so.allowAboveGround = true;
            return so;
        }
    }
}
