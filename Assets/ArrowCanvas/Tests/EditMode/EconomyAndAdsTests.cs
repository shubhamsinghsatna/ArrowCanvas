using System;
using System.Collections.Generic;
using ArrowCanvas.Ads;
using ArrowCanvas.Core;
using ArrowCanvas.Economy;
using ArrowCanvas.Puzzle;
using NUnit.Framework;

namespace ArrowCanvas.Tests
{
    public class EconomyAndAdsTests
    {
        [Test]
        public void ReviewPrompt_AfterFiveLevels_ThenEveryThreeUntilRated()
        {
            var p = new ArrowCanvas.Persistence.PlayerProfile();
            for (int i = 0; i < 4; i++) ReviewPromptRules.OnLevelCompleted(p);
            Assert.IsFalse(ReviewPromptRules.IsDue(p), "not before the 5th completed level");
            ReviewPromptRules.OnLevelCompleted(p);
            Assert.IsTrue(ReviewPromptRules.IsDue(p), "due after the 5th");
            ReviewPromptRules.OnLater(p);
            Assert.IsFalse(ReviewPromptRules.IsDue(p));
            for (int i = 0; i < 2; i++) ReviewPromptRules.OnLevelCompleted(p);
            Assert.IsFalse(ReviewPromptRules.IsDue(p), "only 2 more levels");
            ReviewPromptRules.OnLevelCompleted(p);
            Assert.IsTrue(ReviewPromptRules.IsDue(p), "due again 3 levels after 'Later'");
            ReviewPromptRules.OnRated(p);
            for (int i = 0; i < 10; i++) ReviewPromptRules.OnLevelCompleted(p);
            Assert.IsFalse(ReviewPromptRules.IsDue(p), "never again once rated");
        }

        [Test]
        public void DailyHints_ThreeFreePerDate_ThenNone_ResetNextDay()
        {
            var profile = new Persistence.PlayerProfile();
            Assert.AreEqual(3, DailyHintAllowance.Remaining(profile, "2026-12-08"));
            for (int i = 0; i < 3; i++) Assert.IsTrue(DailyHintAllowance.TryConsume(profile, "2026-12-08"));
            Assert.AreEqual(0, DailyHintAllowance.Remaining(profile, "2026-12-08"));
            Assert.IsFalse(DailyHintAllowance.TryConsume(profile, "2026-12-08"), "the 4th hint of the day needs an ad");
            Assert.AreEqual(3, DailyHintAllowance.Remaining(profile, "2026-12-09"), "a new day brings 3 fresh hints");
            Assert.IsTrue(DailyHintAllowance.TryConsume(profile, "2026-12-09"));
            Assert.AreEqual(2, DailyHintAllowance.Remaining(profile, "2026-12-09"));
        }

        [Test]
        public void Stars_FollowDeterministicRules()
        {
            Assert.AreEqual(3, EconomyRules.Stars(0, 0, false));
            Assert.AreEqual(2, EconomyRules.Stars(1, 0, false));
            Assert.AreEqual(2, EconomyRules.Stars(0, 1, false));
            Assert.AreEqual(1, EconomyRules.Stars(1, 1, false));
            Assert.AreEqual(1, EconomyRules.Stars(2, 0, false));
            Assert.AreEqual(1, EconomyRules.Stars(0, 0, true), "continuing with an extra chance gives one star");
        }

        [Test]
        public void CompletionCoins_MatchBalancingTable()
        {
            Assert.AreEqual(20, EconomyRules.CompletionCoins(DifficultyTier.Beginner));
            Assert.AreEqual(30, EconomyRules.CompletionCoins(DifficultyTier.Intermediate));
            Assert.AreEqual(40, EconomyRules.CompletionCoins(DifficultyTier.Advanced));
            Assert.AreEqual(50, EconomyRules.CompletionCoins(DifficultyTier.Expert));
            var daily = RewardCalculator.Calculate(new CompletionInput { Mode = LevelMode.Daily, Tier = DifficultyTier.Advanced });
            Assert.AreEqual(40 + 10 + 50, daily.Total);
            var picture = RewardCalculator.Calculate(new CompletionInput { Mode = LevelMode.Campaign, Tier = DifficultyTier.Expert, IsPicture = true, Mistakes = 1 });
            Assert.AreEqual(50 + 25, picture.Total);
        }

        [Test]
        public void RewardFlags_PreventRepeats()
        {
            var r = RewardCalculator.Calculate(new CompletionInput
            {
                Mode = LevelMode.Campaign, Tier = DifficultyTier.Beginner, CompletionAlreadyRewarded = true, PerfectAlreadyRewarded = false
            });
            Assert.AreEqual(EconomyRules.PerfectBonus, r.Total, "a later first perfect clear still earns only the perfect bonus");
        }

