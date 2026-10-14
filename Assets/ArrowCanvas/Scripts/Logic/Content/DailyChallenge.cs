using System;
using System.Collections.Generic;
using System.Globalization;
using ArrowCanvas.Common;
using ArrowCanvas.Puzzle;

namespace ArrowCanvas.Content
{
    /// <summary>
    /// Deterministic daily puzzle identity: local calendar date (yyyy-MM-dd) + fixed salt + generator version, hashed
    /// with FNV-1a and fed to the integer PCG32 generator. The same date and version always produce the same puzzle
    /// on every device. The local date is used deliberately so that the puzzle changes at the player's midnight;
    /// offline apps cannot fully prevent device-clock manipulation, which is accepted.
    /// </summary>
    public static class DailyChallenge
    {
        public const string Salt = "ArrowCanvas.Daily|7f3a9c";
        public const int GeneratorVersion = LevelGenerator.Version;
        public const int MaxGenerationRetries = 4;
        public const string DateFormat = "yyyy-MM-dd";

        public static string DateKey(DateTime localDate) => localDate.ToString(DateFormat, CultureInfo.InvariantCulture);

        public static bool TryParseDateKey(string key, out DateTime date) =>
            DateTime.TryParseExact(key, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

        public static ulong Seed(string dateKey, int generatorVersion, int retry) =>
            Fnv1a.Hash64($"{Salt}|{dateKey}|v{generatorVersion}|r{retry}");

        public static DifficultyTier TierFor(DayOfWeek day)
        {
            switch (day)
            {
                case DayOfWeek.Monday: return DifficultyTier.Beginner;
                case DayOfWeek.Tuesday: return DifficultyTier.Intermediate;
                case DayOfWeek.Wednesday: return DifficultyTier.Advanced;
                case DayOfWeek.Thursday: return DifficultyTier.Intermediate;
                case DayOfWeek.Friday: return DifficultyTier.Advanced;
                case DayOfWeek.Saturday: return DifficultyTier.Expert;
                default: return DifficultyTier.SpecialPicture;
            }
        }

        public static GeneratorSettings SettingsFor(DifficultyTier tier)
        {
            var s = new GeneratorSettings { MinLength = 2, MaxAttempts = 8 };
            switch (tier)
            {
                case DifficultyTier.Beginner:
                    s.Width = 9; s.Height = 12; s.MaxLength = 5; s.TurnPercent = 25; s.TargetFillPercent = 70; s.MinFillPercent = 55;
                    s.OutwardBiasPercent = 30; s.MinLongestChain = 3;
                    break;
                case DifficultyTier.Intermediate:
                    s.Width = 11; s.Height = 14; s.MaxLength = 6; s.TurnPercent = 35; s.TargetFillPercent = 80; s.MinFillPercent = 65;
                    s.MinLongestChain = 5;
                    break;
                case DifficultyTier.Advanced:
                    s.Width = 13; s.Height = 16; s.MaxLength = 7; s.TurnPercent = 45; s.TargetFillPercent = 88; s.MinFillPercent = 72;
                    s.MinLongestChain = 7;
                    break;
                case DifficultyTier.Expert:
                    s.Width = 15; s.Height = 19; s.MaxLength = 8; s.TurnPercent = 55; s.TargetFillPercent = 93; s.MinFillPercent = 78;
                    s.MinLongestChain = 9; s.MaxInitialFreePercent = 40;
                    break;
                default: // Special Picture: size decided by the silhouette
                    s.Width = 14; s.Height = 14; s.MaxLength = 5; s.TurnPercent = 45; s.TargetFillPercent = 97; s.MinFillPercent = 80;
                    s.MinLongestChain = 6; s.FillHolesWithTailExtension = true;
                    break;
            }
            return s;
        }

        public const int PictureTargetCells = 230;

        public static int PictureIndexFor(string dateKey, int pictureCount) =>
            pictureCount <= 0 ? -1 : (int)(Fnv1a.Hash32("picture|" + dateKey) % (uint)pictureCount);

        /// <summary>
        /// Creates the daily level. Bounded retries with derived seeds; if all fail, a deterministic bundled fallback is
        /// returned (picked by date hash) so the same date never yields a different puzzle.
        /// </summary>
        public static LevelData Create(string dateKey, PictureCatalogData catalog, IReadOnlyList<LevelData> fallbacks,
            out bool usedFallback)
        {
            if (!TryParseDateKey(dateKey, out var date)) throw new ArgumentException($"Invalid date key '{dateKey}'.");
            var tier = TierFor(date.DayOfWeek);
            var settings = SettingsFor(tier);
            string pictureId = string.Empty;

            if (tier == DifficultyTier.SpecialPicture)
            {
                int index = PictureIndexFor(dateKey, catalog?.pictures?.Length ?? 0);
                if (index >= 0)
                {
                    var def = catalog.pictures[index];
                    pictureId = def.id;
                    CampaignBuilder.FitPictureBoard(settings, def, PictureTargetCells);
                }
                else
                {
                    tier = DifficultyTier.Expert; // no catalog available: degrade gracefully to a normal hard puzzle
                    settings = SettingsFor(tier);
                }
            }

            for (int retry = 0; retry < MaxGenerationRetries; retry++)
            {
                ulong seed = Seed(dateKey, GeneratorVersion, retry);
                var result = LevelGenerator.Generate(settings, seed);
                if (!result.Success || result.RemovalOrder.Length == 0) continue;
                usedFallback = false;
                return LevelGenerator.ToLevelData(result, settings, "daily_" + dateKey, LevelMode.Daily, 0, tier, -1,
                    unchecked((long)seed), pictureId);
            }

            usedFallback = true;
            if (fallbacks == null || fallbacks.Count == 0)
                throw new InvalidOperationException("Daily generation failed and no fallback levels are bundled.");
            var fb = fallbacks[(int)(Fnv1a.Hash32("fallback|" + dateKey) % (uint)fallbacks.Count)];
            var copy = new LevelData
            {
                schemaVersion = fb.schemaVersion, generatorVersion = fb.generatorVersion, id = "daily_" + dateKey,
                mode = (int)LevelMode.Daily, tier = fb.tier, chapterIndex = -1, width = fb.width, height = fb.height,
                seed = fb.seed, pictureId = fb.pictureId, pictureMask = fb.pictureMask, arrows = fb.arrows,
                obstacles = fb.obstacles, difficulty = fb.difficulty, verifiedSolution = fb.verifiedSolution, checksum = fb.checksum
            };
            return copy;
        }
    }

