# Release Checklist (Google Play – India & United States)

## Identity & build
- [x] Package name `in.tfptechnologies.arrowcanvas`, company `TFP Technologies` (set in `ProjectSetup`).
- [x] Version **2.0.0**, version code **2** (bump both for every upload; see Docs/PRODUCTION_GUIDE.md §8.2).
- [x] Predictive Back Support **off** (otherwise Android never delivers the Back key to the game).
- [ ] Create an upload keystore (Unity: *Player Settings > Publishing Settings > Keystore Manager*, or `keytool`) and keep it out of source control.
- [ ] Build signed AAB: set env vars `ARROWCANVAS_KEYSTORE`, `ARROWCANVAS_KEYSTORE_PASS`, `ARROWCANVAS_KEY_ALIAS`, `ARROWCANVAS_KEY_PASS`, then `ArrowCanvas > Build > Android App Bundle` (or the CLI in README). Enroll in Play App Signing.
- [ ] Target API level = highest installed (Auto; SDK 36 present). Min SDK 26 (Unity 6.6 minimum). IL2CPP, ARMv7 + ARM64.

## Engine notes
- [ ] URP (2026-12-08, UI via stacked UI camera): verify Home, gameplay, dialogs, banner and the screenshot capture on at least two devices (incl. the Adreno 619 / Vulkan phone where the first attempt failed).

## Firebase
- [ ] Create the Firebase project + Android app, put `google-services.json` in `Assets/`, import FirebaseAnalytics + FirebaseRemoteConfig `.unitypackage` **without** their ExternalDependencyManager folder (Docs/FIREBASE_SETUP.md).
- [ ] Remote Config parameters `update_latest_version` / `update_min_version` created and published; DebugView shows level events.

## Ads & privacy
- [x] LevelPlay (Ads Mediation 9.7.0) installed; app key + ad unit ids in `Resources/AdsConfig.asset` (Docs/LEVELPLAY_SETUP.md).
- [x] Networks: ironSource Ads + Unity Ads + AdMob; AdMob Android App ID set in Mediated Network Settings.
- [ ] Device test with LevelPlay test devices / Test Suite; `launchTestSuiteInDevelopmentBuilds` off for release.
- [ ] app-ads.txt on the developer website; before adding EEA/UK countries, add a certified CMP (see Docs/LEVELPLAY_SETUP.md).
- [ ] Play Console: "Contains ads", Data safety form, privacy policy URL, target audience & content rating (IARC), ads policy (no misleading buttons — all reward buttons say "watch ad").
- [ ] If any audience under 13 is selected, enable child-directed treatment and review Families policy.

## Content & assets
- [x] 200 campaign levels bundled and validated (`Docs/CONTENT_VALIDATION.md`).
- [ ] Replace placeholder SFX/music, add licensed rounded font (ASSET_MANIFEST.md).
- [ ] Real device screenshots (phone 16:9/20:9, 7" and 10" tablet), feature graphic, short/long description in EN (and HI when localized).

## QA (on physical devices — not yet performed)
- [ ] Budget device (2–3 GB RAM, e.g. Helio G-series / Snapdragon 4xx) + mid-range + tablet.
- [ ] 60 FPS on dense levels (190–200), rapid escapes, 30-minute session (memory stable).
- [ ] Notch/punch-hole safe areas, gesture navigation, split-screen resize.
- [ ] Airplane-mode launch and full play; ads unavailable never blocks.
- [ ] Background/foreground mid-escape; kill app mid-level → Continue resumes exact board.
- [ ] Rewarded: grant once, early close = no reward; interstitial gap (3 levels or 5 minutes); no banners.
- [ ] Review prompt after level 5, again every 3 levels after "Later", never after "Rate now" (install from Play Internal testing).
- [ ] Daily: change date/timezone, DST day, midnight rollover while playing; streak + once-only rewards.
- [ ] Notifications permission (Android 13+) for daily reminder.
- [ ] Haptics on buttons / escapes / blocked / level complete; Vibration switch off silences all; all six themes.
- [ ] Export → reset → import backup round trip.
- [ ] Android back button on every screen and dialog.
- [ ] Pre-launch report in Play Console reviewed.
