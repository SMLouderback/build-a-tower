using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public sealed class RoomArtVariantsTests
    {
        [SetUp]
        public void SetUp()
        {
            RoomArtVariants.ResetForTests();
            RoomDollhouseArt.ResetForTests();
            DollhouseContextArt.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            RoomArtVariants.ResetForTests();
            RoomDollhouseArt.ResetForTests();
        }

        [Test]
        public void VariantStem_v1_is_base_v2_suffixes()
        {
            Assert.AreEqual("loft_condo_8x1", RoomDollhouseArt.VariantStem("loft_condo_8x1", 0));
            Assert.AreEqual("loft_condo_8x1", RoomDollhouseArt.VariantStem("loft_condo_8x1", 1));
            Assert.AreEqual("loft_condo_8x1_v2", RoomDollhouseArt.VariantStem("loft_condo_8x1", 2));
            Assert.AreEqual("loft_condo_8x1_v3", RoomDollhouseArt.VariantStem("loft_condo_8x1", 3));
        }

        [Test]
        public void AssignIfUnset_cycles_through_available_variants()
        {
            RoomDollhouseArt.LoadSpriteForTests = path =>
            {
                // Primary + v2 exist for mid condo.
                if (path != null &&
                    (path.EndsWith("mid_condo_8x1_ext") ||
                     path.EndsWith("mid_condo_8x1") ||
                     path.EndsWith("mid_condo_8x1_v2_ext") ||
                     path.EndsWith("mid_condo_8x1_v2")))
                    return Sprite.Create(
                        Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f, 4f);
                return null;
            };

            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = "condo_mid_standard";
            type.size = new Vector2Int(8, 1);

            Assert.AreEqual(2, RoomDollhouseArt.CountVariants(type.id));

            var a = new RoomInstance(1, type, Vector2Int.zero, type.size);
            var b = new RoomInstance(2, type, Vector2Int.zero, type.size);
            var c = new RoomInstance(3, type, Vector2Int.zero, type.size);
            RoomArtVariants.AssignIfUnset(a);
            RoomArtVariants.AssignIfUnset(b);
            RoomArtVariants.AssignIfUnset(c);

            Assert.AreEqual(1, a.ArtVariant);
            Assert.AreEqual(2, b.ArtVariant);
            Assert.AreEqual(1, c.ArtVariant);
        }

        [Test]
        public void TryPlace_assigns_cycled_variant_to_non_office_rooms()
        {
            RoomArtVariants.NextVariantForTests = _ => 2;
            var lobby = ScriptableObject.CreateInstance<RoomTypeSO>();
            lobby.id = "lobby";
            lobby.isLobby = true;
            lobby.allowAboveGround = true;
            lobby.size = Vector2Int.one;
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = "condo_mid_standard";
            type.category = RoomCategory.Condo;
            type.allowAboveGround = true;
            type.size = new Vector2Int(8, 1);

            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(lobby, 0, 40, 0, out _));
            Assert.IsTrue(grid.TryPlace(type, new Vector2Int(0, 1), out var room));
            Assert.AreEqual(2, room.ArtVariant);
        }

        [Test]
        public void AssignIfUnset_does_not_change_existing_variant()
        {
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = "condo_mid_standard";
            type.size = new Vector2Int(8, 1);
            var room = new RoomInstance(1, type, Vector2Int.zero, type.size);
            room.ArtVariant = 2;
            RoomArtVariants.AssignIfUnset(room);
            Assert.AreEqual(2, room.ArtVariant);
        }
    }
}
