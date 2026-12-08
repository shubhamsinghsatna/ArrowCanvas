using System;
using System.Collections.Generic;
using ArrowCanvas.Economy;

namespace ArrowCanvas.Persistence
{
    /// <summary>
    /// Root of all local player data. Serialized as JSON with JsonUtility (public fields, Lists, no dictionaries).
    /// Adding fields is backwards compatible; renames/semantic changes need a step in <see cref="SaveMigrator"/>.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentSchemaVersion = 2;

        public int schemaVersion = CurrentSchemaVersion;
        public long createdUnix;
        public long lastSavedUnix;
        public int saveCounter;
        public PlayerProfile profile = new PlayerProfile();
        public CampaignSave campaign = new CampaignSave();
        public ActiveBoardSave activeBoard = new ActiveBoardSave();
        public DailySave daily = new DailySave();
        public PictureSave pictures = new PictureSave();
        public ThemeSave themes = new ThemeSave();
        public SettingsSave settings = new SettingsSave();
        public StatsSave stats = new StatsSave();
        public AdsSave ads = new AdsSave();
        public List<string> achievements = new List<string>();

        public static SaveData CreateNew(long nowUnix)
        {
            var data = new SaveData { createdUnix = nowUnix, lastSavedUnix = nowUnix };
            data.profile.coins = EconomyRules.StartingCoins;
            data.themes.owned.Add(ThemeCatalog.DefaultThemeId);
            data.themes.owned.Add("calm_light");
            data.themes.selected = ThemeCatalog.DefaultThemeId;
            return data;
        }
    }

    [Serializable]
    public sealed class PlayerProfile
    {
        public int coins;
        /// <summary>Legacy saved-hint inventory (hints were once sold); no longer used.</summary>
        public int freeHints;
        /// <summary>Date key of <see cref="freeHintsUsedToday"/> (see <see cref="Economy.DailyHintAllowance"/>).</summary>
        public string freeHintDay = string.Empty;
        public int freeHintsUsedToday;
        public long totalCoinsEarned;
        public bool tutorialSeen;
        public bool consentFlowCompleted;
        /// <summary>Latest store version the optional "update available" prompt was shown for, and when (Unix s).</summary>
        public string lastUpdatePromptVersion = string.Empty;
        public long lastUpdatePromptUnix;
        /// <summary>Store review prompt (see <see cref="Economy.ReviewPromptRules"/>): levels completed since install,
        /// the count at which to ask next, and whether the player chose "Rate now".</summary>
        public int reviewLevelsCompleted;
        public int reviewNextAt;
        public bool reviewDone;
    }

    [Serializable]
    public sealed class LevelRecord
    {
        public int level;
        public bool completed;
        public int stars;
        /// <summary>Best completion time in milliseconds (0 = none).</summary>
        public int bestTimeMs;
        public int fewestMistakes = -1;
        public int fewestHints = -1;
        public int plays;
        public bool rewardedCompletion;
        public bool rewardedPerfect;
    }

    [Serializable]
    public sealed class CampaignSave
    {
        /// <summary>Highest level the player may open (1-based).</summary>
        public int highestUnlocked = 1;
        public List<LevelRecord> levels = new List<LevelRecord>();

        public LevelRecord Find(int level)
        {
            foreach (var r in levels) if (r.level == level) return r;
            return null;
        }

        public LevelRecord GetOrCreate(int level)
        {
            var r = Find(level);
            if (r != null) return r;
            r = new LevelRecord { level = level };
            levels.Add(r);
            return r;
        }

        public int CompletedCount()
        {
            int n = 0;
            foreach (var r in levels) if (r.completed) n++;
            return n;
        }

        public int TotalStars()
        {
            int n = 0;
            foreach (var r in levels) n += r.stars;
            return n;
        }
    }

    /// <summary>In-progress board, restored after pause, backgrounding or process death.</summary>
    [Serializable]
    public sealed class ActiveBoardSave
    {
        public bool active;
        /// <summary>"campaign:12", "daily:2026-10-13" or "demo:0".</summary>
        public string levelKey = string.Empty;
        public string levelChecksum = string.Empty;
        public List<int> removedArrowIds = new List<int>();
        public int mistakes;
        public int hintsUsed;
        public int extraChancesUsed;
        public int elapsedMs;
        public int combo;
    }

    [Serializable]
    public sealed class DailyRecord
    {
        public string dateKey;
        public int generatorVersion;
        public long seed;
        public string checksum;
        public bool completed;
        /// <summary>Completed on its own calendar date (only these count towards streaks).</summary>
        public bool onTime;
        public bool perfect;
        public bool rewarded;
        public int stars;
        public int timeMs;
        public int mistakes;
        public string pictureId = string.Empty;
    }

    [Serializable]
    public sealed class DailySave
    {
        public List<DailyRecord> records = new List<DailyRecord>();
        public int longestStreak;
        public string lastAdBonusDateKey = string.Empty;
        public bool reminderEnabled;
        public int reminderHour = 19;

        public DailyRecord Find(string dateKey)
        {
            foreach (var r in records) if (r.dateKey == dateKey) return r;
            return null;
        }

        public List<string> CompletedKeys()
        {
            var list = new List<string>();
            foreach (var r in records) if (r.completed) list.Add(r.dateKey);
            return list;
        }

        /// <summary>Dates completed on the day itself; practice runs of past dates do not extend streaks.</summary>
        public List<string> StreakKeys()
        {
            var list = new List<string>();
            foreach (var r in records) if (r.completed && r.onTime) list.Add(r.dateKey);
            return list;
        }
    }

    [Serializable]
    public sealed class PictureSave
    {
        public List<string> unlocked = new List<string>();
        /// <summary>Sunday Special Picture collection entries ("Special Collections" category).</summary>
        public List<string> specialEditions = new List<string>();
    }

    [Serializable]
    public sealed class ThemeSave
    {
        public List<string> owned = new List<string>();
        public string selected = ThemeCatalog.DefaultThemeId;
    }

    [Serializable]
    public sealed class SettingsSave
    {
        public float musicVolume = 0.6f;
        public float sfxVolume = 0.9f;
        public float uiVolume = 0.8f;
        public bool musicMuted;
        public bool sfxMuted;
        public bool hapticsEnabled = true;
        public bool reducedMotion;
        public bool highContrast;
        public bool showCombo = true;
        public string language = "en";
        /// <summary>Anonymous usage analytics (Firebase). Players can turn it off in Privacy, ads &amp; data.</summary>
        public bool analyticsEnabled = true;
    }

    [Serializable]
    public sealed class StatsSave
    {
        public int levelsCompleted;
        public int perfectClears;
        public int arrowsRemoved;
        public int mistakes;
        public int hintsUsed;
        public long playSeconds;
        public int dailiesCompleted;
        public int bestCombo;
        public int picturesCollected;
        public int fastestLevelMs;
    }

    [Serializable]
    public sealed class AdsSave
    {
        public AdFrequencyState frequency = new AdFrequencyState();
        public List<string> grantedTransactions = new List<string>();
        /// <summary>0 unknown, 1 obtained/not required, 2 declined/limited.</summary>
        public int consentStatus;
        /// <summary>US privacy: "Do not sell or share my personal information" (CCPA/CPRA opt-out), passed to the ad SDK.</summary>
        public bool doNotSell;
    }
}
