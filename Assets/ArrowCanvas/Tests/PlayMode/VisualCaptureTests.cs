using System;
using System.Collections;
using System.IO;
using ArrowCanvas.Content;
using ArrowCanvas.Core;
using ArrowCanvas.Puzzle;
using ArrowCanvas.UI.Screens;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ArrowCanvas.Tests.Play
{
    /// <summary>
    /// Opt-in visual capture of every screen at phone resolution, rendered off-screen from the real game.
    /// Run: Unity -batchmode -runTests -testPlatform PlayMode -testFilter VisualCapture  (writes Docs/Screenshots).
    /// These are genuine in-engine renders for QA/design review; Play Store screenshots must still be taken on device.
    /// </summary>
    [Explicit, Category("Capture")]
    public class VisualCaptureTests
    {
        private const string OutDir = "Docs/Screenshots";
        private string _dir;
        private GameBootstrap _boot;
        private GameObject _camGo;
        private Camera _uiCam;
        private RenderTexture _rt;

        private GameManager Manager => _boot.Manager;
        private GameServices Services => _boot.Services;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "arrowcanvas_capture_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            Directory.CreateDirectory(OutDir);
            GameBootstrap.SaveDirectoryOverride = _dir;
            GameBootstrap.SkipSplashDelay = true;
            _camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = _camGo.AddComponent<Camera>();
            _rt = new RenderTexture(1080, 2340, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = _rt;
            _boot = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            cam.cullingMask = ~(1 << 5);
            if (_boot.Manager.Screens.UICamera != null)
            {
                // URP: the game already stacks its UI camera on this camera, so rendering it draws board + UI.
                // Give it the same target so the camera-space canvas is laid out at the capture resolution.
                _boot.Manager.Screens.UICamera.targetTexture = _rt;
                _uiCam = null;
            }
            else
            {
            var uiGo = new GameObject("CaptureUICamera");
            uiGo.transform.SetParent(_camGo.transform.parent, false);
            uiGo.transform.position = new Vector3(1000f, 0f, -10f); // far from the board, never moved by gameplay
            _uiCam = uiGo.AddComponent<Camera>();
            _uiCam.orthographic = true;
            _uiCam.orthographicSize = 10f;
            _uiCam.clearFlags = CameraClearFlags.Nothing;
            _uiCam.cullingMask = 1 << 5;
            _uiCam.targetTexture = _rt;
            _uiCam.enabled = false;
            var canvas = _boot.Manager.Screens.Canvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _uiCam;
            canvas.planeDistance = 5f;
            canvas.sortingOrder = 1000;
            }
            float timeout = Time.realtimeSinceStartup + 10f;
            while (!_boot.Ready && Time.realtimeSinceStartup < timeout) yield return null;
            // Make the profile interesting: progress, stars, coins, pictures and dailies.
            var data = Services.Save.Data;
            data.profile.coins = 1840;
            data.campaign.highestUnlocked = 43;
            for (int n = 1; n <= 42; n++)
            {
                var r = data.campaign.GetOrCreate(n);
                r.completed = true;
                r.stars = n % 5 == 0 ? 2 : 3;
                r.bestTimeMs = 30000 + n * 1700;
            }
            data.pictures.unlocked.AddRange(new[] { "cat", "heart", "dog", "star", "butterfly" });
            data.pictures.specialEditions.Add("rocket");
            var today = Services.Daily.Today;
            for (int d = 1; d <= 9; d++)
            {
                if (d == 4) continue;
                var key = DailyChallenge.DateKey(today.AddDays(-d));
                data.daily.records.Add(new Persistence.DailyRecord { dateKey = key, completed = true, onTime = true, perfect = d % 3 == 0, rewarded = true });
            }
            data.stats.arrowsRemoved = 1532;
            data.stats.levelsCompleted = 42;
            data.stats.perfectClears = 31;
            data.stats.playSeconds = 9420;
            data.stats.dailiesCompleted = 8;
            data.stats.bestCombo = 12;
            Services.Achievements.Evaluate();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_boot != null) UnityEngine.Object.DestroyImmediate(_boot.gameObject);
            if (_camGo != null) UnityEngine.Object.DestroyImmediate(_camGo);
            if (_uiCam != null) UnityEngine.Object.DestroyImmediate(_uiCam.gameObject);
            if (_rt != null) _rt.Release();
            GameServices.ResetForTests();
            GameBootstrap.SaveDirectoryOverride = null;
            GameBootstrap.SkipSplashDelay = false;
            yield return null;
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private IEnumerator Shot(string name, int frames = 20)
        {
            for (int i = 0; i < frames; i++) yield return null;
            Canvas.ForceUpdateCanvases();
            var cam = _camGo.GetComponent<Camera>();
            // In batch mode the camera-space canvas geometry lags one manual render behind; render twice.
            for (int pass = 0; pass < 2; pass++)
            {
                Canvas.ForceUpdateCanvases();
                cam.Render(); // with URP this renders the whole stack (board, then the game's UI camera)
                if (_uiCam != null) _uiCam.Render();
            }
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private IEnumerator PlayPartially(float fraction)
        {
            var s = Manager.Gameplay.Session;
            var solution = PuzzleSolver.Solve(s.Board).SolutionIds;
            int count = (int)(solution.Length * fraction);
            for (int i = 0; i < count; i++)
            {
                Manager.Gameplay.HandleArrowTap(s.Board.IndexOfId(solution[i]));
                yield return null;
            }
            float timeout = Time.realtimeSinceStartup + 6f;
            while (Manager.Gameplay.IsAnimating && Time.realtimeSinceStartup < timeout) yield return null;
        }

        [UnityTest]
        public IEnumerator CaptureAllScreens()
        {
            Manager.Screens.Show<HomeScreen>(null, true);
            yield return Shot("01_home");
            Manager.Screens.Show<ChapterMapScreen>();
            yield return Shot("02_chapter_map");
            Manager.Screens.Show<LevelSelectScreen>(4);
            yield return Shot("03_level_select");
            Manager.Screens.Show<DailyCalendarScreen>();
            yield return Shot("09_daily_calendar");
            Manager.Screens.Show<PictureCategoriesScreen>();
            yield return Shot("10_picture_categories");
            Manager.Screens.Show<PictureGalleryScreen>(PictureCategory.Animals);
            yield return Shot("11_picture_gallery");
            Manager.Screens.Show<ShopScreen>();
            yield return Shot("12_shop");
            Manager.Screens.Show<StatisticsScreen>();
            yield return Shot("13_statistics");
            Manager.Screens.Show<SettingsScreen>();
            yield return Shot("14_settings");
            Manager.Screens.Show<HowToPlayScreen>();
            yield return Shot("15_how_to_play");
            Manager.Screens.Show<PrivacyScreen>();
            yield return Shot("16_privacy");

            Manager.PlayCampaign(1);
            yield return Shot("05a_gameplay_tutorial");
            Manager.PlayCampaign(12);
            yield return Shot("05b_gameplay_intermediate");
            yield return PlayPartially(0.35f);
            Manager.Gameplay.RequestHint();
            yield return Shot("05c_gameplay_hint", 30);

            Services.Save.Data.campaign.highestUnlocked = 200;
            Manager.PlayCampaign(200);
            yield return Shot("05d_gameplay_level200_dense");
            Manager.PlayCampaign(40);
            yield return Shot("05e_picture_level_butterfly");

            // Escape animation mid-flight.
            var s = Manager.Gameplay.Session;
            Manager.Gameplay.HandleArrowTap(PuzzleSolver.FindHint(s.Board));
            yield return Shot("05f_escape_in_motion", 6);

            Manager.Pause();
            yield return Shot("06_pause");
            Manager.Resume();

            // Blocked tap feedback
            for (int i = 0; i < s.Board.ArrowCount; i++)
                if (!s.Board.IsRemoved(i) && !s.Board.Evaluate(i).CanEscape) { Manager.Gameplay.HandleArrowTap(i); break; }
            yield return Shot("05g_blocked_feedback", 8);

            yield return PlayPartially(1f);
            float timeout = Time.realtimeSinceStartup + 6f;
            while (!Manager.Screens.IsOverlayOpen<PictureRevealOverlay>() && Time.realtimeSinceStartup < timeout) yield return null;
            yield return Shot("07a_picture_reveal", 60);
            Manager.Screens.CloseAllOverlays();
            Manager.Screens.ShowOverlay<LevelCompleteOverlay>(Manager.LastResult);
            yield return Shot("07b_level_complete", 60);

            Manager.PlayDemo(0);
            yield return null;
            s = Manager.Gameplay.Session;
            for (int k = 0; k < 3; k++)
                for (int i = 0; i < s.Board.ArrowCount; i++)
                    if (!s.Board.IsRemoved(i) && !s.Board.Evaluate(i).CanEscape) { Manager.Gameplay.HandleArrowTap(i); yield return null; break; }
            timeout = Time.realtimeSinceStartup + 4f;
            while (!Manager.Screens.IsOverlayOpen<LevelFailedOverlay>() && Time.realtimeSinceStartup < timeout) yield return null;
            yield return Shot("08_level_failed", 30);

            Services.Theme.Apply("calm_light", false);
            Manager.PlayCampaign(12);
            yield return Shot("17_theme_calm_light_gameplay");
            Manager.GoHome();
            yield return Shot("18_theme_calm_light_home");
            Services.Theme.Apply("sunset_glow", false);
            yield return Shot("19_theme_sunset_home");
            Assert.Pass("Screenshots written to " + Path.GetFullPath(OutDir));
        }
    }
}
