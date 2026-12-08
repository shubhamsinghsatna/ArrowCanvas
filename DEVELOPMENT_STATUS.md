# Development Status

Engine: **Unity 6000.6.10f1** (built originally on 6000.0.73f1). Rendering: **Universal Render Pipeline 17.6** (2026-12-08), unlit 2D profile
(forward; lights, shadows, HDR, MSAA, depth/opaque textures off; SRP batcher on; `Assets/ArrowCanvas/Rendering`,
assigned automatically). The UI canvas is drawn by a UI camera stacked on the board camera, because URP's
overlay-canvas path drew nothing on an Adreno 619 / Vulkan test phone in the first attempt. The arrow shader keeps a
Built-In fallback SubShader. 🟡 To verify on device. Input: **Input System
1.20** (enhanced touch, Input System UI module) replacing the deprecated Input Manager. Gamma colour space,
IL2CPP ARMv7+ARM64, min SDK 26, target SDK auto (36 installed).
Arrow look (2026-12-08): smaller arrows (half width 0.11, head 0.32 × 0.27, rounder heads `_HeadRound` 0.085) with
candy gloss shading (top-left highlight from a world-space dome normal in UV2). Eyes were tried and removed at the
user's request. Old-format plugin .meta files from the Firebase package are re-saved automatically by
`Editor/PluginMetaUpgrader.cs` (menu ArrowCanvas > Setup > Upgrade Old Plugin Meta Files).
Packages: `com.unity.inputsystem 1.20.2`, `com.unity.ugui 2.6.0`
(uGUI + TextMeshPro), `com.unity.services.levelplay 9.7.0` (ads, see `Docs/LEVELPLAY_SETUP.md`),
`com.unity.mobile.notifications 2.5.0`, `com.unity.test-framework 1.8.0`, `com.unity.2d.sprite`, IDE integrations.
Code: Logic 23 files / ~3.0k lines, Runtime 40 / ~7.3k, Editor 9 / ~1.7k, Tests 9 / ~1.8k.

Legend: ✅ done & verified in this environment · 🟡 implemented, needs device/external verification · ⬜ not done

## Phase 1 – Core prototype
- ✅ Project setup, `Main.unity` + `Phase1Demo.unity`, procedural curved-arrow renderer (analytic AA shader)
- ✅ Precise input (tap/drag/pinch/double-tap/long-press, UI-blocking, cell-exact picking with tolerance)
- ✅ Three demo puzzles (How to Play › Practice 1–3), ribbon escape animation, win/lose logic

## Phase 2 – Content engine
- ✅ Level schema (`Docs/LEVEL_SCHEMA.md`), checksums, validator (all structural rules)
- ✅ Reverse-construction generator (deterministic PCG32, bounded attempts, diagnostics), solver, difficulty evaluator
- ✅ Level Editor window (draw/extend/flip/erase, mask painting, catalog/PNG silhouettes, generate from seed or campaign slot, validate, heatmaps, blocking links, exit rays, solution preview, save/export, bulk validate)
- ✅ Automated generator tests (100 generated puzzles per run across tiers, reproducibility, masks)

## Phase 3 – Campaign
- ✅ 8 intro levels (3 hand-authored + 5 generated, each with tutorial text) + 24 × 8 chapters, pattern B,B,I,I,I,A,A,E
- ✅ Exactly 200 bundled level files, all solver-verified (`Docs/CONTENT_VALIDATION.md`: PASSED, 0 errors, 0 warnings)
- ✅ Difficulty rises across chapters; harder curve since 2026-12-04 (chapter mean score 247 → 754, was 179 → 655; arrows free at start about 35 % → 15 %; boards 8×11 → 22×26, 19 → 106 arrows). Levels 1–8 unchanged.
- ✅ Chapter map, level select, stars / best time / mistakes / hints per level, unlocking, replay
- 🟡 Chapter 15 & 22 picture finales score slightly below their chapter's Advanced levels (thin silhouettes); acceptable, can be hand-tuned

## Phase 4 – Picture Puzzles
- ✅ Silhouette importer → 64×64 catalog masks, aspect-fit to any board size
- ✅ 25 picture milestones (L8 + every chapter finale), ≥85 % silhouette coverage enforced
- ✅ Reveal overlay (artwork, name, coins, share via Android share sheet), gallery with 5 categories incl. Sunday "Special Collections"
- 🟡 Statue of Liberty / Eiffel Tower masks are thin — artist revision recommended

