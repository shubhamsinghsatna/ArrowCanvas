using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ArrowCanvas.Content;
using ArrowCanvas.Puzzle;
using UnityEditor;
using UnityEngine;

namespace ArrowCanvas.EditorTools
{
    /// <summary>
    /// Bulk validation of every bundled level: count, schema, checksum, geometry, solvability (gameplay solver), the
    /// mandatory difficulty pattern, picture milestones and silhouette coverage, duplicates and difficulty trend.
    /// Writes Docs/CONTENT_VALIDATION.md. Run from the menu or CI (-executeMethod ...RunFromCommandLine).
    /// </summary>
    public static class ContentValidationReport
    {
        public const string ReportPath = "Docs/CONTENT_VALIDATION.md";
        public const int MinPictureCoveragePercent = 85;

        public sealed class Result
        {
            public int LevelsFound;
            public readonly List<string> Errors = new List<string>();
            public readonly List<string> Warnings = new List<string>();
            public bool Passed => Errors.Count == 0 && LevelsFound == CampaignPlan.TotalLevels;
        }

        [MenuItem("ArrowCanvas/Content/Validate All Content", priority = 22)]
        public static void RunMenu()
        {
            var r = Run();
            EditorUtility.DisplayDialog("Content validation",
                r.Passed ? $"PASSED: {r.LevelsFound} levels valid ({r.Warnings.Count} warnings)." : $"FAILED: {r.Errors.Count} errors. See {ReportPath}.", "OK");
        }

        public static void RunFromCommandLine()
        {
            var r = Run();
            EditorApplication.Exit(r.Passed ? 0 : 1);
        }

        public static Result Run()
        {
            var result = new Result();
            var levels = new LevelData[CampaignPlan.TotalLevels + 1];
            var checksums = new Dictionary<string, int>();
            var catalog = SilhouetteImporter.LoadCatalogFromDisk();
            var table = new StringBuilder();
            var chapterScores = new List<int>[CampaignPlan.ChapterCount];

            for (int n = 1; n <= CampaignPlan.TotalLevels; n++)
            {
                string path = $"{BulkLevelGenerator.CampaignFolder}/level_{n:000}.json";
                if (!File.Exists(path))
                {
                    result.Errors.Add($"L{n}: file missing ({path}).");
                    continue;
                }
                LevelData level;
                try { level = JsonUtility.FromJson<LevelData>(File.ReadAllText(path)); }
                catch (Exception e)
                {
                    result.Errors.Add($"L{n}: unreadable JSON ({e.Message}).");
                    continue;
                }
                result.LevelsFound++;
                levels[n] = level;

                var report = LevelValidator.Validate(level);
                foreach (var e in report.Errors) result.Errors.Add($"L{n}: {e}");
                foreach (var w in report.Warnings) result.Warnings.Add($"L{n}: {w}");
                if (level.levelNumber != n) result.Errors.Add($"L{n}: levelNumber field is {level.levelNumber}.");
                if (level.id != CampaignPlan.LevelId(n)) result.Errors.Add($"L{n}: id '{level.id}' != '{CampaignPlan.LevelId(n)}'.");

                var slot = CampaignPlan.GetSlot(n);
                var expectedTier = slot.IsTutorial ? DifficultyTier.Beginner : slot.Tier;
                if (level.Tier != expectedTier) result.Errors.Add($"L{n}: tier {level.Tier} breaks the pattern (expected {expectedTier}).");
                if (level.chapterIndex != slot.ChapterIndex) result.Errors.Add($"L{n}: chapter {level.chapterIndex} != {slot.ChapterIndex}.");

                if (slot.IsPicture)
                {
                    var expectedId = PictureCatalogDefaults.Campaign[slot.PictureIndex].Id;
                    if (level.pictureId != expectedId) result.Errors.Add($"L{n}: picture '{level.pictureId}' expected '{expectedId}'.");
                    int coverage = PictureCoverage(level);
                    if (coverage < MinPictureCoveragePercent) result.Errors.Add($"L{n}: silhouette coverage {coverage}% < {MinPictureCoveragePercent}%.");
                    if (catalog?.Find(level.pictureId) == null) result.Errors.Add($"L{n}: picture '{level.pictureId}' not in catalog.");
                }
                else if (level.IsPicture) result.Errors.Add($"L{n}: unexpected picture level.");

                if (!string.IsNullOrEmpty(level.checksum))
                {
                    if (checksums.TryGetValue(level.checksum, out int other)) result.Errors.Add($"L{n}: duplicate of level {other}.");
                    else checksums[level.checksum] = n;
                }
                if (!slot.IsTutorial) (chapterScores[slot.ChapterIndex] ??= new List<int>()).Add(level.difficulty.score);
                table.AppendLine($"| {n} | {level.Tier} | {level.width}x{level.height} | {level.arrows.Length} | {level.difficulty.longestChain} | {level.difficulty.score} | {(report.Solve != null && report.Solve.Solvable ? "yes" : "NO")} | {level.pictureId} |");
            }

            CheckNearDuplicates(levels, result);
            CheckDifficultyTrend(chapterScores, result);

            var sb = new StringBuilder();
            sb.AppendLine("# Content Validation Report");
            sb.AppendLine();
            sb.AppendLine($"Run: {DateTime.Now:yyyy-MM-dd HH:mm}  ");
            sb.AppendLine($"Levels found: **{result.LevelsFound}/{CampaignPlan.TotalLevels}**  ");
            sb.AppendLine($"Result: **{(result.Passed ? "PASSED" : "FAILED")}** ({result.Errors.Count} errors, {result.Warnings.Count} warnings)");
            sb.AppendLine();
            if (result.Errors.Count > 0)
            {
                sb.AppendLine("## Errors");
                foreach (var e in result.Errors) sb.AppendLine("- " + e);
                sb.AppendLine();
            }
            if (result.Warnings.Count > 0)
            {
                sb.AppendLine("## Warnings");
                foreach (var w in result.Warnings) sb.AppendLine("- " + w);
                sb.AppendLine();
            }
            sb.AppendLine("## Chapter difficulty (mean solver score)");
            sb.AppendLine();
            for (int c = 0; c < chapterScores.Length; c++)
                if (chapterScores[c] != null) sb.AppendLine($"- Chapter {c + 1}: {Mean(chapterScores[c])}  (B {chapterScores[c][0]}, E {chapterScores[c][chapterScores[c].Count - 1]})");
            sb.AppendLine();
            sb.AppendLine("## Levels");
            sb.AppendLine();
            sb.AppendLine("| Level | Tier | Board | Arrows | Chain | Score | Solvable | Picture |");
            sb.AppendLine("|---:|---|---|---:|---:|---:|---|---|");
            sb.Append(table);
            Directory.CreateDirectory("Docs");
            File.WriteAllText(ReportPath, sb.ToString());
            Debug.Log($"[Validation] {(result.Passed ? "PASSED" : "FAILED")}: {result.LevelsFound} levels, {result.Errors.Count} errors, {result.Warnings.Count} warnings.");
            foreach (var e in result.Errors) Debug.LogError("[Validation] " + e);
            return result;
        }

