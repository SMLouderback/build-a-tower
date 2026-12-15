using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class RoomIssueRulesTests
    {
        [Test]
        public void Unpowered_room_shows_power_and_a_broken_room_does_not()
        {
            var office = Room(Office(), powered: false);
            Assert.AreEqual(RoomIssue.Power, RoomIssueRules.Evaluate(office, 0, 1, 0, 100f));

            office.Condition = 0;
            Assert.AreEqual(RoomIssue.None, RoomIssueRules.Evaluate(office, 0, 1, 0, 100f));
        }

        [Test]
        public void Lobby_without_power_is_not_flagged()
        {
            var lobby = Room(Lobby(), powered: false);
            Assert.IsFalse(RoomIssueRules.LacksPower(lobby));
        }

        [Test]
        public void Upper_hotel_and_condo_show_water_only_when_pressure_is_short()
        {
            var upper = Room(Hotel(LuxuryBand.Upper), powered: true);
            var baseHotel = Room(Hotel(LuxuryBand.Base), powered: true);
            var upperOffice = Room(Office(LuxuryBand.Upper), powered: true);

            Assert.AreEqual(RoomIssue.Water, RoomIssueRules.Evaluate(upper, 1, 3, 0, 40f));
            Assert.AreEqual(RoomIssue.None, RoomIssueRules.Evaluate(upper, 1, 3, 0, 100f));
            Assert.AreEqual(RoomIssue.None, RoomIssueRules.Evaluate(baseHotel, 0, 3, 0, 40f));
            Assert.AreEqual(RoomIssue.None, RoomIssueRules.Evaluate(upperOffice, 0, 3, 0, 40f));
        }

        [Test]
        public void Sick_room_shows_illness()
        {
            var hotel = Room(Hotel(LuxuryBand.Base), powered: true);
            hotel.SetSick(true);
            Assert.AreEqual(RoomIssue.Illness, RoomIssueRules.Evaluate(hotel, 1, 1, 0, 100f));
        }

        [Test]
        public void Empty_overpriced_room_shows_price_and_an_occupied_one_does_not()
        {
            var hotel = Room(Hotel(LuxuryBand.Base), powered: true);
            hotel.PriceTier = PricePricing.TierMax;

            Assert.AreEqual(RoomIssue.Price, RoomIssueRules.Evaluate(hotel, 0, 0, 0, 100f));
            Assert.AreEqual(RoomIssue.None, RoomIssueRules.Evaluate(hotel, 2, 0, 0, 100f));
            hotel.PriceTier = PricePricing.TierLow;
            Assert.AreEqual(RoomIssue.None, RoomIssueRules.Evaluate(hotel, 0, 0, 0, 100f));
        }

        [Test]
        public void Unsold_overpriced_condo_shows_price_until_it_sells()
        {
            var condo = Room(Condo(), powered: true);
            condo.PriceTier = PricePricing.TierHigh;
            Assert.AreEqual(RoomIssue.Price, RoomIssueRules.Evaluate(condo, 0, 1, 0, 100f));

            condo.CondoSold = true;
            Assert.AreEqual(RoomIssue.None, RoomIssueRules.Evaluate(condo, 0, 1, 0, 100f));
        }

        [Test]
        public void Recession_can_price_out_a_tier_that_was_fine_in_a_normal_market()
        {
            var hotel = Room(Hotel(LuxuryBand.Base), powered: true);
            hotel.PriceTier = PricePricing.TierNormal;
            Assert.AreEqual(RoomIssue.None, RoomIssueRules.Evaluate(hotel, 0, 1, 0, 100f));
            Assert.AreEqual(RoomIssue.Price, RoomIssueRules.Evaluate(hotel, 0, 1, -1, 100f));
        }

        static RoomInstance Room(RoomTypeSO type, bool powered)
        {
            var room = new RoomInstance(1, type, Vector2Int.zero, type.size);
            room.Powered = powered;
            return room;
        }

        static RoomTypeSO Hotel(LuxuryBand band)
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "hotel_unit";
            so.category = RoomCategory.Hotel;
            so.luxuryBand = band;
            so.incomeModel = IncomeModel.NightlyRate;
            so.size = new Vector2Int(4, 1);
            return so;
        }

        static RoomTypeSO Office(LuxuryBand band = LuxuryBand.Base)
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "office_unit";
            so.category = RoomCategory.Office;
            so.luxuryBand = band;
            so.incomeModel = IncomeModel.QuarterlyRent;
            so.size = new Vector2Int(4, 1);
            return so;
        }

        static RoomTypeSO Condo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "condo_unit";
            so.category = RoomCategory.Condo;
            so.luxuryBand = LuxuryBand.Upper;
            so.incomeModel = IncomeModel.UpfrontSale;
            so.size = new Vector2Int(4, 1);
            return so;
        }

        static RoomTypeSO Lobby()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "lobby";
            so.category = RoomCategory.Structure;
            so.isLobby = true;
            so.size = new Vector2Int(8, 1);
            return so;
        }
    }
}
