using System;
using ArrowCanvas.Economy;

namespace ArrowCanvas.Persistence
{
    /// <summary>
    /// Upgrades older save files step by step. Each step must be idempotent and must never discard progress.
    /// Adding new campaign levels never requires a migration because progress is keyed by level number.
    /// </summary>
    public static class SaveMigrator
    {
        public static bool NeedsMigration(SaveData data) => data != null && data.schemaVersion < SaveData.CurrentSchemaVersion;

        public static SaveData Migrate(SaveData data, long nowUnix)
        {
            if (data == null) return SaveData.CreateNew(nowUnix);
            if (data.schemaVersion > SaveData.CurrentSchemaVersion)
                throw new InvalidOperationException(
                    $"Save schema {data.schemaVersion} is newer than this build ({SaveData.CurrentSchemaVersion}).");

            if (data.schemaVersion < 1) data.schemaVersion = 1;
            if (data.schemaVersion == 1) MigrateV1ToV2(data);
            Repair(data, nowUnix);
            return data;
        }

        /// <summary>
        /// v1 stored no per-level reward flags; any completed level was paid, so mark it rewarded to avoid double pay,
        /// and v1 had no owned-theme list for the free light theme.
        /// </summary>
        private static void MigrateV1ToV2(SaveData data)
        {
            if (data.campaign?.levels != null)
                foreach (var r in data.campaign.levels)
                {
                    if (r.completed) r.rewardedCompletion = true;
                    if (r.stars >= 3) r.rewardedPerfect = true;
                }
            data.schemaVersion = 2;
        }

        /// <summary>Fills missing sub-objects (from partial or hand-edited files) and clamps invalid values.</summary>
        public static void Repair(SaveData data, long nowUnix)
        {
            data.profile ??= new PlayerProfile();
            data.campaign ??= new CampaignSave();
            data.campaign.levels ??= new System.Collections.Generic.List<LevelRecord>();
            data.activeBoard ??= new ActiveBoardSave();
            data.activeBoard.removedArrowIds ??= new System.Collections.Generic.List<int>();
            data.daily ??= new DailySave();
            data.daily.records ??= new System.Collections.Generic.List<DailyRecord>();
            data.pictures ??= new PictureSave();
            data.pictures.unlocked ??= new System.Collections.Generic.List<string>();
            data.pictures.specialEditions ??= new System.Collections.Generic.List<string>();
            data.themes ??= new ThemeSave();
            data.themes.owned ??= new System.Collections.Generic.List<string>();
            data.settings ??= new SettingsSave();
            data.stats ??= new StatsSave();
            data.ads ??= new AdsSave();
            data.ads.frequency ??= new AdFrequencyState();
            data.ads.grantedTransactions ??= new System.Collections.Generic.List<string>();
            data.achievements ??= new System.Collections.Generic.List<string>();

            if (!data.themes.owned.Contains(ThemeCatalog.DefaultThemeId)) data.themes.owned.Add(ThemeCatalog.DefaultThemeId);
            if (!data.themes.owned.Contains("calm_light")) data.themes.owned.Add("calm_light");
            if (string.IsNullOrEmpty(data.themes.selected) || !data.themes.owned.Contains(data.themes.selected))
                data.themes.selected = ThemeCatalog.DefaultThemeId;
            if (data.profile.coins < 0) data.profile.coins = 0;
            if (data.profile.freeHints < 0) data.profile.freeHints = 0;
            data.profile.freeHintDay ??= string.Empty;
            if (data.profile.freeHintsUsedToday < 0) data.profile.freeHintsUsedToday = 0;
            if (data.profile.reviewLevelsCompleted < 0) data.profile.reviewLevelsCompleted = 0;
            if (data.profile.reviewNextAt < 0) data.profile.reviewNextAt = 0;
            if (data.campaign.highestUnlocked < 1) data.campaign.highestUnlocked = 1;
            if (data.createdUnix <= 0) data.createdUnix = nowUnix;
            data.settings.musicVolume = Clamp01(data.settings.musicVolume);
            data.settings.sfxVolume = Clamp01(data.settings.sfxVolume);
            data.settings.uiVolume = Clamp01(data.settings.uiVolume);
            // Accessibility and language options were removed from Settings: reset them so nobody is stuck with a
            // choice they can no longer change.
            data.settings.reducedMotion = false;
            data.settings.highContrast = false;
            data.settings.showCombo = true;
            data.settings.language = "en";
        }

        private static float Clamp01(float v) => float.IsNaN(v) ? 1f : v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
