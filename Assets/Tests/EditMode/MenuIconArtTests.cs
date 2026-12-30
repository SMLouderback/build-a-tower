using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class MenuIconArtTests
    {
        [SetUp]
        public void SetUp() => MenuIconArt.ResetCache();

        [TearDown]
        public void TearDown() => MenuIconArt.ResetCache();

        [Test]
        public void TryGetTexture_missing_id_returns_false()
        {
            var ok = MenuIconArt.TryGetTexture("menu_icon_definitely_missing_abc123", out var tex);

            Assert.IsFalse(ok);
            Assert.IsNull(tex);
        }

        [Test]
        public void ResetCache_does_not_throw()
        {
            MenuIconArt.TryGetTexture("menu_icon_definitely_missing_abc123", out _);

            Assert.DoesNotThrow(() => MenuIconArt.ResetCache());
            Assert.DoesNotThrow(() => MenuIconArt.ResetCache());
        }

        [Test]
        public void TryGetTexture_known_icon_keys_magenta_and_crops()
        {
            Assert.IsTrue(MenuIconArt.TryGetTexture("tool_bulldoze", out var tex));
            Assert.IsNotNull(tex);
            Assert.AreEqual(MenuIconArt.OutputPixels, tex.width);
            Assert.AreEqual(MenuIconArt.OutputPixels, tex.height);

            var px = tex.GetPixels();
            var opaque = 0;
            var hotMagenta = 0;
            for (var i = 0; i < px.Length; i++)
            {
                var c = px[i];
                if (c.a < 0.08f) continue;
                opaque++;
                if (MenuIconArt.IsHotMagenta(c))
                    hotMagenta++;
            }

            Assert.Greater(opaque, px.Length / 4);
            Assert.Less(hotMagenta, opaque * 0.02f + 8);
        }

        [Test]
        public void TryGetTexture_conference_icon_is_not_gray_placeholder()
        {
            Assert.IsTrue(MenuIconArt.TryGetTexture("service_conference", out var tex), "service_conference");
            Assert.IsNotNull(tex);
            var px = tex.GetPixels();
            var chromatic = 0;
            var opaque = 0;
            for (var i = 0; i < px.Length; i++)
            {
                var c = px[i];
                if (c.a < 0.08f) continue;
                opaque++;
                var max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                var min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                if (max - min > 0.08f)
                    chromatic++;
            }

            Assert.Greater(opaque, px.Length / 4);
            Assert.Greater(chromatic, 400);
        }

        [Test]
        public void TryGetTexture_leisure_folder_icons_resolve()
        {
            foreach (var id in new[] { "subgroup_amenities", "subgroup_venues", "subgroup_atrium" })
            {
                Assert.IsTrue(MenuIconArt.TryGetTexture(id, out var tex), id);
                Assert.IsNotNull(tex, id);
                Assert.AreEqual(MenuIconArt.OutputPixels, tex.width, id);
                Assert.AreEqual(MenuIconArt.OutputPixels, tex.height, id);
            }
        }

        [Test]
        public void IsHotMagenta_catches_hot_pink_plate()
        {
            // Observed menu plate ~R237 G10 B126
            var plate = new Color(237f / 255f, 10f / 255f, 126f / 255f, 1f);
            Assert.IsTrue(MenuIconArt.IsHotMagenta(plate));
            // Structure ramp plate ~R224 G3 B116 (B below old StructureCutawayArt 0.55 threshold)
            var rampPlate = new Color(224f / 255f, 3f / 255f, 116f / 255f, 1f);
            Assert.IsTrue(MenuIconArt.IsHotMagenta(rampPlate));
            Assert.IsFalse(MenuIconArt.IsHotMagenta(new Color(0.72f, 0.55f, 0.28f, 1f))); // wood
        }
    }
}
