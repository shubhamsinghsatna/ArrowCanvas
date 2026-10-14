using System;
using System.Collections.Generic;
using System.IO;
using ArrowCanvas.Content;
using ArrowCanvas.Core;
using ArrowCanvas.Modes;
using ArrowCanvas.Puzzle;
using ArrowCanvas.Services;
using NUnit.Framework;

namespace ArrowCanvas.Tests
{
    public class DailyChallengeTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "arrowcanvas_daily_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static IReadOnlyList<LevelData> Fallbacks() => new ContentRepository().DailyFallbacks;

        [Test]
        public void SameDateAndVersion_GivesIdenticalPuzzle()
        {
            var catalog = ContentTestUtil.Catalog();
            var a = DailyChallenge.Create("2026-10-13", catalog, Fallbacks(), out _);
            var b = DailyChallenge.Create("2026-10-13", catalog, Fallbacks(), out _);
            Assert.AreEqual(a.checksum, b.checksum);
            Assert.AreEqual(a.seed, b.seed);
        }

        [Test]
        public void KnownDate_HasStableSeed()
        {
            // Guards against accidental changes to the salt/hash: changing this breaks every player's daily history.
            ulong seed = DailyChallenge.Seed("2026-01-01", 1, 0);
            Assert.AreEqual(Common.Fnv1a.Hash64("ArrowCanvas.Daily|7f3a9c|2026-01-01|v1|r0"), seed);
        }

        [Test]
        public void DifferentDates_HaveDifferentIdentity()
        {
            var catalog = ContentTestUtil.Catalog();
            var seen = new HashSet<string>();
            var start = new DateTime(2026, 3, 1);
            for (int i = 0; i < 21; i++)
            {
                var key = DailyChallenge.DateKey(start.AddDays(i));
                var level = DailyChallenge.Create(key, catalog, Fallbacks(), out bool fallback);
                Assert.IsFalse(fallback, key);
                Assert.AreEqual("daily_" + key, level.id);
                Assert.IsTrue(seen.Add(level.checksum), $"{key} repeats an earlier puzzle");
                Assert.IsTrue(LevelValidator.Validate(level).IsValid, key);
            }
        }

        [Test]
        public void WeeklyPattern_MapsDaysToTiers()
        {
            Assert.AreEqual(DifficultyTier.Beginner, DailyChallenge.TierFor(DayOfWeek.Monday));
            Assert.AreEqual(DifficultyTier.Intermediate, DailyChallenge.TierFor(DayOfWeek.Tuesday));
            Assert.AreEqual(DifficultyTier.Advanced, DailyChallenge.TierFor(DayOfWeek.Wednesday));
            Assert.AreEqual(DifficultyTier.Intermediate, DailyChallenge.TierFor(DayOfWeek.Thursday));
            Assert.AreEqual(DifficultyTier.Advanced, DailyChallenge.TierFor(DayOfWeek.Friday));
            Assert.AreEqual(DifficultyTier.Expert, DailyChallenge.TierFor(DayOfWeek.Saturday));
            Assert.AreEqual(DifficultyTier.SpecialPicture, DailyChallenge.TierFor(DayOfWeek.Sunday));
            var sunday = DailyChallenge.Create("2026-10-18", ContentTestUtil.Catalog(), Fallbacks(), out _);
            Assert.IsTrue(sunday.IsPicture, "Sunday is the Special Picture Challenge");
        }

        [Test]
        public void RestartingTheApp_DoesNotChangeTodaysPuzzle()
        {
            var clock = new ManualClock(new DateTime(2026, 10, 14, 9, 30, 0), 1_800_000_000);
            string Checksum()
            {
                var save = new SaveManager(new FileSaveStore(_dir), clock);
                save.Load();
                var manager = new DailyChallengeManager(new ContentRepository(), save, clock);
                var request = manager.Create(manager.TodayKey);
                save.Save();
                return request.Level.checksum;
            }
            string first = Checksum();
            clock.LocalNow = clock.LocalNow.AddHours(10); // later the same day, new process
            Assert.AreEqual(first, Checksum());
        }

