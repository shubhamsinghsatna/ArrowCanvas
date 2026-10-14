using System;
using System.Collections.Generic;

namespace ArrowCanvas.Content
{
    public enum PictureCategory
    {
        Animals = 0,
        EmojisAndSymbols = 1,
        Landmarks = 2,
        OriginalCharacters = 3,
        SpecialCollections = 4
    }

    [Serializable]
    public sealed class PictureDefinition
    {
        public string id;
        /// <summary>Localization key for the display name.</summary>
        public string nameKey;
        public int category;
        /// <summary>Asset file stem, e.g. "pic_01_cat" (mask = stem + "_mask", reveal = stem + "_reveal").</summary>
        public string assetStem;
        /// <summary>Campaign level that unlocks this picture (0 = not in campaign).</summary>
        public int campaignLevel;
        public int maskSize;
        /// <summary>maskSize x maskSize row-major '0'/'1' string, row 0 = bottom of the image.</summary>
        public string mask;

        public PictureCategory Category => (PictureCategory)category;
    }

    [Serializable]
    public sealed class PictureCatalogData
    {
        public int version = 1;
        public PictureDefinition[] pictures = Array.Empty<PictureDefinition>();

        public PictureDefinition Find(string id)
        {
            foreach (var p in pictures) if (p.id == id) return p;
            return null;
        }
    }

    /// <summary>
    /// The 25 campaign picture milestones. Level 8 introduces pictures; every chapter's final level (16, 24 ... 200)
    /// is a picture puzzle. All artwork is original (see ASSET_MANIFEST.md); no third-party characters or logos.
    /// </summary>
    public static class PictureCatalogDefaults
    {
        public struct Entry
        {
            public string Id;
            public string Stem;
            public PictureCategory Category;
            public Entry(string id, string stem, PictureCategory category) { Id = id; Stem = stem; Category = category; }
        }

        public static readonly Entry[] Campaign =
        {
            new Entry("cat", "pic_01_cat", PictureCategory.Animals),
            new Entry("heart", "pic_09_heart", PictureCategory.EmojisAndSymbols),
            new Entry("dog", "pic_02_dog", PictureCategory.Animals),
            new Entry("star", "pic_11_star", PictureCategory.EmojisAndSymbols),
            new Entry("butterfly", "pic_05_butterfly", PictureCategory.Animals),
            new Entry("rocket", "pic_12_rocket", PictureCategory.EmojisAndSymbols),
            new Entry("fox", "pic_04_fox", PictureCategory.Animals),
            new Entry("great_pyramid", "pic_17_great_pyramid", PictureCategory.Landmarks),
            new Entry("statue_of_liberty", "pic_16_statue_of_liberty", PictureCategory.Landmarks),
            new Entry("dolphin", "pic_06_dolphin", PictureCategory.Animals),
            new Entry("robot", "pic_21_robot", PictureCategory.OriginalCharacters),
            new Entry("crown", "pic_13_crown", PictureCategory.EmojisAndSymbols),
            new Entry("india_gate", "pic_18_india_gate", PictureCategory.Landmarks),
            new Entry("owl", "pic_07_owl", PictureCategory.Animals),
            new Entry("astronaut", "pic_20_astronaut", PictureCategory.OriginalCharacters),
            new Entry("eiffel_tower", "pic_15_eiffel_tower", PictureCategory.Landmarks),
            new Entry("panda", "pic_08_panda", PictureCategory.Animals),
            new Entry("wizard", "pic_22_wizard", PictureCategory.OriginalCharacters),
            new Entry("taj_mahal", "pic_14_taj_mahal", PictureCategory.Landmarks),
            new Entry("elephant", "pic_03_elephant", PictureCategory.Animals),
            new Entry("detective", "pic_23_detective", PictureCategory.OriginalCharacters),
            new Entry("colosseum", "pic_19_colosseum", PictureCategory.Landmarks),
            new Entry("explorer", "pic_24_explorer", PictureCategory.OriginalCharacters),
            new Entry("smiley_face", "pic_10_smiley_face", PictureCategory.EmojisAndSymbols),
            new Entry("superhero", "pic_25_superhero", PictureCategory.OriginalCharacters)
        };

