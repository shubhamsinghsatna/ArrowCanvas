# Test Results

Latest run: macOS, Unity 6000.6.10f1 batch mode, 2026-12-03, after the UI/UX and asset-memory pass: EditMode
79/79, PlayMode 15/15 (+ capture test passed; all 27 screens re-rendered and reviewed). Android build not re-run.

Original run: Windows 11, Unity 6000.0.73f1 batch mode, 2026-10-13. Raw NUnit XML: `TestResults/*.xml`.
**No physical Android device testing has been performed.**

| Suite | Result |
|---|---|
| EditMode (`ArrowCanvas.Tests.EditMode`) | **79 / 79 passed** |
| PlayMode (`ArrowCanvas.Tests.PlayMode`) | **15 / 15 passed** (+1 opt-in capture test, run separately: passed) |
| Content validation (`ContentValidationReport`) | **PASSED** – 200/200 levels, 0 errors, 0 warnings |
| Compilation (Logic, Runtime, Editor, both test assemblies) | 0 errors, 0 warnings |
| Android build (IL2CPP, ARMv7+ARM64, AAB, debug-signed) | **Succeeded** – `Builds/Android/ArrowCanvas.aab` 37.6 MB, 0 errors, 24 benign toolchain warnings, 21 min |

## Coverage by requirement

**Puzzle logic** – straight & curved removal, blocked behaviour + first-blocker identification + free distance,
evaluation never mutates, boundary heads, head/segment mismatch, out-of-bounds, self-intersection, body overlap,
zero-length / non-adjacent cells, exit ray through own body, multiple valid moves, deadlock cycle (no hint offered),
full solution + verification on a clone, mid-level state solving, hints always removable, monotonic removal.

**Generator** – 25 puzzles × 4 tiers valid & solvable with verified sequences, seed reproducibility (identical JSON),
30 seeds → 30 distinct puzzles, collision-free and inside silhouette with ≥85 % coverage, bounded attempts with
diagnostics, PRNG determinism/distribution, FNV-1a reference vectors.

**Campaign** – exactly 200 bundled files, all valid/solvable incl. stored solutions, B,B,I,I,I,A,A,E pattern and
chapter indices, 25 pictures exactly at L8,16,…,200 (unique), silhouette fit, no duplicates, difficulty growth
(ch1 < ch13 < ch24; L16 easier than L193/L200), daily fallbacks valid, localization coverage.

**Daily** – same date ⇒ same puzzle, salt/seed stability guard, 21 consecutive dates distinct & valid, weekday tier
mapping + Sunday picture, app restart same day keeps puzzle, midnight/DST/leap-day/DateTimeKind handling, streak
rules, rewards once per date.

**Persistence** – new profile round trip, mid-level resume after simulated process death, resume rejected for other
content, corrupt primary → backup, both corrupt → fresh profile, atomic write (no temp file), v1→v2 migration +
repair, newer-schema file never overwritten, export/import, replay never duplicates rewards, reset keeps settings.

**Economy & ads** – star rules, coin table (+perfect, daily, picture bonuses), reward flags, interstitial pacing
(first 10 levels, 3 levels, 180 s, after rewarded, not mid-game), ledger idempotency, reward only after SDK callback,
duplicate callbacks, early dismissal, unavailable ad never blocks, themes cosmetic.

**Session & input** – chances/fail, successes cost nothing + combo, extra chance, repeated taps ignored, restart,
no hint on cleared board; gestures: tap, drag ≠ tap, long press, pinch cancels tap & finger-lift, double tap, slow tap;
rounded path sampling and mesh windows.

**PlayMode (real game loop, temp save folder, editor mock ads)** – boot to menus offline, demo played to completion,
fast correct taps in one frame never penalised (regression test for a bug found and fixed here), blocked tap costs a
chance and is saved, rapid repeated taps remove once, tap during escape queued then executed, hint charged once and
points at a removable arrow, hint disabled during animation without charge, process termination → exact resume,
pause freezes input and timer, unavailable ad never traps + free restart, rewarded extra chance after mock callback,
level 200 (26×26) fits screen and every cell is pickable, zoom/pan clamping + reset, theme change updates board/camera.

## Visual verification

`VisualCaptureTests` renders 25 screens at 1080×2340 into `Docs/Screenshots` (in-engine renders, not device captures).
All screens were reviewed; issues found and fixed during review: TMP resources not imported in batch mode, HUD hearts
overflow, oversized hint-glow arrowhead, practice title, canvas layer.

## Not yet verified (requires hardware or external setup)

Real-device frame rate / memory / thermal on budget phones, touch feel, haptics, notifications permission,
Android share sheet, back button, safe areas on notched devices, AdMob SDK + UMP consent with test ads (plugin not
installed in this environment), signed release upload.
