using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Caches per-room dollhouse sprites. Prefers authored face leaves
    /// (<c>_ext</c>/<c>_L</c>/<c>_R</c>/<c>_int</c>), then base/legacy single plate.
    /// </summary>
    public static class DollhouseContextArt
    {
        static readonly Dictionary<CacheKey, Sprite> Cache = new();

        public static Sprite GetSprite(
            RoomTypeSO type,
            bool leftExterior,
            bool rightExterior,
            AtriumStackRole atriumRole,
            BuildFamily family,
            Sprite baseSprite = null,
            int artVariant = 1)
        {
            _ = family;
            var typeId = type == null ? null : type.id;
            var variant = RoomDollhouseArt.ResolveVariant(artVariant);
            var key = new CacheKey(typeId, atriumRole, leftExterior, rightExterior, variant);
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var source = ResolveSourceSprite(
                type, leftExterior, rightExterior, atriumRole, baseSprite, variant);
            if (source == null)
                return null;

            var baked = Bake(source, leftExterior, rightExterior);
            Cache[key] = baked;
            return baked;
        }

        public static void ResetForTests() => Cache.Clear();

        /// <summary>Legacy wide seal band retained for tests / missing-leaf tools.</summary>
        public const float InteriorSealFrac = 0.30f;

        /// <summary>
        /// Thin contact strip at shared sides so soft/keyed plate edges meet the cell
        /// boundary flush (no sky gaps between adjacent rooms).
        /// </summary>
        public const int InteriorContactEdgePixels = 2;

        static Sprite ResolveSourceSprite(
            RoomTypeSO type,
            bool leftExterior,
            bool rightExterior,
            AtriumStackRole atriumRole,
            Sprite baseSprite,
            int artVariant)
        {
            if (type == null)
                return baseSprite;

            var cells = type.size.x > 0 && type.size.y > 0 ? type.size : new Vector2Int(1, 1);
            var variant = RoomDollhouseArt.ResolveVariant(artVariant);

            var facePath = RoomDollhouseArt.ResourcePathForFaces(
                type.id, leftExterior, rightExterior, atriumRole, variant);
            var face = RoomDollhouseArt.LoadSpriteAtResourcePath(facePath, cells);
            if (face != null)
                return face;

            // Missing vN face → primary skin faces.
            if (variant > 1)
            {
                facePath = RoomDollhouseArt.ResourcePathForFaces(
                    type.id, leftExterior, rightExterior, atriumRole, 1);
                face = RoomDollhouseArt.LoadSpriteAtResourcePath(facePath, cells);
                if (face != null)
                    return face;
            }

            if (baseSprite != null)
                return baseSprite;

            var path = RoomDollhouseArt.ResourcePathForContext(type.id, atriumRole, variant);
            return RoomDollhouseArt.LoadSpriteAtResourcePath(path, cells);
        }

        static Sprite Bake(Sprite source, bool leftExterior, bool rightExterior)
        {
            var sourceTex = source.texture;
            var pixels = ReadPixels(sourceTex);
            if (pixels == null || pixels.Length == 0)
                return source;

            var w = sourceTex.width;
            var h = sourceTex.height;
            EnsureInteriorContactOpaque(pixels, w, h, leftExterior, rightExterior);

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = sourceTex.filterMode,
                wrapMode = TextureWrapMode.Clamp,
                name = sourceTex.name + "_context"
            };
            tex.SetPixels(pixels);
            tex.Apply(false, false);

            return Sprite.Create(
                tex,
                new Rect(0f, 0f, w, h),
                source.pivot / source.rect.size,
                RoomDollhouseArt.PixelsPerUnit);
        }

        /// <summary>
        /// Fills near-clear pixels on shared (non-exterior) sides so the painted wall
        /// meets the cell edge. Leaves authored plaster/furniture alone when already opaque.
        /// </summary>
        public static void EnsureInteriorContactOpaque(
            Color[] px,
            int w,
            int h,
            bool leftExterior,
            bool rightExterior)
        {
            if (px == null || w < 4 || h < 4)
                return;

            var wall = SampleWallColor(px, w, h);
            wall.a = 1f;
            var y0 = Mathf.Max(0, Mathf.RoundToInt(h * 0.08f));
            var y1 = Mathf.Min(h, Mathf.RoundToInt(h * 0.92f));
            var band = Mathf.Clamp(InteriorContactEdgePixels, 2, Mathf.Max(2, w / 8));

            if (!leftExterior)
                FillNearClearBand(px, w, 0, band, y0, y1, wall);
            if (!rightExterior)
                FillNearClearBand(px, w, w - band, w, y0, y1, wall);
        }

        static void FillNearClearBand(
            Color[] px,
            int w,
            int x0,
            int x1,
            int y0,
            int y1,
            Color wall)
        {
            x0 = Mathf.Max(0, x0);
            x1 = Mathf.Min(w, x1);
            for (var y = y0; y < y1; y++)
            for (var x = x0; x < x1; x++)
            {
                var i = y * w + x;
                if (px[i].a >= 0.85f) continue;
                px[i] = wall;
            }
        }

        /// <summary>
        /// Legacy wide seal for missing-leaf tools / EditMode plaster sampling.
        /// </summary>
        public static void SealInteriorSides(
            Color[] px,
            int w,
            int h,
            bool leftExterior,
            bool rightExterior)
        {
            if (px == null || w < 4 || h < 4)
                return;

            var wall = SampleWallColor(px, w, h);
            var y0 = Mathf.Max(0, Mathf.RoundToInt(h * 0.10f));
            var y1 = Mathf.Min(h, Mathf.RoundToInt(h * 0.85f));
            var band = Mathf.Max(2, Mathf.RoundToInt(w * InteriorSealFrac));

            if (!leftExterior)
                SealBand(px, w, h, 0, band, y0, y1, wall);
            if (!rightExterior)
                SealBand(px, w, h, w - band, w, y0, y1, wall);
        }

        static void SealBand(
            Color[] px,
            int w,
            int h,
            int x0,
            int x1,
            int y0,
            int y1,
            Color wall)
        {
            x0 = Mathf.Clamp(x0, 0, w);
            x1 = Mathf.Clamp(x1, 0, w);
            for (var y = y0; y < y1; y++)
            for (var x = x0; x < x1; x++)
            {
                var i = y * w + x;
                var c = px[i];
                if (IsFurnitureLike(c))
                    continue;
                if (IsSealableGlass(c))
                    px[i] = wall;
            }
        }

        static Color SampleWallColor(Color[] px, int w, int h)
        {
            var x0 = w / 3;
            var x1 = (2 * w) / 3;
            var y0 = h / 4;
            var y1 = (2 * h) / 3;
            var r = 0f;
            var g = 0f;
            var b = 0f;
            var n = 0;
            for (var y = y0; y < y1; y++)
            for (var x = x0; x < x1; x++)
            {
                var c = px[y * w + x];
                if (c.a < 0.85f)
                    continue;
                if (RoomDollhouseArt.IsDollhouseChromaKey(c))
                    continue;
                if (IsFurnitureLike(c))
                    continue;
                Color.RGBToHSV(c, out _, out var s, out var v);
                if (s > 0.45f || v < 0.25f || v > 0.92f)
                    continue;
                r += c.r;
                g += c.g;
                b += c.b;
                n++;
            }

            if (n == 0)
                return new Color(0.58f, 0.48f, 0.38f, 1f);
            return new Color(r / n, g / n, b / n, 1f);
        }

        static bool IsSealableGlass(Color c)
        {
            if (c.a < 0.15f)
                return true;
            if (RoomDollhouseArt.IsDollhouseChromaKey(c))
                return true;
            if (c.b > 0.55f && c.b > c.r + 0.08f && c.b >= c.g - 0.02f && c.g > 0.30f)
                return true;
            Color.RGBToHSV(c, out _, out var s, out var v);
            if (v <= 0.36f && s <= 0.28f && c.b >= c.r - 0.06f)
                return true;
            return false;
        }

        static bool IsFurnitureLike(Color c)
        {
            if (c.a < 0.15f)
                return false;
            if (c.g > c.r + 0.08f && c.g > c.b + 0.08f && c.g > 0.22f)
                return true;
            if (c.r > c.g + 0.08f && c.r > c.b + 0.08f && c.r > 0.22f && c.g > 0.10f)
                return true;
            return false;
        }

        static Color[] ReadPixels(Texture2D tex)
        {
            try
            {
                return tex.GetPixels();
            }
            catch (UnityException)
            {
                return ReadPixelsViaRenderTexture(tex);
            }
        }

        static Color[] ReadPixelsViaRenderTexture(Texture2D tex)
        {
            var previous = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0f, 0f, tex.width, tex.height), 0, 0);
                copy.Apply(false, false);
                var pixels = copy.GetPixels();
                DestroyObject(copy);
                return pixels;
            }
            catch (UnityException)
            {
                return null;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        static void DestroyObject(Object obj)
        {
            if (obj == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(obj);
            else
                Object.DestroyImmediate(obj);
        }

        readonly struct CacheKey
        {
            readonly string TypeId;
            readonly AtriumStackRole AtriumRole;
            readonly bool LeftExterior;
            readonly bool RightExterior;
            readonly int ArtVariant;

            public CacheKey(
                string typeId,
                AtriumStackRole atriumRole,
                bool leftExterior,
                bool rightExterior,
                int artVariant)
            {
                TypeId = typeId ?? "";
                AtriumRole = atriumRole;
                LeftExterior = leftExterior;
                RightExterior = rightExterior;
                ArtVariant = artVariant;
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    var hash = TypeId.GetHashCode();
                    hash = (hash * 397) ^ (int)AtriumRole;
                    hash = (hash * 397) ^ (LeftExterior ? 1 : 0);
                    hash = (hash * 397) ^ (RightExterior ? 1 : 0);
                    hash = (hash * 397) ^ ArtVariant;
                    return hash;
                }
            }

            public override bool Equals(object obj) => obj is CacheKey other && Equals(other);

            bool Equals(CacheKey other) =>
                TypeId == other.TypeId &&
                AtriumRole == other.AtriumRole &&
                LeftExterior == other.LeftExterior &&
                RightExterior == other.RightExterior &&
                ArtVariant == other.ArtVariant;
        }
    }
}
