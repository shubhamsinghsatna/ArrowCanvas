using System;

namespace ArrowCanvas.Economy
{
    /// <summary>Locally configurable interstitial pacing (defaults follow the monetization spec).</summary>
    [Serializable]
    public sealed class AdFrequencyConfig
    {
        /// <summary>No interstitials until the player has completed this many campaign levels.</summary>
        public int minCompletedCampaignLevels = 10;
        /// <summary>
        /// Gap between two interstitials: whichever comes first of this many completed levels or this many seconds.
        /// </summary>
        public int minLevelsBetweenInterstitials = 3;
        public int minSecondsBetweenInterstitials = 300;
        /// <summary>Do not show an interstitial within this many seconds after a rewarded ad.</summary>
        public int quietSecondsAfterRewarded = 120;
    }

    [Serializable]
    public sealed class AdFrequencyState
    {
        public int levelsSinceInterstitial;
        public long lastInterstitialUnix;
        public long lastRewardedUnix;
        public int interstitialsShown;
        public int rewardedShown;
    }

    public enum InterstitialDecision
    {
        Allowed,
        TooEarlyInCampaign,
        NotEnoughLevels,
        Cooldown,
        AfterRewarded,
        NotAtLevelEnd
    }

    public static class AdFrequencyRules
    {
        public static InterstitialDecision Evaluate(AdFrequencyConfig cfg, AdFrequencyState state, int completedCampaignLevels,
            long nowUnix, bool atLevelCompletion)
        {
            if (!atLevelCompletion) return InterstitialDecision.NotAtLevelEnd;
            if (completedCampaignLevels < cfg.minCompletedCampaignLevels) return InterstitialDecision.TooEarlyInCampaign;
            // Either gap is enough: 3 levels since the last ad, or 5 minutes since it (whichever comes first).
            bool enoughLevels = state.levelsSinceInterstitial >= cfg.minLevelsBetweenInterstitials;
            bool enoughTime = state.lastInterstitialUnix <= 0 || nowUnix - state.lastInterstitialUnix >= cfg.minSecondsBetweenInterstitials;
            if (!enoughLevels && !enoughTime) return InterstitialDecision.Cooldown;
            if (state.lastRewardedUnix > 0 && nowUnix - state.lastRewardedUnix < cfg.quietSecondsAfterRewarded)
                return InterstitialDecision.AfterRewarded;
            return InterstitialDecision.Allowed;
        }

        public static void OnLevelCompleted(AdFrequencyState state) => state.levelsSinceInterstitial++;

        public static void OnInterstitialShown(AdFrequencyState state, long nowUnix)
        {
            state.levelsSinceInterstitial = 0;
            state.lastInterstitialUnix = nowUnix;
            state.interstitialsShown++;
        }

        public static void OnRewardedShown(AdFrequencyState state, long nowUnix)
        {
            state.lastRewardedUnix = nowUnix;
            state.rewardedShown++;
        }
    }
}