## Phase 5 – Daily Challenge
- ✅ Deterministic per local date (FNV-1a + salt + generator version), weekly tier pattern, Sunday picture
- ✅ Bounded retries + 7 bundled verified fallbacks; seed/checksum stored per date
- ✅ Calendar with completed/perfect/missed markers, streaks (same-day clears only), once-per-date rewards, history
- 🟡 Optional daily reminder (Unity Mobile Notifications, Android 13 permission) — needs device test

## Phase 6 – UI, audio, economy
- ✅ All 16 screens + pause/complete/failed/reveal/dialog overlays (screenshots in `Docs/Screenshots`)
- ✅ Coins (themes only), hints: 3 free per day (local date), then one rewarded ad per hint; hints are never sold
  (2026-12-08: coin hints and hint packs removed), no charge when no move, disabled during animation; chances, extra chance
- ✅ 2026-12-08: Settings has no Accessibility or Language sections (saved values reset to defaults); Home's fire/streak
  pill removed; sound fixed (Main.unity's camera had no AudioListener, so everything was silent); Remote Config
  real-time updates + `Docs/Firebase/remoteconfig.template.json` (publish via console or `firebase deploy --only remoteconfig`)
- ✅ Six cosmetic themes (shop), high contrast, reduced motion, colour-independent feedback (shapes/text)
- ✅ Separate music / SFX / UI channels, mute + volumes; haptics (soft / warning / celebration) with toggle
- ✅ Localization architecture (307 EN strings, no hard-coded UI text); 🟡 Hindi scaffold hidden until a Devanagari font + native review
- ✅ Statistics + 13 achievements; local save with atomic writes, backup recovery, migrations, export/import, reset

## Phase 7 – Ads (Unity LevelPlay)
- ✅ `IAdsService`, `EditorMockAdsService`, `NullAdsService`, `LevelPlayAdsService` (+ `RewardedShowFlow`), `AdPlacementController`, `AdRewardCoordinator` (idempotent ledger), `AdFrequencyLimiter`, `ConsentManager` (UMP)
- ✅ Rewarded: extra chance, hint, double coins, daily bonus · Interstitial pacing rules · menu-only banners
- 🟡 LevelPlay 9.7.0 integrated (rewarded, interstitial, menu banner with layout inset, US do-not-sell toggle); compiled and unit-tested in the editor — **not yet device-tested**. Networks: ironSource Ads, Unity Ads, AdMob (App ID set; see `Docs/LEVELPLAY_SETUP.md`).

## Analytics & Remote Config (Firebase)
- ✅ `GameAnalytics` events (levels, hints, rewarded/interstitial ads, ad revenue from LevelPlay impressions, daily, pictures, purchases, update prompts), player opt-out in Privacy; console logging until the SDK is installed
- ✅ Remote Config store-update prompts (`update_latest_version` optional / `update_min_version` required), rules unit-tested (`UpdatePolicyTests`), shown on menus only
- 🟡 Firebase SDK not imported yet and the Firebase-specific code is not compiled until it is: follow `Docs/FIREBASE_SETUP.md`, then verify in DebugView

## Phase 8 – Android release prep
- ✅ Player settings (portrait, IL2CPP, ARM64, SDK levels, icons incl. adaptive, splash colours/logo, AAB)
- ✅ Build script with env-var keystore signing; see TEST_RESULTS.md for the AAB build outcome
- ⬜ Physical-device QA and performance profiling (not performed — no device attached)
- ⬜ Real package name, upload keystore, store listing, privacy policy URL (publisher tasks; RELEASE_CHECKLIST.md)

## Release 2.0.0 (2026-12-08)
- ✅ Version 2.0.0 (code 2); EditMode 105/105 and PlayMode 15/15 passing (+1 Explicit capture test)
- ✅ Daily free hints (3/day) then rewarded ads; interstitial gap 3 levels or 5 minutes; banners off
- ✅ Review prompt (Play In-App Review) after level 5, every 3 levels until "Rate now"
- ✅ Haptics working (VIBRATE permission via build hook), Android Back key fixed (predictive back off), audio keeps playing behind system overlays
- ✅ Firebase Analytics + Remote Config (real-time) live; device-tested on a Redmi (MIUI, Android 15)
- See `Docs/PRODUCTION_GUIDE.md` for the full production manual