    public static class StreakCalculator
    {
        /// <summary>
        /// Current streak of consecutive completed dates ending today, or ending yesterday if today is not yet done
        /// (the streak is still alive until today's date passes).
        /// </summary>
        public static int Current(IEnumerable<string> completedDateKeys, DateTime today)
        {
            var set = new HashSet<string>(completedDateKeys ?? Array.Empty<string>());
            var day = today.Date;
            if (!set.Contains(DailyChallenge.DateKey(day))) day = day.AddDays(-1);
            int streak = 0;
            while (set.Contains(DailyChallenge.DateKey(day)))
            {
                streak++;
                day = day.AddDays(-1);
            }
            return streak;
        }

        public static int Longest(IEnumerable<string> completedDateKeys)
        {
            var dates = new List<DateTime>();
            foreach (var k in completedDateKeys ?? Array.Empty<string>())
                if (DailyChallenge.TryParseDateKey(k, out var d)) dates.Add(d.Date);
            dates.Sort();
            int best = 0, run = 0;
            DateTime? prev = null;
            foreach (var d in dates)
            {
                if (prev.HasValue && d == prev.Value) continue;
                run = prev.HasValue && (d - prev.Value).Days == 1 ? run + 1 : 1;
                if (run > best) best = run;
                prev = d;
            }
            return best;
        }
    }
}
