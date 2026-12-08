// Compiled only when the Ads Mediation package (com.unity.services.levelplay) is installed: the ARROWCANVAS_LEVELPLAY
// define comes from a version define in ArrowCanvas.Runtime.asmdef. See Docs/LEVELPLAY_SETUP.md.
#if ARROWCANVAS_LEVELPLAY
using System;
using System.Collections;
using Unity.Services.LevelPlay;
using UnityEngine;

namespace ArrowCanvas.Ads
{
    /// <summary>
    /// Unity LevelPlay (ad unit API, SDK 9.x) behind <see cref="IAdsService"/>. Rules kept from the rest of the ad
    /// system: every call completes (callbacks always fire), nothing blocks gameplay, rewards only come from the SDK's
    /// reward callback, and failed loads retry in the background with growing delays.
    /// </summary>
    public sealed class LevelPlayAdsService : IAdsService, IBannerLayout, IAdsPrivacy, IAdRevenueSource
    {
        private const float BannerHeightDp = 50f; // LevelPlayAdSize.BANNER (320x50)
        private const int MaxInitAttempts = 4;

        private readonly MonoBehaviour _host;
        private readonly AdsConfig _config;
        private readonly RewardedShowFlow _rewardedFlow = new RewardedShowFlow();

        private LevelPlayRewardedAd _rewarded;
        private LevelPlayInterstitialAd _interstitial;
        private LevelPlayBannerAd _banner;
        private Action _interstitialClosed;
        private Action<bool> _initCallback;
        private bool _initStarted, _rewardedLoading, _interstitialLoading;
        private bool _bannerWanted, _bannerLoaded, _bannerShowing;
        private int _initAttempts, _rewardedRetry, _interstitialRetry, _bannerRetry;

        public LevelPlayAdsService(MonoBehaviour host, AdsConfig config)
        {
            _host = host;
            _config = config;
        }

        public string Name => "LevelPlay";
        public bool IsInitialized { get; private set; }
        public event Action<bool> FullScreenStateChanged;
        public event Action BannerLayoutChanged;
        public event Action<AdRevenue> ImpressionRevenue;

        private void ReportImpression(LevelPlayImpressionData data)
        {
            if (data == null) return;
            ImpressionRevenue?.Invoke(new AdRevenue(data.AdNetwork, data.AdFormat, data.MediationAdUnitName, data.Placement, data.Revenue ?? 0d));
        }

        // ------------------------------------------------------------------ init

        public void Initialize(Action<bool> onComplete)
        {
            if (_initStarted)
            {
                onComplete?.Invoke(IsInitialized);
                return;
            }
            if (string.IsNullOrEmpty(_config.androidAppKey))
            {
                Debug.LogWarning("[Ads] LevelPlay app key missing in AdsConfig; ads disabled.");
                onComplete?.Invoke(false);
                return;
            }
            _initStarted = true;
            _initCallback = onComplete;

            if (Debug.isDebugBuild)
            {
                if (_config.adapterDebugInDevelopmentBuilds) LevelPlay.SetAdaptersDebug(true);
                if (_config.launchTestSuiteInDevelopmentBuilds) LevelPlay.SetMetaData("is_test_suite", "enable");
            }
            LevelPlay.OnInitSuccess += OnInitSuccess;
            LevelPlay.OnInitFailed += OnInitFailed;
            TryInit();
        }

        private void TryInit()
        {
            _initAttempts++;
            LevelPlay.Init(_config.androidAppKey);
        }

        private void OnInitSuccess(LevelPlayConfiguration configuration)
        {
            if (IsInitialized) return;
            IsInitialized = true;
            LevelPlay.OnInitSuccess -= OnInitSuccess;
            LevelPlay.OnInitFailed -= OnInitFailed;
            Debug.Log("[Ads] LevelPlay initialised.");

            CreateRewarded();
            CreateInterstitial();
            if (_bannerWanted) EnsureBanner();
            if (Debug.isDebugBuild && _config.launchTestSuiteInDevelopmentBuilds) LevelPlay.LaunchTestSuite();
            CompleteInit(true);
        }

