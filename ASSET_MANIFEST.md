# Asset Manifest

Source pack copied unchanged from `C:\Users\shubh\Downloads\ArrowCanvas_Unity_Assets_Complete\ArrowCanvas_AssetPack`
to `Assets/ArrowCanvas/Art/AssetPack` (445 files incl. its own `ASSET_MANIFEST.json`). Per the pack's README, all
artwork/audio were newly generated original assets for this project; no third-party IP or logos.

## In use

| Asset | Path | Used for | License / status |
|---|---|---|---|
| Logos (stacked, symbol) | `AssetPack/Branding/*.png` | Splash + Unity splash logo (stacked); Home (symbol + live TMP wordmark, so it follows the theme colour) | Original (pack). The horizontal logo PNG is no longer used: it is cropped at the top and its white lettering vanished on the light theme. |
| App icon 1024 | `AssetPack/Publishing/icon_source_1024x1024.png` | Default (non-Android) icon | Original (pack) |
| Adaptive icon layers | `Art/Generated/AppIcon/adaptive_{foreground,background}.png` | Android adaptive icon | Derived from pack symbol (generated in this project) |
| Backgrounds dark/light (7+7) | `AssetPack/Backgrounds/{Dark,Light}` | Screen backgrounds (hidden in high-contrast mode). The two `gameplay_*` images are not used: gameplay shows the board camera | Original (pack) |
| UI icons (32) | `Art/Generated/Icons/icon_*.png` | All UI icons, theme-tinted | White alpha masks at 192 px. Rasterised from the pack's SVGs, except calendar, gallery, gift, hint, settings, zoom_reset and vibration, which were redrawn (the pack versions lost their inner detail as masks: gear became a dot, gallery/calendar blank squares). Sources + script: `Tools/icons/` |
| Effects | `AssetPack/Gameplay/Effects/fx_blocked_flash.png` | Blocked-cell marker | Original (pack) |
| Gallery frames (3) | `AssetPack/UI/Frames` | Gallery tiles | Original (pack) |
| Silhouettes (25) | `AssetPack/PicturePuzzles/Silhouettes/*_mask.png` | Picture catalog masks, locked gallery tiles | Original (pack). **Statue of Liberty and Eiffel Tower are thin; revise for stronger silhouettes.** Landmark designs: verify rights/appearance before publishing per pack README |
| Reveals (25) | `AssetPack/PicturePuzzles/Reveals/*_reveal.png` | Picture reveal + gallery | Original (pack), stylised concept art – consider final illustrations |
| SFX (21) | `AssetPack/Audio/SFX` | All sound effects | **Synthetic placeholders** (pack) – replace/master before launch |
| Music (3) | `AssetPack/Audio/Music` | Ambient loop rotation | **Demo loops** (pack) – replace with final soundtrack |
| Font | `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF` | All text | Liberation Sans, SIL Open Font License 1.1 (ships with TextMeshPro) |
| Arrow geometry | procedural (`ArrowStroke.shader`, `ArrowMeshBuilder`) | All arrows | Code, no textures |
| Rounded panels | procedural (`UIFactory`) | All UI panels/buttons | Code |

## Not used in the build (reference / store only)

`AssetPack/Gameplay/Arrows/*` (reference sprites; arrows are procedural), `UI/Buttons`, `UI/Dialogs`, `UI/Badges`
(UI is code-built and theme-tinted), other `Gameplay/Effects/fx_*`, `Backgrounds/*/gameplay_*`,
`Branding/arrowcanvas_logo_horizontal.png`, `Reference/*` (art direction
sheets, not production sprites), `Previews/*`, `Publishing/promo_concept_*` (concepts – **not** real screenshots),
`Publishing/feature_graphic_1024x500.png` (usable for the store listing), SVG sources, `Themes/*.json` (palettes
re-implemented in `ThemeCatalog`).

## Memory budget (Android)

Every sprite listed in `Resources/ArrowCanvasConfig` is loaded with the config and stays resident, so the config
lists only art the game shows. Import rules (`AssetImportRules.cs`): backgrounds ASTC 8×8 (≈0.5 MB each instead
of ≈0.9 MB at 6×6), icons ASTC 4×4 (≈37 KB each instead of 147 KB RGBA32), silhouettes capped at 256 px (only
shown as small locked tiles), everything else ASTC 6×6. Texture memory for config art drops from roughly 27 MB to
roughly 13 MB.

## Required replacements / additions before commercial release

1. **Rounded display font** with commercial license and Devanagari coverage for Hindi (e.g. an OFL family such as
   Nunito + Noto Sans Devanagari): create TMP font assets, assign in `ArrowCanvasConfig.font`, set `hi.json`
   `fontReady: true` after native-speaker review.
2. Final mastered SFX set (21 cues) and 2–3 licensed music loops.
3. Stronger silhouettes for `statue_of_liberty` and `eiffel_tower` (or hand-tune levels 72/128 in the Level Editor).
4. Real device screenshots for Google Play (the `Docs/Screenshots` renders are in-engine QA captures at 1080×2340).
5. ~~Privacy policy URL~~ done: https://shubhamsinghsatna.github.io/ArrowCanvas/privacy-policy.html
