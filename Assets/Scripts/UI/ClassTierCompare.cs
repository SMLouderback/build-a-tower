using UnityEngine;

namespace BuildATower
{
    /// <summary>Side-by-side build badge: noise, foot traffic, daily profit.</summary>
    public readonly struct ClassTierCompareBadge
    {
        public readonly string Label;
        public readonly ClassTier Tier;
        public readonly float Noise;
        public readonly float FootTraffic;
        public readonly int DailyProfit;
        public readonly bool UpfrontSale;

        public ClassTierCompareBadge(
            string label,
            ClassTier tier,
            float noise,
            float footTraffic,
            int dailyProfit,
            bool upfrontSale = false)
        {
            Label = label ?? "";
            Tier = tier;
            Noise = noise;
            FootTraffic = footTraffic;
            DailyProfit = dailyProfit;
            UpfrontSale = upfrontSale;
        }

        public static ClassTierCompareBadge From(RoomTypeSO room)
        {
            if (room == null)
                return new ClassTierCompareBadge("", ClassTier.Lower, 0f, 0f, 0);
            var traffic = room.streetVisitWeight * Mathf.Max(1, room.maxOccupants);
            var profit = EconomicBalancingManager.PeriodIncome(
                room,
                PricePricing.TierNormal,
                GameDifficulty.Normal,
                climateSpendMult: 1f,
                pulseMult: 1f,
                floorFit01: 1f);
            var sale = room.incomeModel == IncomeModel.UpfrontSale;
            return new ClassTierCompareBadge(
                room.displayName,
                RoomStateVisuals.TierFor(room.luxuryBand),
                room.noiseOutput,
                traffic,
                profit,
                sale);
        }

        public string NoiseText => $"Noise {Noise:0.00}";
        public string TrafficText => $"Traffic {FootTraffic:0}";
        public string ProfitText =>
            DailyProfit <= 0
                ? "Profit —"
                : UpfrontSale
                    ? $"Sale ${DailyProfit}"
                    : $"Profit ${DailyProfit}/day";
    }
}
