using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Whole-room dollhouse interiors. Magenta/pink chroma plates are keyed at load;
    /// callers scale a SpriteRenderer to the room's cell footprint (1 cell = 1 world unit).
    /// </summary>
    public static class RoomDollhouseArt
    {
        public const string ResourceRoot = "Art/Dollhouse/";
        public const float PixelsPerUnit = 128f;
        /// <summary>Below rooms tilemap transit (15) and stairs overlay (20).</summary>
        public const int SortingOrder = 5;

        /// <summary>Test seam: replaces Resources-backed PNG decode when set.</summary>
        public static Func<string, Sprite> LoadSpriteForTests;

        static readonly Dictionary<string, string> LeafByTypeId = new()
        {
            ["office_micro"] = "micro_office_3x1",
            ["office_studio"] = "studio_office_4x1",
            ["office_base"] = "small_office_6x1",
            // Stems match RoomSizeRebalance footprints + face leaves (_ext/_L/_R/_int).
            ["office_mid_standard"] = "mid_office_8x1",
            ["office_mid_clinic"] = "professional_suite_9x1",
            ["office_mid_team"] = "team_bay_10x1",
            ["office_upper_standard"] = "upper_office_10x1",
            ["office_upper_corner"] = "corner_suite_12x1",
            ["office_upper_floor"] = "corporate_14x1",
            ["hotel_base"] = "base_hotel_3x1",
            ["hotel_accessible"] = "accessible_hotel_3x1",
            ["hotel_mid_standard"] = "mid_standard_hotel_4x1",
            ["hotel_mid_extended"] = "mid_extended_hotel_6x1",
            ["hotel_studio"] = "studio_hotel_5x1",
            ["hotel_junior_suite"] = "junior_suite_5x1",
            ["hotel_upper_standard"] = "upper_standard_hotel_5x1",
            ["hotel_upper_king"] = "upper_king_hotel_5x1",
            ["hotel_upper_suite"] = "upper_suite_8x1",
            ["condo_studio"] = "studio_condo_4x1",
            ["condo_alcove"] = "alcove_studio_5x1",
            ["condo_base"] = "one_bedroom_condo_6x1",
            ["condo_mid_standard"] = "mid_condo_8x1",
            ["condo_mid_loft"] = "loft_condo_8x1",
            ["condo_mid_family"] = "family_condo_8x1",
            ["condo_upper_standard"] = "upper_condo_8x1",
            ["condo_upper_corner"] = "corner_condo_8x1",
            ["condo_upper_penthouse"] = "penthouse_8x1",
            ["shop_food_fast"] = "fast_food_8x1",
            ["shop_food_taco"] = "taco_counter_6x1",
            ["shop_food_chicken"] = "chicken_shack_6x1",
            ["shop_food_restaurant"] = "restaurant_10x1",
            ["shop_food_mexican"] = "mexican_restaurant_10x1",
            ["shop_food_fine"] = "fine_dining_8x1",
            ["shop_retail"] = "retail_8x1",
            ["shop_retail_gifts"] = "gag_gifts_6x1",
            ["shop_retail_shoes"] = "shoe_store_6x1",
            ["shop_retail_department"] = "department_store_12x2",
            ["service_housekeeping"] = "housekeeping_4x1",
            ["service_maintenance"] = "maintenance_4x1",
            ["service_security"] = "security_post_2x1",
            ["service_research"] = "research_lab_8x1",
            ["service_conference"] = "conference_8x1",
            ["service_event_hall"] = "event_hall_12x2",
            [TrophyRoomDisplay.RoomTypeId] = TrophyRoomDisplay.ResourceLeaf,
            ["service_mail"] = "mail_4x1",
            ["service_recycling"] = "recycling_6x1",
            ["service_loading_dock"] = "loading_dock_8x1",
            ["service_treatment"] = "treatment_6x1",
            ["service_pump"] = "pump_4x1",
            ["service_power"] = "breaker_4x1",
            ["service_clinic"] = "clinic_6x1",
            ["service_daycare"] = "daycare_6x1",
            ["service_fire_station"] = "fire_station_8x1",
            ["service_medical_center"] = "medical_center_10x2",
            ["service_trash"] = "trash_6x1",
            ["service_public_restroom"] = "public_restroom_3x1",
            ["service_office_restroom"] = "office_restroom_3x1",
            ["parking_underground"] = "underground_parking_6x1",
            ["service_valet"] = "valet_3x1",
            ["leisure_gym"] = "gym_6x1",
            ["leisure_spa"] = "spa_6x1",
            ["leisure_pool"] = "pool_8x2",
            ["leisure_bowling"] = "bowling_10x1",
            ["leisure_theater"] = "theater_8x2",
            ["leisure_casino"] = "casino_10x1",
            ["leisure_nightclub"] = "nightclub_8x1",
            ["leisure_chapel"] = "chapel_6x1",
            ["leisure_cathedral"] = "cathedral_10x2",
            ["leisure_atrium_base"] = "atrium_base_8x3",
            ["leisure_atrium_mid"] = "atrium_mid_8x3",
            ["leisure_atrium_cap"] = "atrium_cap_8x3",
            ["leisure_arcade"] = "arcade_6x1",
            ["leisure_rec_room"] = "rec_room_6x1",
            ["leisure_observation"] = "observation_10x2",
            ["leisure_sky_lounge"] = "sky_lounge_8x1",
            ["metro_station"] = "metro_station_8x3",
        };

        static readonly Dictionary<string, Sprite> SpriteCache = new();

        public static string ResourceLeaf(string typeId)
        {
            if (string.IsNullOrEmpty(typeId)) return null;
            return LeafByTypeId.TryGetValue(typeId, out var leaf) ? leaf : null;
        }

        public static string ResourceLeafForContext(string typeId, AtriumStackRole atriumRole)
        {
            _ = atriumRole;
            return ResourceLeaf(typeId);
        }

        /// <summary>
        /// Variant 1 (or unset) = base stem. Variant 2+ = <c>{stem}_v{n}</c>
        /// (e.g. <c>loft_condo_10x1_v2</c>).
        /// </summary>
        public static string VariantStem(string baseStem, int artVariant)
        {
            if (string.IsNullOrEmpty(baseStem)) return null;
            var v = artVariant <= 1 ? 1 : artVariant;
            return v <= 1 ? baseStem : $"{baseStem}_v{v}";
        }

        public static int ResolveVariant(int artVariant) => artVariant <= 0 ? 1 : artVariant;

        /// <summary>
        /// How many authored skins exist for this type (probes face <c>_ext</c> then bare stem).
        /// Always at least 1 when the type is mapped and the primary leaf exists.
        /// </summary>
        public static int CountVariants(string typeId)
        {
            var baseStem = ResourceLeaf(typeId);
            if (baseStem == null) return 0;
            if (!LeafBundleExists(baseStem)) return 0;
            var count = 1;
            for (var v = 2; v <= 8; v++)
            {
                if (!LeafBundleExists(VariantStem(baseStem, v)))
                    break;
                count = v;
            }

            return count;
        }

        public static bool LeafBundleExists(string stem)
        {
            if (string.IsNullOrEmpty(stem)) return false;
            // Face leaf preferred; fall back to legacy single plate.
            return ResourceExists(ResourceRoot + stem + "_ext")
                   || ResourceExists(ResourceRoot + stem);
        }

        static bool ResourceExists(string resourcePath)
        {
            if (LoadSpriteForTests != null)
                return LoadSpriteForTests(resourcePath) != null;
            if (Resources.Load<TextAsset>(resourcePath) != null) return true;
            if (Resources.Load<Texture2D>(resourcePath) != null) return true;
            return false;
        }

        public static string ResourcePath(string typeId, int artVariant = 1)
        {
            var leaf = VariantStem(ResourceLeaf(typeId), artVariant);
            return leaf == null ? null : ResourceRoot + leaf;
        }

        public static string ResourcePathForContext(
            string typeId, AtriumStackRole atriumRole, int artVariant = 1)
        {
            var leaf = VariantStem(ResourceLeafForContext(typeId, atriumRole), artVariant);
            return leaf == null ? null : ResourceRoot + leaf;
        }

        public static string FaceSuffix(bool leftExterior, bool rightExterior)
        {
            if (leftExterior && rightExterior) return "_ext";
            if (leftExterior) return "_L";
            if (rightExterior) return "_R";
            return "_int";
        }

        public static string ResourcePathForFaces(
            string typeId, bool leftExterior, bool rightExterior, int artVariant = 1)
        {
            var stem = VariantStem(ResourceLeaf(typeId), artVariant);
            return stem == null ? null : ResourceRoot + stem + FaceSuffix(leftExterior, rightExterior);
        }

        public static string ResourcePathForFaces(
            string typeId,
            bool leftExterior,
            bool rightExterior,
            AtriumStackRole atriumRole,
            int artVariant = 1)
        {
            var stem = VariantStem(ResourceLeafForContext(typeId, atriumRole), artVariant);
            return stem == null ? null : ResourceRoot + stem + FaceSuffix(leftExterior, rightExterior);
        }

        public static Sprite LoadSpriteAtResourcePath(string resourcePath) =>
            LoadSpriteAtResourcePath(resourcePath, default);

        public static Sprite LoadSpriteAtResourcePath(string resourcePath, Vector2Int cellSize)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            return GetOrLoadSprite(resourcePath, cellSize);
        }

        public static bool IsMapped(RoomTypeSO type)
        {
            if (type == null || type.isStairs || type.isElevatorShaft || type.isLobby ||
                type.isParkingRamp)
                return false;
            return ResourceLeaf(type.id) != null;
        }

        public static Vector3 OverlayScale(Vector2 spriteWorldSize, Vector2Int cellSize)
        {
            var sx = spriteWorldSize.x > 0.01f ? cellSize.x / spriteWorldSize.x : 1f;
            var sy = spriteWorldSize.y > 0.01f ? cellSize.y / spriteWorldSize.y : 1f;
            return new Vector3(sx, sy, 1f);
        }

        /// <summary>
        /// Parses <c>3x1</c> from leaves like <c>micro_office_3x1_ext</c> / <c>atrium_8x3_mid</c>.
        /// </summary>
        public static bool TryParseCellSizeFromLeaf(string leafOrPath, out Vector2Int cellSize)
        {
            cellSize = default;
            if (string.IsNullOrEmpty(leafOrPath)) return false;
            var leaf = leafOrPath;
            var slash = leaf.LastIndexOf('/');
            if (slash >= 0) leaf = leaf.Substring(slash + 1);
            if (leaf.EndsWith("_ext", StringComparison.Ordinal) ||
                leaf.EndsWith("_int", StringComparison.Ordinal))
                leaf = leaf.Substring(0, leaf.Length - 4);
            else if (leaf.EndsWith("_L", StringComparison.Ordinal) ||
                     leaf.EndsWith("_R", StringComparison.Ordinal))
                leaf = leaf.Substring(0, leaf.Length - 2);
            // Atrium mid faces are stem_mid_{ext|L|R|int}; strip context after face.
            if (leaf.EndsWith("_mid", StringComparison.Ordinal))
                leaf = leaf.Substring(0, leaf.Length - 4);
            // Variant skins: corporate_14x1_v2 → corporate_14x1
            leaf = Regex.Replace(leaf, @"_v\d+$", "", RegexOptions.CultureInvariant);

            var m = Regex.Match(leaf, @"(\d+)x(\d+)$", RegexOptions.CultureInvariant);
            if (!m.Success) return false;
            if (!int.TryParse(m.Groups[1].Value, out var w) ||
                !int.TryParse(m.Groups[2].Value, out var h))
                return false;
            if (w < 1 || h < 1) return false;
            cellSize = new Vector2Int(w, h);
            return true;
        }

        /// <summary>
        /// Aspect-correct cover onto cells×PPU (uniform scale + center crop).
        /// Fills the full room footprint — no large wall letterboxing that
        /// shrinks art relative to the tower. Seam flush stays in plate tools.
        /// </summary>
        public static Texture2D NormalizeToCellCanvas(Texture2D source, Vector2Int cellSize)
        {
            if (source == null || cellSize.x < 1 || cellSize.y < 1)
                return source;

            var tw = Mathf.Max(1, Mathf.RoundToInt(cellSize.x * PixelsPerUnit));
            var th = Mathf.Max(1, Mathf.RoundToInt(cellSize.y * PixelsPerUnit));
            if (source.width == tw && source.height == th)
                return source;

            Color[] srcPx;
            try
            {
                srcPx = source.GetPixels();
            }
            catch (UnityException)
            {
                return source;
            }

            var sw = source.width;
            var sh = source.height;
            var scale = Mathf.Max(tw / (float)sw, th / (float)sh);
            var rw = sw * scale;
            var rh = sh * scale;
            var x0 = (rw - tw) * 0.5f;
            var y0 = (rh - th) * 0.5f;

            var dstPx = new Color[tw * th];
            for (var y = 0; y < th; y++)
            for (var x = 0; x < tw; x++)
            {
                var sx = Mathf.Clamp(Mathf.FloorToInt((x0 + x + 0.5f) / scale), 0, sw - 1);
                var sy = Mathf.Clamp(Mathf.FloorToInt((y0 + y + 0.5f) / scale), 0, sh - 1);
                dstPx[y * tw + x] = srcPx[sy * sw + sx];
            }

            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = source.name + "_cell"
            };
            tex.SetPixels(dstPx);
            tex.Apply(false, false);
            return tex;
        }

        public static bool TrySprite(RoomInstance room, out Sprite sprite)
        {
            sprite = null;
            if (room?.Type == null || !IsMapped(room.Type)) return false;

            var variant = ResolveVariant(room.ArtVariant);
            var path = ResourcePath(room.Type.id, variant);
            if (string.IsNullOrEmpty(path)) return false;

            var cells = room.Size.x > 0 && room.Size.y > 0 ? room.Size : room.Type.size;
            sprite = GetOrLoadSprite(path, cells);
            // Fall back to primary skin if a missing vN was saved.
            if (sprite == null && variant > 1)
            {
                path = ResourcePath(room.Type.id, 1);
                sprite = GetOrLoadSprite(path, cells);
            }

            return sprite != null;
        }

        public static void ResetForTests()
        {
            LoadSpriteForTests = null;
            SpriteCache.Clear();
        }

        static Sprite GetOrLoadSprite(string resourcePath, Vector2Int cellSize)
        {
            if (LoadSpriteForTests != null)
                return LoadSpriteForTests(resourcePath);

            if (cellSize.x < 1 || cellSize.y < 1)
                TryParseCellSizeFromLeaf(resourcePath, out cellSize);

            var cacheKey = cellSize.x > 0
                ? resourcePath + "@" + cellSize.x + "x" + cellSize.y
                : resourcePath;

            if (SpriteCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            var loaded = LoadSprite(resourcePath, cellSize);
            if (loaded != null)
                SpriteCache[cacheKey] = loaded;
            return loaded;
        }

        static Sprite LoadSprite(string resourcePath, Vector2Int cellSize)
        {
            var tex = DecodeTexture(resourcePath);
            if (tex == null) return null;

            // Keep canvas size — opaque-bounds crop was re-stretching face variants
            // to different aspects and misaligning neighbor floors/ceilings.
            tex = KeyMagentaKeepCanvas(tex, destroySource: true);
            if (tex == null) return null;

            if (cellSize.x > 0 && cellSize.y > 0)
            {
                var normalized = NormalizeToCellCanvas(tex, cellSize);
                if (normalized != null && normalized != tex)
                {
                    DestroyTexture(tex);
                    tex = normalized;
                }
            }

            // Bottom-left pivot: overlay pins to the room origin. Canvas matches
            // catalog cells×PPU so OverlayScale is ~identity across face variants.
            return Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0f, 0f),
                PixelsPerUnit);
        }

        static Texture2D DecodeTexture(string resourcePath)
        {
            var bytesAsset = Resources.Load<TextAsset>(resourcePath);
            byte[] png = bytesAsset != null ? bytesAsset.bytes : null;

            if (png == null || png.Length < 32)
            {
                var srcTex = Resources.Load<Texture2D>(resourcePath);
                if (srcTex == null) return null;
                try
                {
                    png = srcTex.EncodeToPNG();
                }
                catch (UnityException)
                {
                    return SpriteTextureFromImported(srcTex);
                }
            }

            if (png == null || png.Length < 32) return null;

            var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = resourcePath
            };
            if (!decoded.LoadImage(png, false))
            {
                DestroyTexture(decoded);
                return null;
            }

            return decoded;
        }

        static Texture2D LoadTexture(string resourcePath)
        {
            var decoded = DecodeTexture(resourcePath);
            if (decoded == null) return null;
            return KeyCropMagentaPlate(decoded, destroySource: true);
        }

        /// <summary>
        /// Clear magenta plate/fringe in place — preserves width/height so cell canvases stay aligned.
        /// </summary>
        public static Texture2D KeyMagentaKeepCanvas(Texture2D source, bool destroySource)
        {
            if (source == null) return null;

            Color[] px;
            try
            {
                px = source.GetPixels();
            }
            catch (UnityException)
            {
                return source;
            }

            var w = source.width;
            var h = source.height;
            FloodKeyMagentaPlate(px, w, h);
            KeyHotMagenta(px);
            // Bright magenta glass only — do NOT scrub near-magenta fringe here;
            // that erase pass was deleting thin dark window frames.
            KeyBrightMagentaGlassOnly(px);
            // Opaque black pane fills (micro/small offices) → clear so parallax shows.
            KeyOpaqueBlackWindowPanes(px, w, h);

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = source.name
            };
            tex.SetPixels(px);
            tex.Apply(false, false);

            if (destroySource)
                DestroyTexture(source);
            return tex;
        }

        /// <summary>
        /// Clears leftover bright pink/magenta glass without touching charcoal frames
        /// or mauve/purple hotel walls (those share a magenta-ish hue but have higher G).
        /// </summary>
        static void KeyBrightMagentaGlassOnly(Color[] px)
        {
            for (var i = 0; i < px.Length; i++)
            {
                var c = px[i];
                if (c.a < 0.02f) continue;
                if (IsDollhouseChromaKey(c))
                    px[i] = Color.clear;
            }
        }

        /// <summary>
        /// Clears near-black opaque glass fills in the window band only.
        /// Requires a clear neighbor so black monitors/chairs are not punched out.
        /// </summary>
        static void KeyOpaqueBlackWindowPanes(Color[] px, int w, int h)
        {
            if (px == null || w < 8 || h < 8) return;
            var y0 = Mathf.Max(0, Mathf.RoundToInt(h * 0.10f));
            // Stop above typical desk/monitor band (~0.50–0.55).
            var y1 = Mathf.Min(h, Mathf.RoundToInt(h * 0.48f));
            for (var y = y0; y < y1; y++)
            for (var x = 0; x < w; x++)
            {
                var i = y * w + x;
                var c = px[i];
                if (c.a < 0.85f) continue;
                var max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                if (max > 0.09f) continue; // keep charcoal frames / furniture
                var clearN =
                    (x > 0 && px[i - 1].a < 0.15f) ||
                    (x + 1 < w && px[i + 1].a < 0.15f) ||
                    (y > 0 && px[i - w].a < 0.15f) ||
                    (y + 1 < h && px[i + w].a < 0.15f);
                if (!clearN) continue;
                px[i] = Color.clear;
            }
        }

        /// <summary>
        /// Strict chroma key for dollhouse plates: hot #FF00FF / generator pinks only.
        /// Broader <see cref="MenuIconArt.IsHotMagenta"/> also matches mauve hotel walls.
        /// </summary>
        public static bool IsDollhouseChromaKey(Color c)
        {
            if (c.a < 0.08f) return true;
            // Mauve plaster / cool grey walls carry more green — keep them.
            if (c.g > 0.19f) return false;
            Color.RGBToHSV(c, out var h, out var s, out var v);
            var magentaHue = h < 0.12f || h > 0.70f;
            if (!magentaHue || s < 0.40f) return false;
            // Bright hot pink / #FF00FF glass (~R203 G54 B111 needs g<=0.19).
            if (c.r >= 0.74f && v >= 0.50f
                && c.r >= c.g + 0.45f && c.b >= c.g + 0.22f && c.r >= c.b + 0.15f)
                return true;
            // Darker pink plate fringe (~R113 G10 B58). Must stay clear of mauve plaster.
            if (c.r >= 0.24f && c.g <= 0.13f && c.b >= 0.12f
                && c.r >= c.b + 0.09f && c.r >= c.g + 0.22f && c.b >= c.g + 0.07f)
                return true;
            if (c.r >= 0.85f && c.g <= 0.10f && c.b >= 0.85f)
                return true;
            return false;
        }

        /// <summary>
        /// Flood-key hot magenta/pink plates (AI chroma), scrub fringe, crop to opaque bounds.
        /// Reuses <see cref="MenuIconArt.IsHotMagenta"/> so dollhouse and menu share one detector.
        /// Prefer <see cref="KeyMagentaKeepCanvas"/> for cell-aligned dollhouse overlays.
        /// </summary>
        public static Texture2D KeyCropMagentaPlate(Texture2D source, bool destroySource)
        {
            if (source == null) return null;

            Color[] px;
            try
            {
                px = source.GetPixels();
            }
            catch (UnityException)
            {
                return source;
            }

            var w = source.width;
            var h = source.height;
            FloodKeyMagentaPlate(px, w, h);
            KeyHotMagenta(px);
            ScrubNearMagentaFringe(px, w, h);

            FindOpaqueBounds(px, w, h, out var minX, out var minY, out var maxX, out var maxY);
            if (maxX < minX || maxY < minY)
            {
                if (destroySource)
                    DestroyTexture(source);
                return null;
            }

            var cw = Mathf.Max(1, maxX - minX + 1);
            var ch = Mathf.Max(1, maxY - minY + 1);
            var cropped = new Color[cw * ch];
            for (var y = 0; y < ch; y++)
            for (var x = 0; x < cw; x++)
                cropped[y * cw + x] = px[(minY + y) * w + (minX + x)];

            KeyHotMagenta(cropped);
            ScrubNearMagentaFringe(cropped, cw, ch);

            var tex = new Texture2D(cw, ch, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = source.name
            };
            tex.SetPixels(cropped);
            tex.Apply(false, false);

            if (destroySource)
                DestroyTexture(source);
            return tex;
        }

        static void DestroyTexture(Texture2D tex)
        {
            if (tex == null) return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(tex);
            else
                UnityEngine.Object.DestroyImmediate(tex);
        }

        static void FloodKeyMagentaPlate(Color[] px, int w, int h)
        {
            var visit = new bool[w * h];
            var q = new Queue<int>();

            void TryEnq(int x, int y)
            {
                if ((uint)x >= w || (uint)y >= h) return;
                var i = y * w + x;
                if (visit[i] || !IsDollhouseChromaKey(px[i])) return;
                visit[i] = true;
                q.Enqueue(i);
            }

            for (var x = 0; x < w; x++)
            {
                TryEnq(x, 0);
                TryEnq(x, h - 1);
            }
            for (var y = 0; y < h; y++)
            {
                TryEnq(0, y);
                TryEnq(w - 1, y);
            }

            while (q.Count > 0)
            {
                var i = q.Dequeue();
                px[i] = Color.clear;
                var x = i % w;
                var y = i / w;
                TryEnq(x + 1, y);
                TryEnq(x - 1, y);
                TryEnq(x, y + 1);
                TryEnq(x, y - 1);
            }
        }

        static void KeyHotMagenta(Color[] px)
        {
            for (var i = 0; i < px.Length; i++)
            {
                if (IsDollhouseChromaKey(px[i]))
                    px[i] = Color.clear;
            }
        }

        static void ScrubNearMagentaFringe(Color[] px, int w, int h)
        {
            var copy = (Color[])px.Clone();
            for (var y = 1; y < h - 1; y++)
            for (var x = 1; x < w - 1; x++)
            {
                var i = y * w + x;
                if (copy[i].a < 0.08f) continue;
                if (!IsNearMagentaFringe(copy[i])) continue;

                var clearN =
                    copy[i - 1].a < 0.08f ||
                    copy[i + 1].a < 0.08f ||
                    copy[i - w].a < 0.08f ||
                    copy[i + w].a < 0.08f;
                if (clearN)
                    px[i] = Color.clear;
            }
        }

        static bool IsNearMagentaFringe(Color c)
        {
            if (c.a < 0.08f) return true;
            // Keep mauve hotel plaster / cool grey office walls out of fringe scrub.
            if (c.g > 0.28f) return false;
            if (c.r < 0.55f) return false;
            Color.RGBToHSV(c, out _, out var s, out var v);
            if (s < 0.45f || v < 0.45f) return false;
            return (c.r - c.g) > 0.28f && c.b > 0.30f && (c.b - c.g) > 0.15f;
        }

        static void FindOpaqueBounds(
            Color[] px, int w, int h,
            out int minX, out int minY, out int maxX, out int maxY)
        {
            minX = w;
            minY = h;
            maxX = -1;
            maxY = -1;
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                if (px[y * w + x].a < 0.08f) continue;
                if (x < minX) minX = x;
                if (y < minY) minY = y;
                if (x > maxX) maxX = x;
                if (y > maxY) maxY = y;
            }
        }

        static Texture2D SpriteTextureFromImported(Texture2D srcTex)
        {
            if (srcTex == null) return null;
            try
            {
                var copy = new Texture2D(srcTex.width, srcTex.height, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = srcTex.name
                };
                copy.SetPixels(srcTex.GetPixels());
                copy.Apply();
                return copy;
            }
            catch (UnityException)
            {
                return srcTex;
            }
        }
    }
}
