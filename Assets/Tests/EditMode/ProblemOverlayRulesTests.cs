using System.Collections.Generic;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class ProblemOverlayRulesTests
    {
        [Test]
        public void Stuck_person_washes_immediately()
        {
            var agent = Walker();
            agent.Phase = AgentPhase.Moving;
            agent.GoalCell = new Vector2Int(4, 1);
            agent.Path = new List<Vector2Int>();
            Assert.IsTrue(ProblemOverlayRules.PersonNeedsWash(agent));
        }

        [Test]
        public void Stress_69_does_not_wash_and_70_washes_while_walking()
        {
            var agent = Walker();
            agent.Stress = 69f;
            Assert.IsFalse(ProblemOverlayRules.PersonNeedsWash(agent));
            agent.Stress = 70f;
            Assert.IsTrue(ProblemOverlayRules.PersonNeedsWash(agent));
        }

        [Test]
        public void Upper_waiter_washes_after_15_game_seconds()
        {
            var agent = LivingWaiter(CondoLuxury.UpperStandardId, LuxuryBand.Upper, AgentRole.CondoResident);
            agent.ElevatorWaitMinutes = 15f / 60f;
            Assert.IsFalse(ProblemOverlayRules.WaiterNeedsWash(agent));
            agent.ElevatorWaitMinutes = 16f / 60f;
            Assert.IsTrue(ProblemOverlayRules.WaiterNeedsWash(agent));
        }

        [Test]
        public void Mid_waiter_washes_after_25_game_seconds()
        {
            var agent = LivingWaiter(CondoLuxury.MidStandardId, LuxuryBand.Mid, AgentRole.CondoResident);
            agent.ElevatorWaitMinutes = 25f / 60f;
            Assert.IsFalse(ProblemOverlayRules.WaiterNeedsWash(agent));
            agent.ElevatorWaitMinutes = 26f / 60f;
            Assert.IsTrue(ProblemOverlayRules.WaiterNeedsWash(agent));
        }

        [Test]
        public void Staff_waiter_washes_after_5_game_minutes()
        {
            var maid = new Agent(2, AgentRole.Maid, null, Vector2Int.zero)
            {
                Phase = AgentPhase.WaitingAtElevator,
                ElevatorShaftId = 9,
                Visible = true
            };
            maid.ElevatorWaitMinutes = 5f;
            Assert.IsFalse(ProblemOverlayRules.WaiterNeedsWash(maid));
            maid.ElevatorWaitMinutes = 5.01f;
            Assert.IsTrue(ProblemOverlayRules.WaiterNeedsWash(maid));
        }

        [Test]
        public void Lower_living_waiter_does_not_wash_from_waiting()
        {
            Assert.IsFalse(TenantClassStress.ElevWaitStress(TenantClass.Lower, waitSeconds: 30f * 60f));

            var agent = LivingWaiter(CondoLuxury.MidStandardId, LuxuryBand.Mid, AgentRole.CondoResident);
            agent.ElevatorWaitMinutes = 25f / 60f;
            Assert.IsFalse(ProblemOverlayRules.WaiterNeedsWash(agent));
        }

        [Test]
        public void Landing_washes_when_one_waiter_has_crossed_their_wait()
        {
            var mid = LivingWaiter(CondoLuxury.MidStandardId, LuxuryBand.Mid, AgentRole.CondoResident);
            mid.ElevatorWaitMinutes = 25f / 60f;
            mid.ElevatorShaftId = 4;
            mid.Cell = new Vector2Int(2, 3);

            var upper = LivingWaiter(CondoLuxury.UpperStandardId, LuxuryBand.Upper, AgentRole.CondoResident);
            upper.ElevatorWaitMinutes = 16f / 60f;
            upper.ElevatorShaftId = 4;
            upper.Cell = new Vector2Int(2, 3);

            Assert.IsFalse(ProblemOverlayRules.LandingNeedsWash(new[] { mid }, 4, 3));
            Assert.IsTrue(ProblemOverlayRules.LandingNeedsWash(new[] { mid, upper }, 4, 3));
        }

        [Test]
        public void Sick_unpowered_dry_failing_and_long_dirty_rooms_wash()
        {
            var sick = Hotel(LuxuryBand.Base);
            sick.SetSick(true);
            Assert.IsTrue(ProblemOverlayRules.RoomNeedsWash(sick, 100f, 0f));

            var dark = Office();
            dark.Powered = false;
            Assert.IsTrue(ProblemOverlayRules.RoomNeedsWash(dark, 100f, 0f));

            var dry = Hotel(LuxuryBand.Upper);
            dry.Powered = true;
            Assert.IsTrue(ProblemOverlayRules.RoomNeedsWash(dry, 40f, 0f));

            var failing = Office();
            failing.Powered = true;
            failing.Condition = 39;
            Assert.IsTrue(ProblemOverlayRules.RoomNeedsWash(failing, 100f, 0f));
            failing.Condition = 0;
            Assert.IsTrue(ProblemOverlayRules.RoomNeedsWash(failing, 100f, 0f));
            failing.Condition = 40;
            Assert.IsFalse(ProblemOverlayRules.RoomNeedsWash(failing, 100f, 0f));
        }

        [Test]
        public void Maid_room_washes_after_48_hours_and_cleaning_clears_it()
        {
            var room = Hotel(LuxuryBand.Base);
            room.Powered = true;
            room.QueueCleanWork(15f, 100f);
            Assert.IsFalse(ProblemOverlayRules.RoomNeedsWash(room, 100f, 100f + 2880f));
            Assert.IsTrue(ProblemOverlayRules.RoomNeedsWash(room, 100f, 100f + 2880.01f));
            room.ApplyCleanWork(15f);
            Assert.IsFalse(ProblemOverlayRules.RoomNeedsWash(room, 100f, 100f + 4000f));
        }

        [Test]
        public void Price_only_room_does_not_wash()
        {
            var hotel = Hotel(LuxuryBand.Base);
            hotel.Powered = true;
            hotel.PriceTier = PricePricing.TierMax;
            Assert.IsFalse(ProblemOverlayRules.RoomNeedsWash(hotel, 100f, 0f));
        }

        static Agent Walker()
        {
            return new Agent(1, AgentRole.OfficeWorker, null, Vector2Int.zero)
            {
                Phase = AgentPhase.Moving,
                Visible = true,
                Path = new List<Vector2Int> { Vector2Int.zero, new Vector2Int(1, 0) },
                PathIndex = 0,
                GoalCell = new Vector2Int(1, 0)
            };
        }

        static Agent LivingWaiter(string typeId, LuxuryBand band, AgentRole role)
        {
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = typeId;
            type.category = RoomCategory.Condo;
            type.luxuryBand = band;
            type.size = Vector2Int.one;
            var home = new RoomInstance(1, type, Vector2Int.zero, Vector2Int.one);
            return new Agent(1, role, home, Vector2Int.zero)
            {
                Phase = AgentPhase.WaitingAtElevator,
                ElevatorShaftId = 4,
                Visible = true
            };
        }

        static RoomInstance Hotel(LuxuryBand band)
        {
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = "hotel_room";
            type.category = RoomCategory.Hotel;
            type.luxuryBand = band;
            type.size = new Vector2Int(4, 1);
            var room = new RoomInstance(1, type, Vector2Int.zero, type.size) { Powered = true };
            return room;
        }

        static RoomInstance Office()
        {
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = "office_unit";
            type.category = RoomCategory.Office;
            type.size = new Vector2Int(4, 1);
            return new RoomInstance(2, type, Vector2Int.zero, type.size);
        }
    }
}