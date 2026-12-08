using System.Globalization;
using ArrowCanvas.Content;
using ArrowCanvas.Gameplay;
using ArrowCanvas.Modes;
using ArrowCanvas.Progression;
using ArrowCanvas.Puzzle;
using ArrowCanvas.Services;
using ArrowCanvas.UI;
using ArrowCanvas.UI.Screens;
using UnityEngine;

namespace ArrowCanvas.Core
{
    /// <summary>
    /// Application flow: starting/resuming levels in each mode, completion and failure dialogs, interstitial
    /// pacing between levels and navigation back to the menus.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public GameServices Services { get; private set; }
        public ScreenManager Screens { get; private set; }
        public GameplayController Gameplay { get; private set; }
        public LevelResult LastResult { get; private set; }

        public void Initialize(GameServices services, ScreenManager screens, GameplayController gameplay)
        {
            Instance = this;
            Services = services;
            Screens = screens;
            Gameplay = gameplay;
            Gameplay.LevelCompleted += OnLevelCompleted;
            Gameplay.LevelFailed += OnLevelFailed;
            Screens.ScreenChanged += OnScreenChanged;
            services.Events.Subscribe<ThemeChangedEvent>(_ => OnThemeChanged());
            services.Events.Subscribe<LanguageChangedEvent>(_ => Screens.RefreshAll());
            services.Updates.PromptReady += _ => TryShowUpdatePrompt();
            if (services.Ads.Service is Ads.IBannerLayout banner)
            {
                Screens.BottomInsetSource = () => banner.BannerHeightPixels;
                Screens.BannerSlotSource = () => banner.BannerOnlyPixels;
                Screens.BannerAnchorSink = banner.SetBannerAnchor;
            }
            services.Events.Subscribe<AchievementUnlockedEvent>(e =>
                Screens.Toast(services.Localization.Format("toast.achievement", services.Localization.Get("achievement." + e.Id + ".name"))));
        }

        private void OnThemeChanged()
        {
            Services.PushUIContext();
            Screens.HighContrast = Services.Theme.HighContrast;
            Screens.RefreshAll();
            Gameplay.ApplyTheme();
            var cam = Gameplay.CameraController.Camera;
            if (cam != null) cam.backgroundColor = Services.Theme.Palette.Background;
        }

        private void OnScreenChanged(UIScreen current)
        {
            TryShowUpdatePrompt();
            bool banner = current != null && current.AllowsMenuBanner && Screens.TopOverlay == null &&
                          Services.State.State == GameState.Menu;
            Services.Ads.Placements.SetMenuBannerVisible(banner);
        }

        // ------------------------------------------------------------------ starting play

        public bool HasResumableBoard(out string key)
        {
            var b = Services.Save.Data.activeBoard;
            key = b != null && b.active ? b.levelKey : null;
            return !string.IsNullOrEmpty(key) && ResolveKey(key) != null;
        }

        /// <summary>Continue = resume an interrupted board, otherwise the next campaign level.</summary>
        public void Continue()
        {
            if (HasResumableBoard(out var key))
            {
                var req = ResolveKey(key);
                if (req != null)
                {
                    Play(req, true);
                    return;
                }
            }
            PlayCampaign(Services.Campaign.ContinueLevel);
        }