        private void OnInitFailed(LevelPlayInitError error)
        {
            Debug.LogWarning("[Ads] LevelPlay init failed: " + error);
            CompleteInit(false); // the game carries on without ads; we keep retrying quietly
            if (_initAttempts < MaxInitAttempts) After(15f * _initAttempts, TryInit);
        }

        private void CompleteInit(bool ok)
        {
            var cb = _initCallback;
            _initCallback = null;
            cb?.Invoke(ok);
        }

        // ------------------------------------------------------------------ privacy

        public void ApplyPrivacy(bool doNotSell, bool childDirected)
        {
            LevelPlayPrivacySettings.SetCCPA(doNotSell);
            LevelPlayPrivacySettings.SetCOPPA(childDirected);
            if (childDirected) LevelPlay.SetMetaData("is_deviceid_optout", "true");
        }

        // ------------------------------------------------------------------ rewarded

        private void CreateRewarded()
        {
            if (string.IsNullOrEmpty(_config.androidRewardedAdUnitId)) return;
            _rewarded = new LevelPlayRewardedAd(_config.androidRewardedAdUnitId);
            _rewarded.OnAdImpressionDataReady += ReportImpression;
            _rewarded.OnAdLoaded += info =>
            {
                _rewardedLoading = false;
                _rewardedRetry = 0;
                Debug.Log("[Ads] Rewarded ready (" + info?.AdNetwork + ").");
            };
            _rewarded.OnAdLoadFailed += e =>
            {
                _rewardedLoading = false;
                Debug.LogWarning("[Ads] Rewarded load failed: " + e?.ErrorMessage);
                After(Backoff(ref _rewardedRetry), LoadRewarded);
            };
            _rewarded.OnAdDisplayed += info =>
            {
                Debug.Log("[Ads] Rewarded displayed (" + info?.AdNetwork + ").");
                FullScreenStateChanged?.Invoke(true);
            };
            _rewarded.OnAdDisplayFailed += (_, e) =>
            {
                Debug.LogWarning("[Ads] Rewarded display failed: " + e?.ErrorMessage);
                FullScreenStateChanged?.Invoke(false);
                _rewardedFlow.Failed();
                LoadRewarded();
            };
            _rewarded.OnAdRewarded += (_, __) =>
            {
                Debug.Log("[Ads] Rewarded: reward callback received.");
                _rewardedFlow.Rewarded();
            };
            _rewarded.OnAdClosed += _ =>
            {
                FullScreenStateChanged?.Invoke(false);
                if (_rewardedFlow.Closed())
                    After(RewardedShowFlow.GraceSeconds, () =>
                    {
                        _rewardedFlow.GraceExpired();
                        LoadRewarded();
                    });
                else LoadRewarded();
            };
            LoadRewarded();
        }

        public bool IsRewardedReady => _rewarded != null && !_rewardedFlow.IsActive && _rewarded.IsAdReady();

        public void LoadRewarded()
        {
            if (_rewarded == null || _rewardedLoading || _rewardedFlow.IsActive || _rewarded.IsAdReady()) return;
            _rewardedLoading = true;
            _rewarded.LoadAd();
        }

        public void ShowRewarded(Action<RewardedOutcome> onComplete)
        {
            if (!IsRewardedReady)
            {
                LoadRewarded();
                onComplete?.Invoke(RewardedOutcome.Unavailable);
                return;
            }
            _rewardedFlow.Begin(outcome =>
            {
                Debug.Log("[Ads] Rewarded finished: " + outcome + ".");
                onComplete?.Invoke(outcome);
            });
            _rewarded.ShowAd();
        }

        // ------------------------------------------------------------------ interstitial

