# AdMob setup (Phase 7)

The game compiles and runs **without** the Google Mobile Ads plugin: the editor uses `EditorMockAdsService`, and a
device build without the plugin uses `NullAdsService` (ads simply unavailable, every reward path still works).
`AdMobAdsService` and the UMP consent code compile only when the plugin is present (define `ARROWCANVAS_ADMOB`).

## 1. Install the plugin (choose one)

**A. Unity Package Manager (recommended; define is set automatically)**
`Edit > Project Settings > Package Manager` → add scoped registry:
- Name `package.openupm.com`, URL `https://package.openupm.com`, scopes `com.google`
Then `Window > Package Manager > My Registries` → install **Google Mobile Ads for Unity** (`com.google.ads.mobile`,
current release). The asmdef version-define turns on `ARROWCANVAS_ADMOB`.

**B. .unitypackage** from https://github.com/googleads/googleads-mobile-unity/releases → import, then add
`ARROWCANVAS_ADMOB` to `Player Settings > Android > Scripting Define Symbols`.

Afterwards run `Assets > External Dependency Manager > Android Resolver > Force Resolve`.

## 2. Where to enter YOUR ids

| What | Where |
|---|---|
| AdMob **App ID** (`ca-app-pub-XXXX~YYYY`) | `Assets > Google Mobile Ads > Settings` → Android App ID (during development you may use Google's test app id `ca-app-pub-3940256099942544~3347511713`) |
| Rewarded / Interstitial / Banner **ad unit ids** | `Assets/ArrowCanvas/Resources/AdsConfig.asset` → `androidRewardedId`, `androidInterstitialId`, `androidBannerId` |
| Switch to production | `AdsConfig.useTestAds = false` (keep `true` for all development builds) |
| Test phones with production ids | `AdsConfig.testDeviceIds` (hashed id printed in logcat) |
| Child-directed treatment | `AdsConfig.tagForChildDirectedTreatment` – must match your Play Console target-audience declaration |
| Interstitial pacing | `AdsConfig.frequency` (defaults: none before 10 completed levels, ≥3 levels and ≥180 s apart, not within 120 s of a rewarded ad) |

Production ids are **never** hard-coded; defaults are Google's public test units.

## 3. Consent (UMP)

`ConsentManager` calls `ConsentInformation.Update` → `LoadAndShowConsentFormIfRequired` at boot, then initialises the
SDK only if `CanRequestAds()`. Settings › Privacy shows **Privacy & consent options** when UMP reports it is required.
Configure your GDPR / US-state messages in the AdMob console (Privacy & messaging).

## 4. Placements implemented

Rewarded: +1 chance after failure, hint, double completion coins, daily bonus (+30). Interstitial: only between
levels after a completion. Banner: menu screens only, never on the board. Rewards are granted only after the SDK's
reward callback **and** ad close, once per transaction id (persisted ledger).

## 5. Play Console

Declare "Contains ads", complete the Data safety form (advertising ID, diagnostics as collected by the Google Mobile
Ads SDK), add a privacy policy URL (set `PrivacyScreen.PrivacyPolicyUrl`), and set the target audience accurately.

## 6. Verify with test ads

Build a development APK, run on a device, and confirm: test rewarded ad grants exactly once; closing early grants
nothing; airplane mode → "No ad available" and gameplay continues; consent form appears in an EEA test geography
(`ConsentDebugSettings` if needed).
