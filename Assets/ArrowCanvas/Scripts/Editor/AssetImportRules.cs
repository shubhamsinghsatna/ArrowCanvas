using UnityEditor;
using UnityEngine;

namespace ArrowCanvas.EditorTools
{
    /// <summary>
    /// Import settings for the art/audio pack: UI sprites without mipmaps, ASTC-compressed textures, decompressed
    /// short SFX and streamed music. Applied automatically to anything under Assets/ArrowCanvas/Art.
    /// </summary>
    public sealed class AssetImportRules : AssetPostprocessor
    {
        private const string ArtRoot = "Assets/ArrowCanvas/Art/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.sRGBTexture = true;
            ti.isReadable = false;
            ti.spritePixelsPerUnit = 100;

            // Android formats chosen for memory: every sprite in GameConfig is resident while the game runs.
            int maxSize = 512;
            var compression = TextureImporterCompression.Compressed;
            var androidFormat = TextureImporterFormat.ASTC_6x6;
            if (assetPath.Contains("/Backgrounds/"))
            {
                maxSize = 2048;
                androidFormat = TextureImporterFormat.ASTC_8x8; // soft gradients: 2 bpp, about half of 6x6
            }
            else if (assetPath.Contains("/Reference/") || assetPath.Contains("/Publishing/") || assetPath.Contains("/Previews/")) maxSize = 1024;
            else if (assetPath.Contains("/Generated/Icons/") || assetPath.Contains("/Icons/"))
            {
                maxSize = 256;
                compression = TextureImporterCompression.CompressedHQ;
                androidFormat = TextureImporterFormat.ASTC_4x4; // white masks: crisp edges at a quarter of RGBA32
            }
            else if (assetPath.Contains("/Silhouettes/")) maxSize = 256; // shown only as small locked gallery tiles
            else if (assetPath.Contains("/Branding/")) maxSize = 1024;
            ti.maxTextureSize = maxSize;
            ti.textureCompression = compression;

            var android = ti.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = maxSize;
            android.format = androidFormat;
            ti.SetPlatformTextureSettings(android);
        }

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;
            var ai = (AudioImporter)assetImporter;
            bool music = assetPath.Contains("/Music/");
            var s = ai.defaultSampleSettings;
            if (music)
            {
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                ai.loadInBackground = true;
            }
            else
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
                ai.loadInBackground = false;
            }
            s.preloadAudioData = !music;
            ai.defaultSampleSettings = s;
            ai.forceToMono = !music;
        }
    }
}
