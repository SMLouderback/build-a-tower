using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class PrestigeLeisureMarketingTests
    {
        [Test]
        public void No_prestige_venue_returns_neutral_marketing_values()
        {
            var grid = BuildGrid();

            Assert.IsFalse(PrestigeLeisureMarketing.HasPrestigeVenue(grid));
            Assert.AreEqual(0f, PrestigeLeisureMarketing.HotelFillBonusFor(grid));
            Assert.AreEqual(0f, PrestigeLeisureMarketing.CondoDemandBonusFor(grid));
            Assert.AreEqual(1f, PrestigeLeisureMarketing.StreetSpawnMultiplierFor(grid));
        }

        [Test]
        public void Observation_deck_returns_marketing_values()
        {
            var grid = BuildGrid();
            Assert.IsTrue(grid.TryPlace(PrestigeVenueSo("leisure_observation"), new Vector2Int(0, 1), out _));

            Assert.IsTrue(PrestigeLeisureMarketing.HasPrestigeVenue(grid));
            Assert.AreEqual(0.03f, PrestigeLeisureMarketing.HotelFillBonusFor(grid));
            Assert.AreEqual(0.03f, PrestigeLeisureMarketing.CondoDemandBonusFor(grid));
            Assert.AreEqual(1.08f, PrestigeLeisureMarketing.StreetSpawnMultiplierFor(grid));
        }

        [Test]
        public void Sky_lounge_returns_marketing_values()
        {
            var grid = BuildGrid();
            Assert.IsTrue(grid.TryPlace(PrestigeVenueSo("leisure_sky_lounge"), new Vector2Int(0, 1), out _));

            Assert.IsTrue(PrestigeLeisureMarketing.HasPrestigeVenue(grid));
            Assert.AreEqual(0.03f, PrestigeLeisureMarketing.HotelFillBonusFor(grid));
            Assert.AreEqual(0.03f, PrestigeLeisureMarketing.CondoDemandBonusFor(grid));
            Assert.AreEqual(1.08f, PrestigeLeisureMarketing.StreetSpawnMultiplierFor(grid));
        }

        [Test]
        public void Multiple_prestige_venues_do_not_stack_marketing_values()
        {
            var grid = BuildGrid();
            Assert.IsTrue(grid.TryPlace(PrestigeVenueSo("leisure_observation"), new Vector2Int(0, 1), out _));
            Assert.IsTrue(grid.TryPlace(PrestigeVenueSo("leisure_sky_lounge"), new Vector2Int(8, 1), out _));

            Assert.IsTrue(PrestigeLeisureMarketing.HasPrestigeVenue(grid));
            Assert.AreEqual(0.03f, PrestigeLeisureMarketing.HotelFillBonusFor(grid));
            Assert.AreEqual(0.03f, PrestigeLeisureMarketing.CondoDemandBonusFor(grid));
            Assert.AreEqual(1.08f, PrestigeLeisureMarketing.StreetSpawnMultiplierFor(grid));
        }

        [Test]
        public void Broken_prestige_venue_returns_neutral_marketing_values()
        {
            var grid = BuildGrid();
            Assert.IsTrue(grid.TryPlace(PrestigeVenueSo("leisure_observation"), new Vector2Int(0, 1), out var venue));
            venue.Condition = 0;

            Assert.IsFalse(PrestigeLeisureMarketing.HasPrestigeVenue(grid));
            Assert.AreEqual(0f, PrestigeLeisureMarketing.HotelFillBonusFor(grid));
            Assert.AreEqual(0f, PrestigeLeisureMarketing.CondoDemandBonusFor(grid));
            Assert.AreEqual(1f, PrestigeLeisureMarketing.StreetSpawnMultiplierFor(grid));
        }

        static TowerGrid BuildGrid()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(LobbySo(), 0, 40, 0, out _));
            return grid;
        }

        static RoomTypeSO LobbySo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "lobby";
            so.isLobby = true;
            so.allowAboveGround = true;
            so.size = Vector2Int.one;
            return so;
        }

        static RoomTypeSO PrestigeVenueSo(string id)
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = id;
            so.category = RoomCategory.Commercial;
            so.buildFamily = BuildFamily.Leisure;
            so.size = new Vector2Int(6, 1);
            so.allowAboveGround = true;
            return so;
        }
    }
}
