using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class AtriumStackPlacementTests
    {
        [Test]
        public void Base_plus_cap_with_zero_middles_places()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(grid.TryPlace(CapSo(), new Vector2Int(0, 4), out _));
        }

        [Test]
        public void Middle_and_cap_stack_on_matching_base()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(grid.TryPlace(MidSo(), new Vector2Int(0, 4), out _));
            Assert.IsTrue(grid.TryPlace(CapSo(), new Vector2Int(0, 7), out _));
        }

        [Test]
        public void Middle_on_hotel_is_refused()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(PadSo(), new Vector2Int(0, 1), out _));
            Assert.IsFalse(grid.CanPlace(MidSo(), new Vector2Int(0, 2)));
        }

        [Test]
        public void Cap_with_mismatched_x_is_refused()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsFalse(grid.CanPlace(CapSo(), new Vector2Int(1, 4)));
        }

        [Test]
        public void Cap_canopy_blocks_room_stair_elevator_and_scaffold()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(grid.TryPlace(CapSo(), new Vector2Int(0, 4), out _));
            Assert.IsFalse(grid.CanPlace(PadSo(), new Vector2Int(0, 7)));
            Assert.IsFalse(grid.CanPlace(StairsSo(), new Vector2Int(0, 7)));
            Assert.IsFalse(grid.CanPlace(ElevatorSo(), new Vector2Int(0, 7)));
            Assert.IsFalse(grid.CanPlaceScaffold(new Vector2Int(0, 7)));
        }

        [Test]
        public void Hotel_on_base_places_and_later_cap_is_refused()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(AtriumStackRules.BlocksNonCapOnOpenStack(grid, PadSo(), new Vector2Int(0, 4)));
            Assert.IsTrue(grid.TryPlace(PadSo(), new Vector2Int(0, 4), out _));
            Assert.IsFalse(grid.CanPlace(CapSo(), new Vector2Int(0, 4)));
        }

        [Test]
        public void Bulldoze_cap_succeeds_base_waits_for_piece_above()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out var bas));
            Assert.IsTrue(grid.TryPlace(CapSo(), new Vector2Int(0, 4), out _));
            Assert.IsFalse(grid.TryDemolishAt(bas.Origin, out _));
            Assert.IsTrue(grid.TryDemolishAt(new Vector2Int(0, 4), out _));
            Assert.IsTrue(grid.TryDemolishAt(bas.Origin, out _));
        }

        [Test]
        public void Elevator_extended_through_cap_then_one_floor_further_is_refused()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(grid.TryPlace(CapSo(), new Vector2Int(0, 4), out _));
            Assert.IsTrue(grid.TryPlace(ElevatorSo(), new Vector2Int(0, 1), out var shaft));
            Assert.IsTrue(grid.TryExtendElevator(shaft, 1, 6, out _));
            Assert.IsTrue(grid.TryGetRoomAt(new Vector2Int(0, 1), out shaft));
            Assert.IsFalse(grid.CanExtendElevator(shaft, 1, 7));
        }

        [Test]
        public void Second_stair_flight_through_cap_is_refused()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(grid.TryPlace(CapSo(), new Vector2Int(0, 4), out _));
            Assert.IsTrue(grid.TryPlace(StairsSo(), new Vector2Int(0, 5), out _));
            Assert.IsFalse(grid.CanPlace(StairsSo(), new Vector2Int(0, 6)));
        }

        [Test]
        public void Middle_and_cap_place_when_shaft_occupies_support_top()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(grid.TryPlace(ElevatorSo(), new Vector2Int(0, 1), out var shaft));
            Assert.IsTrue(grid.TryExtendElevator(shaft, 1, 3, out _));
            Assert.IsTrue(grid.TryPlace(MidSo(), new Vector2Int(0, 4), out _));
            Assert.IsTrue(grid.TryGetRoomAt(new Vector2Int(0, 1), out shaft));
            Assert.IsTrue(grid.TryExtendElevator(shaft, 1, 6, out _));
            Assert.IsTrue(grid.TryPlace(CapSo(), new Vector2Int(0, 7), out _));
        }

        [Test]
        public void Middle_on_base_does_not_warn_hotel_on_base_still_warns()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsFalse(AtriumStackRules.BlocksNonCapOnOpenStack(grid, MidSo(), new Vector2Int(0, 4)));
            Assert.IsTrue(AtriumStackRules.BlocksNonCapOnOpenStack(grid, PadSo(), new Vector2Int(0, 4)));
            Assert.IsFalse(AtriumStackRules.BlocksNonCapOnOpenStack(grid, StairsSo(), new Vector2Int(0, 2)));
        }

        [Test]
        public void Wide_non_cap_room_warns_when_origin_or_any_footprint_cell_overlaps_base_top()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));

            var wide = WideSo(8);

            // 8-wide non-Cap room whose origin is on the atrium top warns / BlocksNonCapOnOpenStack is true:
            Assert.IsTrue(AtriumStackRules.BlocksNonCapOnOpenStack(grid, wide, new Vector2Int(0, 4)));

            // Origin is off the stack but another footprint cell sits on the Base top:
            Assert.IsTrue(AtriumStackRules.BlocksNonCapOnOpenStack(grid, wide, new Vector2Int(-4, 4)));

            // Completely off the stack does not warn:
            Assert.IsFalse(AtriumStackRules.BlocksNonCapOnOpenStack(grid, wide, new Vector2Int(-8, 4)));
            Assert.IsFalse(AtriumStackRules.BlocksNonCapOnOpenStack(grid, wide, new Vector2Int(8, 4)));

            // Cap on the atrium top does not trigger non-cap warning:
            Assert.IsFalse(AtriumStackRules.BlocksNonCapOnOpenStack(grid, CapSo(), new Vector2Int(0, 4)));
        }

        static TowerGrid GridWithLobby()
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

        static RoomTypeSO PadSo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "hotel_single";
            so.size = Vector2Int.one;
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO WideSo(int width = 8)
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = $"office_{width}x1";
            so.size = new Vector2Int(width, 1);
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO StairsSo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "stairs";
            so.isStairs = true;
            so.size = new Vector2Int(2, 2);
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO ElevatorSo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "elevator_normal";
            so.isElevatorShaft = true;
            so.size = new Vector2Int(1, 2);
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO BaseSo() => Piece("leisure_atrium_base");
        static RoomTypeSO MidSo() => Piece("leisure_atrium_mid");
        static RoomTypeSO CapSo() => Piece("leisure_atrium_cap");

        static RoomTypeSO Piece(string id)
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = id;
            so.isAtrium = true;
            so.size = new Vector2Int(8, 3);
            so.allowAboveGround = true;
            return so;
        }
    }
}