        public PlayRequest ResolveKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            int colon = key.IndexOf(':');
            if (colon < 0) return null;
            string kind = key.Substring(0, colon), value = key.Substring(colon + 1);
            switch (kind)
            {
                case "campaign":
                    return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? Services.Journey.Create(n) : null;
                case "daily":
                    return Services.Daily.Create(value);
                case "demo":
                    return int.TryParse(value, out int d) ? DemoRequest(d) : null;
                default:
                    return null;
            }
        }

        public void PlayCampaign(int level)
        {
            var req = Services.Journey.Create(level);
            if (req == null)
            {
                Screens.Toast(Services.Localization.Get("toast.level_locked"));
                return;
            }
            Play(req, IsSameActive(req.Key));
        }

        public void PlayDaily(string dateKey)
        {
            var req = Services.Daily.Create(dateKey);
            if (req == null)
            {
                Screens.Toast(Services.Localization.Get("daily.future_locked"));
                return;
            }
            Play(req, IsSameActive(req.Key));
        }

        public void PlayDemo(int index) => Play(DemoRequest(index), false);

        private static PlayRequest DemoRequest(int index)
        {
            index = Mathf.Clamp(index, 0, 2);
            return new PlayRequest { Mode = LevelMode.Demo, Level = ContentRepository.DemoLevel(index), Key = "demo:" + index };
        }

        private bool IsSameActive(string key)
        {
            var b = Services.Save.Data.activeBoard;
            return b != null && b.active && b.levelKey == key;
        }

        public void Play(PlayRequest request, bool resume)
        {
            if (request == null) return;
            Services.Ads.Placements.SetMenuBannerVisible(false);
            Screens.CloseAllOverlays();
            var hud = Screens.Show<GameplayScreen>(null, true);
            Gameplay.AttachHud(hud);
            Services.State.Force(GameState.Playing);
            Gameplay.Begin(request, resume);
            Services.Analytics.LevelStart(request.Mode, request.LevelNumber, request.DateKey, request.Level.Tier, resume);
        }

        public void Replay()
        {
            var req = Gameplay.Request;
            if (req == null) { GoHome(); return; }
            AfterLevelEnded(() => Play(ResolveKey(req.Key) ?? req, false));
        }

        public void NextLevel()
        {
            var req = Gameplay.Request;
            if (req != null && req.Mode == LevelMode.Campaign && Services.Journey.HasNext(req.LevelNumber))
            {
                int next = req.LevelNumber + 1;
                AfterLevelEnded(() => PlayCampaign(next));
            }
            else GoHomeAfterLevel();
        }

        public void GoHomeAfterLevel() => AfterLevelEnded(GoHome);

        /// <summary>Interstitials may only appear between levels, after a completion, subject to pacing rules.</summary>
        private void AfterLevelEnded(System.Action next)
        {
            bool completed = Services.State.State == GameState.LevelComplete;
            Screens.CloseAllOverlays();
            if (!completed)
            {
                next();
                return;
            }
            if (Services.Review.IsDue)
            {
                // The review prompt takes this level end instead of an interstitial: never an ad and a rating
                // request back to back. The level still counts toward the ad gap.
                Services.Ads.Placements.LevelEndedWithoutInterstitial();
                Screens.ShowOverlay<ReviewOverlay>((System.Action)next);
                return;
            }
            Services.Ads.Placements.TryShowLevelEndInterstitial(Services.Campaign.CompletedCount, () => next());
        }

        public void GoHome()
        {
            Gameplay.End();
            Services.State.Force(GameState.Menu);
            Screens.Show<HomeScreen>(null, true);
        }

        public void Pause()
        {
            if (Services.State.State != GameState.Playing) return;
            Services.State.TryTransition(GameState.Paused);
            Gameplay.SetPaused(true);
            Services.Audio.Play(Sfx.Pause);
            Screens.ShowOverlay<PauseOverlay>();
        }

        public void Resume()
        {
            Screens.CloseAllOverlays();
            Services.State.Force(GameState.Playing);
            Gameplay.SetPaused(false);
            Gameplay.RefitCamera();
        }

        // ------------------------------------------------------------------ results

        private void OnLevelCompleted(LevelResult result)
        {
            LastResult = result;
            Services.Review.LevelCompleted();
            Services.Analytics.LevelComplete(result);
            if (result.Mode == LevelMode.Daily) Services.Analytics.DailyCompleted(result.DateKey, Services.Daily.CurrentStreak);
            Services.Ads.Placements.SetMenuBannerVisible(false);
            bool showReveal = !string.IsNullOrEmpty(result.PictureId);
            if (showReveal) Screens.ShowOverlay<PictureRevealOverlay>(result);
            else Screens.ShowOverlay<LevelCompleteOverlay>(result);
        }

        private void OnLevelFailed()
        {
            var req = Gameplay.Request;
            var session = Gameplay.Session;
            if (req != null && session != null)
                Services.Analytics.LevelFailed(req.Mode, req.LevelNumber, req.DateKey, session.Board.RemainingCount, session.HintsUsed);
            Screens.ShowOverlay<LevelFailedOverlay>();
        }

        // ------------------------------------------------------------------ store update prompt

        /// <summary>
        /// Shows a pending update prompt, but only on a menu screen with no other dialog open: never mid-level and
        /// never on top of a result dialog.
        /// </summary>
        private void TryShowUpdatePrompt()
        {
            var pending = Services.Updates.Pending;
            if (pending == ArrowCanvas.Config.UpdateDecision.None) return;
            if (Services.State.State != GameState.Menu || Screens.TopOverlay != null) return;
            if (Screens.Current == null || Screens.Current is SplashScreen) return;
            Screens.ShowOverlay<UpdateOverlay>(pending);
        }

        // ------------------------------------------------------------------ app lifecycle

        private void OnApplicationPause(bool paused)
        {
            if (Services == null) return;
            if (paused)
            {
                if (Services.State.State == GameState.Playing) Gameplay.PersistSnapshot();
                Services.Save.Save();
                _pausedAt = Time.realtimeSinceStartup;
            }
            else if (Time.realtimeSinceStartup - _pausedAt > 600f)
            {
                // Back after a while (e.g. from the store): pick up any newly published version requirement.
                Services.RemoteConfig.Refresh(_ => Services.Updates.Evaluate());
            }
        }

        private float _pausedAt;

        private void OnApplicationFocus(bool focus)
        {
            if (!focus && Services != null) Services.Save.SaveIfDirty();
        }

        private void OnApplicationQuit()
        {
            if (Services == null) return;
            if (Gameplay != null && Gameplay.IsActive) Gameplay.PersistSnapshot();
            Services.Save.Save();
        }
    }
}
