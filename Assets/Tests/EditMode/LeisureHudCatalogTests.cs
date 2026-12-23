using System.Collections.Generic;
using System.Linq;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class LeisureHudCatalogTests
    {
        [Test]
        public void MenuIconIdForFamily_leisure_returns_family_leisure()
        {
            Assert.AreEqual("family_leisure", TowerHudController.MenuIconIdForFamily(BuildFamily.Leisure));
        }

        [Test]
        public void BuildCatalog_includes_leisure_after_shops_before_utility()
        {
            var rooms = new List<RoomTypeSO>
            {
                Resources.Load<RoomTypeSO>("Rooms/ShopFastFood"),
                Resources.Load<RoomTypeSO>("Rooms/LeisureGym"),
                Resources.Load<RoomTypeSO>("Rooms/Housekeeping"),
            };

            var groups = BuildCatalog.Group(rooms);
            var families = groups.Select(g => g.Family).ToList();

            Assert.AreEqual(BuildFamily.Shops, families[0]);
            Assert.AreEqual(BuildFamily.Leisure, families[1]);
            Assert.AreEqual(BuildFamily.Utility, families[2]);
        }

        [Test]
        public void BuildMenuCatalogForTests_loads_sixteen_leisure_rooms()
        {
            var catalog = TowerHudController.BuildMenuCatalogForTests(new List<RoomTypeSO>());
            var leisure = catalog.FirstOrDefault(entry => entry.Family == BuildFamily.Leisure);

            Assert.IsNotNull(leisure, "Leisure family should appear in build menu catalog");
            Assert.AreEqual("Leisure", leisure.Label);
            Assert.AreEqual(0, leisure.Rooms.Count);
            Assert.AreEqual(3, leisure.Subgroups.Count);

            var allLeisureIds = leisure.Subgroups
                .SelectMany(sg => sg.Rooms)
                .Select(room => room.id)
                .ToArray();
            Assert.AreEqual(18, allLeisureIds.Length);
            CollectionAssert.AreEquivalent(
                new[]
                {
                    "leisure_gym", "leisure_spa", "leisure_pool", "leisure_bowling", "leisure_theater",
                    "leisure_casino", "leisure_nightclub", "leisure_chapel", "leisure_cathedral",
                    "leisure_atrium_base", "leisure_atrium_mid", "leisure_atrium_cap",
                    "leisure_arcade", "leisure_rec_room", "leisure_observation", "leisure_sky_lounge",
                    "service_conference", "service_event_hall"
                },
                allLeisureIds);
        }
    }
}
