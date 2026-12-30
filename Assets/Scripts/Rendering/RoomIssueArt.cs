using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Issue tiles for rooms. Loads Resources/Art/Hud/issue_{power,water,illness,price}.
    /// </summary>
    public static class RoomIssueArt
    {
        public const string ResourcesRoot = "Art/Hud/";
        public const float PixelsPerUnit = 128f;

        static readonly Dictionary<RoomIssue, Sprite> Sprites = new();
        static readonly List<Texture2D> Owned = new();

        public static Sprite GetSprite(RoomIssue issue)
        {
            if (issue is not (RoomIssue.Power or RoomIssue.Water or RoomIssue.Illness or RoomIssue.Price))
                return null;
            if (Sprites.TryGetValue(issue, out var cached) && cached != null)
                return cached;

            var tex = LoadTexture(ResourcePath(issue));
            if (tex == null)
                return null;

            var sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            Sprites[issue] = sprite;
            return sprite;
        }

        public static string ResourcePath(RoomIssue issue) => issue switch
        {
            RoomIssue.Power => ResourcesRoot + "issue_power",
            RoomIssue.Water => ResourcesRoot + "issue_water",
            RoomIssue.Illness => ResourcesRoot + "issue_illness",
            RoomIssue.Price => ResourcesRoot + "issue_price",
            _ => null
        };

        public static void ResetCache()
        {
            Sprites.Clear();
            for (var i = 0; i < Owned.Count; i++)
            {
                var tex = Owned[i];
                if (tex == null) continue;
                if (Application.isPlaying) Object.Destroy(tex);
                else Object.DestroyImmediate(tex);
            }

            Owned.Clear();
        }

        static Texture2D LoadTexture(string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;

            var bytesAsset = Resources.Load<TextAsset>(path);
            var png = bytesAsset != null ? bytesAsset.bytes : null;
            if (png != null && png.Length >= 32)
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = path
                };
                if (tex.LoadImage(png, false))
                {
                    Owned.Add(tex);
                    return tex;
                }

                if (Application.isPlaying) Object.Destroy(tex);
                else Object.DestroyImmediate(tex);
                return null;
            }

            return Resources.Load<Texture2D>(path);
        }
    }
}
