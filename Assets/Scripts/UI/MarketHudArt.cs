using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// Stock-market tile for the top HUD bar. Loads Resources/Art/Hud/market
    /// (raw PNG in a .bytes TextAsset, or a Texture2D fallback).
    /// </summary>
    public static class MarketHudArt
    {
        public const string ResourcePath = "Art/Hud/market";

        static Texture2D _texture;
        static bool _ownsTexture;

        public static bool TryGetTexture(out Texture2D tex)
        {
            if (_texture != null)
            {
                tex = _texture;
                return true;
            }

            tex = Load();
            _texture = tex;
            return tex != null;
        }

        public static void ResetCache()
        {
            if (_ownsTexture && _texture != null)
            {
                if (Application.isPlaying) Object.Destroy(_texture);
                else Object.DestroyImmediate(_texture);
            }

            _texture = null;
            _ownsTexture = false;
        }

        static Texture2D Load()
        {
            var bytesAsset = Resources.Load<TextAsset>(ResourcePath);
            var png = bytesAsset != null ? bytesAsset.bytes : null;
            if (png != null && png.Length >= 32)
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = ResourcePath
                };
                if (tex.LoadImage(png, false))
                {
                    _ownsTexture = true;
                    return tex;
                }

                if (Application.isPlaying) Object.Destroy(tex);
                else Object.DestroyImmediate(tex);
                return null;
            }

            return Resources.Load<Texture2D>(ResourcePath);
        }
    }
}
