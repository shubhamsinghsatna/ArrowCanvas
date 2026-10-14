using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using ArrowCanvas.Content;
using ArrowCanvas.Puzzle;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ArrowCanvas.EditorTools
{
    /// <summary>
    /// Authoring-time generation of the bundled campaign (exactly 200 levels) and the daily fallback set. The shipped
    /// game never generates campaign levels at runtime; it loads these validated files. Files can be hand-edited in
    /// the Level Editor afterwards; regeneration overwrites them, so lock edited levels in source control.
    /// </summary>
    public static class BulkLevelGenerator
    {
        public const string CampaignFolder = "Assets/ArrowCanvas/Resources/Levels/Campaign";
        public const string FallbackFolder = "Assets/ArrowCanvas/Resources/Levels/DailyFallback";
        public const string ReportPath = "Docs/CONTENT_REPORT.md";

        [MenuItem("ArrowCanvas/Content/Generate Campaign (200 levels)", priority = 21)]
        public static void GenerateCampaignMenu()
        {
            if (!EditorUtility.DisplayDialog("Generate campaign",
                    "Regenerate all 200 campaign level files? Hand-edited levels will be overwritten.", "Generate", "Cancel"))
                return;
            GenerateAll();
        }

        public static bool GenerateAll()
        {
            var catalog = SilhouetteImporter.LoadCatalogFromDisk();
            if (catalog == null)
            {
                SilhouetteImporter.ImportAll();
                catalog = SilhouetteImporter.LoadCatalogFromDisk();
            }
            Directory.CreateDirectory(CampaignFolder);
            var sw = Stopwatch.StartNew();
            var log = new StringBuilder();
            var report = new StringBuilder();
            report.AppendLine("# Campaign Content Report");
            report.AppendLine();
            report.AppendLine($"Generated with LevelGenerator v{LevelGenerator.Version} on {DateTime.Now:yyyy-MM-dd HH:mm}.");
            report.AppendLine();
            report.AppendLine("| Level | Chapter | Tier | Board | Arrows | Fill % | Chain | Free | Score | Picture |");
            report.AppendLine("|---:|---:|---|---|---:|---:|---:|---:|---:|---|");
            bool ok = true;
            try
            {
                for (int n = 1; n <= CampaignPlan.TotalLevels; n++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("ArrowCanvas", $"Generating level {n}/200", n / 200f))
                    {
                        ok = false;
                        break;
                    }
                    var level = CampaignBuilder.Build(n, catalog, log);
                    var validation = LevelValidator.Validate(level);
                    if (!validation.IsValid)
                    {
                        ok = false;
                        Debug.LogError($"[Campaign] Level {n} invalid: {validation}");
                    }
                    File.WriteAllText($"{CampaignFolder}/level_{n:000}.json", JsonUtility.ToJson(level, false));
                    var d = level.difficulty;
                    int fill = d.boardCells > 0 ? d.occupiedCells * 100 / Math.Max(1, string.IsNullOrEmpty(level.pictureMask) ? d.boardCells : CountMask(level.pictureMask)) : 0;
                    report.AppendLine($"| {n} | {(level.chapterIndex < 0 ? "Intro" : (level.chapterIndex + 1).ToString())} | {level.Tier} | {level.width}x{level.height} | {d.arrowCount} | {fill} | {d.longestChain} | {d.initiallyFree} | {d.score} | {level.pictureId} |");
                }
                GenerateDailyFallbacks(catalog);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            Directory.CreateDirectory("Docs");
            File.WriteAllText(ReportPath, report.ToString());
            AssetDatabase.Refresh();
            Debug.Log($"[Campaign] Generated 200 levels in {sw.ElapsedMilliseconds} ms. ok={ok}\n{log}");
            return ok;
        }

        private static int CountMask(string mask)
        {
            int n = 0;
            foreach (char c in mask) if (c == '1') n++;
            return n;
        }

        /// <summary>Seven verified fallback puzzles (one per weekday tier) used if runtime daily generation fails.</summary>
        public static void GenerateDailyFallbacks(PictureCatalogData catalog)
        {
            Directory.CreateDirectory(FallbackFolder);
            var tiers = new[]
            {
                DifficultyTier.Beginner, DifficultyTier.Intermediate, DifficultyTier.Advanced, DifficultyTier.Intermediate,
                DifficultyTier.Advanced, DifficultyTier.Expert, DifficultyTier.SpecialPicture
            };
            for (int i = 0; i < tiers.Length; i++)
            {
                var settings = DailyChallenge.SettingsFor(tiers[i]);
                string pictureId = string.Empty;
                if (tiers[i] == DifficultyTier.SpecialPicture && catalog != null && catalog.pictures.Length > 0)
                {
                    var def = catalog.pictures[i % catalog.pictures.Length];
                    pictureId = def.id;
                    CampaignBuilder.FitPictureBoard(settings, def, DailyChallenge.PictureTargetCells);
                }
                ulong seed = Common.Fnv1a.Hash64($"ArrowCanvas.DailyFallback|{i}");
                var result = LevelGenerator.Generate(settings, seed);
                if (result.RemovalOrder.Length == 0) throw new InvalidOperationException($"Fallback {i} failed: {result.Diagnostics}");
                var level = LevelGenerator.ToLevelData(result, settings, $"daily_fallback_{i}", LevelMode.Daily, 0, tiers[i], -1,
                    unchecked((long)seed), pictureId);
                File.WriteAllText($"{FallbackFolder}/fallback_{i}.json", JsonUtility.ToJson(level, false));
            }
        }
    }
}
