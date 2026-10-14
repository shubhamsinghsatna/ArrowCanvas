using ArrowCanvas.Economy;
using UnityEngine;

namespace ArrowCanvas.Ads
{
    /// <summary>
    /// Ad unit configuration. Defaults are Google's official public TEST ad unit ids. Before release, create your own
    /// units in the AdMob console and enter them in Assets/ArrowCanvas/Resources/AdsConfig.asset (see Docs/ADMOB_SETUP.md).
    /// The AdMob *app id* is entered in Assets > Google Mobile Ads > Settings (GoogleMobileAdsSettings).
    /// </summary>
    [CreateAssetMenu(menuName = "ArrowCanvas/Ads Config", fileName = "AdsConfig")]
    public sealed class AdsConfig : ScriptableObject
    {
        public const string ResourcePath = "AdsConfig";
        public const string TestRewardedId = "ca-app-pub-3940256099942544/5224354917";
        public const string TestInterstitialId = "ca-app-pub-3940256099942544/1033173712";
        public const string TestBannerId = "ca-app-pub-3940256099942544/6300978111";

        [Tooltip("Keep enabled for development. Production ids are only used when this is off.")]
        public bool useTestAds = true;
        public string androidRewardedId = "";
        public string androidInterstitialId = "";
        public string androidBannerId = "";
        [Tooltip("Show banners on menu screens (never on the gameplay board).")]
        public bool enableMenuBanners = true;
        [Tooltip("Editor mock: simulate network failure to test unavailable-ad flows.")]
        public bool editorSimulateNoFill;
        [Tooltip("Editor mock: simulate the user closing a rewarded ad early.")]
        public bool editorSimulateEarlyClose;
        [Tooltip("Treat the audience as child-directed (set according to your Play Console target-audience declaration).")]
        public bool tagForChildDirectedTreatment;
        [Tooltip("Add hashed device ids of your test phones (from logcat) to get test ads with production units.")]
        public string[] testDeviceIds = new string[0];
        public AdFrequencyConfig frequency = new AdFrequencyConfig();

        public string RewardedId => useTestAds || string.IsNullOrEmpty(androidRewardedId) ? TestRewardedId : androidRewardedId;
        public string InterstitialId => useTestAds || string.IsNullOrEmpty(androidInterstitialId) ? TestInterstitialId : androidInterstitialId;
        public string BannerId => useTestAds || string.IsNullOrEmpty(androidBannerId) ? TestBannerId : androidBannerId;

        public static AdsConfig Load()
        {
            var cfg = Resources.Load<AdsConfig>(ResourcePath);
            return cfg != null ? cfg : CreateInstance<AdsConfig>();
        }
    }
}
