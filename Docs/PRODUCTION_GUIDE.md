# ArrowCanvas: Production Guide (v2.0.0)

This is the operating manual for shipping and running **ArrowCanvas: Tap Escape** on Google Play. It covers what the
game does, how every system is configured, how to build and sign a release, how to test it, what to fill in on Play
Console, and how to run it after launch. It links to the deeper docs where they exist.

| | |
|---|---|
| Package | `in.tfptechnologies.arrowcanvas` |
| Version | **2.0.0** (version code **2**) |
| Product name (Player Settings) | `Arrow Canvas` (store title: *ArrowCanvas: Tap Escape*, see §8) |
| Publisher | TFP Technologies |
| Engine | Unity **6000.6.10f1**, URP 17.6, IL2CPP, ARM64 + ARMv7 |
| Android | min SDK 26 (Android 8.0), target = highest installed (SDK 36) |
| Markets | India and United States (no EEA/UK consent flow yet, see §5.4) |
| Repo | `shubhamsinghsatna/ArrowCanvas` (**public**: never commit secrets, see §12) |

---

## 1. What ships in 2.0.0

* **Three modes:** Classic Journey (200 solver-verified levels in 24 chapters), Daily Challenge (one per local date,
  deterministic), Picture Puzzles (25 silhouette milestones with collectible reveals).
* **Hints:** 3 free hints per day (reset at local midnight), then one rewarded ad per hint. Hints are never sold.
* **Ads (Unity LevelPlay):** rewarded (hint, extra chance, double coins, daily bonus) and interstitials between levels.
  **No banner ads.**
* **Interstitial gap:** an interstitial may show at a level end once **3 levels or 5 minutes** have passed since the
  previous one, whichever comes first (plus the start gate and rewarded quiet period, §4.3).
* **Store review prompt:** after the 5th completed level since install, then every 3 levels until the player taps
  *Rate now* (§4.4).
* **Haptics:** light tick on every button, click when an arrow escapes, double-click on a blocked move, pattern on
  level complete. Hidden on devices without a vibration motor (§4.5).
* **Sound:** music and effects keep playing behind the volume panel and notification shade (run-in-background).
* **Android Back key / back gesture:** closes the top dialog, goes back one screen, pauses a level; on Home it sends
  the app to the background. Read as an input-action event in `ScreenManager` (Android sends key-down and key-up
  within one frame, which per-frame polling missed). Requires Unity's *Predictive Back Support* to stay **off** (§8.2).
* **Firebase:** Analytics events and Remote Config with real-time updates; Remote Config drives the in-app
  *Update available / Update required* prompt (§6).
* **Settings:** Sound (music / effects / button volume, Music and Sound effects switches, Vibration) and More (How to
  play; Privacy, ads & data). Accessibility and Language sections were removed in this release.
* **Economy:** coins from level clears, perfect clears, daily bonus and ads; spent on cosmetic themes only.

### Changes since 1.0.0 (for the release notes)
Arrow restyle (smaller, rounder, glossy), URP rendering, daily free hints instead of sold hints, rewarded-ad hints,
interstitial gap 3 levels / 5 minutes, review prompt, working haptics, sound no longer pauses on volume keys, Android
Back key works again, menu banner removed, streak pill removed from Home, Accessibility and Language removed from Settings, Firebase Analytics
and Remote Config with live store-update prompts.

---

## 2. Project map

