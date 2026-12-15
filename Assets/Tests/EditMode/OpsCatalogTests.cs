using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class OpsCatalogTests
    {
        static RoomTypeSO Load(string resourceName) =>
            Resources.Load<RoomTypeSO>("Rooms/" + resourceName);

        [Test]
        public void Ops_catalog_assets_match_spec_values()
        {
            AssertOpsRoom(
                Load("ServiceDaycare"),
                DaycareMarketing.DaycareId,
                "Daycare",
                6,
                1,
                95000,
                2,
                0.25f,
                true,
                BuildSubgroup.HealthSanitation);

            AssertOpsRoom(
                Load("ServiceFireStation"),
                CrimeSystem.FireStationId,
                "Fire Station",
                8,
                1,
                180000,
                3,
                0.40f,
                true,
                BuildSubgroup.Services);

            AssertOpsRoom(
                Load("ServiceMedicalCenter"),
                "service_medical_center",
                "Medical Center",
                10,
                2,
                320000,
                4,
                0.20f,
                false,
                BuildSubgroup.HealthSanitation);
        }

        static void AssertOpsRoom(
            RoomTypeSO room,
            string id,
            string displayName,
            int width,
            int height,
            int cost,
            int stars,
            float noise,
            bool allowBasement,
            BuildSubgroup subgroup)
        {
            Assert.IsNotNull(room, id);
            Assert.AreEqual(id, room.id);
            Assert.AreEqual(displayName, room.displayName);
            Assert.AreEqual(new Vector2Int(width, height), room.size);
            Assert.AreEqual(cost, room.buildCost);
            Assert.AreEqual(stars, room.requiredStars);
            Assert.AreEqual(noise, room.noiseOutput, 0.001f);
            Assert.AreEqual(BuildFamily.Utility, room.ResolvedBuildFamily());
            Assert.AreEqual(IncomeModel.None, room.incomeModel);
            Assert.IsTrue(room.allowAboveGround);
            Assert.AreEqual(allowBasement, room.allowBasement);
            Assert.AreEqual(subgroup, room.ResolvedBuildSubgroup());
        }
    }
}
