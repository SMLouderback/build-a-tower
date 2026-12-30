using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class WalkStressRulesTests
    {
        [Test]
        public void Bands_match_locked_lengths()
        {
            Assert.AreEqual(16, WalkStressRules.StressStartCells(WalkBand.Upper));
            Assert.AreEqual(28, WalkStressRules.RefuseCells(WalkBand.Upper));
            Assert.AreEqual(20, WalkStressRules.StressStartCells(WalkBand.Mid));
            Assert.AreEqual(32, WalkStressRules.RefuseCells(WalkBand.Mid));
            Assert.AreEqual(24, WalkStressRules.StressStartCells(WalkBand.Lower));
            Assert.AreEqual(36, WalkStressRules.RefuseCells(WalkBand.Lower));
        }

        [Test]
        public void Upper_accepts_27_and_refuses_28()
        {
            Assert.AreEqual(55, WalkStressRules.ExtraStress(WalkBand.Upper, 27));
            Assert.IsFalse(WalkStressRules.ShouldRefuse(WalkBand.Upper, 27));
            Assert.IsTrue(WalkStressRules.ShouldRefuse(WalkBand.Upper, 28));
            Assert.AreEqual(0, WalkStressRules.ExtraStress(WalkBand.Upper, 16));
        }

        [Test]
        public void Staff_are_exempt()
        {
            Assert.IsTrue(WalkStressRules.IsStaffExempt(AgentRole.Maid));
            Assert.IsTrue(WalkStressRules.IsStaffExempt(AgentRole.Handyman));
            Assert.IsTrue(WalkStressRules.IsStaffExempt(AgentRole.Security));
            Assert.IsTrue(WalkStressRules.IsStaffExempt(AgentRole.Doctor));
            Assert.IsFalse(WalkStressRules.IsStaffExempt(AgentRole.OfficeWorker));
            Assert.IsFalse(WalkStressRules.ShouldRefuse(WalkBand.Exempt, 40));
            Assert.AreEqual(0, WalkStressRules.ExtraStress(WalkBand.Exempt, 40));
        }

        [Test]
        public void Street_visitor_is_lower_and_event_visitor_is_mid()
        {
            var street = new Agent(1, AgentRole.StreetVisitor, null, Vector2Int.zero);
            var eventVisitor = new Agent(2, AgentRole.EventVisitor, null, Vector2Int.zero);
            Assert.AreEqual(WalkBand.Lower, WalkStressRules.ResolveBand(street));
            Assert.AreEqual(WalkBand.Mid, WalkStressRules.ResolveBand(eventVisitor));
        }

        [Test]
        public void Stall_signs_match_missing_route()
        {
            WalkStressRules.StallSigns(4, stairsPathExists: false, elevatorPathUsable: false,
                out var elev, out var stairs);
            Assert.IsTrue(elev);
            Assert.IsFalse(stairs);

            WalkStressRules.StallSigns(2, stairsPathExists: false, elevatorPathUsable: true,
                out elev, out stairs);
            Assert.IsFalse(elev);
            Assert.IsTrue(stairs);

            WalkStressRules.StallSigns(2, stairsPathExists: false, elevatorPathUsable: false,
                out elev, out stairs);
            Assert.IsTrue(elev);
            Assert.IsTrue(stairs);
        }
    }
}