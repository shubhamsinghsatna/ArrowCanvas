using System;
using ArrowCanvas.Analytics;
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
        private readonly GameAnalytics _analytics;
        private bool _inFlight;
        private int _nonce;

        public AdRewardCoordinator(IAdsService ads, RewardLedger ledger, AdFrequencyLimiter limiter, Action persist, GameAnalytics analytics = null)
        {
            _analytics = analytics;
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
                Debug.Log($"[Ads] {placement}: already rewarded for '{contextKey}', not shown again.");
                onNotGranted?.Invoke(RewardedOutcome.Unavailable);
                return;
            }
            if (_inFlight || !_ads.IsRewardedReady)
            {
                Debug.Log($"[Ads] {placement}: no rewarded ad ready ({(_inFlight ? "another ad is showing" : "not loaded")}).");
                _ads.LoadRewarded();
                onNotGranted?.Invoke(RewardedOutcome.Unavailable);
                return;
            }
            Debug.Log($"[Ads] {placement}: showing rewarded ad.");
            _inFlight = true;
            _nonce++;
            _ads.ShowRewarded(outcome =>
            {
                _inFlight = false;
                _analytics?.RewardedAd(placement, outcome);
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
        private readonly GameAnalytics _analytics;
        private bool _bannerWanted;

        public AdPlacementController(IAdsService ads, AdFrequencyLimiter limiter, AdsConfig config, GameAnalytics analytics = null)
        {
            _analytics = analytics;
            _ads = ads;
            _limiter = limiter;
            _config = config;
        }

        /// <summary>Called after the completion dialog closed. Never during gameplay.</summary>
        public void TryShowLevelEndInterstitial(int completedCampaignLevels, Action onDone)
        {
            _limiter.LevelCompleted();
            var decision = _limiter.Check(completedCampaignLevels, true);
            Debug.Log($"[Ads] Level end: interstitial {decision}, {(_ads.IsInterstitialReady ? "ad ready" : "no ad loaded")}.");
            if (decision != InterstitialDecision.Allowed || !_ads.IsInterstitialReady)
            {
                if (decision == InterstitialDecision.Allowed) _ads.LoadInterstitial();
                onDone?.Invoke();
                return;
            }
            _limiter.InterstitialShown();
            _analytics?.InterstitialShown();
            _ads.ShowInterstitial(onDone);
        }

        /// <summary>A level ended and something else took the moment (the review prompt): count it, show no ad.</summary>
        public void LevelEndedWithoutInterstitial() => _limiter.LevelCompleted();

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
        private readonly AdsSave _save;

        /// <summary>US privacy choice ("Do not sell or share my personal information"), persisted and applied live.</summary>
        public bool DoNotSell
        {
            get => _save.doNotSell;
            set
            {
                _save.doNotSell = value;
                ApplyPrivacy();
            }
        }

        private void ApplyPrivacy()
        {
            if (Service is IAdsPrivacy privacy) privacy.ApplyPrivacy(_save.doNotSell, Config.tagForChildDirectedTreatment);
        }

        public AdsManager(MonoBehaviour host, AdsSave save, IClock clock, Action persist, GameAnalytics analytics = null)
        {
            Config = AdsConfig.Load();
            _save = save;
#if UNITY_EDITOR
            Service = new EditorMockAdsService(host, Config);
#elif ARROWCANVAS_LEVELPLAY && UNITY_ANDROID
            Service = new LevelPlayAdsService(host, Config);
#else
            Service = new NullAdsService();
#endif
            Consent = new ConsentManager(save);
            Limiter = new AdFrequencyLimiter(EffectiveFrequency(Config), save.frequency, clock);
            Rewards = new AdRewardCoordinator(Service, new RewardLedger(save.grantedTransactions), Limiter, persist, analytics);
            Placements = new AdPlacementController(Service, Limiter, Config, analytics);
            if (analytics != null && Service is IAdRevenueSource revenue)
                revenue.ImpressionRevenue += r => analytics.AdImpression(r.Network, r.Format, r.AdUnitName, r.Placement, r.RevenueUsd);
        }

        /// <summary>
        /// The configured pacing, except in development builds on a device with relaxed pacing enabled: then an
        /// interstitial may follow every completed level, so testers see one without playing ten levels first.
        /// </summary>
        public static AdFrequencyConfig EffectiveFrequency(AdsConfig config)
        {
            if (config.relaxedInterstitialPacingInDevelopmentBuilds && Debug.isDebugBuild && !Application.isEditor)
            {
                Debug.Log("[Ads] Development build: relaxed interstitial pacing (after every completed level).");
                return new AdFrequencyConfig
                {
                    minCompletedCampaignLevels = 0,
                    minLevelsBetweenInterstitials = 1,
                    minSecondsBetweenInterstitials = 0,
                    quietSecondsAfterRewarded = 0
                };
            }
            return config.frequency;
        }

        /// <summary>Consent first, then SDK init. Gameplay starts regardless; ads simply stay unavailable on failure.</summary>
        public void Start(Action<bool> onReady = null)
        {
            ApplyPrivacy(); // privacy flags must be set before the SDK initialises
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