        public static string NameKey(string id) => "picture." + id;
    }

    public static class PictureMasks
    {
        public static bool[] Parse(string mask, int size)
        {
            var result = new bool[size * size];
            for (int i = 0; i < result.Length && i < mask.Length; i++) result[i] = mask[i] == '1';
            return result;
        }

        /// <summary>
        /// Fits the silhouette's bounding box into a width x height board (aspect preserved, centred, optional margin)
        /// and marks a cell when at least <paramref name="thresholdPercent"/> of its source pixels are inside.
        /// Integer arithmetic only, so masks are identical on all devices.
        /// </summary>
        public static bool[] Fit(string mask, int size, int width, int height, int margin = 0, int thresholdPercent = 45)
        {
            var src = Parse(mask, size);
            int minX = size, minY = size, maxX = -1, maxY = -1;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    if (src[y * size + x])
                    {
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                    }
            var result = new bool[width * height];
            if (maxX < 0) return result;

            int bw = maxX - minX + 1, bh = maxY - minY + 1;
            int innerW = Math.Max(1, width - margin * 2), innerH = Math.Max(1, height - margin * 2);
            // Source pixels per board cell, as a rational number (span / cells) shared by both axes.
            int span, cells;
            if (bw * innerH >= bh * innerW) { span = bw; cells = innerW; }
            else { span = bh; cells = innerH; }
            int usedW = (bw * cells + span - 1) / span, usedH = (bh * cells + span - 1) / span;
            if (usedW > innerW) usedW = innerW;
            if (usedH > innerH) usedH = innerH;
            int offX = margin + (innerW - usedW) / 2, offY = margin + (innerH - usedH) / 2;

            for (int cy = 0; cy < usedH; cy++)
            {
                for (int cx = 0; cx < usedW; cx++)
                {
                    int sx0 = minX + cx * span / cells, sx1 = minX + (cx + 1) * span / cells;
                    int sy0 = minY + cy * span / cells, sy1 = minY + (cy + 1) * span / cells;
                    if (sx1 <= sx0) sx1 = sx0 + 1;
                    if (sy1 <= sy0) sy1 = sy0 + 1;
                    int inside = 0, total = 0;
                    for (int sy = sy0; sy < sy1 && sy < size; sy++)
                        for (int sx = sx0; sx < sx1 && sx < size; sx++)
                        {
                            total++;
                            if (src[sy * size + sx]) inside++;
                        }
                    if (total > 0 && inside * 100 >= thresholdPercent * total)
                        result[(offY + cy) * width + offX + cx] = true;
                }
            }
            RemoveIsolated(result, width, height);
            return result;
        }

        /// <summary>Drops cells with no orthogonal neighbour; they cannot host an arrow body.</summary>
        public static void RemoveIsolated(bool[] mask, int width, int height)
        {
            var copy = (bool[])mask.Clone();
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (!copy[y * width + x]) continue;
                    bool n = (x > 0 && copy[y * width + x - 1]) || (x < width - 1 && copy[y * width + x + 1]) ||
                             (y > 0 && copy[(y - 1) * width + x]) || (y < height - 1 && copy[(y + 1) * width + x]);
                    if (!n) mask[y * width + x] = false;
                }
        }

        public static int Count(bool[] mask)
        {
            int n = 0;
            foreach (var b in mask) if (b) n++;
            return n;
        }

        /// <summary>Intersection-over-union between a board's occupied cells and the target mask (0..100).</summary>
        public static int CoveragePercent(bool[] mask, IList<bool> occupied)
        {
            int inter = 0, union = 0;
            for (int i = 0; i < mask.Length; i++)
            {
                bool a = mask[i], b = occupied[i];
                if (a && b) inter++;
                if (a || b) union++;
            }
            return union == 0 ? 0 : inter * 100 / union;
        }
    }
}