```
Assets/ArrowCanvas/
  Scripts/Logic/      pure C# (no UnityEngine): puzzle model, solver, generator, content, economy, ad pacing,
                      review-prompt rules, save data + migrations          -> unit-tested, deterministic
  Scripts/Runtime/    Core (bootstrap, services, flow), Ads, Analytics, RemoteConfig, Services (save, audio,
                      haptics, store review, localization), Puzzle (rendering/input), Gameplay, UI (code-built uGUI)
  Scripts/Editor/     setup, build script, manifest permissions hook, plugin-meta upgrader, level editor, validators
  Resources/          ArrowCanvasConfig.asset, AdsConfig.asset, Levels/, Pictures/, Localization/en.json
  Tests/EditMode, Tests/PlayMode
Assets/Plugins/Android/   mainTemplate.gradle / settingsTemplate.gradle (dependency lines managed by EDM)
Docs/                 this guide, ARCHITECTURE, FIREBASE_SETUP, LEVELPLAY_SETUP, LEVEL_SCHEMA, PlayStore/, Firebase/
Tools/build_localization.py   source of all UI text (regenerates Resources/Localization/en.json)
firebase.json, .firebaserc    Firebase CLI config (Remote Config template deploy)
```

Composition: `GameBootstrap` (only object in `Main.unity`) → `GameServices.Create` (all services) → `ScreenManager`
(UI) → `GameplayController` (board) → `GameManager` (flow: levels, results, ads, review, update prompts).
Details: [ARCHITECTURE.md](ARCHITECTURE.md).

**Text changes:** edit `Tools/build_localization.py`, then run `python3 Tools/build_localization.py`. Never edit
`en.json` by hand. Only English ships (the Language setting was removed; saves are forced to `en`).

---

## 3. Gameplay and economy rules

| Rule | Value | Where |
|---|---|---|
| Escape | an arrow leaves if every cell on the ray from its head to the edge is empty | `Logic/Puzzle/MoveValidator` |
| Mistakes before fail | 3 | `EconomyRules.MaxMistakes` |
| Starting coins | 100 | `EconomyRules.StartingCoins` |
| Free hints | 3 per local calendar day | `EconomyRules.FreeHintsPerDay`, `DailyHintAllowance` |
| Perfect clear bonus | 10 coins | `EconomyRules.PerfectBonus` |
| Daily challenge bonus | 50 coins (+30 with an ad) | `EconomyRules.DailyBonus`, `DailyAdBonus` |
| Picture first clear | 25 coins | `EconomyRules.PictureFirstClearBonus` |
| Themes | Midnight Neon, Calm Light (free); Ocean Blue 500, Sunset Glow 800, Forest Mint 1000, Royal Gold 1200 | `ThemeCatalog` |

Saves: `Application.persistentDataPath/arrowcanvas_save.json` (with backup), migrated on load by `SaveMigrator`.
Players can export, import and reset in *Settings › Privacy, ads & data*. Uninstalling deletes everything.

---

## 4. Monetisation and engagement systems

### 4.1 LevelPlay setup (Android)
| | Value |
|---|---|
| App key | `2a23f3be5` |
| Rewarded ad unit | `gd5v6madpo8l8k73` |
| Interstitial ad unit | `no7mfqtrrphnomlk` |
| Banner ad unit | `np6nqsj5hkrn5dz1` (**unused**: banners are off) |
| AdMob App ID | in `Assets/LevelPlay/Resources/LevelPlayMediatedNetworkSettings.asset` (the build refuses to run without it) |
| Networks | Google AdMob (bidding), ironSource Ads (bidding), Unity Ads adapter installed |

These ids identify the app and are not secrets. They live in `Resources/AdsConfig.asset` (defaults in `AdsConfig.cs`).
Full SDK notes: [LEVELPLAY_SETUP.md](LEVELPLAY_SETUP.md).

