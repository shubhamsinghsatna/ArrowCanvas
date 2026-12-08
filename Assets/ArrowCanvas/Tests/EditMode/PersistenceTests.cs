using System;
using System.IO;
using ArrowCanvas.Content;
using ArrowCanvas.Core;
using ArrowCanvas.Persistence;
using ArrowCanvas.Progression;
using ArrowCanvas.Puzzle;
using ArrowCanvas.Services;
using NUnit.Framework;
using UnityEngine;

namespace ArrowCanvas.Tests
{
    public class PersistenceTests
    {
        private string _dir;
        private ManualClock _clock;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "arrowcanvas_save_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _clock = new ManualClock(new DateTime(2026, 10, 13, 10, 0, 0), 1_800_000_000);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private SaveManager NewManager() => new SaveManager(new FileSaveStore(_dir), _clock);

        [Test]
        public void NewProfile_HasStarterValues_AndRoundTrips()
        {
            var m = NewManager();
            m.Load();
            Assert.AreEqual(SaveLoadSource.NewProfile, m.LoadSource);
            Assert.AreEqual(Economy.EconomyRules.FreeHintsPerDay, Economy.DailyHintAllowance.Remaining(m.Data.profile, "2026-10-13"));
            m.Data.profile.coins = 777;
            m.Save();
            var again = NewManager();
            again.Load();
            Assert.AreEqual(SaveLoadSource.Primary, again.LoadSource);
            Assert.AreEqual(777, again.Data.profile.coins);
        }

        [Test]
        public void MidLevelResume_RestoresExactBoard()
        {
            var level = CampaignBuilder.Build(12, null);
            var session = new PuzzleSession(level);
            var solution = PuzzleSolver.Solve(session.Board).SolutionIds;
            for (int i = 0; i < 3; i++) session.Tap(session.Board.IndexOfId(solution[i]));
            // A blocked tap to record a mistake.
            for (int i = 0; i < session.Board.ArrowCount; i++)
                if (!session.Board.IsRemoved(i) && !session.Board.Evaluate(i).CanEscape) { session.Tap(i); break; }
            session.Tick(12345);

            var m = NewManager();
            m.Load();
            m.Data.activeBoard = session.Snapshot("campaign:12");
            m.Save();

            // Simulated process death: brand new objects read the file.
            var m2 = NewManager();
            m2.Load();
            var restored = new PuzzleSession(level);
            Assert.IsTrue(restored.TryRestore(m2.Data.activeBoard));
            Assert.AreEqual(session.Board.RemainingCount, restored.Board.RemainingCount);
            Assert.AreEqual(session.Mistakes, restored.Mistakes);
            Assert.AreEqual(12345, restored.ElapsedMs);
            CollectionAssert.AreEquivalent(session.Board.GetRemovedIds(), restored.Board.GetRemovedIds());
        }

        [Test]
        public void Resume_IsRejectedForDifferentLevelContent()
        {
            var a = CampaignBuilder.Build(12, null);
            var b = CampaignBuilder.Build(13, null);
            var snapshot = new PuzzleSession(a).Snapshot("campaign:12");
            Assert.IsFalse(new PuzzleSession(b).TryRestore(snapshot));
        }

        [Test]
        public void CorruptPrimary_RecoversFromBackup()
        {
            var m = NewManager();
            m.Load();
            m.Data.profile.coins = 500;
            m.Save();
            m.Data.profile.coins = 900;
            m.Save(); // primary = 900, backup = 500
            File.WriteAllText(Path.Combine(_dir, "arrowcanvas_save.json"), "{ this is not json");
            var m2 = NewManager();
            m2.Load();
            Assert.AreEqual(SaveLoadSource.Backup, m2.LoadSource);
            Assert.AreEqual(500, m2.Data.profile.coins);
            Assert.IsTrue(Directory.GetFiles(_dir, "*.corrupt-*").Length > 0, "corrupt file is preserved for support");
        }

        [Test]
        public void CorruptPrimaryAndBackup_StartsFreshWithoutCrashing()
        {
            File.WriteAllText(Path.Combine(_dir, "arrowcanvas_save.json"), "garbage");
            File.WriteAllText(Path.Combine(_dir, "arrowcanvas_save.json.bak"), "");
            var m = NewManager();
            Assert.DoesNotThrow(() => m.Load());
            Assert.AreEqual(SaveLoadSource.RecoveredFromCorruption, m.LoadSource);
            Assert.NotNull(m.Data.campaign);
        }

