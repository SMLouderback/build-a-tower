using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class OpsArtTests
    {
        [TestCase("service_daycare", "daycare_6x1")]
        [TestCase("service_fire_station", "fire_station_8x1")]
        [TestCase("service_medical_center", "medical_center_10x2")]
        public void Ops_dollhouse_leaf_mapped_and_resource_loads(string id, string leaf)
        {
            Assert.AreEqual(leaf, RoomDollhouseArt.ResourceLeaf(id));
            Assert.AreEqual(RoomDollhouseArt.ResourceRoot + leaf, RoomDollhouseArt.ResourcePath(id));

            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = id;
            Assert.IsTrue(RoomDollhouseArt.IsMapped(so), id);

            var tex = Resources.Load<Texture2D>(RoomDollhouseArt.ResourcePath(id));
            Assert.IsNotNull(tex, id);
        }

        [TestCase("service_daycare")]
        [TestCase("service_fire_station")]
        [TestCase("service_medical_center")]
        public void Ops_menu_icon_loads(string iconId)
        {
            Assert.IsTrue(MenuIconArt.TryGetTexture(iconId, out var tex), iconId);
            Assert.IsNotNull(tex, iconId);
        }

        [TestCase("service_daycare", "daycare_6x1")]
        [TestCase("service_fire_station", "fire_station_8x1")]
        [TestCase("service_medical_center", "medical_center_10x2")]
        public void Ops_dollhouse_face_variants_are_committed(string id, string expectedStem)
        {
            var dir = System.IO.Path.Combine(Application.dataPath, "Resources/Art/Dollhouse");
            var stem = RoomDollhouseArt.ResourceLeaf(id);
            Assert.AreEqual(expectedStem, stem, id);

            foreach (var suffix in new[] { "_ext", "_L", "_R", "_int" })
            {
                var png = System.IO.Path.Combine(dir, stem + suffix + ".png");
                var bytes = System.IO.Path.Combine(dir, stem + suffix + ".bytes");
                Assert.IsTrue(System.IO.File.Exists(png), "Missing face PNG " + png);
                Assert.IsTrue(System.IO.File.Exists(bytes), "Missing face bytes " + bytes);
                Assert.Greater(new System.IO.FileInfo(png).Length, 1024, png + " is too small");
                Assert.Greater(new System.IO.FileInfo(bytes).Length, 1024, bytes + " is too small");
            }
        }
    }
}
