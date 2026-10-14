// Compiled only when the Google Mobile Ads Unity plugin is installed as the UPM package "com.google.ads.mobile"
// (version define in ArrowCanvas.Runtime.asmdef), or when ARROWCANVAS_ADMOB is added manually to
// Player Settings > Scripting Define Symbols after importing the .unitypackage. See Docs/ADMOB_SETUP.md.
#if ARROWCANVAS_ADMOB
using System;
using System.Collections.Generic;
using GoogleMobileAds.Api;
using UnityEngine;

namespace ArrowCanvas.Ads
{
    public sealed class AdMobAdsService : IAdsService
    {
        private readonly AdsConfig _config;
        private RewardedAd _rewarded;
        private InterstitialAd _interstitial;
        private BannerView _banner;
        private bool _loadingRewarded;
        private bool _loadingInterstitial;
        private int _rewardedRetry;
        private int _interstitialRetry;

        public AdMobAdsService(AdsConfig config) => _config = config;

        public string Name => "AdMob";
        public bool IsInitialized { get; private set; }
        public event Action<bool> FullScreenStateChanged;

        public void Initialize(Action<bool> onComplete)
        {
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            var requestConfig = new RequestConfiguration
            {
                TagForChildDirectedTreatment = _config.tagForChildDirectedTreatment
                    ? TagForChildDirectedTreatment.True
                    : TagForChildDirectedTreatment.Unspecified,
                TestDeviceIds = new List<string>(_config.testDeviceIds ?? new string[0])
            };
            MobileAds.SetRequestConfiguration(requestConfig);
            MobileAds.Initialize(status =>
            {
                IsInitialized = true;
                LoadRewarded();
                LoadInterstitial();
                onComplete?.Invoke(true);
            });
        }

        public bool IsRewardedReady => _rewarded != null && _rewarded.CanShowAd();
        public bool IsInterstitialReady => _interstitial != null && _interstitial.CanShowAd();

        public void LoadRewarded()
        {
            if (!IsInitialized || _loadingRewarded || IsRewardedReady) return;
            _loadingRewarded = true;
            RewardedAd.Load(_config.RewardedId, new AdRequest(), (ad, error) =>
            {
                _loadingRewarded = false;
                if (error != null || ad == null)
                {
                    Debug.LogWarning("[Ads] Rewarded failed to load: " + error);
                    _rewardedRetry++;
                    return; // retried lazily on next request; never blocks gameplay
                }
                _rewardedRetry = 0;
                _rewarded?.Destroy();
                _rewarded = ad;
            });
        }

        public void ShowRewarded(Action<RewardedOutcome> onComplete)
        {
            if (!IsRewardedReady)
            {
                LoadRewarded();
                onComplete?.Invoke(RewardedOutcome.Unavailable);
                return;
            }
            var ad = _rewarded;
            _rewarded = null;
            bool earned = false, finished = false;
            void Finish(RewardedOutcome outcome)
            {
                if (finished) return;
                finished = true;
                FullScreenStateChanged?.Invoke(false);
                ad.Destroy();
                LoadRewarded();
                onComplete?.Invoke(outcome);
            }
            ad.OnAdFullScreenContentOpened += () => FullScreenStateChanged?.Invoke(true);
            ad.OnAdFullScreenContentClosed += () => Finish(earned ? RewardedOutcome.Rewarded : RewardedOutcome.DismissedEarly);
            ad.OnAdFullScreenContentFailed += err =>
            {
                Debug.LogWarning("[Ads] Rewarded show failed: " + err);
                Finish(RewardedOutcome.Unavailable);
            };
            // The reward is only granted after the SDK reports it AND the ad has closed.
            ad.Show(reward => earned = true);
        }

        public void LoadInterstitial()
        {
            if (!IsInitialized || _loadingInterstitial || IsInterstitialReady) return;
            _loadingInterstitial = true;
            InterstitialAd.Load(_config.InterstitialId, new AdRequest(), (ad, error) =>
            {
                _loadingInterstitial = false;
                if (error != null || ad == null)
                {
                    Debug.LogWarning("[Ads] Interstitial failed to load: " + error);
                    _interstitialRetry++;
                    return;
                }
                _interstitialRetry = 0;
                _interstitial?.Destroy();
                _interstitial = ad;
            });
        }

        public void ShowInterstitial(Action onClosed)
        {
            if (!IsInterstitialReady)
            {
                LoadInterstitial();
                onClosed?.Invoke();
                return;
            }
            var ad = _interstitial;
            _interstitial = null;
            bool finished = false;
            void Finish()
            {
                if (finished) return;
                finished = true;
                FullScreenStateChanged?.Invoke(false);
                ad.Destroy();
                LoadInterstitial();
                onClosed?.Invoke();
            }
            ad.OnAdFullScreenContentOpened += () => FullScreenStateChanged?.Invoke(true);
            ad.OnAdFullScreenContentClosed += Finish;
            ad.OnAdFullScreenContentFailed += err => Finish();
            ad.Show();
        }

        public void ShowBanner()
        {
            if (!IsInitialized || !_config.enableMenuBanners) return;
            if (_banner == null)
            {
                var size = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth);
                _banner = new BannerView(_config.BannerId, size, AdPosition.Bottom);
                _banner.LoadAd(new AdRequest());
            }
            _banner.Show();
        }

        public void HideBanner() => _banner?.Hide();
    }
}
#endif
