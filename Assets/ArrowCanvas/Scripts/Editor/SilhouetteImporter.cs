using System.Collections.Generic;
using System.IO;
using System.Text;
using ArrowCanvas.Content;
using UnityEditor;
using UnityEngine;

namespace ArrowCanvas.EditorTools
{
    /// <summary>
    /// Converts silhouette PNG masks into resolution-independent 64x64 bit masks stored in the picture catalog.
    /// Masks are later fitted to any board size with <see cref="PictureMasks.Fit"/>. A cell is "inside" when at least
    /// half of its source pixels are opaque. Arbitrary images are NOT guaranteed to make good puzzles; review the
    /// generated level in the Level Editor and touch it up manually where packing struggles.
    /// </summary>
    public static class SilhouetteImporter
    {
        public const int MaskSize = 64;
        public const string SilhouetteFolder = "Assets/ArrowCanvas/Art/AssetPack/PicturePuzzles/Silhouettes";
        public const string CatalogPath = "Assets/ArrowCanvas/Resources/Pictures/picture_catalog.json";

        [MenuItem("ArrowCanvas/Content/Import Silhouettes -> Picture Catalog", priority = 20)]
        public static void ImportAll()
        {
            var list = new List<PictureDefinition>();
            for (int i = 0; i < PictureCatalogDefaults.Campaign.Length; i++)
            {
                var entry = PictureCatalogDefaults.Campaign[i];
                string png = $"{SilhouetteFolder}/{entry.Stem}_mask.png";
                string mask = ReadMask(png, MaskSize);
                if (mask == null)
                {
                    Debug.LogError($"[Silhouettes] Missing or unreadable mask {png}");
                    continue;
                }
                list.Add(new PictureDefinition
                {
                    id = entry.Id,
                    nameKey = PictureCatalogDefaults.NameKey(entry.Id),
                    category = (int)entry.Category,
                    assetStem = entry.Stem,
                    campaignLevel = CampaignPlan.TutorialLevels + i * CampaignPlan.ChapterSize,
                    maskSize = MaskSize,
                    mask = mask
                });
            }
            var catalog = new PictureCatalogData { version = 1, pictures = list.ToArray() };
            Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
            File.WriteAllText(CatalogPath, JsonUtility.ToJson(catalog, false));
            AssetDatabase.ImportAsset(CatalogPath);
            Debug.Log($"[Silhouettes] Wrote {list.Count} pictures to {CatalogPath}");
        }

        /// <summary>Reads a PNG from disk (no import settings needed) and returns a size x size '0'/'1' mask.</summary>
        public static string ReadMask(string path, int size)
        {
            if (!File.Exists(path)) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(path))) return null;
                var px = tex.GetPixels32(); // row 0 = bottom, matching the board's y-up convention
                int w = tex.width, h = tex.height;
                var sb = new StringBuilder(size * size);
                for (int y = 0; y < size; y++)
                {
                    int sy0 = y * h / size, sy1 = (y + 1) * h / size;
                    for (int x = 0; x < size; x++)
                    {
                        int sx0 = x * w / size, sx1 = (x + 1) * w / size;
                        int inside = 0, total = 0;
                        for (int sy = sy0; sy < sy1; sy++)
                            for (int sx = sx0; sx < sx1; sx++)
                            {
                                total++;
                                var c = px[sy * w + sx];
                                // Opaque and dark = silhouette. (Transparent background or white background both work.)
                                bool solid = c.a > 127 && (c.r + c.g + c.b) < 3 * 200;
                                if (solid) inside++;
                            }
                        sb.Append(total > 0 && inside * 2 >= total ? '1' : '0');
                    }
                }
                return sb.ToString();
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        public static PictureCatalogData LoadCatalogFromDisk()
        {
            if (!File.Exists(CatalogPath)) return null;
            return JsonUtility.FromJson<PictureCatalogData>(File.ReadAllText(CatalogPath));
        }
    }
}