        [Test]
        public void DateChangesAtLocalMidnight_AndHandlesDstAndLeapDays()
        {
            Assert.AreEqual("2026-03-08", DailyChallenge.DateKey(new DateTime(2026, 3, 8, 23, 59, 59)));
            Assert.AreEqual("2026-03-09", DailyChallenge.DateKey(new DateTime(2026, 3, 9, 0, 0, 1)));
            // US DST starts 2026-03-08 and Europe 2026-03-29: calendar days stay consecutive regardless of clock shifts.
            var keys = new List<string>();
            for (var d = new DateTime(2026, 3, 27); d <= new DateTime(2026, 3, 31); d = d.AddDays(1)) keys.Add(DailyChallenge.DateKey(d));
            Assert.AreEqual(5, StreakCalculator.Longest(keys));
            Assert.IsTrue(DailyChallenge.TryParseDateKey("2028-02-29", out var leap));
            Assert.AreEqual(29, leap.Day);
            Assert.IsFalse(DailyChallenge.TryParseDateKey("2027-02-29", out _));
            // Local time vs UTC kinds of the same calendar date give the same key.
            Assert.AreEqual(DailyChallenge.DateKey(new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc)),
                DailyChallenge.DateKey(new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Local)));
        }

        [Test]
        public void Streaks_CountOnlyConsecutiveDates()
        {
            var today = new DateTime(2026, 10, 13);
            var done = new List<string> { "2026-10-10", "2026-10-11", "2026-10-12" };
            Assert.AreEqual(3, StreakCalculator.Current(done, today), "streak alive until today ends");
            done.Add("2026-10-13");
            Assert.AreEqual(4, StreakCalculator.Current(done, today));
            Assert.AreEqual(0, StreakCalculator.Current(new[] { "2026-10-10" }, today), "a gap breaks the streak");
            Assert.AreEqual(4, StreakCalculator.Longest(new[] { "2026-01-01", "2026-01-02", "2026-01-04", "2026-01-05", "2026-01-06", "2026-01-07", "2026-01-07" }));
        }

        [Test]
        public void DailyRewards_AreGrantedOncePerDate()
        {
            var clock = new ManualClock(new DateTime(2026, 10, 13, 12, 0, 0), 1_800_000_000);
            var save = new SaveManager(new FileSaveStore(_dir), clock);
            save.Load();
            var events = new EventBus();
            var currency = new Progression.CurrencyManager(save, events);
            var campaign = new Progression.CampaignProgression(save);
            var rewards = new Progression.RewardManager(save, currency, campaign, new Progression.AchievementManager(save, events));
            var daily = new DailyChallengeManager(new ContentRepository(), save, clock);
            var request = daily.Create(daily.TodayKey);

            int start = currency.Coins;
            var first = rewards.CompleteDaily(request.Level, Solved(request.Level), daily.Record(daily.TodayKey));
            Assert.Greater(first.Reward.Total, 0);
            Assert.AreEqual(start + first.Reward.Total, currency.Coins);
            int afterFirst = currency.Coins;
            var second = rewards.CompleteDaily(request.Level, Solved(request.Level), daily.Record(daily.TodayKey));
            Assert.AreEqual(0, second.Reward.Total);
            Assert.AreEqual(afterFirst, currency.Coins, "replaying a completed date must not pay again");
            Assert.AreEqual(1, save.Data.stats.dailiesCompleted);
        }

        public static PuzzleSession Solved(LevelData level)
        {
            var session = new PuzzleSession(level);
            foreach (var id in PuzzleSolver.Solve(session.Board).SolutionIds) session.Tap(session.Board.IndexOfId(id));
            Assert.AreEqual(SessionState.Won, session.State);
            return session;
        }
    }
}
