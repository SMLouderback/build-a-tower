using System;

namespace BuildATower
{
    /// <summary>Problems drawn as icons on a room so the player can act on them.</summary>
    [Flags]
    public enum RoomIssue
    {
        None = 0,
        Power = 1,
        Water = 2,
        Illness = 4,
        Price = 8
    }

    public static class RoomIssueRules
    {
        public static RoomIssue Evaluate(
            RoomInstance room,
            int occupantCount,
            int stars,
            int climateOffset,
            float waterPressure)
        {
            if (room == null || ReferenceEquals(room.Type, null))
                return RoomIssue.None;

            var issues = RoomIssue.None;
            if (LacksPower(room))
                issues |= RoomIssue.Power;
            if (LacksWater(room, waterPressure))
                issues |= RoomIssue.Water;
            if (room.Sick)
                issues |= RoomIssue.Illness;
            if (PricedOut(room, occupantCount, stars, climateOffset))
                issues |= RoomIssue.Price;
            return issues;
        }

        public static bool LacksPower(RoomInstance room) =>
            room != null
            && !room.IsBroken
            && !room.Powered
            && PowerSystem.Cost(room.Type) > 0;

        /// <summary>Upper hotels and condos are the rooms water pressure actually starves.</summary>
        public static bool LacksWater(RoomInstance room, float waterPressure)
        {
            if (room == null || waterPressure >= 100f)
                return false;
            if (room.Type.luxuryBand != LuxuryBand.Upper)
                return false;
            return room.Type.category is RoomCategory.Hotel or RoomCategory.Condo;
        }

        /// <summary>
        /// Empty priced room whose tier is above what the current stars and climate will support.
        /// A sold condo or a room that still has occupants is not flagged.
        /// </summary>
        public static bool PricedOut(RoomInstance room, int occupantCount, int stars, int climateOffset)
        {
            if (room == null || !PricePricing.IsPricedRoom(room.Type))
                return false;
            if (PricePricing.OverpriceSteps(room.PriceTier, stars, climateOffset) <= 0)
                return false;
            if (room.Type.category == RoomCategory.Condo)
                return !room.CondoSold;
            return occupantCount <= 0;
        }
    }
}
