using System;

namespace ArrowCanvas.Ads
{
    public enum RewardedOutcome
    {
        /// <summary>The SDK confirmed the reward callback.</summary>
        Rewarded,
        /// <summary>The user closed the ad before earning the reward.</summary>
        DismissedEarly,
        /// <summary>No ad loaded, no network, consent not granted or SDK error.</summary>
        Unavailable
    }

    public enum AdPlacement
    {
        RewardedExtraChance,
        RewardedHint,
        RewardedDoubleCoins,
        RewardedDailyBonus,
        InterstitialLevelComplete,
        BannerMenu
    }

    /// <summary>
    /// Advertising SDK abstraction. Gameplay never depends on an implementation being available: every call must
    /// complete (callbacks always fire), and an unavailable ad never blocks progress.
    /// </summary>
    public interface IAdsService
    {
        string Name { get; }
        bool IsInitialized { get; }
        void Initialize(Action<bool> onComplete);
        bool IsRewardedReady { get; }
        void LoadRewarded();
        /// <summary>onComplete fires exactly once, on the main thread.</summary>
        void ShowRewarded(Action<RewardedOutcome> onComplete);
        bool IsInterstitialReady { get; }
        void LoadInterstitial();
        void ShowInterstitial(Action onClosed);
        void ShowBanner();
        void HideBanner();
        /// <summary>Raised while a full-screen ad is open (true) / closed (false); used to pause audio and input.</summary>
        event Action<bool> FullScreenStateChanged;
    }

    /// <summary>Used when no SDK is compiled in and not running in the editor: ads are simply never available.</summary>
    public sealed class NullAdsService : IAdsService
    {
        public string Name => "None";
        public bool IsInitialized { get; private set; }
        public void Initialize(Action<bool> onComplete) { IsInitialized = true; onComplete?.Invoke(false); }
        public bool IsRewardedReady => false;
        public void LoadRewarded() { }
        public void ShowRewarded(Action<RewardedOutcome> onComplete) => onComplete?.Invoke(RewardedOutcome.Unavailable);
        public bool IsInterstitialReady => false;
        public void LoadInterstitial() { }
        public void ShowInterstitial(Action onClosed) => onClosed?.Invoke();
        public void ShowBanner() { }
        public void HideBanner() { }
        public event Action<bool> FullScreenStateChanged { add { } remove { } }
    }
}
