using System.Collections;
using ArrowCanvas.Gameplay;
using ArrowCanvas.UI;
using ArrowCanvas.UI.Screens;
using UnityEngine;

namespace ArrowCanvas.Core
{
    /// <summary>
    /// Single entry point placed in the Main scene. Creates services, camera, UI and gameplay objects, shows the
    /// splash while content warms up, then opens Home. No network access is required at any point; ads initialise in
    /// the background after consent and never delay the game.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Tooltip("Start directly into Phase 1 demo puzzle (0..2) instead of the menus. -1 = normal flow.")]
        public int startDemoIndex = -1;

        /// <summary>Tests point the save system at a temporary folder so the real profile is never touched.</summary>
        public static string SaveDirectoryOverride;
        /// <summary>Tests may skip the splash delay.</summary>
        public static bool SkipSplashDelay;

        public GameServices Services { get; private set; }
        public GameManager Manager { get; private set; }
        public bool Ready { get; private set; }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            // Keep running (and playing sound) when a system overlay takes window focus, e.g. MIUI's volume panel
            // or the notification shade. Leaving the app still pauses it (onPause); the level timer stops on focus loss.
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;

            var clock = new SystemClock();
            var save = string.IsNullOrEmpty(SaveDirectoryOverride)
                ? null
                : new global::ArrowCanvas.Services.SaveManager(new global::ArrowCanvas.Services.FileSaveStore(SaveDirectoryOverride), clock);
            Services = GameServices.Create(this, clock, save);

            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Services.Theme.Palette.Background;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            cam.eventMask = 0; // no OnMouse* handlers in the game: skip legacy mouse-event raycasts
            // Unity plays nothing without an AudioListener, and Main.unity's camera has none: every sound was silent.
            if (FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

            var uiGo = new GameObject("UI");
            uiGo.transform.SetParent(transform, false);
            var screens = uiGo.AddComponent<ScreenManager>();
            screens.Initialize(cam); // URP: the UI is drawn by a camera stacked on this one
            screens.HighContrast = Services.Theme.HighContrast;

            var gameplayGo = new GameObject("Gameplay");
            gameplayGo.transform.SetParent(transform, false);
            var gameplay = gameplayGo.AddComponent<GameplayController>();
            gameplay.Initialize(Services, cam);

            Manager = gameObject.AddComponent<GameManager>();
            Manager.Initialize(Services, screens, gameplay);
            Services.State.Force(GameState.Menu);
            screens.Show<SplashScreen>();
        }

        private IEnumerator Start()
        {
            yield return null;
            // Warm caches so the first screens open instantly.
            _ = Services.Content.Pictures;
            Services.Content.GetCampaignLevel(Services.Campaign.ContinueLevel);
            yield return null;
            Services.Ads.Start();
            // Analytics privacy first, then Remote Config (cached values apply at once, fresh ones when fetched).
            Services.ApplyAnalyticsPrivacy();
            Services.Analytics.Service.SetUserProperty("app_version", Application.version);
            Services.Updates.Evaluate();
            Services.RemoteConfig.Refresh(_ => Services.Updates.Evaluate());
            if (!SkipSplashDelay) yield return new WaitForSecondsRealtime(Services.Save.Data.settings.reducedMotion ? 0.2f : 0.9f);
            Ready = true;
            if (startDemoIndex >= 0) Manager.PlayDemo(startDemoIndex);
            else if (!Services.Save.Data.profile.tutorialSeen)
            {
                Services.Save.Data.profile.tutorialSeen = true;
                Services.Save.Save();
                Manager.Screens.Show<HomeScreen>(null, true);
                Manager.Screens.Show<HowToPlayScreen>(true);
            }
            else Manager.Screens.Show<HomeScreen>(null, true);
        }
    }
}
