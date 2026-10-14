using UnityEditor;
using UnityEngine;

namespace ArrowCanvas.EditorTools
{
    /// <summary>
    /// Import settings for the art/audio pack: UI sprites without mipmaps, compressed backgrounds, decompressed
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

            int maxSize = 512;
            var compression = TextureImporterCompression.Compressed;
            if (assetPath.Contains("/Backgrounds/")) maxSize = 2048;
            else if (assetPath.Contains("/Reference/") || assetPath.Contains("/Publishing/") || assetPath.Contains("/Previews/")) maxSize = 1024;
            else if (assetPath.Contains("/Icons/") || assetPath.Contains("/Generated/Icons/"))
            {
                maxSize = 256;
                compression = TextureImporterCompression.Uncompressed; // tiny white masks; keep edges clean
            }
            else if (assetPath.Contains("/Branding/")) maxSize = 1024;
            ti.maxTextureSize = maxSize;
            ti.textureCompression = compression;

            var android = ti.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = maxSize;
            android.format = compression == TextureImporterCompression.Uncompressed
                ? TextureImporterFormat.RGBA32
                : TextureImporterFormat.ASTC_6x6;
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