        private void CreateInterstitial()
        {
            if (string.IsNullOrEmpty(_config.androidInterstitialAdUnitId)) return;
            _interstitial = new LevelPlayInterstitialAd(_config.androidInterstitialAdUnitId);
            _interstitial.OnAdImpressionDataReady += ReportImpression;
            _interstitial.OnAdLoaded += info =>
            {
                _interstitialLoading = false;
                _interstitialRetry = 0;
                Debug.Log("[Ads] Interstitial ready (" + info?.AdNetwork + ").");
            };
            _interstitial.OnAdLoadFailed += e =>
            {
                _interstitialLoading = false;
                Debug.LogWarning("[Ads] Interstitial load failed: " + e?.ErrorMessage);
                After(Backoff(ref _interstitialRetry), LoadInterstitial);
            };
            _interstitial.OnAdDisplayed += info =>
            {
                Debug.Log("[Ads] Interstitial displayed (" + info?.AdNetwork + ").");
                FullScreenStateChanged?.Invoke(true);
            };
            _interstitial.OnAdDisplayFailed += (_, e) =>
            {
                Debug.LogWarning("[Ads] Interstitial display failed: " + e?.ErrorMessage);
                FinishInterstitial();
            };
            _interstitial.OnAdClosed += _ => FinishInterstitial();
            LoadInterstitial();
        }

        public bool IsInterstitialReady => _interstitial != null && _interstitialClosed == null && _interstitial.IsAdReady();

        public void LoadInterstitial()
        {
            if (_interstitial == null || _interstitialLoading || _interstitialClosed != null || _interstitial.IsAdReady()) return;
            _interstitialLoading = true;
            _interstitial.LoadAd();
        }

        public void ShowInterstitial(Action onClosed)
        {
            if (!IsInterstitialReady)
            {
                LoadInterstitial();
                onClosed?.Invoke();
                return;
            }
            _interstitialClosed = onClosed ?? (() => { });
            _interstitial.ShowAd();
        }

        private void FinishInterstitial()
        {
            FullScreenStateChanged?.Invoke(false);
            var cb = _interstitialClosed;
            _interstitialClosed = null;
            LoadInterstitial();
            cb?.Invoke();
        }

        // ------------------------------------------------------------------ banner

        /// <summary>
        /// Space the menus must leave at the bottom, in Unity screen pixels, measured from the bottom of
        /// <see cref="Screen.safeArea"/>. The banner respects the safe area, so it sits ABOVE the Android navigation
        /// bar; on edge-to-edge Android (target SDK 35+) Unity's safe area does not exclude that bar, so its height
        /// is added explicitly. Density and insets come from Android itself rather than Screen.dpi.
        /// </summary>
        public float BannerHeightPixels => _bannerShowing ? _reservedPixels : 0f;
        public float BannerOnlyPixels => _bannerShowing ? _bannerOnlyPixels : 0f;

        private float _reservedPixels, _bannerOnlyPixels;

        // Where the banner's bottom edge should be (screen px from the bottom; 0 = LevelPlay's own bottom placement).
        private float _anchorPixels, _appliedAnchorPixels = -1f;
        private bool _anchorPending;
        private int _anchorAttempts;

        public void SetBannerAnchor(float bottomPixels)
        {
            _anchorPixels = Mathf.Max(0f, bottomPixels);
            ScheduleAnchor(0.15f); // coalesces the stream of values while a screen animates in
        }

        private void ScheduleAnchor(float delay)
        {
            if (_anchorPending) return;
            _anchorPending = true;
            After(delay, () =>
            {
                _anchorPending = false;
                if (_banner == null || !_bannerShowing) { _appliedAnchorPixels = -1f; return; }
                if (Mathf.Abs(_anchorPixels - _appliedAnchorPixels) < 1f) return;
                _anchorAttempts = 0;
                ApplyAnchor();
            });
        }

