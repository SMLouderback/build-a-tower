using System.Linq;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class BuildMenuRevealCatalogTests
    {
        [Test]
        public void Filter_hides_leisure_at_zero_stars_and_teases_two_star_rooms_at_one()
        {
            var gym = ScriptableObject.CreateInstance<RoomTypeSO>();
            gym.id = "leisure_gym";
            gym.buildFamily = BuildFamily.Leisure;
            gym.requiredStars = 2;
            var office = ScriptableObject.CreateInstance<RoomTypeSO>();
            office.id = "office_micro";
            office.buildFamily = BuildFamily.Office;
            office.requiredStars = 0;
            var elevator = ScriptableObject.CreateInstance<RoomTypeSO>();
            elevator.id = "elevator_normal";
            elevator.isElevatorShaft = true;
            elevator.requiredStars = 1;

            try
            {
                var grouped = BuildCatalog.Group(new[] { gym, office, elevator });
                var atZero = BuildMenuReveal.Filter(grouped, 0);
                Assert.IsFalse(atZero.Any(f => f.Family == BuildFamily.Leisure));
                Assert.IsTrue(atZero.Any(f => f.Family == BuildFamily.Transit));
                Assert.IsTrue(atZero.Any(f => f.Family == BuildFamily.Office));

                var atOne = BuildMenuReveal.Filter(grouped, 1);
                var leisure = atOne.First(f => f.Family == BuildFamily.Leisure);
                Assert.AreEqual("leisure_gym", leisure.Subgroups.SelectMany(s => s.Rooms).Single().id);
            }
            finally
            {
                Object.DestroyImmediate(gym);
                Object.DestroyImmediate(office);
                Object.DestroyImmediate(elevator);
            }
        }

        [Test]
        public void Filter_drops_empty_subgroup_and_does_not_mutate_source()
        {
            var food = ScriptableObject.CreateInstance<RoomTypeSO>();
            food.id = "shop_cafe";
            food.buildFamily = BuildFamily.Shops;
            food.buildSubgroup = BuildSubgroup.Food;
            food.requiredStars = 0;
            var retail = ScriptableObject.CreateInstance<RoomTypeSO>();
            retail.id = "shop_boutique";
            retail.buildFamily = BuildFamily.Shops;
            retail.buildSubgroup = BuildSubgroup.Retail;
            retail.requiredStars = 3;

            try
            {
                var grouped = BuildCatalog.Group(new[] { food, retail });
                var shopsBefore = grouped.First(f => f.Family == BuildFamily.Shops);
                Assert.AreEqual(2, shopsBefore.Subgroups.Count);

                var filtered = BuildMenuReveal.Filter(grouped, 0);
                var shops = filtered.First(f => f.Family == BuildFamily.Shops);
                Assert.AreEqual(1, shops.Subgroups.Count);
                Assert.AreEqual(BuildSubgroup.Food, shops.Subgroups[0].Subgroup);
                Assert.AreEqual("shop_cafe", shops.Subgroups[0].Rooms.Single().id);

                Assert.AreEqual(2, shopsBefore.Subgroups.Count);
                Assert.AreEqual(BuildSubgroup.Retail, shopsBefore.Subgroups[1].Subgroup);
                Assert.AreEqual("shop_boutique", shopsBefore.Subgroups[1].Rooms.Single().id);
                Assert.AreNotSame(grouped, filtered);
            }
            finally
            {
                Object.DestroyImmediate(food);
                Object.DestroyImmediate(retail);
            }
        }

        [Test]
        public void ResolveBuildMenuSubgroup_replaces_leftover_folder_when_opening_shops()
        {
            var catalog = TowerHudController.BuildMenuCatalogForTests(System.Array.Empty<RoomTypeSO>());
            var shops = catalog.First(entry => entry.Family == BuildFamily.Shops);
            var leisure = catalog.First(entry => entry.Family == BuildFamily.Leisure);
            var utility = catalog.First(entry => entry.Family == BuildFamily.Utility);

            Assert.AreEqual(BuildSubgroup.Amenities, leisure.Subgroups[0].Subgroup);
            Assert.AreEqual(BuildSubgroup.Food, shops.Subgroups[0].Subgroup);

            Assert.AreEqual(
                BuildSubgroup.Food,
                TowerHudController.ResolveBuildMenuSubgroup(shops, BuildSubgroup.Amenities));
            Assert.AreEqual(
                BuildSubgroup.Food,
                TowerHudController.ResolveBuildMenuSubgroup(shops, utility.Subgroups[0].Subgroup));
            Assert.AreEqual(
                BuildSubgroup.Retail,
                TowerHudController.ResolveBuildMenuSubgroup(shops, BuildSubgroup.Retail));
            Assert.AreEqual(
                BuildSubgroup.Food,
                TowerHudController.ResolveBuildMenuSubgroup(shops, null));
        }
    }
}
