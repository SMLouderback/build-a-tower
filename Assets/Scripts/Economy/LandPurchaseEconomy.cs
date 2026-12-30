using System;

namespace BuildATower
{
    public static class LandPurchaseEconomy
    {
        public const int BaseNominalPrice = 100000;

        public static int NominalPrice(int purchaseCount)
        {
            if (purchaseCount < 0) purchaseCount = 0;
            var price = (double)BaseNominalPrice;
            for (var i = 0; i < purchaseCount; i++)
                price *= 1.5d;
            return (int)Math.Round(price, MidpointRounding.AwayFromZero);
        }

        public static int ChargedPrice(int purchaseCount, GameDifficulty? difficulty = null) =>
            DifficultyProfile.EffectiveBuildCost(NominalPrice(purchaseCount), difficulty);
    }
}