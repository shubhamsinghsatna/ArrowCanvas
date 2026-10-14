using System;
using System.Collections;
using UnityEngine;

namespace ArrowCanvas.Ads
{
    /// <summary>
    /// Editor stand-in for the ad SDK: simulates load latency, full-screen display, reward callbacks, early closes
    /// and no-fill, so every monetization path can be exercised without a device or network.
    /// </summary>
    public sealed class EditorMockAdsService : IAdsService
    {
        private readonly MonoBehaviour _host;
        private readonly AdsConfig _config;
        private bool _rewardedLoaded;
        private bool _interstitialLoaded;
        private bool _showing;

        public EditorMockAdsService(MonoBehaviour host, AdsConfig config)
        {
            _host = host;
            _config = config;
        }

        public string Name => "EditorMock";
        public bool IsInitialized { get; private set; }
        public bool BannerVisible { get; private set; }
        public event Action<bool> FullScreenStateChanged;

        public void Initialize(Action<bool> onComplete)
        {
            IsInitialized = true;
            LoadRewarded();
            LoadInterstitial();
            onComplete?.Invoke(true);
        }

        public bool IsRewardedReady => _rewardedLoaded && !_config.editorSimulateNoFill;
        public bool IsInterstitialReady => _interstitialLoaded && !_config.editorSimulateNoFill;

        public void LoadRewarded()
        {
            if (!_rewardedLoaded && _host != null) _host.StartCoroutine(Delay(0.3f, () => _rewardedLoaded = true));
        }

        public void LoadInterstitial()
        {
            if (!_interstitialLoaded && _host != null) _host.StartCoroutine(Delay(0.3f, () => _interstitialLoaded = true));
        }

        public void ShowRewarded(Action<RewardedOutcome> onComplete)
        {
            if (!IsRewardedReady || _showing || _host == null)
            {
                onComplete?.Invoke(RewardedOutcome.Unavailable);
                return;
            }
            _rewardedLoaded = false;
            _showing = true;
            FullScreenStateChanged?.Invoke(true);
            Debug.Log("[Ads:Mock] Showing rewarded test ad");
            _host.StartCoroutine(Delay(0.6f, () =>
            {
                _showing = false;
                FullScreenStateChanged?.Invoke(false);
                onComplete?.Invoke(_config.editorSimulateEarlyClose ? RewardedOutcome.DismissedEarly : RewardedOutcome.Rewarded);
                LoadRewarded();
            }));
        }

        public void ShowInterstitial(Action onClosed)
        {
            if (!IsInterstitialReady || _showing || _host == null)
            {
                onClosed?.Invoke();
                return;
            }
            _interstitialLoaded = false;
            _showing = true;
            FullScreenStateChanged?.Invoke(true);
            Debug.Log("[Ads:Mock] Showing interstitial test ad");
            _host.StartCoroutine(Delay(0.5f, () =>
            {
                _showing = false;
                FullScreenStateChanged?.Invoke(false);
                onClosed?.Invoke();
                LoadInterstitial();
            }));
        }

        public void ShowBanner() => BannerVisible = true;
        public void HideBanner() => BannerVisible = false;

        private static IEnumerator Delay(float seconds, Action action)
        {
            yield return new WaitForSecondsRealtime(seconds);
            action();
        }
    }
}
