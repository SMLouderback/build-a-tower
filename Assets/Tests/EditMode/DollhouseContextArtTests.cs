using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class DollhouseContextArtTests
    {
        [TearDown]
        public void TearDown()
        {
            DollhouseContextArt.ResetForTests();
            RoomDollhouseArt.ResetForTests();
        }

        [Test]
        public void Single_plate_keeps_side_glass_regardless_of_neighbors()
        {
            var type = Type("office_micro", BuildFamily.Office);
            var baseSprite = SpriteWithLeftWindowBand();
            var window = Pixel(baseSprite, 0, 4);
            // Force face-leaf miss so this asserts bake (not Resource face plates).
            RoomDollhouseArt.LoadSpriteForTests = _ => null;

            var baked = DollhouseContextArt.GetSprite(
                type,
                leftExterior: false,
                rightExterior: false,
                AtriumStackRole.Solo,
                BuildFamily.Office,
                baseSprite);

            Assert.Less(ColorDistance(Pixel(baked, 0, 4), window), 0.001f);
        }

        [Test]
        public void Exterior_flags_do_not_change_baked_pixels_when_face_leaves_missing()
        {
            var type = Type("office_micro", BuildFamily.Office);
            var baseSprite = SpriteWithLeftWindowBand();
            RoomDollhouseArt.LoadSpriteForTests = _ => null;

            var open = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: true,
                AtriumStackRole.Solo,
                BuildFamily.Office,
                baseSprite);
            DollhouseContextArt.ResetForTests();
            var closed = DollhouseContextArt.GetSprite(
                type,
                leftExterior: false,
                rightExterior: false,
                AtriumStackRole.Solo,
                BuildFamily.Office,
                baseSprite);

            Assert.Less(ColorDistance(Pixel(open, 0, 4), Pixel(closed, 0, 4)), 0.001f);
            Assert.Less(ColorDistance(Pixel(open, 10, 4), Pixel(closed, 10, 4)), 0.001f);
        }

        [Test]
        public void Bake_preserves_furniture_pixels()
        {
            var type = Type("office_micro", BuildFamily.Office);
            var baseSprite = SpriteWithLeftFurnitureInBand();
            var before = Pixel(baseSprite, 1, 4);
            RoomDollhouseArt.LoadSpriteForTests = _ => null;

            var baked = DollhouseContextArt.GetSprite(
                type,
                leftExterior: false,
                rightExterior: true,
                AtriumStackRole.Solo,
                BuildFamily.Office,
                baseSprite);

            Assert.Less(ColorDistance(Pixel(baked, 1, 4), before), 0.001f);
        }

        [Test]
        public void Family_parameter_does_not_change_baked_pixels()
        {
            var type = Type("condo_base", BuildFamily.Condo);
            var baseSprite = SpriteWithAccentPatch();
            var beforeAccent = Pixel(baseSprite, 8, 5);
            RoomDollhouseArt.LoadSpriteForTests = _ => null;

            var withFamily = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: true,
                AtriumStackRole.Solo,
                BuildFamily.Condo,
                baseSprite);

            DollhouseContextArt.ResetForTests();

            var withoutFamily = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: true,
                AtriumStackRole.Solo,
                BuildFamily.None,
                baseSprite);

            Assert.Less(ColorDistance(Pixel(withFamily, 8, 5), beforeAccent), 0.001f);
            Assert.Less(ColorDistance(Pixel(withoutFamily, 8, 5), beforeAccent), 0.001f);
        }

        [Test]
        public void Different_family_values_share_cache_entry()
        {
            var type = Type("hotel_base", BuildFamily.Hotel);
            var baseSprite = SpriteWithAccentPatch();
            RoomDollhouseArt.LoadSpriteForTests = _ => null;

            var hotel = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: false,
                AtriumStackRole.Solo,
                BuildFamily.Hotel,
                baseSprite);
            var none = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: false,
                AtriumStackRole.Solo,
                BuildFamily.None,
                baseSprite);

            Assert.AreSame(hotel, none);
        }

        [Test]
        public void Same_arguments_return_cached_sprite_instance()
        {
            var type = Type("hotel_base", BuildFamily.Hotel);
            var baseSprite = SpriteWithAccentPatch();
            RoomDollhouseArt.LoadSpriteForTests = _ => null;

            var first = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: false,
                AtriumStackRole.Solo,
                BuildFamily.Hotel,
                baseSprite);
            var second = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: false,
                AtriumStackRole.Solo,
                BuildFamily.Hotel,
                baseSprite);

            Assert.AreSame(first, second);
        }

        [Test]
        public void ResetForTests_clears_cache()
        {
            var type = Type("hotel_base", BuildFamily.Hotel);
            var baseSprite = SpriteWithAccentPatch();
            RoomDollhouseArt.LoadSpriteForTests = _ => null;

            var first = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: false,
                AtriumStackRole.Solo,
                BuildFamily.Hotel,
                baseSprite);
            DollhouseContextArt.ResetForTests();
            var second = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: false,
                AtriumStackRole.Solo,
                BuildFamily.Hotel,
                baseSprite);

            Assert.AreNotSame(first, second);
        }

        [Test]
        public void ResolveSourceSprite_uses_base_sprite_when_face_leaf_missing()
        {
            var type = Type("office_micro", BuildFamily.Office);
            var baseSprite = SolidSprite(new Color(0.12f, 0.34f, 0.56f, 1f));
            var other = SolidSprite(new Color(0.92f, 0.11f, 0.08f, 1f));
            RoomDollhouseArt.LoadSpriteForTests = path =>
                path == "Art/Dollhouse/micro_office_3x1" ? other : null;

            var baked = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: true,
                AtriumStackRole.Solo,
                BuildFamily.Office,
                baseSprite);

            Assert.Less(ColorDistance(Pixel(baked, 4, 4), Pixel(baseSprite, 4, 4)), 0.001f);
        }

        [Test]
        public void ResolveSourceSprite_loads_legacy_plate_when_base_sprite_null()
        {
            var type = Type("office_micro", BuildFamily.Office);
            var legacySprite = SolidSprite(new Color(0.12f, 0.34f, 0.56f, 1f));
            RoomDollhouseArt.LoadSpriteForTests = path =>
                path == "Art/Dollhouse/micro_office_3x1" ? legacySprite : null;

            var baked = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: true,
                AtriumStackRole.Solo,
                BuildFamily.Office,
                baseSprite: null);

            Assert.Less(ColorDistance(Pixel(baked, 4, 4), Pixel(legacySprite, 4, 4)), 0.001f);
        }

        [Test]
        public void ResolveSourceSprite_prefers_face_leaf_over_legacy_and_base()
        {
            var type = Type("office_micro", BuildFamily.Office);
            var baseSprite = SolidSprite(new Color(0.92f, 0.11f, 0.08f, 1f));
            var legacySprite = SolidSprite(new Color(0.45f, 0.38f, 0.30f, 1f));
            var faceSprite = SolidSprite(new Color(0.12f, 0.34f, 0.56f, 1f));
            RoomDollhouseArt.LoadSpriteForTests = path =>
            {
                if (path == "Art/Dollhouse/micro_office_3x1_L") return faceSprite;
                if (path == "Art/Dollhouse/micro_office_3x1") return legacySprite;
                return null;
            };

            var baked = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: false,
                AtriumStackRole.Solo,
                BuildFamily.Office,
                baseSprite);

            Assert.Less(ColorDistance(Pixel(baked, 4, 4), Pixel(faceSprite, 4, 4)), 0.001f);
        }

        [Test]
        public void GetSprite_caches_separately_per_face_pair()
        {
            var type = Type("office_micro", BuildFamily.Office);
            var ext = SolidSprite(new Color(0.12f, 0.34f, 0.56f, 1f));
            var interior = SolidSprite(new Color(0.92f, 0.11f, 0.08f, 1f));
            RoomDollhouseArt.LoadSpriteForTests = path =>
            {
                if (path == "Art/Dollhouse/micro_office_3x1_ext") return ext;
                if (path == "Art/Dollhouse/micro_office_3x1_int") return interior;
                return null;
            };

            var a = DollhouseContextArt.GetSprite(
                type, true, true, AtriumStackRole.Solo, BuildFamily.Office);
            var b = DollhouseContextArt.GetSprite(
                type, false, false, AtriumStackRole.Solo, BuildFamily.Office);

            Assert.AreNotSame(a, b);
            Assert.Less(ColorDistance(Pixel(a, 4, 4), Pixel(ext, 4, 4)), 0.001f);
            Assert.Less(ColorDistance(Pixel(b, 4, 4), Pixel(interior, 4, 4)), 0.001f);
        }

        [Test]
        public void GetSprite_variant_2_loads_v2_face_leaf()
        {
            var type = Type("office_micro", BuildFamily.Office);
            var v1 = SolidSprite(new Color(0.12f, 0.34f, 0.56f, 1f));
            var v2 = SolidSprite(new Color(0.90f, 0.20f, 0.15f, 1f));
            RoomDollhouseArt.LoadSpriteForTests = path =>
            {
                if (path == "Art/Dollhouse/micro_office_3x1_v2_ext") return v2;
                if (path == "Art/Dollhouse/micro_office_3x1_ext") return v1;
                return null;
            };

            var baked = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: true,
                AtriumStackRole.Solo,
                BuildFamily.Office,
                baseSprite: null,
                artVariant: 2);

            Assert.Less(ColorDistance(Pixel(baked, 4, 4), Pixel(v2, 4, 4)), 0.001f);
        }

        [Test]
        public void GetSprite_missing_v2_face_falls_back_to_primary_skin()
        {
            var type = Type("office_micro", BuildFamily.Office);
            var v1 = SolidSprite(new Color(0.12f, 0.34f, 0.56f, 1f));
            RoomDollhouseArt.LoadSpriteForTests = path =>
                path == "Art/Dollhouse/micro_office_3x1_ext" ? v1 : null;

            var baked = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: true,
                AtriumStackRole.Solo,
                BuildFamily.Office,
                baseSprite: null,
                artVariant: 2);

            Assert.Less(ColorDistance(Pixel(baked, 4, 4), Pixel(v1, 4, 4)), 0.001f);
        }

        [Test]
        public void Atrium_mid_uses_mapped_stem_not_legacy_open_well()
        {
            var type = Type("leisure_atrium_mid", BuildFamily.Leisure, isAtrium: true);
            var baseSprite = SolidSprite(new Color(0.45f, 0.38f, 0.30f, 1f));
            var midSprite = SolidSprite(new Color(0.12f, 0.34f, 0.56f, 1f));
            var legacyMid = SolidSprite(new Color(0.90f, 0.10f, 0.10f, 1f));
            RoomDollhouseArt.LoadSpriteForTests = path =>
            {
                if (path == "Art/Dollhouse/atrium_mid_8x3_ext") return midSprite;
                if (path == "Art/Dollhouse/atrium_mid_8x3") return midSprite;
                if (path == "Art/Dollhouse/atrium_8x3_mid_ext") return legacyMid;
                if (path == "Art/Dollhouse/atrium_8x3_mid") return legacyMid;
                return null;
            };

            var baked = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: true,
                AtriumStackRole.Mid,
                BuildFamily.Leisure,
                baseSprite);

            Assert.Less(ColorDistance(Pixel(baked, 4, 4), Pixel(midSprite, 4, 4)), 0.001f);
        }

        [Test]
        public void Atrium_piece_falls_back_to_base_sprite_when_leaf_is_missing()
        {
            var type = Type("leisure_atrium_mid", BuildFamily.Leisure, isAtrium: true);
            var baseSprite = SolidSprite(new Color(0.45f, 0.38f, 0.30f, 1f));
            RoomDollhouseArt.LoadSpriteForTests = _ => null;

            var baked = DollhouseContextArt.GetSprite(
                type,
                leftExterior: true,
                rightExterior: true,
                AtriumStackRole.Mid,
                BuildFamily.Leisure,
                baseSprite);

            Assert.Less(ColorDistance(Pixel(baked, 4, 4), Pixel(baseSprite, 4, 4)), 0.001f);
        }

        static Sprite SpriteWithLeftWindowBand()
        {
            var tex = Texture(20, 10, new Color(0.52f, 0.43f, 0.34f, 1f));
            var window = new Color(0.55f, 0.85f, 0.95f, 1f);
            for (var y = 0; y < tex.height; y++)
            {
                tex.SetPixel(0, y, window);
                tex.SetPixel(1, y, window);
                tex.SetPixel(2, y, new Color(0.48f, 0.39f, 0.31f, 1f));
            }

            tex.Apply();
            return CreateSprite(tex);
        }

        static Sprite SpriteWithLeftFurnitureInBand()
        {
            var wall = new Color(0.72f, 0.68f, 0.62f, 1f);
            var desk = new Color(0.55f, 0.32f, 0.18f, 1f);
            var tex = Texture(20, 10, wall);
            for (var y = 0; y < tex.height; y++)
            {
                tex.SetPixel(0, y, wall);
                tex.SetPixel(1, y, desk);
            }

            tex.Apply();
            return CreateSprite(tex);
        }

        static Sprite SpriteWithAccentPatch()
        {
            var tex = Texture(20, 10, new Color(0.50f, 0.43f, 0.34f, 1f));
            tex.SetPixel(8, 5, new Color(0.30f, 0.12f, 0.90f, 1f));
            tex.SetPixel(9, 5, new Color(0.34f, 0.10f, 0.82f, 1f));
            tex.Apply();
            return CreateSprite(tex);
        }

        static Sprite SolidSprite(Color color) => CreateSprite(Texture(20, 10, color));

        static Texture2D Texture(int width, int height, Color color)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[width * height];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = color;
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        static Sprite CreateSprite(Texture2D tex) =>
            Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.zero, RoomDollhouseArt.PixelsPerUnit);

        static Color Pixel(Sprite sprite, int x, int y) => sprite.texture.GetPixel(x, y);

        static float ColorDistance(Color a, Color b)
        {
            var dr = a.r - b.r;
            var dg = a.g - b.g;
            var db = a.b - b.b;
            return Mathf.Sqrt(dr * dr + dg * dg + db * db);
        }

        static RoomTypeSO Type(string id, BuildFamily family, bool isAtrium = false)
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = id;
            so.buildFamily = family;
            so.category = RoomCategory.Commercial;
            so.isAtrium = isAtrium;
            so.size = Vector2Int.one;
            return so;
        }
    }
}
