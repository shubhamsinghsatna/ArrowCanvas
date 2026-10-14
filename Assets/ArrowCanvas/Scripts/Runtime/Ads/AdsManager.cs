using System;
using ArrowCanvas.Core;
using ArrowCanvas.Economy;
using ArrowCanvas.Persistence;
using UnityEngine;

namespace ArrowCanvas.Ads
{
    /// <summary>Wraps the persisted <see cref="AdFrequencyState"/> with the configured interstitial pacing rules.</summary>
    public sealed class AdFrequencyLimiter
    {
        private readonly AdFrequencyConfig _config;
        private readonly AdFrequencyState _state;
        private readonly IClock _clock;

        public AdFrequencyLimiter(AdFrequencyConfig config, AdFrequencyState state, IClock clock)
        {
            _config = config;
            _state = state;
            _clock = clock;
        }

        public InterstitialDecision Check(int completedCampaignLevels, bool atLevelCompletion) =>
            AdFrequencyRules.Evaluate(_config, _state, completedCampaignLevels, _clock.UnixNow, atLevelCompletion);

        public void LevelCompleted() => AdFrequencyRules.OnLevelCompleted(_state);
        public void InterstitialShown() => AdFrequencyRules.OnInterstitialShown(_state, _clock.UnixNow);
        public void RewardedShown() => AdFrequencyRules.OnRewardedShown(_state, _clock.UnixNow);
    }

    /// <summary>
    /// Grants rewards only after the SDK confirmed them, exactly once per transaction id (persisted), so duplicate
    /// callbacks, double taps or app restarts can never double-grant.
    /// </summary>
    public sealed class AdRewardCoordinator
    {
        private readonly IAdsService _ads;
        private readonly RewardLedger _ledger;
        private readonly AdFrequencyLimiter _limiter;
        private readonly Action _persist;
        private bool _inFlight;
        private int _nonce;

        public AdRewardCoordinator(IAdsService ads, RewardLedger ledger, AdFrequencyLimiter limiter, Action persist)
        {
            _ads = ads;
            _ledger = ledger;
            _limiter = limiter;
            _persist = persist;
        }

        public bool IsBusy => _inFlight;
        public bool IsAvailable => !_inFlight && _ads.IsRewardedReady;

        /// <param name="contextKey">Stable context (e.g. "campaign:12:chance:1"); identical requests are idempotent.</param>
        public void Request(AdPlacement placement, string contextKey, Action onGranted, Action<RewardedOutcome> onNotGranted)
        {
            string tx = $"{placement}|{contextKey}";
            if (_ledger.WasGranted(tx))
            {
                onNotGranted?.Invoke(RewardedOutcome.Unavailable);
                return;
            }
            if (_inFlight || !_ads.IsRewardedReady)
            {
                _ads.LoadRewarded();
                onNotGranted?.Invoke(RewardedOutcome.Unavailable);
                return;
            }
            _inFlight = true;
            _nonce++;
            _ads.ShowRewarded(outcome =>
            {
                _inFlight = false;
                _limiter.RewardedShown();
                if (outcome == RewardedOutcome.Rewarded && _ledger.TryMarkGranted(tx))
                {
                    onGranted?.Invoke();
                    _persist?.Invoke();
                }
                else
                {
                    _persist?.Invoke();
                    onNotGranted?.Invoke(outcome == RewardedOutcome.Rewarded ? RewardedOutcome.Unavailable : outcome);
                }
            });
        }

        public string UniqueContext(string prefix) => $"{prefix}:{DateTime.UtcNow.Ticks}:{_nonce}";
    }

    /// <summary>Decides where and when each ad format may appear.</summary>
    public sealed class AdPlacementController
    {
        private readonly IAdsService _ads;
        private readonly AdFrequencyLimiter _limiter;
        private readonly AdsConfig _config;
        private bool _bannerWanted;

        public AdPlacementController(IAdsService ads, AdFrequencyLimiter limiter, AdsConfig config)
        {
            _ads = ads;
            _limiter = limiter;
            _config = config;
        }

        /// <summary>Called after the completion dialog closed. Never during gameplay.</summary>
        public void TryShowLevelEndInterstitial(int completedCampaignLevels, Action onDone)
        {
            _limiter.LevelCompleted();
            var decision = _limiter.Check(completedCampaignLevels, true);
            if (decision != InterstitialDecision.Allowed || !_ads.IsInterstitialReady)
            {
                if (decision == InterstitialDecision.Allowed) _ads.LoadInterstitial();
                onDone?.Invoke();
                return;
            }
            _limiter.InterstitialShown();
            _ads.ShowInterstitial(onDone);
        }

        /// <summary>Banners only on menu screens with room for them, never on the gameplay board.</summary>
        public void SetMenuBannerVisible(bool visible)
        {
            visible &= _config.enableMenuBanners;
            if (visible == _bannerWanted) return;
            _bannerWanted = visible;
            if (visible) _ads.ShowBanner();
            else _ads.HideBanner();
        }
    }

    /// <summary>Composition of the advertising subsystem; safe to use before/without SDK initialisation.</summary>
    public sealed class AdsManager
    {
        public IAdsService Service { get; }
        public ConsentManager Consent { get; }
        public AdFrequencyLimiter Limiter { get; }
        public AdRewardCoordinator Rewards { get; }
        public AdPlacementController Placements { get; }
        public AdsConfig Config { get; }
        public bool Initialized => Service.IsInitialized;

        public AdsManager(MonoBehaviour host, AdsSave save, IClock clock, Action persist)
        {
            Config = AdsConfig.Load();
#if ARROWCANVAS_ADMOB && !UNITY_EDITOR
            Service = new AdMobAdsService(Config);
#elif UNITY_EDITOR
            Service = new EditorMockAdsService(host, Config);
#else
            Service = new NullAdsService();
#endif
            Consent = new ConsentManager(save);
            Limiter = new AdFrequencyLimiter(Config.frequency, save.frequency, clock);
            Rewards = new AdRewardCoordinator(Service, new RewardLedger(save.grantedTransactions), Limiter, persist);
            Placements = new AdPlacementController(Service, Limiter, Config);
        }

        /// <summary>Consent first, then SDK init. Gameplay starts regardless; ads simply stay unavailable on failure.</summary>
        public void Start(Action<bool> onReady = null)
        {
            Consent.Gather(canRequest =>
            {
                if (!canRequest)
                {
                    Debug.Log("[Ads] Consent does not allow ad requests; continuing without ads.");
                    onReady?.Invoke(false);
                    return;
                }
                Service.Initialize(ok => onReady?.Invoke(ok));
            });
        }
    }
}
