using BuildATower;
using NUnit.Framework;

namespace BuildATower.Tests
{
    public class OperationsHudTests
    {
        [Test]
        public void Labels_and_button_height_match_the_spec()
        {
            Assert.AreEqual("▶ Operations", OperationsHud.ClosedLabel);
            Assert.AreEqual("▼ Operations", OperationsHud.OpenLabel);
            Assert.GreaterOrEqual(OperationsHud.MinButtonHeight, 36f);
            Assert.AreEqual(
                SecurityStanceRules.Sentence(SecurityStance.Friendly),
                OperationsHud.Sentence(SecurityStance.Friendly));
        }
    }
}