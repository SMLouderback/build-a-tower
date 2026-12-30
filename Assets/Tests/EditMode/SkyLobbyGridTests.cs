using System.Linq;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class SkyLobbyGridTests
    {
        RoomTypeSO Lobby()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "lobby";
            so.isLobby = true;
            so.allowAboveGround = true;
            so.size = Vector2Int.one;
            return so;
        }

        RoomTypeSO SkyLobby()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "sky_lobby";
            so.isSkyLobby = true;
            so.allowAboveGround = true;
            so.size = Vector2Int.one;
            return so;
        }

        static void PlaceGroundLobby(TowerGrid grid) =>
            grid.TryPlaceLobby(new SkyLobbyGridTests().Lobby(), 0, 10, TowerGrid.LobbyFloor, out _);

        static void BuildSupportBand(TowerGrid grid, int minX, int maxX, int topFloorInclusive)
        {
            for (var y = 1; y <= topFloorInclusive; y++)
            for (var x = minX; x <= maxX; x++)
                Assert.IsTrue(grid.TryPlaceScaffold(new Vector2Int(x, y), out _));
        }

        static TowerGrid CapToppingAtFloor15()
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(new SkyLobbyGridTests().Lobby(), 0, 20, TowerGrid.LobbyFloor, out _);
            BuildSupportBand(grid, 0, 7, 9);
            var tests = new SkyLobbyGridTests();
            Assert.IsTrue(grid.TryPlace(tests.AtriumBase(), new Vector2Int(0, 10), out _));
            Assert.IsTrue(grid.TryPlace(tests.AtriumCap(), new Vector2Int(0, 13), out _));
            return grid;
        }

        RoomTypeSO AtriumBase()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "leisure_atrium_base";
            so.isAtrium = true;
            so.allowAboveGround = true;
            so.size = new Vector2Int(8, 3);
            return so;
        }

        RoomTypeSO AtriumCap()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "leisure_atrium_cap";
            so.isAtrium = true;
            so.allowAboveGround = true;
            so.size = new Vector2Int(8, 3);
            return so;
        }

        [Test]
        public void CanPlaceSkyLobby_rejects_floor_14()
        {
            var grid = new TowerGrid();
            PlaceGroundLobby(grid);
            BuildSupportBand(grid, 0, 5, 14);
            Assert.IsFalse(grid.CanPlaceSkyLobby(0, 5, 14));
        }

        [Test]
        public void CanPlaceSkyLobby_accepts_floor_15_when_spaced()
        {
            var grid = new TowerGrid();
            PlaceGroundLobby(grid);
            BuildSupportBand(grid, 0, 5, 14);
            Assert.IsTrue(grid.CanPlaceSkyLobby(0, 5, 15));
        }

        [Test]
        public void CanPlaceSkyLobby_rejects_second_within_14_floors()
        {
            var grid = new TowerGrid();
            PlaceGroundLobby(grid);
            BuildSupportBand(grid, 0, 5, 44);
            Assert.IsTrue(grid.TryPlaceSkyLobby(SkyLobby(), 0, 5, 15, out _));
            Assert.IsFalse(grid.CanPlaceSkyLobby(0, 5, 29));
            Assert.IsTrue(grid.CanPlaceSkyLobby(0, 5, 30));
        }

        [Test]
        public void GetLobbyFloors_includes_ground_and_sky()
        {
            var grid = new TowerGrid();
            PlaceGroundLobby(grid);
            BuildSupportBand(grid, 0, 5, 44);
            Assert.IsTrue(grid.TryPlaceSkyLobby(SkyLobby(), 0, 5, 30, out _));
            CollectionAssert.AreEquivalent(new[] { 0, 30 }, grid.GetLobbyFloors());
        }

        [Test]
        public void IsTransferLobbyFloor_matches_ground_and_sky()
        {
            var grid = new TowerGrid();
            PlaceGroundLobby(grid);
            BuildSupportBand(grid, 0, 5, 44);
            Assert.IsTrue(grid.IsTransferLobbyFloor(0));
            Assert.IsFalse(grid.IsTransferLobbyFloor(30));
            Assert.IsTrue(grid.TryPlaceSkyLobby(SkyLobby(), 0, 5, 30, out _));
            Assert.IsTrue(grid.IsTransferLobbyFloor(30));
        }

        [Test]
        public void TryExtendSkyLobby_widens_span()
        {
            var grid = new TowerGrid();
            PlaceGroundLobby(grid);
            BuildSupportBand(grid, 0, 8, 44);
            Assert.IsTrue(grid.TryPlaceSkyLobby(SkyLobby(), 2, 5, 30, out var placed));
            Assert.AreEqual(new Vector2Int(2, 30), placed.Origin);
            Assert.IsTrue(grid.TryExtendSkyLobby(SkyLobby(), 30, 1, 7, out var extended, out var added));
            Assert.AreEqual(3, added);
            Assert.AreEqual(7, extended.Size.x);
        }

        [Test]
        public void CanExtendSkyLobby_allows_scaffolding_like_place()
        {
            var grid = new TowerGrid();
            PlaceGroundLobby(grid);
            BuildSupportBand(grid, 0, 8, 29);
            Assert.IsTrue(grid.TryPlaceSkyLobby(SkyLobby(), 2, 5, 30, out _));
            Assert.IsTrue(grid.TryPlaceScaffold(new Vector2Int(6, 30), out _));
            Assert.IsTrue(grid.TryPlaceScaffold(new Vector2Int(7, 30), out _));
            Assert.IsTrue(grid.CanExtendSkyLobby(30, 2, 7));
        }

        [Test]
        public void TryExtendSkyLobby_clears_scaffolding_on_new_span()
        {
            var grid = new TowerGrid();
            PlaceGroundLobby(grid);
            BuildSupportBand(grid, 0, 8, 29);
            Assert.IsTrue(grid.TryPlaceSkyLobby(SkyLobby(), 2, 5, 30, out _));
            Assert.IsTrue(grid.TryPlaceScaffold(new Vector2Int(6, 30), out var stud));
            Assert.IsTrue(grid.TryExtendSkyLobby(SkyLobby(), 30, 2, 7, out var extended, out var added));
            Assert.AreEqual(2, added);
            Assert.AreEqual(6, extended.Size.x);
            Assert.IsFalse(grid.Rooms.Contains(stud));
            Assert.IsTrue(grid.TryGetRoomAt(new Vector2Int(6, 30), out var at6));
            Assert.IsTrue(at6.Type != null && at6.Type.isSkyLobby);
        }

        [Test]
        public void CanPlaceSkyLobby_rejects_over_cap_canopy()
        {
            var grid = CapToppingAtFloor15();
            Assert.IsFalse(grid.CanPlaceSkyLobby(0, 5, 16));
        }

        [Test]
        public void CanExtendSkyLobby_rejects_over_cap_canopy()
        {
            var grid = CapToppingAtFloor15();
            for (var y = 1; y <= 15; y++)
            for (var x = 8; x <= 12; x++)
            {
                if (grid.TryGetRoomAt(new Vector2Int(x, y), out _)) continue;
                Assert.IsTrue(grid.TryPlaceScaffold(new Vector2Int(x, y), out _), $"scaffold {x},{y}");
            }

            Assert.IsTrue(grid.TryPlaceSkyLobby(SkyLobby(), 8, 12, 16, out _));
            Assert.IsFalse(grid.CanExtendSkyLobby(16, 0, 12));
        }

        [Test]
        public void CanExtendSkyLobby_still_rejects_real_rooms()
        {
            var grid = new TowerGrid();
            PlaceGroundLobby(grid);
            BuildSupportBand(grid, 0, 8, 29);
            Assert.IsTrue(grid.TryPlaceSkyLobby(SkyLobby(), 2, 5, 30, out _));

            var office = ScriptableObject.CreateInstance<RoomTypeSO>();
            office.id = "office";
            office.allowAboveGround = true;
            office.size = Vector2Int.one;
            Assert.IsTrue(grid.TryPlace(office, new Vector2Int(6, 30), out _, out _));
            Assert.IsFalse(grid.CanExtendSkyLobby(30, 2, 7));
        }
    }
}
