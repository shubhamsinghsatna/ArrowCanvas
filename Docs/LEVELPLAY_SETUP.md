# Ads with Unity LevelPlay (Android)

The game shows ads through **Unity LevelPlay** (package *Ads Mediation*, `com.unity.services.levelplay` 9.7.0).
Gameplay never depends on ads: if the SDK is missing, not initialised or has no fill, every ad button simply
reports "unavailable" and the game carries on.

## How it is wired

| Piece | Where |
|---|---|
| App key + ad unit ids | `Assets/ArrowCanvas/Resources/AdsConfig.asset` (`AdsConfig.cs` holds the same values as defaults) |
| SDK wrapper | `Scripts/Runtime/Ads/LevelPlayAdsService.cs`, compiled only when the package is installed (`ARROWCANVAS_LEVELPLAY`, a version define in `ArrowCanvas.Runtime.asmdef`) |
| Reward ordering rules | `RewardedShowFlow.cs` (unit-tested in `Tests/EditMode/RewardedShowFlowTests.cs`) |
| When ads may appear | `AdsManager.cs` (`AdPlacementController`, `AdFrequencyLimiter`, `AdRewardCoordinator`) |
| In the editor | `EditorMockAdsService` (no real ads; simulate no-fill / early close in `AdsConfig`) |

The game initialises LevelPlay itself, after setting the privacy flags. **Leave "Init SDK on app start" off** in
*Ads Mediation › Developer Settings › LevelPlay Mediation Settings*, otherwise the SDK would start twice.

Current ids (Android):

| | Id |
|---|---|
| App key | `2a23f3be5` |
| Rewarded | `gd5v6madpo8l8k73` |
| Interstitial | `no7mfqtrrphnomlk` |
| Banner | `np6nqsj5hkrn5dz1` (320×50, bottom, menus only, refresh 60 s set in the dashboard) |
| AdMob App ID | `ca-app-pub-9095339188186410~6461235949` (in `Assets/LevelPlay/Resources/LevelPlayMediatedNetworkSettings.asset`) |

## Behaviour

* **Rewarded** (extra chance, hint, double coins, daily bonus): granted only from the SDK's reward callback, once
  per transaction (ledger). If the ad closes first, the game waits 1.5 s for a late reward before treating it as
  skipped. One ad unit serves all four rewards; the dashboard reward name/amount are ignored.
* **Hints**: 3 free hints per day (local date), then each hint is a rewarded ad. The hint button shows **×n** while
  free hints remain and **AD** after that; if no ad is loaded the player gets a short "no ad right now" message and
  can keep playing. Hints are never sold.
* **Interstitial**: only when leaving a level-complete screen, never in the first 10 levels, then once **3 levels or
  5 minutes** (whichever comes first) have passed since the previous interstitial, and not within 120 s of a rewarded
  ad (`AdsConfig.frequency`, logic in `Logic/Economy/AdFrequencyRules.cs`). When the store-review prompt is due it
  takes that level end instead. No capping/pacing in the dashboard. `relaxedInterstitialPacingInDevelopmentBuilds`
  (off) would show one after every level in development builds, for QA only.
* **Banner**: **off since 2.0.0** (`AdsConfig.enableMenuBanners = false`): no banner is created or requested. The
  code is kept: when re-enabled, banners show on menus only, and on Home the native view sits above the bottom
  button row (moved with `View.setTranslationY`). Note: on 2026-12-08 AdMob served test banners but no live banners.
* Failed loads retry in the background after 4, 8, 16 … 128 s. Full-screen ads pause music and board input.

## Ad networks

Installed with *Ads Mediation › Network Manager*: **ironSource Ads** (built in), **Unity Ads** and **Google AdMob**.
After any change there: *Assets › External Dependency Manager › Android Resolver › Resolve*.

> **AdMob needs its App ID.** The AdMob adapter brings the Google Mobile Ads SDK, which **crashes the app on launch**
> unless the AdMob *Android App ID* (`ca-app-pub-…~…`, AdMob console › Apps › App settings) is entered in
> *Ads Mediation › Developer Settings › Mediated Network Settings* (tick AdMob, paste the id). The build script
> (`BuildScript.CheckAdMobAppId`) refuses to build while it is missing.

## Privacy

* **US (CCPA/CPRA):** *Settings › Privacy, ads & data › Do not sell or share my info* → `LevelPlayPrivacySettings.SetCCPA`,
  applied before init and live when changed.
* **Children:** `AdsConfig.tagForChildDirectedTreatment` → `SetCOPPA` + `is_deviceid_optout`. Keep it off while the
  Play Console target audience is 13+.
* **EEA/UK (GDPR):** not handled in this build; the app is distributed in India and the US. Before adding EEA/UK
  countries, add a Google-certified CMP (e.g. Google UMP via the Google Mobile Ads plugin; LevelPlay ≥ 7.7 reads its
  consent automatically) and include ironSource, Unity, AppLovin, Vungle and Chartboost in AdMob's Additional Consent
  list. `ConsentManager` already contains the UMP flow behind the `ARROWCANVAS_ADMOB` define.

## Testing

1. Add every test phone as a **test device** in the LevelPlay dashboard (Testing › Test devices) **and** in AdMob
   (Settings › Test devices), so you only see test ads. Never tap live ads on your own phones.
2. For a quick integration check, tick `launchTestSuiteInDevelopmentBuilds` in `AdsConfig.asset`, build
   *ArrowCanvas › Build › Android APK (Development)* and install it: the LevelPlay Test Suite opens after start-up.
   Untick it again afterwards (it never runs in release builds anyway).
3. Check on the phone: airplane-mode launch (no ads, nothing blocked), rewarded hint / extra chance / double coins /
   daily bonus, closing a rewarded ad early (no reward), interstitial pacing after level 10+ (3 levels or 5
   minutes), no banner anywhere, the "Do not sell" toggle.
4. `adb logcat -s Unity LevelPlay` shows `[Ads]` messages from the game.

## Before release

* Play Console: **Contains ads = Yes**, update the **Data safety** form (see `Docs/PlayStore/STORE_LISTING.md`), keep
  the `AD_ID` permission (added by the SDK).
* Publish **app-ads.txt** at the root of the developer website listed in Play Console (copy the lines from the
  LevelPlay dashboard). A GitHub *project* page does not count: use a `<user>.github.io` repository or your own domain.
* Host the updated `privacy-policy.html` (GitHub Pages) and add "Free to play. Optional ads give bonus rewards." to
  the store description.
