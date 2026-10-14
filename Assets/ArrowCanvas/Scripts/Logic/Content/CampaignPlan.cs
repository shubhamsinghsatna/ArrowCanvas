using System;
using ArrowCanvas.Common;
using ArrowCanvas.Puzzle;

namespace ArrowCanvas.Content
{
    public readonly struct LevelSlot
    {
        public readonly int LevelNumber;
        public readonly bool IsTutorial;
        /// <summary>0..23 for themed chapters, -1 for the introduction (levels 1-8).</summary>
        public readonly int ChapterIndex;
        /// <summary>Position inside the eight-level block (0..7).</summary>
        public readonly int Offset;
        public readonly DifficultyTier Tier;
        /// <summary>Index into <see cref="PictureCatalogDefaults.Campaign"/>, -1 if not a picture level.</summary>
        public readonly int PictureIndex;

        public LevelSlot(int levelNumber, bool isTutorial, int chapterIndex, int offset, DifficultyTier tier, int pictureIndex)
        {
            LevelNumber = levelNumber;
            IsTutorial = isTutorial;
            ChapterIndex = chapterIndex;
            Offset = offset;
            Tier = tier;
            PictureIndex = pictureIndex;
        }

        public bool IsPicture => PictureIndex >= 0;
    }

    /// <summary>
    /// Campaign structure: levels 1-8 are the introduction, then 24 chapters of 8 levels each using the pattern
    /// Beginner, Beginner, Intermediate, Intermediate, Intermediate, Advanced, Advanced, Expert. The tier is relative to
    /// the chapter; absolute complexity grows with the chapter index.
    /// </summary>
    public static class CampaignPlan
    {
        public const int TotalLevels = 200;
        public const int TutorialLevels = 8;
        public const int ChapterCount = 24;
        public const int ChapterSize = 8;
        public const string SeedSalt = "ArrowCanvas.Campaign";

        public static readonly DifficultyTier[] ChapterPattern =
        {
            DifficultyTier.Beginner, DifficultyTier.Beginner,
            DifficultyTier.Intermediate, DifficultyTier.Intermediate, DifficultyTier.Intermediate,
            DifficultyTier.Advanced, DifficultyTier.Advanced,
            DifficultyTier.Expert
        };

        public static int ChapterStartLevel(int chapterIndex) => TutorialLevels + 1 + chapterIndex * ChapterSize;

        public static LevelSlot GetSlot(int levelNumber)
        {
            if (levelNumber < 1 || levelNumber > TotalLevels)
                throw new ArgumentOutOfRangeException(nameof(levelNumber), $"Campaign levels are 1..{TotalLevels}.");
            if (levelNumber <= TutorialLevels)
            {
                int pic = levelNumber == TutorialLevels ? 0 : -1;
                return new LevelSlot(levelNumber, true, -1, levelNumber - 1, DifficultyTier.Beginner, pic);
            }
            int chapter = (levelNumber - TutorialLevels - 1) / ChapterSize;
            int offset = (levelNumber - TutorialLevels - 1) % ChapterSize;
            int pictureIndex = offset == ChapterSize - 1 ? chapter + 1 : -1;
            return new LevelSlot(levelNumber, false, chapter, offset, ChapterPattern[offset], pictureIndex);
        }

        public static string LevelId(int levelNumber) => $"campaign_{levelNumber:000}";
        public static string ResourcePath(int levelNumber) => $"Levels/Campaign/level_{levelNumber:000}";

        public static ulong CandidateSeed(int levelNumber, int candidate) =>
            Fnv1a.Hash64($"{SeedSalt}|g{LevelGenerator.Version}|L{levelNumber}|c{candidate}");

        public static string TutorialKey(int levelNumber) =>
            levelNumber >= 1 && levelNumber <= TutorialLevels ? $"tutorial.level{levelNumber}" : string.Empty;

