# ArrowCanvas — Unity-ready Art & Audio Asset Pack

## Design system
Dark Navy `#0B1020` • Cyan `#26D9E7` • Violet `#7968FF` • Gold `#FFC857` • Pink `#FB7185` • Green `#34D399`.

## Inventory
- `Branding/`: scalable original icon marks and logotypes.
- `Backgrounds/Dark`, `Backgrounds/Light`: 1080×1920 backgrounds, independent PNGs.
- `UI/Icons`: 29 icon subjects in neon and light variants, SVG and PNG.
- `UI/Buttons`, `UI/Dialogs`, `UI/Badges`, `UI/Frames`: UI sprites (use 9-slice for panels, or recreate with Unity UI).
- `Gameplay/Arrows`: *reference sprite shapes* for 6 curved-arrow variants in 5 colors. The final game must render arbitrary arrow geometry procedurally.
- `Gameplay/Effects`: lightweight static SVG/PNG effects; animation itself must be implemented in Unity.
- `PicturePuzzles/Silhouettes`: 25 unique black masks.
- `PicturePuzzles/Reveals`: 25 named illustrative matching reveals.
- `Audio/SFX`: 21 original *synthetic placeholder* WAV effects; replace/master as needed before commercial launch.
- `Audio/Music`: 3 original *demo ambient loops*, not final professionally mixed soundtracks.
- `Publishing`: Google Play icon, feature graphic, and six **promotional concepts**, not actual in-game screenshots. Replace with genuine game captures before publishing.
- `Reference`: generated art-direction contact sheets, **NOT production-ready sprites**; labels and baked-in content make them unsuitable as UI texture atlases.
- `Themes`: six JSON palette configurations with sample swatch SVG+PNG.

## Unity import recommendations
- UI sprites PNG: Sprite (2D and UI); enable alpha, disable mipmaps; choose suitable per-platform texture compression.
- Silhouette mask PNG: Sprite, preserve transparency; do not trust these masks as automatically valid playable picture levels.
- SVGs: import using a compatible Unity Vector Graphics workflow or use included PNG alternatives.
- Background PNG: UI Image with aspect-preserving crop/scale. All have 1080×1920 size.
- Generated arrow sprites show **visual variants only**. Use procedural LineRenderer/mesh and exact integer-grid logic for the real puzzle.
- `AssetManifest.json` lists every file and path.

## Limitations and authenticity
The 25 silhouettes and reveals are stylized concept assets; landmarks and some animal forms may need bespoke artist revisions before final release. No licensed famous-character IP is included. No Unity project/scenes, level files, gameplay code or ad SDK integrations are included in this **asset-only** deliverable.
Icons/backgrounds and illustrations are newly generated for this task. Fonts are not included; acquire any chosen open-license fonts separately.
