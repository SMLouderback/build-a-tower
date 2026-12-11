using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class ClassTierVisualTests
    {
        [Test]
        public void Lower_office_is_warmer_than_upper()
        {
            var white = Color.white;
            var lower = RoomStateVisuals.Apply(white, ClassTier.Lower, 0.2f);
            var upper = RoomStateVisuals.Apply(white, ClassTier.Upper, 0.2f);
            Assert.Greater(lower.r, lower.b);
            Assert.Greater(upper.b, lower.b);
        }

        [Test]
        public void Luxury_bands_map_to_class_tiers()
        {
            Assert.AreEqual(ClassTier.Lower, RoomStateVisuals.TierFor(LuxuryBand.Base));
            Assert.AreEqual(ClassTier.Mid, RoomStateVisuals.TierFor(LuxuryBand.Mid));
            Assert.AreEqual(ClassTier.Upper, RoomStateVisuals.TierFor(LuxuryBand.Upper));
        }

        [Test]
        public void Compare_badge_reads_noise_traffic_and_profit()
        {
            var room = ScriptableObject.CreateInstance<RoomTypeSO>();
            room.displayName = "Micro Office";
            room.id = "office_micro";
            room.category = RoomCategory.Office;
            room.luxuryBand = LuxuryBand.Base;
            room.noiseOutput = 0.4f;
            room.streetVisitWeight = 1.5f;
            room.maxOccupants = 4;
            room.baseIncome = 80;
            var badge = ClassTierCompareBadge.From(room);
            Assert.AreEqual(ClassTier.Lower, badge.Tier);
            Assert.AreEqual(0.4f, badge.Noise, 0.001f);
            Assert.AreEqual(6f, badge.FootTraffic, 0.001f);
            // office_micro 1×1 tier 1 mid: 120 * 0.70 = 84. Catalog badge uses the balancer, not YAML baseIncome.
            Assert.AreEqual(84, badge.DailyProfit);
            Assert.AreEqual("Noise 0.40", badge.NoiseText);
            Object.DestroyImmediate(room);
        }

        [Test]
        public void Express_car_reads_clearer_than_local_under_the_same_wait()
        {
            var express = ElevatorTrafficAnimator.LensScore(ElevatorShaftKind.Express, 4f);
            var local = ElevatorTrafficAnimator.LensScore(ElevatorShaftKind.Normal, 4f);
            Assert.Less(express, local);
            Assert.Less(
                ElevatorTrafficAnimator.TravelMinutes(ElevatorShaftKind.Express),
                ElevatorTrafficAnimator.TravelMinutes(ElevatorShaftKind.Normal));
            var clear = ElevatorTrafficAnimator.LensTint(ElevatorShaftKind.Express, 0f, true);
            var jammed = ElevatorTrafficAnimator.LensTint(ElevatorShaftKind.Normal, 4f, true);
            Assert.Greater(clear.g, jammed.g);
        }
    }
}
