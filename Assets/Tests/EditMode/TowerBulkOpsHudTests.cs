using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class TowerBulkOpsHudTests
    {
        [TearDown]
        public void TearDown() => GameSession.ResetForTests();

        [Test]
        public void Hud_actions_staff_prices_and_repair_return_summaries()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _));
            Assert.IsTrue(grid.TryPlace(Service(CrimeSystem.FireStationId, 8), new Vector2Int(0, 1), out var fire));
            Assert.IsTrue(grid.TryPlace(Service(AgentSystem.MedicalCenterId, 10), new Vector2Int(8, 1), out var med));
            Assert.IsTrue(grid.TryPlace(TenantRoom(RoomCategory.Office, "office_mid"), new Vector2Int(18, 1), out var office));
            Assert.IsTrue(grid.TryPlace(TenantRoom(RoomCategory.Hotel, "hotel_mid"), new Vector2Int(24, 1), out var hotel));
            Assert.IsTrue(grid.TryPlace(TenantRoom(RoomCategory.Condo, "condo_mid"), new Vector2Int(30, 1), out var condo));

            var staff = TowerBulkOpsHudActions.AutoStaff(grid);
            Assert.AreEqual(2, staff.RoomsAffected);
            Assert.IsTrue(staff.Summary.Contains("Staffed"));

            var officeHigh = TowerBulkOpsHudActions.SetCategoryHigh(grid, RoomCategory.Office);
            Assert.AreEqual(1, officeHigh.RoomsAffected);
            Assert.AreEqual(PricePricing.TierHigh, office.PriceTier);

            var hotelHigh = TowerBulkOpsHudActions.SetCategoryHigh(grid, RoomCategory.Hotel);
            Assert.AreEqual(1, hotelHigh.RoomsAffected);
            Assert.AreEqual(PricePricing.TierHigh, hotel.PriceTier);

            var condoHigh = TowerBulkOpsHudActions.SetCategoryHigh(grid, RoomCategory.Condo);
            Assert.AreEqual(1, condoHigh.RoomsAffected);
            Assert.AreEqual(PricePricing.TierHigh, condo.PriceTier);

            fire.Condition = 0;
            office.Condition = 0;
            var wallet = new FundsWallet(3_000);
            var repair = TowerBulkOpsHudActions.RepairAll(grid, wallet);
            Assert.AreEqual(1, repair.RoomsAffected);
            Assert.AreEqual(2_500, repair.DollarsSpent);
            Assert.IsTrue(repair.Summary.Contains("Repaired"));
            Assert.AreEqual(500, wallet.Balance);
            Assert.AreEqual(1, med.StaffedWorkers);
        }

        [Test]
        public void Extra_dock_height_includes_status_row_when_active()
        {
            Assert.Less(TowerBulkOpsHudLayout.ExtraDockHeight(false), TowerBulkOpsHudLayout.ExtraDockHeight(true));
        }

        static RoomTypeSO Lobby()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "lobby";
            so.isLobby = true;
            so.allowAboveGround = true;
            so.size = Vector2Int.one;
            return so;
        }

        static RoomTypeSO Service(string id, int width)
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = id;
            so.category = RoomCategory.Service;
            so.size = new Vector2Int(width, 1);
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO TenantRoom(RoomCategory category, string id)
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = id;
            so.category = category;
            so.size = new Vector2Int(4, 1);
            so.allowAboveGround = true;
            return so;
        }
    }
}