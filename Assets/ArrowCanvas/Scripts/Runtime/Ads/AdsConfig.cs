using ArrowCanvas.Economy;
using UnityEngine;

namespace ArrowCanvas.Ads
{
    /// <summary>
    /// Ad mediation configuration (Unity LevelPlay). Values come from the LevelPlay dashboard: the app's App key and
    /// one ad unit id per format. They identify the app, they are not secrets. Edit them in
    /// Assets/ArrowCanvas/Resources/AdsConfig.asset (see Docs/LEVELPLAY_SETUP.md). Android only for now.
    /// </summary>
    [CreateAssetMenu(menuName = "ArrowCanvas/Ads Config", fileName = "AdsConfig")]
    public sealed class AdsConfig : ScriptableObject
    {
        public const string ResourcePath = "AdsConfig";

        [Header("LevelPlay (Android)")]
        public string androidAppKey = "2a23f3be5";
        public string androidRewardedAdUnitId = "gd5v6madpo8l8k73";
        public string androidInterstitialAdUnitId = "no7mfqtrrphnomlk";
        public string androidBannerAdUnitId = "np6nqsj5hkrn5dz1";

        [Header("Testing")]
        [Tooltip("Development builds only: opens the LevelPlay Test Suite after initialisation. Never active in release builds.")]
        public bool launchTestSuiteInDevelopmentBuilds;
        [Tooltip("Development builds only: verbose adapter logs in logcat.")]
        public bool adapterDebugInDevelopmentBuilds = true;
        [Tooltip("Development builds on a device only: an interstitial after every completed level (no first-10-levels " +
                 "gate, no cooldowns) so ads can be checked quickly. Release builds always use 'frequency'.")]
        public bool relaxedInterstitialPacingInDevelopmentBuilds;

        [Header("Placement")]
        [Tooltip("Show banners on menu screens (never on the gameplay board). Off: the game shows no banners.")]
        public bool enableMenuBanners;
        [Tooltip("Treat the audience as child-directed (only if your Play Console target audience includes children).")]
        public bool tagForChildDirectedTreatment;
        public AdFrequencyConfig frequency = new AdFrequencyConfig();

        [Header("Editor mock")]
        [Tooltip("Editor mock: simulate network failure to test unavailable-ad flows.")]
        public bool editorSimulateNoFill;
        [Tooltip("Editor mock: simulate the user closing a rewarded ad early.")]
        public bool editorSimulateEarlyClose;

        public static AdsConfig Load()
        {
            var cfg = Resources.Load<AdsConfig>(ResourcePath);
            return cfg != null ? cfg : CreateInstance<AdsConfig>();
        }
    }
}
