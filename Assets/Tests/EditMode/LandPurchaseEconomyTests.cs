using BuildATower;
using NUnit.Framework;

namespace BuildATower.Tests
{
    public class LandPurchaseEconomyTests
    {
        [TearDown]
        public void TearDown() => GameSession.ResetForTests();

        [Test]
        public void Nominal_ladder_starts_at_100000_and_rises_50_percent()
        {
            Assert.AreEqual(100000, LandPurchaseEconomy.NominalPrice(0));
            Assert.AreEqual(150000, LandPurchaseEconomy.NominalPrice(1));
            Assert.AreEqual(225000, LandPurchaseEconomy.NominalPrice(2));
            Assert.AreEqual(337500, LandPurchaseEconomy.NominalPrice(3));
        }

        [Test]
        public void Charged_first_price_follows_difficulty()
        {
            Assert.AreEqual(0, LandPurchaseEconomy.ChargedPrice(0, GameDifficulty.Sandbox));
            Assert.AreEqual(75000, LandPurchaseEconomy.ChargedPrice(0, GameDifficulty.Easy));
            Assert.AreEqual(100000, LandPurchaseEconomy.ChargedPrice(0, GameDifficulty.Normal));
            Assert.AreEqual(125000, LandPurchaseEconomy.ChargedPrice(0, GameDifficulty.Hard));
            Assert.AreEqual(150000, LandPurchaseEconomy.ChargedPrice(0, GameDifficulty.Extreme));
        }
    }
}