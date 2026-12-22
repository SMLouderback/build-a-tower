using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class LeisureCatalogTests
    {
        static RoomTypeSO Load(string resourceName) =>
            Resources.Load<RoomTypeSO>("Rooms/" + resourceName);

        [Test]
        public void Leisure_assets_match_spec_footprints_and_stars()
        {
            AssertRoom(Load("LeisureGym"), "leisure_gym", 6, 1, 2, true);
            AssertRoom(Load("LeisureSpa"), "leisure_spa", 6, 1, 5, false);
            AssertRoom(Load("LeisurePool"), "leisure_pool", 8, 2, 3, true);
            AssertRoom(Load("LeisureBowling"), "leisure_bowling", 10, 1, 3, true);
            AssertRoom(Load("LeisureTheater"), "leisure_theater", 8, 2, 4, true);
        }

        static void AssertRoom(RoomTypeSO so, string id, int w, int h, int stars, bool basement)
        {
            Assert.IsNotNull(so, id);
            Assert.AreEqual(id, so.id);
            Assert.AreEqual(new Vector2Int(w, h), so.size);
            Assert.AreEqual(stars, so.requiredStars);
            Assert.AreEqual(BuildFamily.Leisure, so.ResolvedBuildFamily());
            Assert.AreEqual(IncomeModel.TrafficVariable, so.incomeModel);
            Assert.AreEqual(basement, so.allowBasement);
            Assert.IsTrue(so.allowAboveGround);
        }

        [Test]
        public void New_leisure_attractions_match_spec()
        {
            AssertRoom(Load("LeisureCasino"), "leisure_casino", 10, 1, 4, true);
            AssertRoom(Load("LeisureNightclub"), "leisure_nightclub", 8, 1, 3, true);
            AssertRoom(Load("LeisureChapel"), "leisure_chapel", 6, 1, 2, true);

            AssertAtriumPiece(Load("LeisureAtriumBase"), "leisure_atrium_base", "Atrium Base", 200000);
            AssertAtriumPiece(Load("LeisureAtriumMid"), "leisure_atrium_mid", "Atrium Middle", 150000);
            AssertAtriumPiece(Load("LeisureAtriumCap"), "leisure_atrium_cap", "Atrium Cap", 200000);
            Assert.IsNull(Load("LeisureAtrium"));
        }

        static void AssertAtriumPiece(RoomTypeSO so, string id, string display, int cost)
        {
            Assert.IsNotNull(so, id);
            Assert.AreEqual(id, so.id);
            Assert.AreEqual(display, so.displayName);
            Assert.AreEqual(new Vector2Int(8, 3), so.size);
            Assert.AreEqual(3, so.requiredStars);
            Assert.AreEqual(cost, so.buildCost);
            Assert.AreEqual(IncomeModel.None, so.incomeModel);
            Assert.IsTrue(so.isAtrium);
            Assert.AreEqual(0, so.maxOccupants);
            Assert.IsTrue(so.allowAboveGround);
            Assert.IsFalse(so.allowBasement);
            Assert.AreEqual(BuildFamily.Leisure, so.ResolvedBuildFamily());
            Assert.IsFalse(ShopVisitRules.IsTrafficVenue(so));
        }

        [Test]
        public void Leisure_pack_catalog_assets_match_spec_values()
        {
            AssertTrafficRoom(Load("LeisureArcade"), "leisure_arcade", 6, 1, 2, true, 165000, 10, 30, 600, 1320, 0.65f, 1.25f);
            AssertTrafficRoom(Load("LeisureRecRoom"), "leisure_rec_room", 6, 1, 2, true, 140000, 8, 25, 480, 1320, 0.50f, 1.0f);
            AssertTrafficRoom(Load("LeisureObservation"), "leisure_observation", 10, 2, 4, false, 480000, 16, 70, 540, 1380, 0.25f, 1.5f);
            AssertTrafficRoom(Load("LeisureSkyLounge"), "leisure_sky_lounge", 8, 1, 5, false, 520000, 12, 85, 960, 120, 0.35f, 1.35f);
        }

        [Test]
        public void Casino_nightclub_chapel_noise_and_street_weights()
        {
            var casino = Load("LeisureCasino");
            Assert.AreEqual(0.85f, casino.noiseOutput, 0.001f);
            Assert.AreEqual(1.5f, casino.streetVisitWeight, 0.001f);
            var club = Load("LeisureNightclub");
            Assert.AreEqual(0.90f, club.noiseOutput, 0.001f);
            Assert.AreEqual(1.75f, club.streetVisitWeight, 0.001f);
            var chapel = Load("LeisureChapel");
            Assert.AreEqual(0.15f, chapel.noiseOutput, 0.001f);
        }

        [Test]
        public void New_leisure_attractions_dwell_ranges()
        {
            Assert.AreEqual((40, 70), ShopVisitRules.DwellRangeForId("leisure_casino"));
            Assert.AreEqual((50, 90), ShopVisitRules.DwellRangeForId("leisure_nightclub"));
            Assert.AreEqual((20, 40), ShopVisitRules.DwellRangeForId("leisure_chapel"));
        }

        [Test]
        public void BuildFamily_Leisure_is_enum_value_7()
        {
            Assert.AreEqual(7, (int)BuildFamily.Leisure);
        }

        static void AssertTrafficRoom(
            RoomTypeSO so,
            string id,
            int w,
            int h,
            int stars,
            bool basement,
            int cost,
            int maxOccupants,
            int baseIncome,
            int activeStart,
            int activeEnd,
            float noise,
            float streetWeight)
        {
            AssertRoom(so, id, w, h, stars, basement);
            Assert.AreEqual(cost, so.buildCost);
            Assert.AreEqual(maxOccupants, so.maxOccupants);
            Assert.AreEqual(baseIncome, so.baseIncome);
            Assert.IsTrue(so.hasActiveHours);
            Assert.AreEqual(activeStart, so.activeHoursStart);
            Assert.AreEqual(activeEnd, so.activeHoursEnd);
            Assert.AreEqual(noise, so.noiseOutput, 0.001f);
            Assert.AreEqual(streetWeight, so.streetVisitWeight, 0.001f);
            Assert.IsTrue(ShopVisitRules.IsTrafficVenue(so));
        }
    }
}