### 4.2 `AdsConfig.asset` reference
| Field | Release value | Meaning |
|---|---|---|
| `enableMenuBanners` | **off** | No banner is created or requested. Turn on to bring menu banners back (code kept). |
| `relaxedInterstitialPacingInDevelopmentBuilds` | **off** | When on, development builds show an interstitial after every level (QA only). |
| `launchTestSuiteInDevelopmentBuilds` | **off** | Opens the LevelPlay Test Suite at launch in development builds. Never ship on. |
| `adapterDebugInDevelopmentBuilds` | on | Verbose adapter logs in development builds only. |
| `tagForChildDirectedTreatment` | off | Only if Play Console target audience includes under-13s. |
| `frequency.minCompletedCampaignLevels` | 10 | No interstitials until 10 Classic Journey levels are done. |
| `frequency.minLevelsBetweenInterstitials` | 3 | Gap option A: 3 completed levels since the last interstitial. |
| `frequency.minSecondsBetweenInterstitials` | 300 | Gap option B: 5 minutes since the last interstitial. |
| `frequency.quietSecondsAfterRewarded` | 120 | No interstitial within 2 minutes after a rewarded ad. |

### 4.3 When ads appear
* **Interstitial:** only when the player leaves a *level complete* screen (Next / Replay / Home), never mid-level and
  never after a failed level. Allowed when the start gate is passed, (3 levels **or** 5 minutes) since the last one,
  and no rewarded ad in the last 2 minutes. If the review prompt is due it takes that level end instead (§4.4).
  Logic: `Logic/Economy/AdFrequencyRules.cs` (unit-tested).
* **Rewarded:** only on the player's request (hint when free hints are used up, extra chance, double coins, daily
  bonus). The reward is granted once, from the SDK's reward callback only.
* If no ad is loaded, the game carries on (the hint button shows a toast; nothing blocks play). Failed loads retry
  after 4, 8, 16 … 128 s.
* LevelPlay dashboard: **no** capping or pacing there; the game does its own pacing.

### 4.4 Review prompt
* Counts every completed level (all modes) since install. First prompt after level **5**; *Later* (or Back)
  snoozes for **3** more levels; *Rate now* ends prompting for good. Logic: `Logic/Economy/ReviewPromptRules.cs`;
  state in the save (`reviewLevelsCompleted`, `reviewNextAt`, `reviewDone`).
* Shown between levels, in place of an interstitial at that level end, so a player never gets an ad and a review
  request back to back.
* *Rate now* opens Google Play's **in-app review** sheet (library `com.google.android.play:review:2.0.2`); if Play
  cannot provide it, the Play Store listing opens. **Google controls whether the sheet appears** (quota, and it never
  appears for builds installed over USB/adb). Test it from an *Internal testing* install.
* Wording is neutral and identical for everyone (Play policy forbids asking "do you like it?" first).
* Analytics event `review_prompt` (action `shown` / `rate` / `later`).

### 4.5 Haptics
* Needs `android.permission.VIBRATE`, added to every build by `Editor/AndroidManifestPermissions.cs`.
* Android 10+ uses the system's predefined effects (tick / click / double-click), older devices short one-shots.
* Devices without a motor hide the Vibration switch (Settings and pause menu). Players can turn it off any time.

### 4.6 Sound
`Application.runInBackground = true` (Player Settings and `GameBootstrap`): system overlays (volume panel,
notification shade) take window focus on MIUI and similar skins; without this the game and its audio paused.
Music pauses during full-screen ads.

---

## 5. Privacy and compliance

### 5.1 What data leaves the device
| Source | Data | Purpose |
|---|---|---|
| Ad SDKs (LevelPlay, ironSource, Unity Ads, Google Mobile Ads) | advertising ID / app set ID, device info, approximate location (IP), ad interactions, diagnostics | Advertising, analytics, fraud prevention |
| Firebase Analytics | app instance ID, app interactions (events in §7), diagnostics | Analytics |
| Firebase Remote Config | installation ID | App functionality (configuration) |
| Play In-App Review | handled by Google Play; the game receives nothing | – |

### 5.2 In-app controls
*Settings › Privacy, ads & data:* analytics on/off, US "Do not sell or share my personal information", export /
import / reset data, privacy policy link.

### 5.3 Privacy policy
`https://shubhamsinghsatna.github.io/ArrowCanvas/privacy-policy.html` (GitHub Pages). It already covers ads and
Firebase. Update it if you add any SDK.

