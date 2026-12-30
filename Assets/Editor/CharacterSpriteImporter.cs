using System;
using UnityEditor;
using UnityEngine;

namespace BuildATower.EditorTools
{
    /// <summary>
    /// Point-filtered 128px strips under Assets/Sprites/Characters, sliced into
    /// six bottom-center frames named {file}_0 .. {file}_5.
    /// </summary>
    public sealed class CharacterSpriteImporter : AssetPostprocessor
    {
        const int FrameCount = 6;

        void OnPreprocessTexture()
        {
            var path = assetPath.Replace('\\', '/');
            if (!path.StartsWith("Assets/Sprites/Characters/", StringComparison.Ordinal))
                return;
            if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 128f;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteExtrude = 0;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(0.5f, 0f);
            settings.filterMode = FilterMode.Point;
            settings.mipmapEnabled = false;
            settings.alphaIsTransparency = true;
            settings.wrapMode = TextureWrapMode.Clamp;
            importer.SetTextureSettings(settings);

            var platform = importer.GetDefaultPlatformTextureSettings();
            platform.textureCompression = TextureImporterCompression.Uncompressed;
            platform.crunchedCompression = false;
            importer.SetPlatformTextureSettings(platform);

            importer.GetSourceTextureWidthAndHeight(out var width, out var height);
            if (width < FrameCount || height <= 0)
                return;

            var frameWidth = width / FrameCount;
            var stem = System.IO.Path.GetFileNameWithoutExtension(path);
            var metas = new SpriteMetaData[FrameCount];
            for (var i = 0; i < FrameCount; i++)
            {
                var sliceWidth = i == FrameCount - 1 ? width - frameWidth * i : frameWidth;
                metas[i] = new SpriteMetaData
                {
                    name = stem + "_" + i,
                    rect = new Rect(i * frameWidth, 0f, sliceWidth, height),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = new Vector2(0.5f, 0f),
                    border = Vector4.zero
                };
            }

            importer.spritesheet = metas;
        }
    }
}
