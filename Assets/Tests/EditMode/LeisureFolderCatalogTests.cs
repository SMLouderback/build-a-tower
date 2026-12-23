using System.Linq;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class LeisureFolderCatalogTests
    {
        [Test]
        public void Leisure_menu_uses_amenities_venues_atrium_folders()
        {
            var catalog = TowerHudController.BuildMenuCatalogForTests(
                System.Array.Empty<RoomTypeSO>());
            var leisure = catalog.First(entry => entry.Family == BuildFamily.Leisure);

            Assert.AreEqual(0, leisure.Rooms.Count);
            Assert.AreEqual(3, leisure.Subgroups.Count);
            Assert.AreEqual(BuildSubgroup.Amenities, leisure.Subgroups[0].Subgroup);
            Assert.AreEqual(BuildSubgroup.Venues, leisure.Subgroups[1].Subgroup);
            Assert.AreEqual(BuildSubgroup.Atrium, leisure.Subgroups[2].Subgroup);
            Assert.AreEqual("Amenities", leisure.Subgroups[0].Label);
            Assert.AreEqual("Venues", leisure.Subgroups[1].Label);
            Assert.AreEqual("Atrium", leisure.Subgroups[2].Label);
            Assert.AreEqual(13, leisure.Subgroups[0].Rooms.Count);
            CollectionAssert.AreEquivalent(
                new[] { "service_conference", "service_event_hall" },
                leisure.Subgroups[1].Rooms.Select(r => r.id).ToArray());
            CollectionAssert.AreEquivalent(
                new[] { "leisure_atrium_base", "leisure_atrium_mid", "leisure_atrium_cap" },
                leisure.Subgroups[2].Rooms.Select(r => r.id).ToArray());
        }

        [Test]
        public void Conference_and_event_hall_resolve_to_leisure_venues()
        {
            var conference = Resources.Load<RoomTypeSO>("Rooms/Conference");
            var hall = Resources.Load<RoomTypeSO>("Rooms/EventHall");
            Assert.AreEqual(BuildFamily.Leisure, conference.ResolvedBuildFamily());
            Assert.AreEqual(BuildFamily.Leisure, hall.ResolvedBuildFamily());
            Assert.AreEqual(BuildSubgroup.Venues, conference.ResolvedBuildSubgroup());
            Assert.AreEqual(BuildSubgroup.Venues, hall.ResolvedBuildSubgroup());
        }
    }
}