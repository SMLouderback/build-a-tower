using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class AgentSpriteArtTests
    {
        [TearDown]
        public void TearDown() => AgentSpriteArt.ResetForTests();

        [Test]
        public void DressTierFromWealth_maps_street_and_premium()
        {
            Assert.AreEqual(AgentDressTier.Basic, AgentSpriteArt.DressTierFromWealth(WealthBand.Street));
            Assert.AreEqual(AgentDressTier.Basic, AgentSpriteArt.DressTierFromWealth(WealthBand.Basic));
            Assert.AreEqual(AgentDressTier.Mid, AgentSpriteArt.DressTierFromWealth(WealthBand.Mid));
            Assert.AreEqual(AgentDressTier.Upper, AgentSpriteArt.DressTierFromWealth(WealthBand.Upper));
            Assert.AreEqual(AgentDressTier.Upper, AgentSpriteArt.DressTierFromWealth(WealthBand.Premium));
        }

        [TestCase(AgentRole.OfficeWorker, AgentGender.Male, WealthBand.Basic, "office_worker_male_basic")]
        [TestCase(AgentRole.HotelGuest, AgentGender.Female, WealthBand.Premium, "hotel_guest_female_upper")]
        [TestCase(AgentRole.CondoResident, AgentGender.Male, WealthBand.Mid, "condo_resident_male_mid")]
        [TestCase(AgentRole.StreetVisitor, AgentGender.Female, WealthBand.Street, "street_visitor_female_basic")]
        [TestCase(AgentRole.EventVisitor, AgentGender.Male, WealthBand.Mid, "event_visitor_male_mid")]
        [TestCase(AgentRole.Maid, AgentGender.Female, WealthBand.Premium, "maid_female_uniform")]
        [TestCase(AgentRole.Handyman, AgentGender.Male, WealthBand.Basic, "handyman_male_uniform")]
        [TestCase(AgentRole.Security, AgentGender.Female, WealthBand.Upper, "security_female_uniform")]
        [TestCase(AgentRole.Doctor, AgentGender.Male, WealthBand.Basic, "doctor_male_uniform")]
        [TestCase(AgentRole.Doctor, AgentGender.Female, WealthBand.Upper, "doctor_female_uniform")]
        [TestCase(AgentRole.Criminal, AgentGender.Male, WealthBand.Basic, "criminal_male")]
        public void ResolveSheetKey_matches_catalog(
            AgentRole role,
            AgentGender gender,
            WealthBand wealth,
            string expected)
        {
            Assert.AreEqual(expected, AgentSpriteArt.ResolveSheetKey(role, gender, wealth));
        }

        [Test]
        public void ResolveSheetKey_reuses_cached_keys_for_every_appearance()
        {
            foreach (AgentRole role in System.Enum.GetValues(typeof(AgentRole)))
            foreach (AgentGender gender in System.Enum.GetValues(typeof(AgentGender)))
            foreach (WealthBand wealth in System.Enum.GetValues(typeof(WealthBand)))
            {
                var first = AgentSpriteArt.ResolveSheetKey(role, gender, wealth);
                var second = AgentSpriteArt.ResolveSheetKey(role, gender, wealth);
                Assert.IsFalse(string.IsNullOrEmpty(first));
                Assert.IsTrue(ReferenceEquals(first, second), $"{role}, {gender}, {wealth}");
            }

            Assert.AreEqual("office_worker_female_upper",
                AgentSpriteArt.ResolveSheetKey(AgentRole.OfficeWorker, AgentGender.Female, WealthBand.Upper));
            Assert.AreEqual("office_worker_male_basic",
                AgentSpriteArt.ResolveSheetKey(AgentRole.OfficeWorker, AgentGender.Male, WealthBand.Basic));
            Assert.IsNull(AgentSpriteArt.ResolveSheetKey((AgentRole)999, AgentGender.Male, WealthBand.Basic));
            Assert.AreEqual("criminal_male",
                AgentSpriteArt.ResolveSheetKey(AgentRole.Criminal, (AgentGender)999, WealthBand.Basic));
            Assert.AreEqual("office_worker_male_basic",
                AgentSpriteArt.ResolveSheetKey(AgentRole.OfficeWorker, AgentGender.Male, (WealthBand)999));
        }

        [Test]
        public void GetWalkFrame_slices_horizontal_strip()
        {
            AgentSpriteArt.LoadSpriteForTests = _ => DummyStrip(384, 256);

            var frame0 = AgentSpriteArt.GetWalkFrame("office_worker_male_basic", 0);
            var frame3 = AgentSpriteArt.GetWalkFrame("office_worker_male_basic", 3);

            Assert.IsNotNull(frame0);
            Assert.IsNotNull(frame3);
            Assert.AreEqual(new Rect(0f, 0f, 96f, 256f), frame0.rect);
            Assert.AreEqual(new Rect(288f, 0f, 96f, 256f), frame3.rect);
            // Sprite.pivot is reported in pixels, not normalized coords.
            Assert.AreEqual(new Vector2(48f, 0f), frame0.pivot);
        }

        [Test]
        public void FrameColumns_detects_legacy_four_and_new_six()
        {
            Assert.AreEqual(4, AgentSpriteArt.FrameColumns(384, 256));
            Assert.AreEqual(6, AgentSpriteArt.FrameColumns(384, 128));
            Assert.AreEqual(6, AgentSpriteArt.FrameColumns(276, 128));
        }

        [Test]
        public void GetWalkFrame_slices_six_column_strip_for_walk_poses()
        {
            AgentSpriteArt.LoadSpriteForTests = _ => DummyStrip(384, 128);

            var frame0 = AgentSpriteArt.GetWalkFrame("maid_female_uniform", 0);
            var frame3 = AgentSpriteArt.GetWalkFrame("maid_female_uniform", 3);

            Assert.IsNotNull(frame0);
            Assert.IsNotNull(frame3);
            Assert.AreEqual(new Rect(0f, 0f, 64f, 128f), frame0.rect);
            Assert.AreEqual(new Rect(192f, 0f, 64f, 128f), frame3.rect);
        }

        [Test]
        public void ScaleForTargetHeight_targets_seventy_percent_cell()
        {
            AgentSpriteArt.LoadSpriteForTests = _ => DummyStrip(384, 256);
            var frame = AgentSpriteArt.GetWalkFrame("test", 0);
            var scale = AgentSpriteArt.ScaleForTargetHeight(frame);
            Assert.AreEqual(AgentSpriteArt.TargetHeightCells, scale * frame.bounds.size.y, 0.001f);
        }

        [Test]
        public void FootLiftFromPivot_reads_lowest_opaque_row()
        {
            AgentSpriteArt.ResetForTests();
            const int w = 96;
            const int h = 256;
            const int footRow = 24;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[w * h];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(0, 0, 0, 0);
            for (var x = 0; x < w; x++)
                pixels[w * footRow + x] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            // Sanity: opaque row must round-trip before Sprite.Create.
            var roundTrip = tex.GetPixels32();
            Assert.Greater(roundTrip[w * footRow + 0].a, 200);

            var frame = Sprite.Create(
                tex,
                new Rect(0f, 0f, w, h),
                new Vector2(0.5f, 0f),
                AgentSpriteArt.PixelsPerUnit,
                0,
                SpriteMeshType.FullRect);
            Assert.AreSame(tex, frame.texture);
            Assert.IsTrue(frame.texture.isReadable);

            // Re-apply the foot row after Sprite.Create (Unity may touch the texture).
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            AgentSpriteArt.ResetForTests();

            var scanned = tex.GetPixels32();
            var lowest = -1;
            for (var y = 0; y < h && lowest < 0; y++)
            for (var x = 0; x < w; x++)
            {
                if (scanned[y * w + x].a <= 32) continue;
                lowest = y;
                break;
            }

            Assert.AreEqual(footRow, lowest, "texture opaque foot row");
            Assert.AreEqual(AgentSpriteArt.PixelsPerUnit, frame.pixelsPerUnit, 0.01f);

            var lift = AgentSpriteArt.FootLiftFromPivot(frame);
            Assert.AreEqual(footRow / AgentSpriteArt.PixelsPerUnit, lift, 0.05f);
        }

        static Sprite DummyStrip(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.SetPixels(new Color[width * height]);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0f, 0f), 128f);
        }
    }
}
