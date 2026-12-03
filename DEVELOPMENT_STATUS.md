# Development Status

Engine: **Unity 6000.0.73f1 (Unity 6 LTS)**, built-in 2D renderer (no lighting needed; cheaper than URP on budget
GPUs), Gamma colour space, legacy Input Manager, IL2CPP ARMv7+ARM64, min SDK 26, target SDK auto (36 installed).
Packages: `com.unity.ugui 2.0.0` (uGUI + TextMeshPro), `com.unity.test-framework 1.6.0`,
`com.unity.mobile.notifications 2.4.3`, `com.unity.2d.sprite`, IDE integrations. Google Mobile Ads: optional, see
`Docs/ADMOB_SETUP.md`. Code: Logic 23 files / ~3.0k lines, Runtime 40 / ~7.3k, Editor 9 / ~1.7k, Tests 9 / ~1.8k.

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
- ✅ Difficulty rises across chapters (mean score 178 → 654; boards 7×9 → 21×26, 3 → 101 arrows)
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
- ✅ Coins, hints (3 free, 120 coins, no charge when no move, disabled during animation), chances, extra chance, hint packs
- ✅ Six cosmetic themes (shop), high contrast, reduced motion, colour-independent feedback (shapes/text)
- ✅ Separate music / SFX / UI channels, mute + volumes; haptics (soft / warning / celebration) with toggle
- ✅ Localization architecture (307 EN strings, no hard-coded UI text); 🟡 Hindi scaffold hidden until a Devanagari font + native review
- ✅ Statistics + 13 achievements; local save with atomic writes, backup recovery, migrations, export/import, reset

## Phase 7 – AdMob
- ✅ `IAdsService`, `EditorMockAdsService`, `NullAdsService`, `AdMobAdsService`, `AdPlacementController`, `AdRewardCoordinator` (idempotent ledger), `AdFrequencyLimiter`, `ConsentManager` (UMP)
- ✅ Rewarded: extra chance, hint, double coins, daily bonus · Interstitial pacing rules · menu-only banners
- 🟡 `AdMobAdsService`/UMP code is compiled only when the plugin is installed — **not compiled or device-tested here** (plugin not downloaded). Install per `Docs/ADMOB_SETUP.md` and verify with test ads.

## Phase 8 – Android release prep
- ✅ Player settings (portrait, IL2CPP, ARM64, SDK levels, icons incl. adaptive, splash colours/logo, AAB)
- ✅ Build script with env-var keystore signing; see TEST_RESULTS.md for the AAB build outcome
- ⬜ Physical-device QA and performance profiling (not performed — no device attached)
- ⬜ Real package name, upload keystore, store listing, privacy policy URL (publisher tasks; RELEASE_CHECKLIST.md)
