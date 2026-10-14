# Level schema (v1)

Files: `Assets/ArrowCanvas/Resources/Levels/Campaign/level_###.json` (exactly 200) and
`Levels/DailyFallback/fallback_#.json`. Serialized from `ArrowCanvas.Puzzle.LevelData` with `JsonUtility`.

| Field | Type | Meaning |
|---|---|---|
| `schemaVersion` | int | currently 1; validator rejects unknown versions |
| `generatorVersion` | int | `LevelGenerator.Version` used to build it |
| `id` | string | `campaign_012`, `daily_2026-10-13`, ... |
| `mode` | int | 0 Campaign, 1 Daily, 2 Picture, 3 Demo |
| `levelNumber` | int | 1..200 for campaign |
| `tier` | int | 0 Beginner, 1 Intermediate, 2 Advanced, 3 Expert, 4 Special Picture |
| `chapterIndex` | int | -1 introduction, 0..23 chapters |
| `width`, `height` | int | board size (3..32) |
| `seed` | long | generation seed (0 for hand-authored) |
| `pictureId` | string | picture catalog id, empty if none |
| `pictureMask` | string | `width*height` chars, `'1'` = inside silhouette, row 0 = bottom |
| `tutorialKey` | string | localization key shown at level start |
| `arrows[]` | `{id, path[], head, theme}` | `path` = flattened x,y pairs tail→head; `head` = 0 Up,1 Right,2 Down,3 Left; `theme` = palette slot 0..4 (cosmetic) |
| `obstacles[]` | int[] | flattened x,y (unused in v1 content, supported by rules) |
| `difficulty` | object | arrowCount, boardCells, occupiedCells, occupancyPercent, averageLengthX100, averageTurnsX100, initiallyFree, dependencyEdges, longestChain, distractors, visualDensityPercent, score |
| `verifiedSolution` | int[] | QA-only removal order (arrow ids); gameplay never depends on it |
| `checksum` | string | FNV-1a 64 over size + arrow geometry + obstacles; verified on load |

Coordinates: `(0,0)` is the bottom-left cell, y grows upwards.
Editing: use **ArrowCanvas > Level Editor** (Save recomputes difficulty, solution and checksum). Re-run
**Content > Validate All Content** before committing.