        /// <summary>Intersection-over-union between the occupied cells and the silhouette mask.</summary>
        public static int PictureCoverage(LevelData level)
        {
            if (string.IsNullOrEmpty(level.pictureMask)) return 0;
            var mask = new bool[level.width * level.height];
            for (int i = 0; i < mask.Length; i++) mask[i] = level.pictureMask[i] == '1';
            var occupied = new bool[mask.Length];
            foreach (var a in level.arrows)
                for (int i = 0; i + 1 < a.path.Length; i += 2) occupied[a.path[i + 1] * level.width + a.path[i]] = true;
            return PictureMasks.CoveragePercent(mask, occupied);
        }

        private static void CheckNearDuplicates(LevelData[] levels, Result result)
        {
            for (int a = 1; a < levels.Length; a++)
            {
                if (levels[a] == null) continue;
                for (int b = a + 1; b < levels.Length; b++)
                {
                    if (levels[b] == null || levels[a].width != levels[b].width || levels[a].height != levels[b].height) continue;
                    int sim = HeadSimilarity(levels[a], levels[b]);
                    if (sim >= 80) result.Errors.Add($"L{a} and L{b} are near-duplicates ({sim}% matching arrowheads).");
                }
            }
        }

        private static int HeadSimilarity(LevelData x, LevelData y)
        {
            var set = new HashSet<long>();
            foreach (var a in x.arrows) set.Add(HeadKey(a));
            int common = 0;
            foreach (var a in y.arrows) if (set.Contains(HeadKey(a))) common++;
            int max = Math.Max(x.arrows.Length, y.arrows.Length);
            return max == 0 ? 0 : common * 100 / max;
        }

        private static long HeadKey(ArrowData a)
        {
            int n = a.path.Length;
            return ((long)a.path[n - 2] << 32) | ((long)a.path[n - 1] << 8) | (uint)a.head;
        }

        private static void CheckDifficultyTrend(List<int>[] chapters, Result result)
        {
            int prevMean = -1;
            for (int c = 0; c < chapters.Length; c++)
            {
                var s = chapters[c];
                if (s == null || s.Count < CampaignPlan.ChapterSize) continue;
                int beginner = (s[0] + s[1]) / 2;
                int advanced = (s[5] + s[6]) / 2;
                if (advanced <= beginner) result.Warnings.Add($"Chapter {c + 1}: advanced levels are not harder than beginner levels ({advanced} <= {beginner}).");
                int mean = Mean(s);
                if (prevMean >= 0 && mean + 25 < prevMean) result.Warnings.Add($"Chapter {c + 1}: mean score {mean} drops below previous chapter ({prevMean}).");
                prevMean = mean;
            }
            // Early experts must remain far easier than the final levels.
            if (chapters[0] != null && chapters[23] != null && chapters[0][7] >= chapters[23][0])
                result.Errors.Add("Chapter 1 Expert is not easier than Chapter 24 Beginner.");
        }

        private static int Mean(List<int> v)
        {
            if (v == null || v.Count == 0) return 0;
            long s = 0;
            foreach (var x in v) s += x;
            return (int)(s / v.Count);
        }
    }
}
