# Asset Manifest

Source pack copied unchanged from `C:\Users\shubh\Downloads\ArrowCanvas_Unity_Assets_Complete\ArrowCanvas_AssetPack`
to `Assets/ArrowCanvas/Art/AssetPack` (445 files incl. its own `ASSET_MANIFEST.json`). Per the pack's README, all
artwork/audio were newly generated original assets for this project; no third-party IP or logos.

## In use

| Asset | Path | Used for | License / status |
|---|---|---|---|
| Logos (horizontal, stacked, symbol) | `AssetPack/Branding/*.png` | Home, splash, Unity splash logo, adaptive icon | Original (pack). *Horizontal logo PNG appears cropped at the top of the symbol – re-export with padding.* |
| App icon 1024 | `AssetPack/Publishing/icon_source_1024x1024.png` | Android legacy + round icon | Original (pack) |
| Adaptive icon layers | `Art/Generated/AppIcon/adaptive_{foreground,background}.png` | Android adaptive icon | Derived from pack symbol (generated in this project) |
| Backgrounds dark/light (8+8) | `AssetPack/Backgrounds/{Dark,Light}` | Screen backgrounds (hidden in high-contrast mode) | Original (pack) |
| UI icons (31) | `Art/Generated/Icons/icon_*.png` | All UI icons, theme-tinted | Rasterised at 192 px from the pack's SVGs, converted to white alpha masks |
| Effects | `AssetPack/Gameplay/Effects/fx_*.png` | Blocked-cell marker (others available) | Original (pack) |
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
(UI is code-built and theme-tinted; badges are loaded into config for future use), `Reference/*` (art direction
sheets, not production sprites), `Previews/*`, `Publishing/promo_concept_*` (concepts – **not** real screenshots),
`Publishing/feature_graphic_1024x500.png` (usable for the store listing), SVG sources, `Themes/*.json` (palettes
re-implemented in `ThemeCatalog`).

## Required replacements / additions before commercial release

1. **Rounded display font** with commercial license and Devanagari coverage for Hindi (e.g. an OFL family such as
   Nunito + Noto Sans Devanagari): create TMP font assets, assign in `ArrowCanvasConfig.font`, set `hi.json`
   `fontReady: true` after native-speaker review.
2. Final mastered SFX set (21 cues) and 2–3 licensed music loops.
3. Stronger silhouettes for `statue_of_liberty` and `eiffel_tower` (or hand-tune levels 72/128 in the Level Editor).
4. Real device screenshots for Google Play (the `Docs/Screenshots` renders are in-engine QA captures at 1080×2340).
5. ~~Privacy policy URL~~ done: https://shubhamsinghsatna.github.io/ArrowCanvas/privacy-policy.html
