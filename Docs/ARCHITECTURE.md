# Architecture

## Assemblies

| Assembly | Depends on | Contents |
|---|---|---|
| `ArrowCanvas.Logic` (noEngineReferences) | – | `Puzzle` (GridPos, Direction, ArrowPath, BoardModel/occupancy grid, MoveValidator, PuzzleSolver, LevelGenerator, DifficultyEvaluator, LevelValidator, LevelData schema, PuzzleSession), `Content` (CampaignPlan, CampaignBuilder, TutorialLevels, PictureCatalog/PictureMasks, DailyChallenge/StreakCalculator), `Economy` (EconomyRules, RewardCalculator, ThemeCatalog, RewardLedger, AdFrequencyRules, AchievementRules), `Persistence` (SaveData, SaveMigrator), `Common` (PCG32 DeterministicRandom, FNV-1a) |
| `ArrowCanvas.Runtime` | Logic, TMP, uGUI, Notifications | MonoBehaviours, services, rendering, UI |
| `ArrowCanvas.Editor` | Logic, Runtime | tooling |
| `ArrowCanvas.Tests.EditMode` / `.PlayMode` | Logic, Runtime | NUnit tests |

The solver/generator never touch Unity, so they are deterministic across devices (integer math + PCG32, no
`UnityEngine.Random`, no float decisions, no hash-set iteration order) and unit-testable.

## Runtime composition

`GameBootstrap` (only object in `Main.unity`) → `GameServices.Create` (composition root) → `ScreenManager` (code-built
uGUI) → `GameplayController` (board) → `GameManager` (flow). One `GameServices.Current` reference exists for UI
builder code; systems otherwise receive dependencies via constructors.

| Spec module | Implementation |
|---|---|
| GameBootstrap, GameStateMachine, GameManager, EventBus | `Runtime/Core` |
| PuzzleLevel / ArrowPath / BoardModel / OccupancyGrid / MoveValidator / PuzzleSolver / LevelGenerator / DifficultyEvaluator | `Logic/Puzzle` (`LevelData` = PuzzleLevel, occupancy grid inside `BoardModel`) |
| ArrowController / PuzzleAnimationController | `Runtime/Puzzle/ArrowView`, `BoardView`, `ArrowMeshBuilder` |
| JourneyManager, DailyChallengeManager, PicturePuzzleManager | `Runtime/Modes/ModeManagers.cs` |
| CampaignProgression, CurrencyManager, RewardManager, StarsManager*, AchievementManager | `Runtime/Progression` (*stars live in CampaignProgression + `EconomyRules.Stars`) |
| ScreenManager, GameplayHUD, MainMenu, ChapterMap, Calendar, Gallery, Settings, ThemeManager | `Runtime/UI` |
| SaveManager, AudioManager, HapticManager, LocalizationManager, Notifications, Share | `Runtime/Services` |
| AdsManager, IAdsService, EditorMockAdsService, LevelPlayAdsService, RewardedShowFlow, AdPlacementController, AdRewardCoordinator, AdFrequencyLimiter, ConsentManager | `Runtime/Ads` |
| PuzzleLevelEditorWindow, BulkLevelGenerator, LevelValidator, SilhouetteImporter, ContentValidationReport | `Scripts/Editor` |

## Puzzle rules (exact)

* Arrow = ordered orthogonally-adjacent cells tail→head, ≥2 cells, no self-intersection, head direction = final segment.
* Escape iff every cell on the straight ray from the head to the boundary is empty (`MoveValidator.Evaluate`, pure).
* Validation rejects overlaps, out-of-bounds, zero length, head/segment mismatch and rays crossing their own body.
* Removal only frees cells (monotonic) ⇒ a board is solvable iff the "blocked-by" graph is acyclic; the solver is a
  topological sort that also yields the longest dependency chain, initial free arrows, edges and deadlocks.
* Hints = any currently removable arrow (always safe by monotonicity); the one unblocking most others is preferred.

## Generator (reverse construction)

Each new arrow is inserted into a maintained removal order at a position p where every arrow on its exit ray is
removed before it and every arrow whose ray crosses its body is removed after it (`maxCover < p ≤ minRay`). Appending
with an empty ray is the classic "exit ray clear in the current construction state"; the generalisation lets later
arrows fill pockets, which is what makes dense boards and recognisable silhouettes possible. Tail-extension fills the
last holes for pictures under the same ordering constraint. Every result is re-verified by the gameplay solver,
scored, and accepted/rejected against tier constraints with bounded attempts and diagnostics.

## Escape animation

The rendered centre line (rounded corners, arc-length parameterised) is extended along the exit direction; the
visible window `[s, s+L]` slides forward, so the head leads and the body follows its own bends like a ribbon. Logic is
committed before the animation starts. Idle arrows are batched in one mesh; only animated arrows get their own
renderer (few draw calls even on 26×26 boards). Taps that would visually cross an escaping arrow are queued and
treated as committed, so fast correct play is never penalised.

## Persistence

JSON (`JsonUtility`) in `persistentDataPath`, written temp → flush → `File.Replace` with `.bak`; corrupt files are
quarantined, backup restored, newer-schema files are never overwritten; `SaveMigrator` upgrades step by step.
Saves after every committed move, on pause/background and quit. Export/import via clipboard + file.
