using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class ParallaxSeasonTreeTests
    {
        [TestCase(Season.Summer, "Art/Parallax/near_trees")]
        [TestCase(Season.Winter, "Art/Parallax/near_trees_winter")]
        [TestCase(Season.Spring, "Art/Parallax/near_trees_spring")]
        [TestCase(Season.Fall, "Art/Parallax/near_trees_fall")]
        public void TreeResourceFor_maps_season_to_resource_key(Season season, string expected)
        {
            Assert.AreEqual(expected, ParallaxBackdrop.TreeResourceFor(season));
        }

        [Test]
        public void TreeResourceFor_keys_are_unique_per_season()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (Season s in System.Enum.GetValues(typeof(Season)))
                Assert.IsTrue(seen.Add(ParallaxBackdrop.TreeResourceFor(s)), s.ToString());
        }

        [Test]
        public void Every_seasonal_tree_plate_exists_in_resources()
        {
            foreach (Season s in System.Enum.GetValues(typeof(Season)))
            {
                var key = ParallaxBackdrop.TreeResourceFor(s);
                var ta = Resources.Load<TextAsset>(key);
                Assert.IsNotNull(ta, key);
                Assert.Greater(ta.bytes.Length, 32, key);
            }
        }

        [Test]
        public void Tree_and_grass_variant_plates_exist_for_summer_winter_grass()
        {
            foreach (var key in ParallaxBackdrop.TreeVariantResources(Season.Summer))
            {
                var ta = Resources.Load<TextAsset>(key);
                Assert.IsNotNull(ta, key);
                Assert.Greater(ta.bytes.Length, 32, key);
            }

            foreach (var key in ParallaxBackdrop.TreeVariantResources(Season.Winter))
            {
                var ta = Resources.Load<TextAsset>(key);
                Assert.IsNotNull(ta, key);
                Assert.Greater(ta.bytes.Length, 32, key);
            }

            foreach (Season s in System.Enum.GetValues(typeof(Season)))
            foreach (var key in ParallaxBackdrop.GrassVariantResources(s))
            {
                var ta = Resources.Load<TextAsset>(key);
                Assert.IsNotNull(ta, key);
                Assert.Greater(ta.bytes.Length, 32, key);
            }

            foreach (var key in ParallaxBackdrop.GrassSnowVariantResources())
            {
                var ta = Resources.Load<TextAsset>(key);
                Assert.IsNotNull(ta, key);
                Assert.Greater(ta.bytes.Length, 32, key);
            }
        }

        [Test]
        public void GrassSnowCover_full_while_snowing_then_tracks_street_recovery()
        {
            Assert.AreEqual(
                1f,
                ParallaxBackdrop.GrassSnowCoverAmount(
                    WeatherKind.Snow, WeatherHangover.None, streetTrafficMultiplier: 0.35f),
                0.001f);
            Assert.AreEqual(
                1f,
                ParallaxBackdrop.GrassSnowCoverAmount(
                    WeatherKind.Blizzard, WeatherHangover.None, streetTrafficMultiplier: 0f),
                0.001f);
            Assert.AreEqual(
                0.5f,
                ParallaxBackdrop.GrassSnowCoverAmount(
                    WeatherKind.Clear,
                    WeatherHangover.BlizzardNextDayHalf,
                    streetTrafficMultiplier: WeatherSystem.HangoverNextDayStreet),
                0.001f);
            Assert.AreEqual(
                0.85f,
                ParallaxBackdrop.GrassSnowCoverAmount(
                    WeatherKind.Clear,
                    WeatherHangover.BlizzardSameDayCleanup,
                    streetTrafficMultiplier: WeatherSystem.HangoverSameDayStreet),
                0.001f);
            Assert.AreEqual(
                0f,
                ParallaxBackdrop.GrassSnowCoverAmount(
                    WeatherKind.Clear, WeatherHangover.None, streetTrafficMultiplier: 1f),
                0.001f);
        }

        [Test]
        public void GrassResourceFor_maps_each_season()
        {
            Assert.AreEqual("Art/Parallax/near_grass", ParallaxBackdrop.GrassResourceFor(Season.Summer));
            Assert.AreEqual("Art/Parallax/near_grass_spring", ParallaxBackdrop.GrassResourceFor(Season.Spring));
            Assert.AreEqual("Art/Parallax/near_grass_fall", ParallaxBackdrop.GrassResourceFor(Season.Fall));
            Assert.AreEqual("Art/Parallax/near_grass_winter", ParallaxBackdrop.GrassResourceFor(Season.Winter));
        }

        [Test]
        public void TreeWindAmplitude_grows_from_clear_to_blizzard()
        {
            Assert.Less(
                ParallaxBackdrop.TreeWindAmplitudeDegrees(WeatherKind.Clear),
                ParallaxBackdrop.TreeWindAmplitudeDegrees(WeatherKind.Rain));
            Assert.Less(
                ParallaxBackdrop.TreeWindAmplitudeDegrees(WeatherKind.Rain),
                ParallaxBackdrop.TreeWindAmplitudeDegrees(WeatherKind.Thunderstorm));
            Assert.Greater(
                ParallaxBackdrop.TreeWindAmplitudeDegrees(WeatherKind.Blizzard),
                ParallaxBackdrop.TreeWindAmplitudeDegrees(WeatherKind.Cloudy));
        }

        [Test]
        public void TreeWindLean_stays_within_amplitude()
        {
            const float amp = 4f;
            for (var t = 0f; t < 20f; t += 0.37f)
            {
                var lean = ParallaxBackdrop.TreeWindLeanDegrees(t, phase: 1.2f, amp);
                Assert.LessOrEqual(Mathf.Abs(lean), amp + 0.001f);
            }
        }

        [Test]
        public void TreeWindShader_loads_from_resources_and_only_applies_offset()
        {
            var shader = Resources.Load<Shader>(ParallaxBackdrop.TreeWindShaderResource);
            Assert.IsNotNull(shader);
            Assert.GreaterOrEqual(shader.FindPropertyIndex("_WindOffset"), 0);
            Assert.Less(shader.FindPropertyIndex("_WindSpeed"), 0);
            Assert.Less(shader.FindPropertyIndex("_WindPhase"), 0);
        }

        [Test]
        public void TreeCanopySwayWeight_keeps_trunk_planted()
        {
            Assert.AreEqual(0f, ParallaxBackdrop.TreeCanopySwayWeight(0f), 0.001f);
            Assert.AreEqual(0f, ParallaxBackdrop.TreeCanopySwayWeight(0.38f), 0.001f);
            Assert.Greater(ParallaxBackdrop.TreeCanopySwayWeight(0.7f), 0.1f);
            Assert.AreEqual(1f, ParallaxBackdrop.TreeCanopySwayWeight(1f), 0.001f);
            Assert.Less(
                ParallaxBackdrop.TreeCanopySwayWeight(0.55f),
                ParallaxBackdrop.TreeCanopySwayWeight(0.9f));
        }

        [Test]
        public void TreeBackgroundIsPlate_keeps_dark_bark_and_keys_white()
        {
            Assert.IsFalse(ParallaxBackdrop.TreeBackgroundIsPlate(new Color(0.12f, 0.08f, 0.05f, 1f)));
            Assert.IsFalse(ParallaxBackdrop.TreeBackgroundIsPlate(new Color(0.02f, 0.02f, 0.02f, 1f)));
            Assert.IsFalse(ParallaxBackdrop.TreeBackgroundIsPlate(new Color(0.35f, 0.22f, 0.10f, 1f)));
            Assert.IsTrue(ParallaxBackdrop.TreeBackgroundIsPlate(new Color(0.95f, 0.95f, 0.95f, 1f)));
            Assert.IsTrue(ParallaxBackdrop.TreeBackgroundIsPlate(new Color(1f, 1f, 1f, 0f)));
        }

        [Test]
        public void GroundSealEmbedY_is_positive()
        {
            // levelHorizon grass strips still embed below Floor G via this constant.
            Assert.Greater(ParallaxBackdrop.GroundSealEmbedY, 0f);
        }

        [Test]
        public void IsResidualPlateWhite_keys_white_keeps_grass_and_soil()
        {
            Assert.IsTrue(ParallaxBackdrop.IsResidualPlateWhite(new Color(1f, 1f, 1f, 1f)));
            Assert.IsTrue(ParallaxBackdrop.IsResidualPlateWhite(new Color(0.96f, 0.95f, 0.94f, 1f)));
            Assert.IsFalse(ParallaxBackdrop.IsResidualPlateWhite(new Color(0.25f, 0.55f, 0.20f, 1f)));
            Assert.IsFalse(ParallaxBackdrop.IsResidualPlateWhite(new Color(0.35f, 0.22f, 0.10f, 1f)));
            Assert.IsFalse(ParallaxBackdrop.IsResidualPlateWhite(new Color(1f, 1f, 1f, 0f)));
        }

        [Test]
        public void UndergroundVoidFill_seal_above_floor_is_positive()
        {
            Assert.Greater(UndergroundVoidFill.SealAboveFloorG, 0f);
        }

        [Test]
        public void WrapOffset_uses_full_period_without_single_step_pop()
        {
            const float period = 100f;
            Assert.AreEqual(10f, ParallaxBackdrop.WrapOffset(10f, period), 0.001f);
            // Crossing +half jumps back by full period (not one tile).
            Assert.AreEqual(-40f, ParallaxBackdrop.WrapOffset(60f, period), 0.001f);
            Assert.AreEqual(40f, ParallaxBackdrop.WrapOffset(-60f, period), 0.001f);
            // Large teleports still land in range.
            var wrapped = ParallaxBackdrop.WrapOffset(250f, period);
            Assert.GreaterOrEqual(wrapped, -period * 0.5f);
            Assert.LessOrEqual(wrapped, period * 0.5f);
        }
    }
}