        [Test]
        public void AtomicWrite_LeavesNoTempFile()
        {
            var m = NewManager();
            m.Load();
            for (int i = 0; i < 5; i++) m.Save();
            Assert.IsFalse(File.Exists(Path.Combine(_dir, "arrowcanvas_save.json.tmp")));
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "arrowcanvas_save.json.bak")));
        }

        [Test]
        public void MigrationV1_MarksPaidRewards_AndRepairsMissingObjects()
        {
            var v1 = SaveData.CreateNew(1);
            v1.schemaVersion = 1;
            v1.campaign.levels.Add(new LevelRecord { level = 1, completed = true, stars = 3 });
            v1.pictures = null;
            v1.themes.selected = "not_a_theme";
            string json = JsonUtility.ToJson(v1).Replace("\"pictures\":{\"unlocked\":[],\"specialEditions\":[]},", "");
            File.WriteAllText(Path.Combine(_dir, "arrowcanvas_save.json"), json);
            var m = NewManager();
            m.Load();
            Assert.AreEqual(SaveData.CurrentSchemaVersion, m.Data.schemaVersion);
            var r = m.Data.campaign.Find(1);
            Assert.IsTrue(r.rewardedCompletion);
            Assert.IsTrue(r.rewardedPerfect);
            Assert.NotNull(m.Data.pictures);
            Assert.AreEqual("midnight_neon", m.Data.themes.selected);
        }

        [Test]
        public void NewerSchema_IsNotOverwrittenByOlderBuild()
        {
            var future = SaveData.CreateNew(1);
            future.schemaVersion = SaveData.CurrentSchemaVersion + 5;
            future.profile.coins = 4242;
            string path = Path.Combine(_dir, "arrowcanvas_save.json");
            File.WriteAllText(path, JsonUtility.ToJson(future));
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("newer than this build"));
            var m = NewManager();
            m.Load();
            Assert.IsTrue(m.WritesSuspended);
            m.Save();
            Assert.AreNotEqual(4242, m.Data.profile.coins);
            StringAssert.Contains("4242", File.ReadAllText(path), "future save file must stay untouched");
        }

        [Test]
        public void ExportImport_RoundTrip()
        {
            var m = NewManager();
            m.Load();
            m.Data.profile.coins = 321;
            string exported = m.ExportJson();
            m.Data.profile.coins = 0;
            Assert.IsTrue(m.ImportJson(exported, out _));
            Assert.AreEqual(321, m.Data.profile.coins);
            Assert.IsFalse(m.ImportJson("not json", out var err));
            Assert.AreEqual("invalid", err);
        }

        [Test]
        public void ReplayingCampaignLevel_NeverDuplicatesRewards()
        {
            var m = NewManager();
            m.Load();
            var events = new EventBus();
            var currency = new CurrencyManager(m, events);
            var campaign = new CampaignProgression(m);
            var rewards = new RewardManager(m, currency, campaign, new AchievementManager(m, events));
            var level = CampaignBuilder.Build(9, null);

            int start = currency.Coins;
            var first = rewards.CompleteCampaign(level, DailyChallengeTests.Solved(level));
            Assert.AreEqual(20 + 10, first.Reward.Total, "beginner + perfect bonus");
            Assert.AreEqual(start + 30, currency.Coins);
            Assert.AreEqual(3, campaign.Stars(9));
            Assert.AreEqual(10, campaign.HighestUnlocked, "next level unlocked");

            var replay = rewards.CompleteCampaign(level, DailyChallengeTests.Solved(level));
            Assert.AreEqual(0, replay.Reward.Total);
            Assert.AreEqual(start + 30, currency.Coins);
        }

        [Test]
        public void ResetProgress_KeepsSettings()
        {
            var m = NewManager();
            m.Load();
            m.Data.settings.reducedMotion = true;
            m.Data.profile.coins = 5000;
            m.ResetProgress();
            Assert.IsTrue(m.Data.settings.reducedMotion);
            Assert.AreEqual(Economy.EconomyRules.StartingCoins, m.Data.profile.coins);
        }
    }
}
