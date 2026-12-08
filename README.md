# ArrowCanvas: Tap Escape

Offline 2D curved-arrow escape puzzle for Android (portrait), built with **Unity 6000.6.10f1** (originally 6000.0.73f1).
Tap arrows whose exit path is clear; winding arrows glide out like ribbons. Three modes: **Classic Journey** (200
bundled, solver-verified levels), **Daily Challenge** (deterministic per local date) and **Picture Puzzles**
(25 silhouette milestones with collectible reveals). Monetized with ads through Unity LevelPlay (optional rewarded ads and paced interstitials; no banners). Current
version **2.0.0** — start with **[Docs/PRODUCTION_GUIDE.md](Docs/PRODUCTION_GUIDE.md)** for building, releasing and
operating the game.

## Quick start

1. Open the folder in **Unity Hub** with editor **6000.6.10f1** (Android Build Support installed).
2. Open `Assets/ArrowCanvas/Scenes/Main.unity` and press **Play**.
   (`Phase1Demo.unity` boots straight into a demo puzzle.)
3. Editor tools live in the **ArrowCanvas** menu:
   - `Setup > Run Full Project Setup` – re-applies Android player settings, TMP resources, config assets, picture
     catalog, regenerates + validates the campaign and rebuilds scenes (all idempotent).
   - `Level Editor` – draw/edit/generate/validate puzzles, silhouette masks, heatmaps, solution preview.
   - `Content > Validate All Content` – bulk validation → `Docs/CONTENT_VALIDATION.md`.
   - `Build > Android App Bundle (Release AAB)` / `Android APK (Development)`.

In the editor, mouse = touch: click to tap, drag to pan, mouse wheel to zoom, hold to inspect, double-click empty
space to reset the view. Ads use an editor mock (configurable no-fill / early-close in `Resources/AdsConfig`).

## Command line (CI)

```bash
Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod ArrowCanvas.EditorTools.ProjectSetup.RunFromCommandLine
Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod ArrowCanvas.EditorTools.ProjectSetup.RunAssetsFromCommandLine   # same, but levels untouched
Unity.exe -batchmode -nographics -projectPath . -executeMethod ArrowCanvas.EditorTools.ContentValidationReport.RunFromCommandLine
Unity.exe -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults TestResults/editmode.xml
Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults TestResults/playmode.xml
Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testFilter VisualCaptureTests   # Docs/Screenshots
Unity.exe -batchmode -nographics -projectPath . -buildTarget Android -executeMethod ArrowCanvas.EditorTools.BuildScript.BuildFromCommandLine -aab -out Builds/Android/ArrowCanvas.aab
```

## Project layout

```
Assets/ArrowCanvas/
  Art/AssetPack/        your original asset pack (unchanged)      Art/Generated/  icon masks, adaptive app icon
  Resources/            ArrowCanvasConfig, AdsConfig, Levels/Campaign (200 json), Levels/DailyFallback (7),
                        Pictures/picture_catalog.json, Localization/en.json + hi.json
  Scenes/               Main.unity (build scene), Phase1Demo.unity
  Shaders/              ArrowStroke.shader (analytic anti-aliased strokes; URP + Built-In fallback)
  Rendering/            URP pipeline asset + renderer (Setup > Configure Render Pipeline (URP); auto-assigned)
  Scripts/Logic/        pure C# (no UnityEngine): puzzle model, solver, generator, difficulty, campaign plan,
                        daily challenge, economy rules, save data + migrations       -> ArrowCanvas.Logic.asmdef
  Scripts/Runtime/      Core, Services, Ads, Progression, Modes, Puzzle (rendering/input), Gameplay, UI
  Scripts/Editor/       setup, import rules, silhouette importer, bulk generator, validator, level editor, build
  Tests/EditMode, Tests/PlayMode
Docs/                   architecture, schema, LevelPlay ads setup, content reports, screenshots
Tools/build_localization.py   source of the localization tables
Tools/clean_project.sh        frees disk space: deletes regenerable git-ignored caches (Library, Logs, ...); -h for options
Tools/icons/                  redrawn icon SVGs + build_icons.sh (macOS sips) → Art/Generated/Icons
```

See `Docs/PRODUCTION_GUIDE.md` (start here), `DEVELOPMENT_STATUS.md`, `ASSET_MANIFEST.md`, `TEST_RESULTS.md`, `RELEASE_CHECKLIST.md`, `Docs/ARCHITECTURE.md`,
`Docs/LEVEL_SCHEMA.md`, `Docs/LEVELPLAY_SETUP.md` and `Docs/FIREBASE_SETUP.md`.
