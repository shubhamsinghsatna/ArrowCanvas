using System;
using ArrowCanvas.Ads;
using ArrowCanvas.Analytics;
using ArrowCanvas.RemoteConfig;
using ArrowCanvas.Modes;
using ArrowCanvas.Progression;
using ArrowCanvas.Services;
using ArrowCanvas.UI;
using UnityEngine;

namespace ArrowCanvas.Core
{
    public enum GameState
    {
        Boot,
        Menu,
        Playing,
        Paused,
        LevelComplete,
        LevelFailed
    }

    /// <summary>Explicit, validated application state transitions.</summary>
    public sealed class GameStateMachine
    {
        public GameState State { get; private set; } = GameState.Boot;
        public event Action<GameState, GameState> Changed;

        public static bool IsAllowed(GameState from, GameState to)
        {
            if (from == to) return false;
            switch (from)
            {
                case GameState.Boot: return to == GameState.Menu || to == GameState.Playing;
                case GameState.Menu: return to == GameState.Playing;
                case GameState.Playing: return to != GameState.Boot;
                case GameState.Paused: return to == GameState.Playing || to == GameState.Menu;
                case GameState.LevelComplete: return to == GameState.Menu || to == GameState.Playing;
                case GameState.LevelFailed: return to == GameState.Menu || to == GameState.Playing;
                default: return false;
            }
        }

        public bool TryTransition(GameState to)
        {
            if (!IsAllowed(State, to)) return false;
            var from = State;
            State = to;
            Changed?.Invoke(from, to);
            return true;
        }

        /// <summary>Unconditional transition for recovery paths (e.g. returning Home from anywhere).</summary>
        public void Force(GameState to)
        {
            if (State == to) return;
            var from = State;
            State = to;
            Changed?.Invoke(from, to);
        }
    }

    /// <summary>
    /// Composition root holding every service, created once by <see cref="GameBootstrap"/>. Systems receive what
    /// they need through constructors; only UI builder code reads <see cref="Current"/>.
    /// </summary>
    public sealed class GameServices
    {
        public static GameServices Current { get; private set; }

        public GameConfig Config { get; private set; }
        public EventBus Events { get; private set; }
        public IClock Clock { get; private set; }
        public SaveManager Save { get; private set; }
        public LocalizationManager Localization { get; private set; }
        public ThemeManager Theme { get; private set; }
        public AudioManager Audio { get; private set; }
        public HapticManager Haptics { get; private set; }
        public ContentRepository Content { get; private set; }
        public CurrencyManager Currency { get; private set; }
        public CampaignProgression Campaign { get; private set; }
        public AchievementManager Achievements { get; private set; }
        public RewardManager Rewards { get; private set; }
        public StatisticsTracker Stats { get; private set; }
        public JourneyManager Journey { get; private set; }
        public DailyChallengeManager Daily { get; private set; }
        public PicturePuzzleManager Pictures { get; private set; }
        public AdsManager Ads { get; private set; }
        public NotificationService Notifications { get; private set; }
        public GameStateMachine State { get; private set; }
        public GameAnalytics Analytics { get; private set; }
        public IRemoteConfig RemoteConfig { get; private set; }
        public UpdateChecker Updates { get; private set; }
        public StoreReview Review { get; private set; }

        public static GameServices Create(MonoBehaviour host, IClock clock = null, SaveManager save = null)
        {
            var s = new GameServices
            {
                Config = GameConfig.Load(),
                Events = new EventBus(),
                Clock = clock ?? new SystemClock(),
                State = new GameStateMachine()
            };
            s.Save = save ?? SaveManager.CreateDefault(s.Clock);
            s.Save.Load();
            var data = s.Save.Data;
            s.Localization = new LocalizationManager(s.Events, data.settings.language);
            s.Theme = new ThemeManager(s.Events, data.themes.selected, data.settings.highContrast);
            s.Audio = host.gameObject.AddComponent<AudioManager>();
            s.Audio.Init(s.Config, data.settings);
            s.Haptics = new HapticManager(data.settings);
            s.Content = new ContentRepository();
            s.Currency = new CurrencyManager(s.Save, s.Events, s.Clock);
            s.Campaign = new CampaignProgression(s.Save);
            s.Achievements = new AchievementManager(s.Save, s.Events);
            s.Rewards = new RewardManager(s.Save, s.Currency, s.Campaign, s.Achievements);
            s.Stats = new StatisticsTracker(s.Save);
            s.Journey = new JourneyManager(s.Content, s.Campaign);
            s.Daily = new DailyChallengeManager(s.Content, s.Save, s.Clock);
            s.Pictures = new PicturePuzzleManager(s.Content, s.Save);
            s.Analytics = new GameAnalytics(CreateAnalytics());
            s.Ads = new AdsManager(host, data.ads, s.Clock, () => s.Save.Save(), s.Analytics);
            s.RemoteConfig = CreateRemoteConfig();
            s.Updates = new UpdateChecker(s.RemoteConfig, s.Save, s.Clock, s.Analytics);
            s.Review = new StoreReview(s.Save, s.Analytics);
            s.Notifications = new NotificationService();
            s.Notifications.Initialize();
            s.Save.DataReplaced += _ => s.OnDataReplaced();
            Current = s;
            s.PushUIContext();
            return s;
        }

        /// <summary>After import/reset the save object instance changes; rebind dependants.</summary>
        private void OnDataReplaced()
        {
            var data = Save.Data;
            Localization.SetLanguage(data.settings.language);
            Theme.Apply(data.themes.selected, data.settings.highContrast);
            Audio.Init(Config, data.settings);
            Haptics = new HapticManager(data.settings);
            Ads = new AdsManager(Audio, data.ads, Clock, () => Save.Save(), Analytics);
            PushUIContext();
            Events.Publish(new ProgressChangedEvent());
            Events.Publish(new CoinsChangedEvent { Coins = data.profile.coins });
        }

        /// <summary>Firebase Analytics on devices when the SDK is installed; console logging otherwise.</summary>
        private static IAnalyticsService CreateAnalytics()
        {
#if ARROWCANVAS_FIREBASE_ANALYTICS && !UNITY_EDITOR
            return new FirebaseAnalyticsService();
#else
            return new LogAnalyticsService();
#endif
        }

        private static IRemoteConfig CreateRemoteConfig()
        {
#if ARROWCANVAS_FIREBASE_REMOTECONFIG && !UNITY_EDITOR
            return new FirebaseRemoteConfigService();
#else
            return new DefaultRemoteConfig();
#endif
        }

        /// <summary>Privacy choices for analytics: the player's toggle and the US "do not sell/share" opt-out.</summary>
        public void ApplyAnalyticsPrivacy() =>
            Analytics.Service.ApplyPrivacy(Save.Data.settings.analyticsEnabled, !Save.Data.ads.doNotSell);

        public void PushUIContext()
        {
            UIContext.Palette = Theme.Palette;
            UIContext.Loc = Localization;
            UIContext.Audio = Audio;
            UIContext.Haptics = Haptics;
            UIContext.Config = Config;
            UIContext.ReducedMotion = Save.Data.settings.reducedMotion;
        }

        /// <summary>Test hook: clears the static reference.</summary>
        public static void ResetForTests() => Current = null;
    }
}
