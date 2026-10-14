using System.Collections.Generic;
using ArrowCanvas.Content;
using ArrowCanvas.Puzzle;
using ArrowCanvas.Services;
using NUnit.Framework;
using UnityEngine;

namespace ArrowCanvas.Tests
{
    /// <summary>Validates the bundled campaign exactly as the game loads it (Resources + checksum verification).</summary>
    public class CampaignContentTests
    {
        private static LevelData Load(int n)
        {
            var asset = Resources.Load<TextAsset>(CampaignPlan.ResourcePath(n));
            Assert.NotNull(asset, $"Level {n} is not bundled");
            var level = ContentRepository.ParseLevel(asset.text);
            Assert.NotNull(level, $"Level {n} failed to parse or checksum");
            return level;
        }

        [Test]
        public void Exactly200CampaignLevels_AreBundled()
        {
            var all = Resources.LoadAll<TextAsset>("Levels/Campaign");
            Assert.AreEqual(CampaignPlan.TotalLevels, all.Length);
            for (int n = 1; n <= CampaignPlan.TotalLevels; n++) Load(n);
        }

        [Test]
        public void EveryCampaignLevel_IsValidAndSolvable()
        {
            for (int n = 1; n <= CampaignPlan.TotalLevels; n++)
            {
                var level = Load(n);
                var report = LevelValidator.Validate(level);
                Assert.IsTrue(report.IsValid, $"Level {n}: {report}");
                Assert.IsTrue(report.Solve.Solvable, $"Level {n} unsolvable");
                Assert.IsTrue(PuzzleSolver.VerifySequence(LevelConversion.CreateBoard(level), level.verifiedSolution), $"Level {n} stored solution");
            }
        }

        [Test]
        public void DifficultyPattern_MatchesSpecification()
        {
            var pattern = new[]
            {
                DifficultyTier.Beginner, DifficultyTier.Beginner, DifficultyTier.Intermediate, DifficultyTier.Intermediate,
                DifficultyTier.Intermediate, DifficultyTier.Advanced, DifficultyTier.Advanced, DifficultyTier.Expert
            };
            for (int chapter = 0; chapter < 24; chapter++)
            {
                int start = 9 + chapter * 8;
                Assert.AreEqual(start, CampaignPlan.ChapterStartLevel(chapter));
                for (int offset = 0; offset < 8; offset++)
                {
                    var level = Load(start + offset);
                    Assert.AreEqual(pattern[offset], level.Tier, $"Level {start + offset}");
                    Assert.AreEqual(chapter, level.chapterIndex);
                }
            }
            for (int n = 1; n <= 8; n++) Assert.AreEqual(-1, Load(n).chapterIndex, "levels 1-8 are the introduction");
        }

        [Test]
        public void TwentyFivePictureMilestones_AtLevel8AndEachChapterFinale()
        {
            var expected = new List<int> { 8 };
            for (int c = 0; c < 24; c++) expected.Add(16 + c * 8);
            var actual = new List<int>();
            var ids = new HashSet<string>();
            for (int n = 1; n <= CampaignPlan.TotalLevels; n++)
            {
                var level = Load(n);
                if (!level.IsPicture) continue;
                actual.Add(n);
                Assert.IsTrue(ids.Add(level.pictureId), $"picture {level.pictureId} used twice");
            }
            CollectionAssert.AreEqual(expected, actual);
            Assert.AreEqual(25, ids.Count);
        }

        [Test]
        public void PictureLevels_FitTheirSilhouette()
        {
            var catalog = ContentTestUtil.Catalog();
            for (int n = 8; n <= CampaignPlan.TotalLevels; n += 8)
            {
                var level = Load(n);
                Assert.IsTrue(level.IsPicture);
                Assert.NotNull(catalog.Find(level.pictureId), $"L{n} picture not in catalog");
                var mask = new bool[level.width * level.height];
                for (int i = 0; i < mask.Length; i++) mask[i] = level.pictureMask[i] == '1';
                var occupied = new bool[mask.Length];
                foreach (var a in level.arrows)
                    for (int i = 0; i + 1 < a.path.Length; i += 2)
                    {
                        int idx = a.path[i + 1] * level.width + a.path[i];
                        Assert.IsTrue(mask[idx], $"L{n}: arrow {a.id} leaves the silhouette");
                        occupied[idx] = true;
                    }
                Assert.GreaterOrEqual(PictureMasks.CoveragePercent(mask, occupied), 85, $"L{n} silhouette coverage");
            }
        }

        [Test]
        public void NoDuplicateLevels()
        {
            var seen = new Dictionary<string, int>();
            for (int n = 1; n <= CampaignPlan.TotalLevels; n++)
            {
                var level = Load(n);
                Assert.IsFalse(seen.ContainsKey(level.checksum), $"Level {n} duplicates level {(seen.ContainsKey(level.checksum) ? seen[level.checksum] : 0)}");
                seen[level.checksum] = n;
            }
        }

        [Test]
        public void DifficultyGrowsAcrossChapters_AndEarlyExpertIsEasierThanLateLevels()
        {
            int ChapterMean(int c)
            {
                int sum = 0;
                for (int o = 0; o < 8; o++) sum += Load(9 + c * 8 + o).difficulty.score;
                return sum / 8;
            }
            Assert.Less(ChapterMean(0), ChapterMean(12));
            Assert.Less(ChapterMean(12), ChapterMean(23));
            Assert.Less(Load(16).difficulty.score, Load(200).difficulty.score);
            Assert.Less(Load(16).difficulty.score, Load(193).difficulty.score, "Level 16 (early expert) must be easier than late beginner levels");
        }

        [Test]
        public void DailyFallbacks_AreBundledAndValid()
        {
            var all = Resources.LoadAll<TextAsset>(ContentRepository.DailyFallbackFolder);
            Assert.GreaterOrEqual(all.Length, 7);
            foreach (var t in all)
            {
                var level = ContentRepository.ParseLevel(t.text);
                Assert.NotNull(level);
                Assert.IsTrue(LevelValidator.Validate(level).IsValid, t.name);
            }
        }

        [Test]
        public void LocalizationTables_CoverEveryPictureChapterAndTutorial()
        {
            var loc = new LocalizationManager(null, "en");
            foreach (var p in PictureCatalogDefaults.Campaign) Assert.IsTrue(loc.Has(PictureCatalogDefaults.NameKey(p.Id)), p.Id);
            for (int c = 0; c < 24; c++) Assert.IsTrue(loc.Has("chapter.name." + c));
            for (int n = 1; n <= 8; n++) Assert.IsTrue(loc.Has(CampaignPlan.TutorialKey(n)));
            foreach (var a in Economy.AchievementRules.All) Assert.IsTrue(loc.Has(a.NameKey) && loc.Has(a.DescriptionKey), a.Id);
        }
    }
}
