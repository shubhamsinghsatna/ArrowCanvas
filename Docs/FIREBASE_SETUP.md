# Firebase: Analytics + Remote Config (Android)

The game is already wired for Firebase. Until the SDK is imported it uses console analytics (development builds and
editor only) and the in-app Remote Config defaults, so nothing breaks without it. Importing the SDK switches the
Firebase code on automatically (`Scripts/Editor/FirebaseDefines.cs` adds `ARROWCANVAS_FIREBASE*` defines).

## 1. Firebase console

1. Create a project (Google Analytics: **on**, link or create a GA4 property).
2. Add an **Android app** with package name `in.tfptechnologies.arrowcanvas`, nickname "ArrowCanvas".
3. Download **google-services.json** and put it in `Assets/` (exact file name, no "(2)").
   It is git-ignored (this repository is public), as are the files Firebase generates from it and the SDK's
   desktop-only `Assets/Firebase/Plugins/x86_64/` libraries (one is over GitHub's 100 MB limit). On a fresh clone,
   re-import the Firebase .unitypackage (Analytics + Remote Config) and copy google-services.json back in.
   It identifies the Firebase project (not a secret, but keep it out of public forks if you prefer).

## 2. SDK (Firebase Unity SDK 14.x)

Use the **.unitypackage** files: download the Firebase Unity SDK zip from https://firebase.google.com/download/unity
and import (Assets > Import Package > Custom Package):

* `dotnet4/FirebaseAnalytics.unitypackage`
* `dotnet4/FirebaseRemoteConfig.unitypackage`

**In the import dialog untick the `ExternalDependencyManager` folder.** The project already has Unity's own copy
(`com.unity.external-dependency-manager`, installed with LevelPlay); two copies conflict. Do not install Firebase as
UPM tgz packages for the same reason (they pull in Google's EDM package).

Then: *Assets > External Dependency Manager > Android Resolver > Force Resolve*, and check the Console for
`[Setup] Firebase defines for Android: ARROWCANVAS_FIREBASE, ..._ANALYTICS, ..._REMOTECONFIG`
(or run *ArrowCanvas > Setup > Refresh Firebase Defines*). Firebase 14 needs minSdk 24 (project: 26).

## 3. Analytics events

| Event | When | Main parameters |
|---|---|---|
| `level_start` | a level begins | level_name, mode, level_number, chapter, tier, resumed |
| `level_end` | completed or failed | success, stars, time_sec, mistakes, hints, extra_chance, first_clear / arrows_left |
| `tutorial_complete` | first clear of level 8 | |
| `picture_unlocked` | new picture | picture_id |
| `daily_complete` | daily solved | date, streak |
| `hint_used` | hint given | source (free / ad), level_number |
| `rewarded_ad` | rewarded ad finished | placement, outcome (rewarded / dismissedearly / unavailable) |
| `interstitial_ad` | interstitial shown | placement |
| `ad_impression` | every LevelPlay impression | ad_platform, ad_source, ad_format, ad_unit_name, value, currency (USD) |
| `spend_virtual_currency` | theme bought | item_name, value |
| `update_prompt` | update prompt | kind (optional / required), action (shown / update / later), latest_version |
| `review_prompt` | store review prompt | action (shown / rate / later), levels_completed |

User property: `app_version`. Players can switch analytics off in *Settings > Privacy, ads & data*; the US
"Do not sell or share" switch also denies ad-personalisation consent in Analytics.

## 4. Remote Config: store update prompts

The five parameters are ready in [`Firebase/remoteconfig.template.json`](Firebase/remoteconfig.template.json).
Publish them once, either way:

* **Console:** Firebase console > *Run* > **Remote Config** > **Create configuration** (first time) or the **⋮** menu >
  **Publish from a file** > choose `Docs/Firebase/remoteconfig.template.json` > **Publish**.
* **CLI** (repo root has `firebase.json` and `.firebaserc` for project `arrow-canvas-26`): sign in with the Google
  account that owns the project (`firebase login:add`, then `firebase login:use <email>`) and run
  `firebase deploy --only remoteconfig`. This replaces the whole Remote Config template.

Or create them by hand:

| Key | Type | Default | Meaning |
|---|---|---|---|
| `update_latest_version` | String | (empty) | Newest version on Google Play, e.g. `1.0.3`. Older installs see **Update available** (Update / Later). |
| `update_min_version` | String | (empty) | Oldest supported version. Older installs see **Update required** (cannot be dismissed). |
| `update_prompt_interval_hours` | Number | 72 | How long "Later" snoozes the optional prompt for the same version. |
| `update_message` | String | (empty) | Optional custom text for the prompt. |
| `update_url` | String | (empty) | Optional link; empty = this app's Play Store page. |

Versions compare as numbers (`1.0.10` > `1.0.9`) against the app's *Version* (Player Settings > bundleVersion).
Typical release flow: publish the new build to Play, wait until it is live for everyone, then set
`update_latest_version`. Only raise `update_min_version` for breaking problems. Prompts appear only on menu screens,
never during a level; malformed values never block players. Values are cached on the device, so the last fetched
configuration also applies offline. Release builds fetch at most once an hour (development builds every launch),
and **real-time Remote Config** pushes every newly published template to running apps within seconds, so a raised
`update_latest_version` / `update_min_version` triggers the prompt on the player's next menu screen without a restart.

**To trigger a store update** (after the new build is live on Google Play): Remote Config > edit
`update_latest_version` to the new version (e.g. `2.0.0`) > **Save** > **Publish changes**. For a forced update, also
set `update_min_version`.

## 5. Testing

* Development build: Remote Config fetches on every launch; `adb logcat -s Unity` shows `[Firebase] Ready.`,
  `[RemoteConfig] Fetched ...` and analytics calls.
* Firebase console > Analytics > **DebugView**: run
  `adb shell setprop debug.firebase.analytics.app in.tfptechnologies.arrowcanvas` and relaunch the app.
* Update prompt: set `update_latest_version` above the installed version (e.g. `9.0.0`), publish, relaunch.

## 6. Play Console and privacy

Firebase Analytics adds to the Data safety form: **App activity** (app interactions), **App info and performance**
(diagnostics), **Device or other IDs** (app instance ID); purpose Analytics; collection can be turned off in the
app. The privacy policy (`privacy-policy.html`) already describes Firebase.
