using System;
using System.Collections;
using System.IO;
using ArrowCanvas.Ads;
using ArrowCanvas.Core;
using ArrowCanvas.Gameplay;
using ArrowCanvas.Puzzle;
using ArrowCanvas.UI.Screens;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ArrowCanvas.Tests.Play
{
    /// <summary>
    /// Boots the real game (offline, editor mock ads) with an isolated save folder and drives it through the same
    /// code paths as touch input (GameplayController.HandleArrowTap).
    /// </summary>
    public class GameplayPlayModeTests
    {
        private string _dir;
        private GameBootstrap _boot;
        private GameObject _camera;

        private GameManager Manager => _boot.Manager;
        private GameplayController Gameplay => _boot.Manager.Gameplay;
        private GameServices Services => _boot.Services;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "arrowcanvas_play_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            yield return Boot();
        }

        private IEnumerator Boot()
        {
            GameBootstrap.SaveDirectoryOverride = _dir;
            GameBootstrap.SkipSplashDelay = true;
            _camera = new GameObject("Main Camera") { tag = "MainCamera" };
            _camera.AddComponent<Camera>();
            _boot = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            float timeout = Time.realtimeSinceStartup + 10f;
            while (!_boot.Ready && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.IsTrue(_boot.Ready, "game failed to boot");
        }

        private void Shutdown()
        {
            if (_boot != null) UnityEngine.Object.DestroyImmediate(_boot.gameObject);
            if (_camera != null) UnityEngine.Object.DestroyImmediate(_camera);
            _boot = null;
            _camera = null;
            GameServices.ResetForTests();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Shutdown();
            GameBootstrap.SaveDirectoryOverride = null;
            GameBootstrap.SkipSplashDelay = false;
            yield return null;
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private IEnumerator WaitForAnimations(float seconds = 8f)
        {
            float timeout = Time.realtimeSinceStartup + seconds;
            while (Gameplay.IsAnimating && Time.realtimeSinceStartup < timeout) yield return null;
            yield return null;
        }

        private static int FindBlocked(PuzzleSession s)
        {
            for (int i = 0; i < s.Board.ArrowCount; i++)
                if (!s.Board.IsRemoved(i) && !s.Board.Evaluate(i).CanEscape) return i;
            return -1;
        }

        [UnityTest]
        public IEnumerator Boot_ReachesMenus_WithoutNetwork()
        {
            yield return null;
            Assert.AreEqual(GameState.Menu, Services.State.State);
            Assert.NotNull(Manager.Screens.Current);
            Assert.IsTrue(Services.Content.HasCampaignLevel(1));
        }

        [UnityTest]
        public IEnumerator DemoPuzzle_PlaysToCompletion()
        {
            Manager.PlayDemo(2);
            yield return null;
            var session = Gameplay.Session;
            Assert.NotNull(session);
            foreach (var id in PuzzleSolver.Solve(session.Board).SolutionIds)
            {
                Gameplay.HandleArrowTap(session.Board.IndexOfId(id));
                yield return null;
            }
            float timeout = Time.realtimeSinceStartup + 10f;
            while (Services.State.State != GameState.LevelComplete && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.AreEqual(GameState.LevelComplete, Services.State.State);
            Assert.IsTrue(Manager.Screens.IsOverlayOpen<LevelCompleteOverlay>());
            Assert.AreEqual(0, session.Mistakes);
        }

        [UnityTest]
        public IEnumerator FastCorrectSequence_WithoutWaiting_IsNeverPenalised()
        {
            Manager.PlayDemo(2);
            yield return null;
            var session = Gameplay.Session;
            foreach (var id in PuzzleSolver.Solve(session.Board).SolutionIds)
                Gameplay.HandleArrowTap(session.Board.IndexOfId(id)); // all in the same frame
            Assert.AreEqual(0, session.Mistakes);
            float timeout = Time.realtimeSinceStartup + 10f;
            while (Services.State.State != GameState.LevelComplete && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.AreEqual(GameState.LevelComplete, Services.State.State);
            Assert.AreEqual(0, session.Mistakes);
        }

        [UnityTest]
        public IEnumerator BlockedTap_CostsChance_AndDoesNotMoveArrow()
        {
            Manager.PlayDemo(0);
            yield return null;
            var s = Gameplay.Session;
            int blocked = FindBlocked(s);
            int remaining = s.Board.RemainingCount;
            Gameplay.HandleArrowTap(blocked);
            yield return null;
            Assert.AreEqual(1, s.Mistakes);
            Assert.AreEqual(remaining, s.Board.RemainingCount);
            Assert.IsFalse(s.Board.IsRemoved(blocked));
            Assert.AreEqual(1, Services.Save.Data.activeBoard.mistakes, "state saved after the committed mistake");
        }

        [UnityTest]
        public IEnumerator RapidRepeatedTaps_RemoveOnlyOnce()
        {
            Manager.PlayDemo(0);
            yield return null;
            var s = Gameplay.Session;
            int free = PuzzleSolver.FindHint(s.Board);
            int before = s.Board.RemainingCount;
            for (int i = 0; i < 6; i++) Gameplay.HandleArrowTap(free);
            yield return null;
            Assert.AreEqual(before - 1, s.Board.RemainingCount);
            Assert.AreEqual(0, s.Mistakes, "taps on an escaping arrow are ignored, never penalised");
        }

        [UnityTest]
        public IEnumerator TapDuringEscapeAnimation_IsQueuedAndExecuted()
        {
            Manager.PlayDemo(0); // level-2 layout: arrow 1 waits for arrow 2
            yield return null;
            var s = Gameplay.Session;
            int lower = s.Board.IndexOfId(1), blocker = s.Board.IndexOfId(2);
            Assert.IsFalse(s.Board.Evaluate(lower).CanEscape);
            Gameplay.HandleArrowTap(blocker);
            Assert.IsTrue(Gameplay.IsAnimating);
            Gameplay.HandleArrowTap(lower); // logically free now, visually still crossing the escaping arrow
            Assert.IsFalse(s.Board.IsRemoved(lower), "conflicting input waits for the animation");
            yield return WaitForAnimations();
            float timeout = Time.realtimeSinceStartup + 5f;
            while (!s.Board.IsRemoved(lower) && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.IsTrue(s.Board.IsRemoved(lower));
            Assert.AreEqual(0, s.Mistakes);
        }

        [UnityTest]
        public IEnumerator Hint_ChargesOnce_AndPointsAtRemovableArrow()
        {
            Manager.PlayDemo(2); // no tutorial guidance on this board, so the first hint is a paid one
            yield return null;
            int hints = Services.Currency.FreeHints;
            Assert.AreEqual(HintResult.Shown, Gameplay.RequestHint());
            Assert.AreEqual(hints - 1, Services.Currency.FreeHints);
            Assert.IsTrue(Gameplay.Session.Board.Evaluate(Gameplay.View.HintIndex).CanEscape);
            Assert.AreEqual(HintResult.AlreadyShown, Gameplay.RequestHint(), "repeated tap points at the same arrow again");
            Assert.AreEqual(hints - 1, Services.Currency.FreeHints, "same highlighted hint is not charged twice");
        }

        [UnityTest]
        public IEnumerator Hint_IsUnavailableDuringAnimation_AndNothingIsCharged()
        {
            Manager.PlayDemo(2);
            yield return null;
            int hints = Services.Currency.FreeHints;
            Gameplay.HandleArrowTap(PuzzleSolver.FindHint(Gameplay.Session.Board));
            Assert.AreEqual(HintResult.Busy, Gameplay.RequestHint());
            Assert.AreEqual(hints, Services.Currency.FreeHints);
            yield return WaitForAnimations();
        }

        [UnityTest]
        public IEnumerator ProcessTermination_ResumesExactBoard()
        {
            Manager.PlayCampaign(1);
            yield return null;
            var s = Gameplay.Session;
            Gameplay.HandleArrowTap(PuzzleSolver.FindHint(s.Board));
            yield return WaitForAnimations();
            int remaining = s.Board.RemainingCount;
            Manager.SendMessage("OnApplicationPause", true); // what Android sends when the app is backgrounded

            Shutdown(); // simulate the OS killing the process
            yield return null;
            yield return Boot();
            Assert.IsTrue(Manager.HasResumableBoard(out var key));
            Assert.AreEqual("campaign:1", key);
            Manager.Continue();
            yield return null;
            Assert.AreEqual(remaining, Gameplay.Session.Board.RemainingCount);
        }

        [UnityTest]
        public IEnumerator PauseAndResume_StopsInputAndTime()
        {
            Manager.PlayDemo(1);
            yield return null;
            Manager.Pause();
            Assert.AreEqual(GameState.Paused, Services.State.State);
            Assert.IsFalse(Gameplay.Input.InputEnabled);
            long t = Gameplay.Session.ElapsedMs;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(t, Gameplay.Session.ElapsedMs, "timer frozen while paused");
            Manager.Resume();
            Assert.AreEqual(GameState.Playing, Services.State.State);
            Assert.IsTrue(Gameplay.Input.InputEnabled);
        }

        [UnityTest]
        public IEnumerator UnavailableAd_NeverTrapsThePlayer()
        {
            Manager.PlayDemo(0);
            yield return null;
            var s = Gameplay.Session;
            int blocked = FindBlocked(s);
            for (int i = 0; i < 3; i++) { Gameplay.HandleArrowTap(blocked); yield return null; }
            float timeout = Time.realtimeSinceStartup + 3f;
            while (Services.State.State != GameState.LevelFailed && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.IsTrue(Manager.Screens.IsOverlayOpen<LevelFailedOverlay>());

            Services.Ads.Config.editorSimulateNoFill = true;
            try
            {
                bool told = false;
                Services.Ads.Rewards.Request(AdPlacement.RewardedExtraChance, "test", () => Assert.Fail("no reward without ad"), _ => told = true);
                Assert.IsTrue(told);
            }
            finally { Services.Ads.Config.editorSimulateNoFill = false; }

            Gameplay.Restart(); // free restart is always available
            Assert.AreEqual(SessionState.Playing, s.State);
            Assert.AreEqual(0, s.Mistakes);
        }

        [UnityTest]
        public IEnumerator RewardedExtraChance_GrantsAfterMockCallback()
        {
            Manager.PlayDemo(0);
            yield return null;
            var s = Gameplay.Session;
            int blocked = FindBlocked(s);
            for (int i = 0; i < 3; i++) { Gameplay.HandleArrowTap(blocked); yield return null; }
            yield return new WaitForSecondsRealtime(0.8f);
            float timeout = Time.realtimeSinceStartup + 3f;
            while (!Services.Ads.Rewards.IsAvailable && Time.realtimeSinceStartup < timeout) yield return null;
            bool granted = false;
            Services.Ads.Rewards.Request(AdPlacement.RewardedExtraChance, Gameplay.RewardContext("chance"), () =>
            {
                granted = true;
                Gameplay.GrantExtraChance();
            }, null);
            Assert.IsFalse(granted, "reward waits for the SDK callback");
            timeout = Time.realtimeSinceStartup + 3f;
            while (!granted && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.IsTrue(granted);
            Assert.AreEqual(SessionState.Playing, s.State);
            Assert.AreEqual(1, s.ChancesRemaining);
        }

        [UnityTest]
        public IEnumerator DenseExpertBoard_FitsScreen_AndSmallArrowsArePickable()
        {
            Services.Save.Data.campaign.highestUnlocked = 200;
            Manager.PlayCampaign(200);
            yield return null;
            yield return null;
            var view = Gameplay.View;
            var cam = Gameplay.CameraController.Camera;
            var b = view.LocalBounds;
            foreach (var corner in new[] { new Vector2(b.xMin, b.yMin), new Vector2(b.xMax, b.yMax) })
            {
                var sp = cam.WorldToScreenPoint(view.transform.TransformPoint(corner));
                Assert.That(sp.x, Is.InRange(-1f, Screen.width + 1f));
                Assert.That(sp.y, Is.InRange(-1f, Screen.height + 1f));
            }
            var board = Gameplay.Session.Board;
            for (int i = 0; i < board.ArrowCount; i++)
            {
                var arrow = board.GetArrow(i);
                for (int c = 0; c < arrow.Length; c++)
                    Assert.AreEqual(i, view.PickArrow(view.CellToLocal(arrow[c]) + new Vector2(0.3f, -0.3f)), $"arrow {i} cell {c}");
            }
        }

        [UnityTest]
        public IEnumerator ZoomAndPan_StayClamped_AndDoubleTapResetRestoresFit()
        {
            Manager.PlayDemo(2);
            yield return null;
            var camCtl = Gameplay.CameraController;
            float fit = camCtl.FitSize;
            camCtl.ZoomAround(new Vector2(Screen.width / 2f, Screen.height / 2f), 3f);
            Assert.IsTrue(camCtl.IsZoomedIn);
            camCtl.PanPixels(new Vector2(100000f, 100000f));
            var p = camCtl.Camera.transform.position;
            var b = Gameplay.View.LocalBounds;
            Assert.LessOrEqual(p.x, b.xMax + 0.01f);
            Assert.LessOrEqual(p.y, b.yMax + 0.01f);
            camCtl.ResetZoom(true);
            Assert.AreEqual(fit, camCtl.Camera.orthographicSize, 1e-3f);
        }

        [UnityTest]
        public IEnumerator ThemeChange_UpdatesBoardAndCamera()
        {
            Manager.PlayDemo(0);
            yield return null;
            Services.Save.Data.themes.owned.Add("ocean_blue");
            Services.Theme.Apply("ocean_blue", false);
            yield return null;
            Assert.AreEqual(Services.Theme.Palette.Background, Gameplay.CameraController.Camera.backgroundColor);
        }
    }
}