        /// <summary>Generator parameters for a slot. Mask must be supplied for picture slots.</summary>
        public static GeneratorSettings GetSettings(LevelSlot slot)
        {
            var s = new GeneratorSettings { MaxAttempts = 10, FillHolesWithTailExtension = slot.IsPicture };
            if (slot.IsTutorial)
            {
                // Levels 1-3 are hand-authored (see TutorialLevels); 4-8 are small generated boards.
                switch (slot.LevelNumber)
                {
                    case 4: Set(s, 6, 7, 2, 3, 15, 55, 45); s.OutwardBiasPercent = 60; s.MaxLongestChain = 3; break;
                    case 5: Set(s, 6, 8, 2, 4, 25, 65, 50); s.OutwardBiasPercent = 40; s.MinLongestChain = 2; s.MaxLongestChain = 4; break;
                    case 6: Set(s, 8, 10, 2, 4, 30, 70, 55); s.OutwardBiasPercent = 30; s.MinLongestChain = 2; break;
                    case 7: Set(s, 7, 9, 2, 5, 35, 75, 60); s.MinLongestChain = 3; break;
                    default: Set(s, 10, 10, 2, 4, 35, 97, 80); s.MinLongestChain = 2; break; // level 8 picture
                }
                return s;
            }

            int c = slot.ChapterIndex;
            if (slot.IsPicture)
            {
                // Square board; the builder enlarges it until the silhouette holds PictureTargetCells(slot) cells.
                int size = 11 + c * 11 / 23;                       // starting size 11 .. 22
                Set(s, size, size, 2, 3 + c / 5, 35 + c, 97, 82);
                s.MinLongestChain = 4 + c / 3;
                s.MaxAttempts = 14;
                return s;
            }

            int tierIndex = (int)slot.Tier;                          // 0..2 for regular chapter levels
            int width = 7 + c * 12 / 23 + tierIndex;                 // 7 .. 21
            int height = Math.Min(26, width + width / 4 + 1);
            int maxLen = 3 + c / 3 + tierIndex;                      // 3 .. 12
            int turn = Math.Min(75, 15 + c * 2 + tierIndex * 8);
            int fill;
            switch (slot.Tier)
            {
                case DifficultyTier.Beginner: fill = Math.Min(85, 62 + c); break;
                case DifficultyTier.Intermediate: fill = Math.Min(92, 72 + c); break;
                default: fill = Math.Min(96, 80 + c); break;
            }
            Set(s, width, height, 2, maxLen, turn, fill, fill - 15);
            switch (slot.Tier)
            {
                case DifficultyTier.Beginner:
                    s.OutwardBiasPercent = Math.Max(0, 50 - c * 2);
                    s.MinInitialFreePercent = 15;
                    break;
                case DifficultyTier.Intermediate:
                    s.OutwardBiasPercent = Math.Max(0, 25 - c);
                    s.MinLongestChain = 2 + c / 6;
                    break;
                default:
                    s.MinLongestChain = 3 + c / 4;
                    s.MaxInitialFreePercent = 45;
                    break;
            }
            return s;
        }

        public const int MaxPictureBoardSize = 26;

        /// <summary>Playable cells inside the silhouette for a picture slot (grows across chapters).</summary>
        public static int PictureTargetCells(LevelSlot slot) =>
            slot.IsTutorial ? 55 : 80 + slot.ChapterIndex * 17;     // 80 .. 471

        private static void Set(GeneratorSettings s, int w, int h, int minLen, int maxLen, int turn, int fill, int minFill)
        {
            s.Width = w;
            s.Height = h;
            s.MinLength = minLen;
            s.MaxLength = maxLen;
            s.TurnPercent = turn;
            s.TargetFillPercent = fill;
            s.MinFillPercent = minFill;
        }

        /// <summary>
        /// Target difficulty score used to choose between candidates: rises across chapters and within each chapter by
        /// tier, so an early Expert stays far easier than a late one.
        /// </summary>
        public static int TargetScore(LevelSlot slot)
        {
            if (slot.IsTutorial) return 30 + slot.LevelNumber * 12;
            int chapterBase = 90 + slot.ChapterIndex * 22;
            int tierBonus;
            switch (slot.Tier)
            {
                case DifficultyTier.Beginner: tierBonus = slot.Offset * 8; break;
                case DifficultyTier.Intermediate: tierBonus = 40 + (slot.Offset - 2) * 10; break;
                case DifficultyTier.Advanced: tierBonus = 85 + (slot.Offset - 5) * 15; break;
                default: tierBonus = 130; break;
            }
            return chapterBase + tierBonus;
        }
    }
}