        /// <summary>
        /// LevelPlay fixes the banner's position when the ad object is created, so moving it would mean destroying
        /// and reloading it. Instead the native banner view is shifted with View.setTranslationY: no reload, no
        /// layout pass, and translation 0 restores LevelPlay's own placement.
        /// </summary>
        private void ApplyAnchor()
        {
            float target = _anchorPixels;
#if UNITY_ANDROID && !UNITY_EDITOR
            float screenHeight = Screen.height;
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                    {
                        bool applied = false;
                        try
                        {
                            using (var content = activity.Call<AndroidJavaObject>("findViewById", 0x01020002)) // android.R.id.content
                            {
                                int contentHeight = content.Call<int>("getHeight");
                                int count = content.Call<int>("getChildCount");
                                for (int i = 0; i < count; i++)
                                {
                                    using (var child = content.Call<AndroidJavaObject>("getChildAt", i))
                                    using (var cls = child.Call<AndroidJavaObject>("getClass"))
                                    {
                                        if (!cls.Call<string>("getName").Contains("Banner")) continue;
                                        if (target <= 0f) { child.Call("setTranslationY", 0f); applied = true; continue; }
                                        if (child.Call<int>("getHeight") <= 0 || contentHeight <= 0) continue; // not laid out yet
                                        // Unity draws into the whole content view: convert screen px to view px.
                                        float bottomFromBottom = target * contentHeight / Mathf.Max(1f, screenHeight);
                                        float layoutBottom = child.Call<int>("getBottom");
                                        child.Call("setTranslationY", contentHeight - bottomFromBottom - layoutBottom);
                                        applied = true;
                                    }
                                }
                            }
                        }
                        catch (Exception e)
                        {
                            Debug.LogWarning("[Ads] Could not move the banner: " + e.Message);
                        }
                        finally
                        {
                            activity.Dispose();
                        }
                        _anchorApplied = applied;
                    }));
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Ads] Could not move the banner: " + e.Message);
                return;
            }
            // The UI thread reports back asynchronously; check, and retry while the banner view is not laid out yet.
            After(0.4f, () =>
            {
                if (_anchorApplied)
                {
                    _appliedAnchorPixels = target;
                    _anchorApplied = false;
                    Debug.Log(target > 0f ? $"[Ads] Banner placed above the menu's bottom row ({target:0}px from the bottom)."
                                          : "[Ads] Banner back in its default place.");
                }
                else if (++_anchorAttempts < 8 && _bannerShowing) ApplyAnchor();
            });
#else
            _appliedAnchorPixels = target;