        [Test]
        public void Interstitials_RespectAllPacingRules()
        {
            var cfg = new AdFrequencyConfig();
            var state = new AdFrequencyState { levelsSinceInterstitial = 5 };
            long now = 10_000;
            Assert.AreEqual(InterstitialDecision.TooEarlyInCampaign, AdFrequencyRules.Evaluate(cfg, state, 9, now, true));
            Assert.AreEqual(InterstitialDecision.NotAtLevelEnd, AdFrequencyRules.Evaluate(cfg, state, 50, now, false));
            Assert.AreEqual(InterstitialDecision.Allowed, AdFrequencyRules.Evaluate(cfg, state, 10, now, true));
            AdFrequencyRules.OnInterstitialShown(state, now);
            AdFrequencyRules.OnRewardedShown(state, now - 1000); // long ago: no quiet period in play
            for (int i = 0; i < 2; i++) AdFrequencyRules.OnLevelCompleted(state);
            Assert.AreEqual(InterstitialDecision.Cooldown, AdFrequencyRules.Evaluate(cfg, state, 50, now + 299, true),
                "2 levels and under 5 minutes: no ad yet");
            Assert.AreEqual(InterstitialDecision.Allowed, AdFrequencyRules.Evaluate(cfg, state, 50, now + 300, true),
                "5 minutes since the last ad is enough on its own");
            AdFrequencyRules.OnLevelCompleted(state);
            Assert.AreEqual(InterstitialDecision.Allowed, AdFrequencyRules.Evaluate(cfg, state, 50, now + 60, true),
                "3 levels since the last ad is enough on its own");
            AdFrequencyRules.OnRewardedShown(state, now + 200);
            Assert.AreEqual(InterstitialDecision.AfterRewarded, AdFrequencyRules.Evaluate(cfg, state, 50, now + 250, true));
        }

        [Test]
        public void Ledger_GrantsEachTransactionOnce()
        {
            var ledger = new RewardLedger(new List<string>());
            Assert.IsTrue(ledger.TryMarkGranted("tx1"));
            Assert.IsFalse(ledger.TryMarkGranted("tx1"));
            Assert.IsFalse(ledger.TryMarkGranted(""));
        }

        private sealed class FakeAds : IAdsService
        {
            public RewardedOutcome NextOutcome = RewardedOutcome.Rewarded;
            public bool Ready = true;
            public int Shows;
            public Action<RewardedOutcome> Pending;
            public string Name => "Fake";
            public bool IsInitialized => true;
            public void Initialize(Action<bool> onComplete) => onComplete(true);
            public bool IsRewardedReady => Ready;
            public void LoadRewarded() { }
            public void ShowRewarded(Action<RewardedOutcome> onComplete) { Shows++; Pending = onComplete; }
            public bool IsInterstitialReady => Ready;
            public void LoadInterstitial() { }
            public void ShowInterstitial(Action onClosed) { Shows++; onClosed(); }
            public void ShowBanner() { }
            public void HideBanner() { }
            public event Action<bool> FullScreenStateChanged { add { } remove { } }
            public void Complete() => Pending?.Invoke(NextOutcome);
        }

        private static (AdRewardCoordinator, FakeAds) Coordinator()
        {
            var ads = new FakeAds();
            var limiter = new AdFrequencyLimiter(new AdFrequencyConfig(), new AdFrequencyState(), new ManualClock(DateTime.Now, 1000));
            return (new AdRewardCoordinator(ads, new RewardLedger(new List<string>()), limiter, null), ads);
        }

        [Test]
        public void Reward_IsGrantedOnlyAfterSdkConfirms()
        {
            var (coord, ads) = Coordinator();
            int granted = 0;
            coord.Request(AdPlacement.RewardedHint, "ctx", () => granted++, null);
            Assert.AreEqual(0, granted, "nothing before the callback");
            Assert.IsTrue(coord.IsBusy);
            ads.Complete();
            Assert.AreEqual(1, granted);
        }

        [Test]
        public void DuplicateCallbacks_DoNotDoubleGrant()
        {
            var (coord, ads) = Coordinator();
            int granted = 0;
            coord.Request(AdPlacement.RewardedExtraChance, "lvl:1", () => granted++, null);
            ads.Complete();
            ads.Complete(); // SDK firing twice
            coord.Request(AdPlacement.RewardedExtraChance, "lvl:1", () => granted++, null); // same context again
            Assert.AreEqual(1, granted);
        }

        [Test]
        public void DismissedEarly_GivesNoReward()
        {
            var (coord, ads) = Coordinator();
            ads.NextOutcome = RewardedOutcome.DismissedEarly;
            int granted = 0;
            RewardedOutcome? reason = null;
            coord.Request(AdPlacement.RewardedDoubleCoins, "x", () => granted++, o => reason = o);
            ads.Complete();
            Assert.AreEqual(0, granted);
            Assert.AreEqual(RewardedOutcome.DismissedEarly, reason);
        }

        [Test]
        public void UnavailableAd_NeverBlocks()
        {
            var (coord, ads) = Coordinator();
            ads.Ready = false;
            bool notified = false;
            coord.Request(AdPlacement.RewardedHint, "y", () => Assert.Fail("must not grant"), o => notified = o == RewardedOutcome.Unavailable);
            Assert.IsTrue(notified, "caller is told immediately so the UI can continue");
            Assert.IsFalse(coord.IsBusy);
            var none = new NullAdsService();
            bool closed = false;
            none.ShowInterstitial(() => closed = true);
            Assert.IsTrue(closed);
        }

        [Test]
        public void Themes_AreCosmeticAndComplete()
        {
            Assert.AreEqual(6, ThemeCatalog.Themes.Length);
            foreach (var t in ThemeCatalog.Themes)
            {
                Assert.AreEqual(5, t.arrows.Length, t.id);
                Assert.IsFalse(string.IsNullOrEmpty(t.background));
            }
            Assert.AreEqual(0, ThemeCatalog.Find("midnight_neon").price);
        }
    }
}
