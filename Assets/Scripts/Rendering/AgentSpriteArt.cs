using System;
using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    public enum AgentDressTier
    {
        Basic,
        Mid,
        Upper
    }

    /// <summary>
    /// Loads horizontal walk strips from Resources and slices 4-frame cycles.
    /// </summary>
    public static class AgentSpriteArt
    {
        public const string ResourceRoot = "Art/Agents/";
        /// <summary>Walk cycle length. New strips are 6 columns; walk still uses 0–3.</summary>
        public const int WalkFrameCount = 4;
        /// <summary>Column count for the current 6-pose character strips (walk + talk).</summary>
        public const int SheetColumnCount = 6;
        /// <summary>Passing/neutral pose in the walk strip.</summary>
        public const int IdleFrameIndex = 1;
        public const float PixelsPerUnit = 128f;
        public const float TargetHeightCells = 1.15f;
        public const float DefaultFootLift = 61f / PixelsPerUnit;
        /// <summary>
        /// Extra Y offset after foot alignment. Positive sinks into the floor; negative lifts
        /// onto the dollhouse slab (cell.y is the cell bottom, not the top of the floor board).
        /// </summary>
        public const float ExtraFootSinkPixels = -8f;
        public static float ExtraFootSinkWorld => ExtraFootSinkPixels / PixelsPerUnit;

        public static Func<string, Sprite> LoadSpriteForTests;

        static readonly Dictionary<string, Sprite> SheetCache = new();
        static readonly Dictionary<(string key, int frame), Sprite> FrameCache = new();
        static readonly Dictionary<int, float> FootLiftCache = new();

        public static AgentDressTier DressTierFromWealth(WealthBand wealth) => wealth switch
        {
            WealthBand.Street or WealthBand.Basic => AgentDressTier.Basic,
            WealthBand.Mid => AgentDressTier.Mid,
            WealthBand.Upper or WealthBand.Premium => AgentDressTier.Upper,
            _ => AgentDressTier.Basic
        };

        const int SheetRoleCount = (int)AgentRole.Doctor + 1;
        const int SheetGenderCount = (int)AgentGender.Female + 1;
        const int SheetWealthCount = (int)WealthBand.Premium + 1;
        static readonly string[] SheetKeyCache = CreateSheetKeyCache();

        static string[] CreateSheetKeyCache()
        {
            var cache = new string[SheetRoleCount * SheetGenderCount * SheetWealthCount];
            for (var r = 0; r < SheetRoleCount; r++)
            for (var g = 0; g < SheetGenderCount; g++)
            for (var w = 0; w < SheetWealthCount; w++)
                cache[(r * SheetGenderCount + g) * SheetWealthCount + w] =
                    BuildSheetKey((AgentRole)r, (AgentGender)g, (WealthBand)w);
            return cache;
        }

        public static string ResolveSheetKey(AgentRole role, AgentGender gender, WealthBand wealth)
        {
            var r = (int)role;
            var g = (int)gender;
            var w = (int)wealth;
            if ((uint)r < SheetRoleCount && (uint)g < SheetGenderCount && (uint)w < SheetWealthCount)
                return SheetKeyCache[(r * SheetGenderCount + g) * SheetWealthCount + w];
            return BuildSheetKey(role, gender, wealth);
        }

        static string BuildSheetKey(AgentRole role, AgentGender gender, WealthBand wealth)
        {
            var genderSlug = gender == AgentGender.Female ? "female" : "male";
            if (role == AgentRole.Criminal)
                return $"criminal_{genderSlug}";

            if (!TryRoleSlug(role, out var roleSlug))
                return null;

            if (role is AgentRole.Maid or AgentRole.Handyman or AgentRole.Security or AgentRole.Doctor)
                return $"{roleSlug}_{genderSlug}_uniform";

            var tier = DressTierSlug(DressTierFromWealth(wealth));
            return $"{roleSlug}_{genderSlug}_{tier}";
        }

        public static string ResourcePath(string sheetKey) =>
            string.IsNullOrEmpty(sheetKey) ? null : ResourceRoot + sheetKey;

        public static Sprite GetSheet(string sheetKey)
        {
            if (string.IsNullOrEmpty(sheetKey)) return null;

            var path = ResourcePath(sheetKey);
            if (string.IsNullOrEmpty(path)) return null;

            if (SheetCache.TryGetValue(path, out var cached) && cached != null)
                return cached;

            var loaded = LoadStripSprite(path);
            if (loaded != null)
                SheetCache[path] = loaded;
            return loaded;
        }

        public static Sprite GetWalkFrame(string sheetKey, int frameIndex)
        {
            if (string.IsNullOrEmpty(sheetKey)) return null;

            var frame = ((frameIndex % WalkFrameCount) + WalkFrameCount) % WalkFrameCount;
            var cacheKey = (sheetKey, frame);
            if (FrameCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            var sheet = GetSheet(sheetKey);
            if (sheet == null) return null;

            var sliced = SliceWalkFrame(sheet, frame);
            if (sliced != null)
            {
                FrameCache[cacheKey] = sliced;
                FootLiftCache[sliced.GetInstanceID()] = ComputeFootLiftFromPixels(sliced);
            }
            return sliced;
        }

        public static float ScaleForTargetHeight(Sprite frameSprite)
        {
            if (frameSprite == null) return 1f;
            var bounds = frameSprite.bounds;
            var height = bounds.max.y - bounds.min.y;
            if (height <= 0.001f)
                height = bounds.size.y;
            if (height <= 0.001f) return 1f;
            return TargetHeightCells / height;
        }

        /// <summary>World-space distance from pivot (bottom-center) up to the lowest visible pixel row.</summary>
        public static float FootLiftFromPivot(Sprite frameSprite)
        {
            if (frameSprite == null) return 0f;

            var key = frameSprite.GetInstanceID();
            if (FootLiftCache.TryGetValue(key, out var cached))
                return cached;

            // Prefer a readable pixel scan: Unity sprite meshes for sparse test / keyed
            // art often report a tiny non-zero bounds.min.y that is not the foot row.
            var lift = ComputeFootLiftFromPixels(frameSprite);
            if (lift <= 0.001f)
                lift = frameSprite.bounds.min.y;
            if (lift <= 0.001f)
                lift = DefaultFootLift;
            FootLiftCache[key] = lift;
            return lift;
        }

        public static void ResetForTests()
        {
            LoadSpriteForTests = null;
            SheetCache.Clear();
            FrameCache.Clear();
            FootLiftCache.Clear();
        }

        static bool TryRoleSlug(AgentRole role, out string slug)
        {
            slug = role switch
            {
                AgentRole.OfficeWorker => "office_worker",
                AgentRole.HotelGuest => "hotel_guest",
                AgentRole.CondoResident => "condo_resident",
                AgentRole.StreetVisitor => "street_visitor",
                AgentRole.EventVisitor => "event_visitor",
                AgentRole.Maid => "maid",
                AgentRole.Handyman => "handyman",
                AgentRole.Security => "security",
                AgentRole.Doctor => "doctor",
                _ => null
            };
            return slug != null;
        }

        static string DressTierSlug(AgentDressTier tier) => tier switch
        {
            AgentDressTier.Mid => "mid",
            AgentDressTier.Upper => "upper",
            _ => "basic"
        };

        static Sprite LoadStripSprite(string resourcePath)
        {
            if (LoadSpriteForTests != null)
                return LoadSpriteForTests(resourcePath);

            var tex = LoadTexture(resourcePath);
            if (tex == null) return null;

            return Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0f, 0f),
                PixelsPerUnit);
        }

        static Sprite SliceWalkFrame(Sprite sheet, int frameIndex)
        {
            if (sheet?.texture == null) return null;

            var columns = FrameColumns(sheet.texture.width, sheet.texture.height);
            var frameWidth = sheet.texture.width / columns;
            if (frameWidth <= 0) return null;

            var rect = new Rect(frameIndex * frameWidth, 0f, frameWidth, sheet.texture.height);
            return Sprite.Create(
                sheet.texture,
                rect,
                new Vector2(0.5f, 0f),
                PixelsPerUnit);
        }

        /// <summary>
        /// New character strips are 6 columns (≈128px tall). Legacy Resources strips are 4 columns taller.
        /// </summary>
        public static int FrameColumns(int width, int height)
        {
            if (width <= 0) return WalkFrameCount;
            if (width % SheetColumnCount == 0 && (width % WalkFrameCount != 0 || height <= 160))
                return SheetColumnCount;
            if (width % WalkFrameCount == 0)
                return WalkFrameCount;
            return WalkFrameCount;
        }

        static Texture2D LoadTexture(string resourcePath)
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
                    return CopyTexture(srcTex);
                }
            }

            if (png == null || png.Length < 32) return null;

            var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = resourcePath
            };
            if (!decoded.LoadImage(png, false))
            {
                UnityEngine.Object.Destroy(decoded);
                return null;
            }

            KeyFlatBackground(decoded);
            return decoded;
        }

        static void KeyFlatBackground(Texture2D tex, byte threshold = 240)
        {
            if (tex == null) return;

            var pixels = tex.GetPixels32();
            var width = tex.width;
            var height = tex.height;
            var count = pixels.Length;
            var visited = new bool[count];
            var queue = new Queue<int>();

            void Consider(int x, int y)
            {
                if ((uint)x >= (uint)width || (uint)y >= (uint)height) return;
                var i = y * width + x;
                if (visited[i]) return;
                if (!IsBackgroundKey(pixels[i], threshold)) return;
                visited[i] = true;
                queue.Enqueue(i);
            }

            for (var x = 0; x < width; x++)
            {
                Consider(x, 0);
                Consider(x, height - 1);
            }

            for (var y = 0; y < height; y++)
            {
                Consider(0, y);
                Consider(width - 1, y);
            }

            while (queue.Count > 0)
            {
                var i = queue.Dequeue();
                var x = i % width;
                var y = i / width;
                Consider(x + 1, y);
                Consider(x - 1, y);
                Consider(x, y + 1);
                Consider(x, y - 1);
            }

            for (var i = 0; i < count; i++)
            {
                if (!visited[i] || pixels[i].a == 0) continue;
                var p = pixels[i];
                p.a = 0;
                pixels[i] = p;
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
        }

        /// <summary>
        /// The only delete color is hot magenta. Transparent pixels are a flood
        /// path so edge magenta still clears. White, gray, cream, and pink stay;
        /// those are shirts, aprons, and coats.
        /// </summary>
        static bool IsBackgroundKey(Color32 p, byte threshold)
        {
            _ = threshold;
            if (p.a == 0) return true;
            return p.r >= 190 && p.b >= 140 && p.g <= 60
                && p.r >= p.g + 90 && p.b >= p.g + 60;
        }

        static float ComputeFootLiftFromPixels(Sprite frameSprite)
        {
            var tex = frameSprite.texture;
            if (tex == null || !tex.isReadable) return 0f;

            var rect = frameSprite.textureRect;
            var x0 = Mathf.FloorToInt(rect.xMin);
            var x1 = Mathf.FloorToInt(rect.xMax);
            var y0 = Mathf.FloorToInt(rect.yMin);
            var y1 = Mathf.FloorToInt(rect.yMax);
            if (x1 <= x0 || y1 <= y0) return 0f;

            Color32[] pixels;
            try
            {
                pixels = tex.GetPixels32();
            }
            catch (UnityException)
            {
                return 0f;
            }

            var width = tex.width;
            var footRow = y0;
            for (var y = y0; y < y1; y++)
            {
                for (var x = x0; x < x1; x++)
                {
                    if (pixels[y * width + x].a <= 32) continue;
                    footRow = y;
                    goto foundFoot;
                }
            }

            foundFoot:
            var liftPixels = footRow - y0;
            var ppu = frameSprite.pixelsPerUnit > 0.01f
                ? frameSprite.pixelsPerUnit
                : PixelsPerUnit;
            return liftPixels / ppu;
        }

        static Texture2D CopyTexture(Texture2D srcTex)
        {
            if (srcTex == null) return null;
            try
            {
                var copy = new Texture2D(srcTex.width, srcTex.height, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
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
