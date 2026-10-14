using System.Collections.Generic;
using ArrowCanvas.Content;
using ArrowCanvas.Puzzle;
using NUnit.Framework;
using UnityEngine;

namespace ArrowCanvas.Tests
{
    public class GeneratorTests
    {
        private static IEnumerable<DifficultyTier> Tiers()
        {
            yield return DifficultyTier.Beginner;
            yield return DifficultyTier.Intermediate;
            yield return DifficultyTier.Advanced;
            yield return DifficultyTier.Expert;
        }

        [Test]
        public void ManyGeneratedPuzzles_PerTier_AreValidAndSolvable([ValueSource(nameof(Tiers))] DifficultyTier tier)
        {
            var settings = DailyChallenge.SettingsFor(tier);
            for (ulong seed = 1; seed <= 25; seed++)
            {
                var result = LevelGenerator.Generate(settings, seed * 7919UL);
                Assert.Greater(result.Arrows.Count, 0, $"seed {seed} produced nothing");
                Assert.AreEqual(result.Arrows.Count, result.RemovalOrder.Length, $"seed {seed}: no verified solution");
                var level = LevelGenerator.ToLevelData(result, settings, "t", LevelMode.Daily, 0, tier, -1, (long)seed);
                var report = LevelValidator.Validate(level);
                Assert.IsTrue(report.IsValid, $"seed {seed}: {report}");
                Assert.IsTrue(report.Solve.Solvable);
                Assert.IsTrue(PuzzleSolver.VerifySequence(LevelConversion.CreateBoard(level), level.verifiedSolution));
            }
        }

        [Test]
        public void SameSeed_IsReproducible()
        {
            var settings = DailyChallenge.SettingsFor(DifficultyTier.Advanced);
            var a = LevelGenerator.ToLevelData(LevelGenerator.Generate(settings, 424242UL), settings, "a", LevelMode.Daily, 0, DifficultyTier.Advanced, -1, 1);
            var b = LevelGenerator.ToLevelData(LevelGenerator.Generate(settings, 424242UL), settings, "a", LevelMode.Daily, 0, DifficultyTier.Advanced, -1, 1);
            Assert.AreEqual(a.checksum, b.checksum);
            Assert.AreEqual(JsonUtility.ToJson(a), JsonUtility.ToJson(b));
        }

        [Test]
        public void DifferentSeeds_ProduceDifferentPuzzles()
        {
            var settings = DailyChallenge.SettingsFor(DifficultyTier.Intermediate);
            var seen = new HashSet<string>();
            for (ulong s = 100; s < 130; s++)
            {
                var level = LevelGenerator.ToLevelData(LevelGenerator.Generate(settings, s), settings, "x", LevelMode.Daily, 0, DifficultyTier.Intermediate, -1, 0);
                Assert.IsTrue(seen.Add(level.checksum), $"duplicate puzzle for seed {s}");
            }
        }

        [Test]
        public void GeneratedBoards_AreCollisionFreeAndInsideMask()
        {
            var catalog = ContentTestUtil.Catalog();
            var def = catalog.Find("butterfly");
            Assert.NotNull(def, "picture catalog must contain the butterfly");
            var settings = DailyChallenge.SettingsFor(DifficultyTier.SpecialPicture);
            CampaignBuilder.FitPictureBoard(settings, def, 200);
            var result = LevelGenerator.Generate(settings, 99UL);
            var occupied = new bool[settings.Width * settings.Height];
            foreach (var arrow in result.Arrows)
                for (int i = 0; i < arrow.Length; i++)
                {
                    int idx = arrow[i].Y * settings.Width + arrow[i].X;
                    Assert.IsFalse(occupied[idx], "two arrows share a cell");
                    Assert.IsTrue(settings.Mask[idx], $"cell {arrow[i]} outside the silhouette");
                    occupied[idx] = true;
                }
            Assert.GreaterOrEqual(PictureMasks.CoveragePercent(settings.Mask, occupied), 85, "silhouette must stay recognisable");
        }

        [Test]
        public void Generator_RespectsBoundedAttempts_OnImpossibleTargets()
        {
            var settings = new GeneratorSettings { Width = 4, Height = 4, MinArrows = 50, MaxAttempts = 3 };
            var result = LevelGenerator.Generate(settings, 5UL);
            Assert.IsFalse(result.Success);
            Assert.AreEqual(3, result.AttemptsUsed);
            StringAssert.Contains("rejected", result.Diagnostics);
        }

        [Test]
        public void Prng_IsDeterministicAndUnbiasedEnough()
        {
            var a = new Common.DeterministicRandom(1234UL);
            var b = new Common.DeterministicRandom(1234UL);
            var buckets = new int[10];
            for (int i = 0; i < 10000; i++)
            {
                int x = a.Next(10);
                Assert.AreEqual(x, b.Next(10));
                buckets[x]++;
            }
            foreach (var count in buckets) Assert.That(count, Is.InRange(850, 1150));
        }

        [Test]
        public void Fnv1a_MatchesReferenceVectors()
        {
            Assert.AreEqual(0x811C9DC5u, Common.Fnv1a.Hash32(""));
            Assert.AreEqual(0xE40C292Cu, Common.Fnv1a.Hash32("a"));
            Assert.AreEqual(0xCBF29CE484222325UL, Common.Fnv1a.Hash64(""));
            Assert.AreEqual(0xAF63DC4C8601EC8CUL, Common.Fnv1a.Hash64("a"));
        }
    }

    public static class ContentTestUtil
    {
        public static PictureCatalogData Catalog()
        {
            var asset = Resources.Load<TextAsset>("Pictures/picture_catalog");
            Assert.NotNull(asset, "picture catalog missing - run ArrowCanvas > Content > Import Silhouettes");
            return JsonUtility.FromJson<PictureCatalogData>(asset.text);
        }
    }
}