### 5.4 Regions
Shipping to **India and the US only**. Before adding EEA/UK/Switzerland, integrate a Google-certified CMP (consent
form) and re-test; LevelPlay must not initialise before consent there.

---

## 6. Firebase

Project **arrow-canvas-26**, Android app `in.tfptechnologies.arrowcanvas`. Setup details:
[FIREBASE_SETUP.md](FIREBASE_SETUP.md).

* `Assets/google-services.json` is **not** in the repo (public repo). Download it from the Firebase console
  (*Project settings › Your apps*) and place it in `Assets/` on every build machine.
* The Firebase desktop/x86_64 native bundle is gitignored (over GitHub's 100 MB limit); it is not needed for Android.

### 6.1 Remote Config keys
| Key | Type | Live value | Meaning |
|---|---|---|---|
| `update_latest_version` | String | `1.0.0` | Installs older than this see **Update available** (Update / Later). |
| `update_min_version` | String | empty | Installs older than this see **Update required** (cannot be dismissed). |
| `update_prompt_interval_hours` | Number | 72 | How long *Later* snoozes the optional prompt. |
| `update_message` | String | empty | Optional custom prompt text. |
| `update_url` | String | empty | Optional link; empty = this app's Play Store page. |

Template file: `Docs/Firebase/remoteconfig.template.json`; deploy with `firebase deploy --only remoteconfig` from the
repo root (replaces the whole template). Real-time Remote Config pushes changes to running apps within seconds;
the prompt appears on the next menu screen, never mid-level.

**Triggering a store update (after 2.0.0 is live for 100% of users):** Firebase console › Remote Config › set
`update_latest_version` = `2.0.0` › Publish. For a forced update (critical bug only) also set
`update_min_version`. Do **not** raise it before the build is live everywhere, or players are sent to a store page
that still serves the old version.

---

## 7. Analytics events

| Event | When | Parameters |
|---|---|---|
| `level_start` | level begins | level_name, mode, level_number, chapter, tier, resumed |
| `level_end` | completed / failed | success, stars, time_sec, mistakes, hints, extra_chance, first_clear / arrows_left |
| `tutorial_complete` | first clear of level 8 | |
| `picture_unlocked` | new picture | picture_id |
| `daily_complete` | daily solved | date, streak |
| `hint_used` | hint given | source (free / ad), level_number |
| `rewarded_ad` | rewarded finished | placement, outcome |
| `interstitial_ad` | interstitial shown | placement |
| `ad_impression` | every LevelPlay impression | ad_platform, ad_source, ad_format, ad_unit_name, value, currency |
| `spend_virtual_currency` | theme bought | item_name, value |
| `update_prompt` | update prompt | kind, action, latest_version |
| `review_prompt` | review prompt | action (shown / rate / later), levels_completed |

Suggested dashboards: D1/D7 retention; `level_end` success rate by `level_number` (difficulty spikes);
`hint_used` source split; `ad_impression` revenue by format; `review_prompt` rate vs later.
Live debugging: `adb shell setprop debug.firebase.analytics.app in.tfptechnologies.arrowcanvas`, then Firebase ›
DebugView.

---

## 8. Building

### 8.1 Prerequisites (build machine)
* Unity Hub + **6000.6.10f1** with Android Build Support (SDK, NDK, OpenJDK).
* `Assets/google-services.json` present (§6).
* Internet on the first build (Gradle downloads the dependencies listed in `mainTemplate.gradle`).
* Upload keystore `arrowcanvas.jks` (alias `arrowcanvas`), kept **outside** the repo with its passwords in a
  password manager. Losing it means you can only ship updates through a Play upload-key reset.

### 8.2 Version bump (every upload)
*Player Settings › Other Settings:* **Version** (e.g. `2.0.1`) and **Bundle Version Code** (must be higher than
any code ever uploaded; currently **2**). Or pass `-versionName` / `-versionCode` to the CLI build.

**Player Settings to keep as they are:** *Run In Background* **on** (§4.6); *Predictive Back Support* **off**
(with it on, Android drops the Back key before it reaches the game: logcat shows "OnBackInvokedCallback is enabled,
drop Back Key Event"). *ArrowCanvas › Setup › Configure Player Settings* enforces both.

### 8.3 Development APK (testing on a phone)
*File › Build And Run* (Development Build ticked in the Android build profile) or
*ArrowCanvas › Build › Android APK (Development)* → `Builds/Android/ArrowCanvas-dev.apk`.
MIUI/HyperOS: enable *Developer options › Install via USB* or tap **Install** on the phone's prompt, otherwise the
install fails with `INSTALL_FAILED_USER_RESTRICTED`.

### 8.4 Release AAB (Google Play)
1. *Player Settings › Publishing Settings*: select the upload keystore and alias, enter the passwords (Unity keeps
   them for the session only), or set the environment variables `ARROWCANVAS_KEYSTORE`,
   `ARROWCANVAS_KEYSTORE_PASS`, `ARROWCANVAS_KEY_ALIAS`, `ARROWCANVAS_KEY_PASS` for CLI builds.
2. Untick **Development Build**.
3. *ArrowCanvas › Build › Android App Bundle (Release AAB)* → `Builds/Android/ArrowCanvas.aab`. The script warns if
   the keystore is missing (a debug-signed AAB is rejected by Play) and refuses to build without the AdMob App ID.
4. CLI (editor closed):
   ```bash
   /Applications/Unity/Hub/Editor/6000.6.10f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -quit \
     -projectPath . -buildTarget Android \
     -executeMethod ArrowCanvas.EditorTools.BuildScript.BuildFromCommandLine -aab -out Builds/Android/ArrowCanvas.aab
   ```
5. Check the log line `[Build] Version 2.0.0 (2), package …, signed with upload key`.

### 8.5 Dependencies
Android libraries are declared in `*Dependencies.xml` files (Firebase, LevelPlay, `Scripts/Editor/PlayReviewDependencies.xml`)
and written into `Assets/Plugins/Android/mainTemplate.gradle` by the External Dependency Manager. After adding or
changing an ad network: *Assets › External Dependency Manager › Android Resolver › Resolve*. Commit the regenerated
`mainTemplate.gradle`, `settingsTemplate.gradle` and `ProjectSettings/AndroidResolverDependencies.xml`.

### 8.6 Do not commit
`Assets/Settings/Build Profiles/Android™.asset` changes that only set a deploy target (they contain a phone serial),
`google-services.json`, keystores, passwords, `Builds/`, `Library/`.

### 8.7 Freeing disk space
`Library/` grows to about 10 GB, mostly the IL2CPP/Gradle build cache in `Library/Bee`. Close the Unity editor, then:
```bash
Tools/clean_project.sh -n        # dry run: list what would go and how much space it frees
Tools/clean_project.sh --light   # build caches only (~9 GB); the editor reopens without a re-import
Tools/clean_project.sh           # everything Unity regenerates: Library, Temp, Logs, IDE project files, ...
```
Add `--builds` to also delete `Builds/` (APK/AAB) and `--user-settings` for the editor layout. Only git-ignored
paths are deleted, and the script refuses to run while the editor has the project open. It never touches
`google-services.json`, keystores or `Assets/Firebase/Plugins/x86_64` (none of them regenerate). After a full clean
the next open re-imports everything and re-downloads packages (internet, several minutes); the first Android build
after any clean is slower.

---

## 9. Testing

### 9.1 Automated (run before every release)
*Window › General › Test Runner*: **EditMode** (105 tests) and **PlayMode** (16 tests; `VisualCaptureTests` is
Explicit and only renders store screenshots). CLI (editor closed):
```bash
Unity -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults TestResults/editmode.xml
Unity -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults TestResults/playmode.xml
```
Result for 2.0.0 (2026-12-08): **EditMode 105/105 passed, PlayMode 15/15 passed (+1 Explicit capture test)**.

### 9.2 Device QA checklist
Use a budget phone (2–3 GB RAM), a mid-range phone and, if possible, a tablet. Release candidates should be
installed from **Play Internal testing**, not adb (the review sheet only works from Play).

- [ ] Fresh install → tutorial → levels 1–10 play; no interstitial before level 10 is done.
- [ ] Interstitials: none within 3 levels **and** 5 minutes of the previous one; one appears once either is met.
- [ ] Review prompt after level 5; *Later* → again after level 8; *Rate now* → Play review sheet; never again.
- [ ] Hints: 3 free (badge ×3, ×2, ×1), then **AD**; reward only after the ad completes; counter resets next day.
- [ ] Extra chance / double coins / daily bonus via rewarded ads; early close gives nothing.
- [ ] No banner anywhere.
- [ ] Haptics on buttons, escapes, blocked moves and level complete; Vibration off stops all of them.
- [ ] Volume keys and notification shade during music: sound keeps playing.
- [ ] Airplane mode: launch, play, hints after the free 3 show "no ad" and never block.
- [ ] Kill the app mid-level → *Continue* resumes the exact board.
- [ ] Daily challenge across midnight / timezone change; streak correct.
- [ ] Remote Config: set `update_latest_version` to `9.0.0` → *Update available* on the next menu; revert.
- [ ] Android Back on every screen and dialog; gesture navigation; notch / punch-hole.
- [ ] 60 FPS on levels 190–200; 30-minute session without memory growth.
- [ ] Settings: Music / Sound effects / Vibration switches; Privacy export → reset → import round trip.
- [ ] Play Console pre-launch report: no crashes, no accessibility blockers.

### 9.3 Useful adb commands
```bash
ADB=/Applications/Unity/Hub/Editor/6000.6.10f1/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb
$ADB logcat -s Unity                                   # game logs: [Ads] [RemoteConfig] [Firebase] [Haptics] [Review] [UI]
$ADB shell dumpsys package in.tfptechnologies.arrowcanvas | grep -E "versionName|versionCode|VIBRATE"
$ADB install -r Builds/Android/ArrowCanvas-dev.apk
```

### 9.4 Ads testing without risking the AdMob account
Never tap live ads on your own phones. Register every test phone as a **test device** in AdMob (Settings › Test
devices, using the phone's advertising ID) and in LevelPlay (Testing › Test devices). The LevelPlay Test Suite
(`launchTestSuiteInDevelopmentBuilds`) shows each network's status and loads test ads per ad unit.

---

## 10. Google Play Console

Listing texts, graphics and the full App content answers: [PlayStore/STORE_LISTING.md](PlayStore/STORE_LISTING.md).

1. **App content:** privacy policy URL (§5.3); **Contains ads: Yes**; target audience **13+**; content rating via
   IARC (expected Everyone / PEGI 3); Data safety per §5.1 (collected and shared: device or other IDs, app activity,
   app info and performance, approximate location; purposes advertising, analytics, fraud prevention; encrypted in
   transit: yes).
2. **app-ads.txt:** publish the LevelPlay/AdMob lines on the developer website listed in the store listing.
3. **Release:** Testing › Internal testing → upload `ArrowCanvas.aab` → Play App Signing on → testers → roll out.
   New personal developer accounts need a **closed test with 12+ testers for 14 days** before production.
4. **Production:** staged rollout (e.g. 10% → 50% → 100%), watching Android vitals between steps.

Release notes 2.0.0 (max 500 characters):
```
Big update!
• Cuter, rounder arrows and smoother visuals
• 3 free hints every day
• Gentle haptics (turn off in Settings)
• Fewer interruptions: no banner ads
• Sound keeps playing when you change the volume
• Fixes and performance improvements
```

---

## 11. Running the game after launch

| Task | How |
|---|---|
| Prompt players to update | Remote Config `update_latest_version` (§6.1), only after the build is 100% live |
| Force an update | also `update_min_version`; reserve for broken builds |
| Watch stability | Play Console › Android vitals (crash rate < 1.09%, ANR rate < 0.47% thresholds) |
| Watch revenue | LevelPlay dashboard (ARPDAU, fill rate per network); Firebase `ad_impression` |
| Tune difficulty | Firebase `level_end` success rate by level; regenerate with the Level Editor, validate, ship an update |
| Change ad pacing | `AdsConfig.asset › frequency`, ship an update (not remote-controlled) |
| Reply to reviews | Play Console › Ratings and reviews |
| New ad network | LevelPlay Network Manager → Resolve dependencies → Test Suite → update Data safety and privacy policy |

---

## 12. Secrets and repository hygiene

* **Never in git:** keystore files and passwords, `google-services.json`, any API secret. The repo is public.
* Ad unit ids, LevelPlay app key, AdMob App ID and Firebase project id are identifiers, not secrets (they ship inside
  the APK anyway).
* Keystore: one offline backup plus the password manager entry; enrol in Play App Signing so a lost upload key can
  be reset.

---

## 13. Known issues and open items

| Item | Status / action |
|---|---|
| Live banner fill | Banners are off. If re-enabled: AdMob served test banners but no live banners (check the AdMob banner ad unit and app status first). |
| ironSource Ads | Returns errors / no fill until the app is live and approved; AdMob fills interstitial and rewarded meanwhile. |
| Product name | Player Settings now says `Arrow Canvas`; `ProjectSetup.ProductName` still says `ArrowCanvas: Tap Escape` and would restore it if *Run Full Project Setup* is used. Decide on one name. |
| 8 Firebase plugin `.meta` files | Still in Unity's old importer format (console warning only); `PluginMetaUpgrader` cannot re-save them yet. Harmless for builds. |
| Real-device QA | Done on one Redmi (MIUI, Android 15). Run §9.2 on more devices before production. |
| Review sheet | Only verifiable from a Play install (Internal testing). |
| Placeholder audio / font | See `ASSET_MANIFEST.md`; replace with licensed assets if not done. |
| EEA/UK | Needs a certified CMP before launch there (§5.4). |

---

## 14. Troubleshooting

| Symptom | Cause / fix |
|---|---|
| `INSTALL_FAILED_USER_RESTRICTED` | MIUI blocks USB installs: enable *Install via USB* or tap Install on the phone. |
| App crashes on launch after network changes | AdMob App ID missing in Mediated Network Settings. |
| No ads at all | No internet, consent declined, or ads not yet approved; check `adb logcat -s Unity` for `[Ads]`. |
| `Mediation No fill` | Normal for new apps / new ad units; verify test devices, wait, check dashboards. |
| Remote Config "Fetch failed … installation auth token" | Device offline or wrong `google-services.json`. |
| No vibration | Vibration off in Settings, no motor, or the device's touch-vibration setting is off. |
| Android Back key does nothing | *Predictive Back Support* was turned on in Player Settings; turn it off (§8.2). On MIUI a *long* press of Back can be set to kill the app: that is a phone setting, not the game. |
| Gradle "plugin com.android.application not found" | Transient network failure on first Gradle run; build again. |
| Version prompt shows for the current build | `update_latest_version` is higher than the installed `bundleVersion`. |

Related docs: [ARCHITECTURE.md](ARCHITECTURE.md) · [FIREBASE_SETUP.md](FIREBASE_SETUP.md) ·
[LEVELPLAY_SETUP.md](LEVELPLAY_SETUP.md) · [LEVEL_SCHEMA.md](LEVEL_SCHEMA.md) ·
[PlayStore/STORE_LISTING.md](PlayStore/STORE_LISTING.md) · `../RELEASE_CHECKLIST.md` · `../TEST_RESULTS.md`