#endif
        }

        private volatile bool _anchorApplied;

        /// <summary>Measured once per show (JNI calls), then read every frame by the menus.</summary>
        private float MeasureReservedPixels()
        {
            AndroidScreenMetrics.Read(out float density, out float navBarBottom, out float windowToScreen);
            float banner = (BannerHeightDp + 8f) * density * windowToScreen;
            float navBar = navBarBottom * windowToScreen;
            float alreadyInset = Screen.safeArea.yMin; // part of the nav bar Unity's safe area already excludes
            float total = banner + Mathf.Max(0f, navBar - alreadyInset);
            _bannerOnlyPixels = banner;
            Debug.Log($"[Ads] Banner shown: reserving {total:0}px (density {density:0.##}, navBar {navBar:0}px, " +
                      $"safeArea.yMin {alreadyInset:0}px, screen {Screen.width}x{Screen.height}, window->screen {windowToScreen:0.###}).");
            return total;
        }

        public void ShowBanner()
        {
            if (!_config.enableMenuBanners || string.IsNullOrEmpty(_config.androidBannerAdUnitId)) return;
            _bannerWanted = true;
            if (!IsInitialized) return; // created once init succeeds
            EnsureBanner();
            if (_bannerLoaded) SetBannerShowing(true);
        }

        public void HideBanner()
        {
            _bannerWanted = false;
            SetBannerShowing(false);
        }

        private void EnsureBanner()
        {
            if (_banner != null) return;
            var config = new LevelPlayBannerAd.Config.Builder()
                .SetSize(LevelPlayAdSize.BANNER)
                .SetPosition(LevelPlayBannerPosition.BottomCenter)
                .SetDisplayOnLoad(false) // shown only while a menu wants it
                .SetRespectSafeArea(true)
                .Build();
            _banner = new LevelPlayBannerAd(_config.androidBannerAdUnitId, config);
            _banner.OnAdImpressionDataReady += ReportImpression;
            _banner.OnAdLoaded += _ =>
            {
                _bannerLoaded = true;
                _bannerRetry = 0;
                SetBannerShowing(_bannerWanted);
            };
            _banner.OnAdLoadFailed += e =>
            {
                Debug.LogWarning("[Ads] Banner load failed: " + e?.ErrorMessage);
                if (_bannerLoaded) return; // a refresh failed; the previous creative stays up
                After(Backoff(ref _bannerRetry), () => _banner?.LoadAd());
            };
            _banner.LoadAd();
        }

        private void SetBannerShowing(bool show)
        {
            show &= _banner != null && _bannerLoaded;
            if (show == _bannerShowing) return;
            _bannerShowing = show;
            if (show)
            {
                _reservedPixels = MeasureReservedPixels();
                _banner.ShowAd();
                _banner.ResumeAutoRefresh();
                _appliedAnchorPixels = -1f;
                ScheduleAnchor(0.3f); // put it above the menu's bottom row if the current screen wants that
            }
            else if (_banner != null)
            {
                _banner.HideAd();
                _banner.PauseAutoRefresh(); // no refreshes nobody can see
            }
            BannerLayoutChanged?.Invoke();
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Reads display density and the navigation-bar inset from the Android window (falls back to Screen.dpi).</summary>
        private static class AndroidScreenMetrics
        {
            public static void Read(out float density, out float navBarBottomPx, out float windowToScreen)
            {
                density = Screen.dpi > 0f ? Screen.dpi / 160f : 2.75f;
                navBarBottomPx = 0f;
                windowToScreen = 1f;
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var resources = activity.Call<AndroidJavaObject>("getResources"))
                    using (var metrics = resources.Call<AndroidJavaObject>("getDisplayMetrics"))
                    using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                    using (var decor = window.Call<AndroidJavaObject>("getDecorView"))
                    {
                        density = metrics.Get<float>("density");
                        int decorHeight = decor.Call<int>("getHeight");
                        if (decorHeight > 0) windowToScreen = Screen.height / (float)decorHeight; // render-resolution scaling
                        using (var insets = decor.Call<AndroidJavaObject>("getRootWindowInsets"))
                        {
                            if (insets != null)
                            {
                                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                                {
                                    if (version.GetStatic<int>("SDK_INT") >= 30)
                                    {
                                        // The game runs fullscreen with the navigation bar hidden, but LevelPlay still
                                        // keeps the banner above the bar's space, so measure it ignoring visibility.
                                        using (var types = new AndroidJavaClass("android.view.WindowInsets$Type"))
                                        {
                                            int navType = types.CallStatic<int>("navigationBars");
                                            using (var visible = insets.Call<AndroidJavaObject>("getInsets", navType))
                                            using (var stable = insets.Call<AndroidJavaObject>("getInsetsIgnoringVisibility", navType))
                                                navBarBottomPx = Mathf.Max(visible.Get<int>("bottom"), stable.Get<int>("bottom"));
                                        }
                                    }
                                    else navBarBottomPx = insets.Call<int>("getStableInsetBottom");
                                }
                            }
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Ads] Could not read Android insets: " + e.Message);
                }
#endif
            }
        }

        private static float Backoff(ref int attempt)
        {
            attempt = Mathf.Min(attempt + 1, 6);
            return Mathf.Pow(2f, attempt) * 2f; // 4, 8, 16 ... 128 seconds
        }

        private void After(float seconds, Action action)
        {
            if (_host != null && _host.isActiveAndEnabled) _host.StartCoroutine(Delay(seconds, action));
            else action?.Invoke(); // never leave a pending outcome hanging
        }

        private static IEnumerator Delay(float seconds, Action action)
        {
            yield return new WaitForSecondsRealtime(seconds);
            action?.Invoke();
        }
    }
}
#endif
