using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class PowerUserAndHardeningTests
    {
        [TearDown]
        public void TearDown() => GameSession.ResetForTests();

        [Test]
        public void Tower_balance_matches_system_aliases()
        {
            Assert.AreEqual(TowerBalance.OccupiedPaybackDays, VpsfCatalog.OccupiedPaybackDays, 0.0001f);
            Assert.AreEqual(TowerBalance.BuildCostPerIncomeCell, VpsfCatalog.BuildCostPerIncomeCell, 0.0001f);
            Assert.AreEqual(TowerBalance.CondoSaleToRent, VpsfCatalog.CondoSaleToRent, 0.0001f);
            Assert.AreEqual(TowerBalance.FireDecayCapPerMinute, CrimeSystem.FireDecayCapPerMinute, 0.0001f);
            Assert.AreEqual(TowerBalance.MedicalBaselinePerMinute, HealthSystem.MedicalBaselinePerMinute, 0.0001f);
            Assert.AreEqual(TowerBalance.MedicalStaffScaleCap, HealthSystem.MedicalStaffScaleCap, 0.0001f);
            Assert.AreEqual(TowerBalance.DaycareCondoDemandBonus, DaycareMarketing.CondoDemandBonus, 0.0001f);
            Assert.AreEqual(TowerBalance.MailPerWorker, BuildingLogistics.MailPerWorker);
        }

        [Test]
        public void Bulk_ops_auto_staffs_sets_prices_and_repairs_within_budget()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _));
            Assert.IsTrue(grid.TryPlace(Service(CrimeSystem.FireStationId, 8), new Vector2Int(0, 1), out var fire));
            Assert.IsTrue(grid.TryPlace(Service(AgentSystem.MedicalCenterId, 10), new Vector2Int(8, 1), out var med));
            Assert.IsTrue(grid.TryPlace(Office(), new Vector2Int(18, 1), out var office));

            Assert.AreEqual(2, TowerBulkOps.AutoStaffServices(grid));
            Assert.AreEqual(2, fire.StaffedWorkers);
            Assert.AreEqual(1, med.StaffedWorkers);

            Assert.AreEqual(2, TowerBulkOps.AutoStaffServices(grid, minStaff: 8));
            Assert.AreEqual(4, fire.StaffedWorkers); // capped at 4
            Assert.AreEqual(8, med.StaffedWorkers);  // medical center allows up to 10
            Assert.AreEqual(0, TowerBulkOps.AutoStaffServices(grid, minStaff: 8)); // idempotent

            Assert.AreEqual(1, TowerBulkOps.SetCategoryPriceTier(grid, RoomCategory.Office, PricePricing.TierHigh));
            Assert.AreEqual(PricePricing.TierHigh, office.PriceTier);

            fire.Condition = 0;
            office.Condition = 0;
            var wallet = new FundsWallet(3_000);
            var repaired = TowerBulkOps.RepairAllBroken(grid, wallet, out var spent, costPerRoom: 2_500);
            Assert.AreEqual(1, repaired);
            Assert.AreEqual(2_500, spent);
            Assert.AreEqual(500, wallet.Balance);
        }

        [Test]
        public void Sync_rate_limiter_backs_off_and_stops_at_budget()
        {
            var limiter = new SyncRateLimiter(maxConsecutiveFailures: 3);
            Assert.IsTrue(limiter.CanAttempt(0d));

            limiter.RecordFailure(10d);
            Assert.IsFalse(limiter.CanAttempt(11d));
            Assert.IsTrue(limiter.CanAttempt(12d));

            limiter.RecordFailure(12d);
            Assert.IsFalse(limiter.CanAttempt(15d));
            Assert.IsTrue(limiter.CanAttempt(16d));

            limiter.RecordFailure(16d);
            Assert.IsTrue(limiter.IsBudgetExhausted);
            Assert.IsFalse(limiter.CanAttempt(1000d));

            limiter.Reset();
            Assert.IsTrue(limiter.CanAttempt(1000d));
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

        static RoomTypeSO Office()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "office_mid_standard";
            so.category = RoomCategory.Office;
            so.size = new Vector2Int(4, 1);
            so.allowAboveGround = true;
            return so;
        }
    }
}
