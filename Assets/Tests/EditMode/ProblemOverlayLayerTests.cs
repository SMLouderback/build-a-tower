using System.Collections.Generic;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class ProblemOverlayLayerTests
    {
        [Test]
        public void Stressed_person_gets_one_plate()
        {
            var layer = new ProblemOverlayLayer(new GameObject("overlay").transform);
            var agent = new Agent(1, AgentRole.OfficeWorker, null, new Vector2Int(2, 1))
            {
                Visible = true,
                Stress = 70f,
                WorldPosition = new Vector2(2.5f, 1.5f),
                Phase = AgentPhase.Moving,
                Path = new List<Vector2Int> { new Vector2Int(2, 1), new Vector2Int(3, 1) },
                GoalCell = new Vector2Int(3, 1)
            };
            layer.SyncPeople(new[] { agent }, default);
            Assert.AreEqual(1, layer.ActivePersonWashCount);
        }

        [Test]
        public void Offscreen_person_skips_the_plate()
        {
            var layer = new ProblemOverlayLayer(new GameObject("overlay").transform);
            var agent = new Agent(1, AgentRole.OfficeWorker, null, new Vector2Int(40, 8))
            {
                Visible = true,
                Stress = 80f,
                WorldPosition = new Vector2(40.5f, 8.5f),
                Phase = AgentPhase.AtHome
            };
            var cull = ViewportCull.FromRect(new Rect(0f, 0f, 8f, 6f));
            layer.SyncPeople(new[] { agent }, cull);
            Assert.AreEqual(0, layer.ActivePersonWashCount);
        }

        [Test]
        public void Problem_room_gets_one_plate_and_price_only_does_not()
        {
            var layer = new ProblemOverlayLayer(new GameObject("overlay").transform);
            var sick = Room(true);
            var priced = Room(false);
            priced.PriceTier = PricePricing.TierMax;
            layer.SyncRooms(new[] { sick, priced }, 100f, 0f, default);
            Assert.AreEqual(1, layer.ActiveRoomWashCount);
        }

        [Test]
        public void Long_wait_landing_gets_one_plate()
        {
            var layer = new ProblemOverlayLayer(new GameObject("overlay").transform);
            var maid = new Agent(3, AgentRole.Maid, null, new Vector2Int(5, 2))
            {
                Visible = true,
                Phase = AgentPhase.WaitingAtElevator,
                ElevatorShaftId = 11,
                ElevatorWaitMinutes = 6f,
                WorldPosition = new Vector2(5.5f, 2.5f)
            };
            layer.SyncPeople(new[] { maid }, default);
            Assert.AreEqual(1, layer.ActivePersonWashCount);
            Assert.AreEqual(1, layer.ActiveLandingWashCount);
        }

        static RoomInstance Room(bool sick)
        {
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = "hotel_room";
            type.category = RoomCategory.Hotel;
            type.size = new Vector2Int(4, 1);
            var room = new RoomInstance(sick ? 1 : 2, type, Vector2Int.zero, type.size)
            {
                Powered = true
            };
            room.SetSick(sick);
            return room;
        }
    }
}