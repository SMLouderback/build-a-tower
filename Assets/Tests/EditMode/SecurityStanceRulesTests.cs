using BuildATower;
using NUnit.Framework;

namespace BuildATower.Tests
{
    public class SecurityStanceRulesTests
    {
        [Test]
        public void Crime_multipliers_are_0_70_1_and_1_40()
        {
            Assert.AreEqual(0.70f, SecurityStanceRules.CrimeMultiplier(SecurityStance.Friendly), 0.0001f);
            Assert.AreEqual(1.00f, SecurityStanceRules.CrimeMultiplier(SecurityStance.Standard), 0.0001f);
            Assert.AreEqual(1.40f, SecurityStanceRules.CrimeMultiplier(SecurityStance.Aggressive), 0.0001f);
        }

        [Test]
        public void Stress_fall_multipliers_are_1_35_1_and_0_65()
        {
            Assert.AreEqual(1.35f, SecurityStanceRules.StressFallMultiplier(SecurityStance.Friendly), 0.0001f);
            Assert.AreEqual(1.00f, SecurityStanceRules.StressFallMultiplier(SecurityStance.Standard), 0.0001f);
            Assert.AreEqual(0.65f, SecurityStanceRules.StressFallMultiplier(SecurityStance.Aggressive), 0.0001f);
        }

        [Test]
        public void Sentences_match_the_operations_copy()
        {
            Assert.AreEqual(
                "Guards suppress less crime. Stress fades faster.",
                SecurityStanceRules.Sentence(SecurityStance.Friendly));
            Assert.AreEqual(
                "Guards work as they do today.",
                SecurityStanceRules.Sentence(SecurityStance.Standard));
            Assert.AreEqual(
                "Guards suppress more crime. Stress lingers.",
                SecurityStanceRules.Sentence(SecurityStance.Aggressive));
        }

        [Test]
        public void Calm_decay_uses_the_stress_fall_multiplier()
        {
            const float start = 40f;
            const float minute = 1f;
            var friendly = AgentSystem.ApplyCalmDecay(start, minute, 1.35f);
            var standard = AgentSystem.ApplyCalmDecay(start, minute, 1.00f);
            var aggressive = AgentSystem.ApplyCalmDecay(start, minute, 0.65f);
            Assert.AreEqual(start - AgentSystem.StressDecayPerSecond * 1.35f, friendly, 0.0001f);
            Assert.AreEqual(start - AgentSystem.StressDecayPerSecond, standard, 0.0001f);
            Assert.AreEqual(start - AgentSystem.StressDecayPerSecond * 0.65f, aggressive, 0.0001f);
            Assert.Greater(aggressive, standard);
            Assert.Less(friendly, standard);
        }
    }
}