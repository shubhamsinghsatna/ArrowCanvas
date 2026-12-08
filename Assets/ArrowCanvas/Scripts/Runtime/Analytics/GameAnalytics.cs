using ArrowCanvas.Ads;
using ArrowCanvas.Content;
using ArrowCanvas.Progression;
using ArrowCanvas.Puzzle;

namespace ArrowCanvas.Analytics
{
    /// <summary>
    /// The game's analytics vocabulary in one place, so event and parameter names stay consistent. Names follow
    /// Firebase conventions (snake_case, recommended events where they exist: level_start, level_end, ad_impression).
    /// Nothing here identifies the player; the save file never leaves the device.
    /// </summary>
    public sealed class GameAnalytics
    {
        public IAnalyticsService Service { get; }

        public GameAnalytics(IAnalyticsService service) => Service = service;

        private static string ModeName(LevelMode mode) => mode == LevelMode.Daily ? "daily" : mode == LevelMode.Campaign ? "campaign" : "practice";

        private static string LevelName(LevelMode mode, int levelNumber, string dateKey) =>
            mode == LevelMode.Daily ? "daily_" + dateKey : mode == LevelMode.Campaign ? "level_" + levelNumber.ToString("000") : "practice_" + levelNumber;

        public void LevelStart(LevelMode mode, int levelNumber, string dateKey, DifficultyTier tier, bool resumed)
        {
            Service.LogEvent("level_start",
                AnalyticsParam.Of("level_name", LevelName(mode, levelNumber, dateKey)),
                AnalyticsParam.Of("mode", ModeName(mode)),
                AnalyticsParam.Of("level_number", levelNumber),
                AnalyticsParam.Of("chapter", mode == LevelMode.Campaign && levelNumber > CampaignPlan.TutorialLevels ? CampaignPlan.GetSlot(levelNumber).ChapterIndex + 1 : 0),
                AnalyticsParam.Of("tier", tier.ToString().ToLowerInvariant()),
                AnalyticsParam.Of("resumed", resumed));
        }

        public void LevelComplete(LevelResult r)
        {
            Service.LogEvent("level_end",
                AnalyticsParam.Of("level_name", LevelName(r.Mode, r.LevelNumber, r.DateKey)),
                AnalyticsParam.Of("mode", ModeName(r.Mode)),
                AnalyticsParam.Of("level_number", r.LevelNumber),
                AnalyticsParam.Of("success", true),
                AnalyticsParam.Of("stars", r.Reward.Stars),
                AnalyticsParam.Of("time_sec", r.TimeMs / 1000),
                AnalyticsParam.Of("mistakes", r.Mistakes),
                AnalyticsParam.Of("hints", r.HintsUsed),
                AnalyticsParam.Of("extra_chance", r.UsedExtraChance),
                AnalyticsParam.Of("first_clear", r.FirstCompletion));
            if (r.PictureNewlyUnlocked) Service.LogEvent("picture_unlocked", AnalyticsParam.Of("picture_id", r.PictureId ?? string.Empty));
            if (r.Mode == LevelMode.Campaign && r.FirstCompletion && r.LevelNumber == CampaignPlan.TutorialLevels)
                Service.LogEvent("tutorial_complete");
        }

        public void LevelFailed(LevelMode mode, int levelNumber, string dateKey, int arrowsLeft, int hintsUsed)
        {
            Service.LogEvent("level_end",
                AnalyticsParam.Of("level_name", LevelName(mode, levelNumber, dateKey)),
                AnalyticsParam.Of("mode", ModeName(mode)),
                AnalyticsParam.Of("level_number", levelNumber),
                AnalyticsParam.Of("success", false),
                AnalyticsParam.Of("arrows_left", arrowsLeft),
                AnalyticsParam.Of("hints", hintsUsed));
        }

        /// <summary>source: "ad", "saved" or "coins".</summary>
        public void HintUsed(string source, int levelNumber) =>
            Service.LogEvent("hint_used", AnalyticsParam.Of("source", source), AnalyticsParam.Of("level_number", levelNumber));

        public void RewardedAd(AdPlacement placement, RewardedOutcome outcome) =>
            Service.LogEvent("rewarded_ad", AnalyticsParam.Of("placement", placement.ToString()), AnalyticsParam.Of("outcome", outcome.ToString().ToLowerInvariant()));

        public void InterstitialShown() => Service.LogEvent("interstitial_ad", AnalyticsParam.Of("placement", "level_end"));

        /// <summary>Ad revenue for one impression (Firebase recommended "ad_impression", used for ROAS reporting).</summary>
        public void AdImpression(string adNetwork, string adFormat, string adUnitName, string placement, double revenueUsd) =>
            Service.LogEvent("ad_impression",
                AnalyticsParam.Of("ad_platform", "ironSource"),
                AnalyticsParam.Of("ad_source", adNetwork ?? string.Empty),
                AnalyticsParam.Of("ad_format", adFormat ?? string.Empty),
                AnalyticsParam.Of("ad_unit_name", adUnitName ?? string.Empty),
                AnalyticsParam.Of("placement", placement ?? string.Empty),
                AnalyticsParam.Of("value", revenueUsd),
                AnalyticsParam.Of("currency", "USD"));

        public void DailyCompleted(string dateKey, int streak) =>
            Service.LogEvent("daily_complete", AnalyticsParam.Of("date", dateKey ?? string.Empty), AnalyticsParam.Of("streak", streak));

        public void ThemePurchased(string themeId, int price) =>
            Service.LogEvent("spend_virtual_currency", AnalyticsParam.Of("item_name", "theme_" + themeId),
                AnalyticsParam.Of("virtual_currency_name", "coins"), AnalyticsParam.Of("value", (long)price));

        /// <summary>action: "shown", "rate", "later"; levels = levels completed since install.</summary>
        public void ReviewPrompt(string action, int levels) =>
            Service.LogEvent("review_prompt", AnalyticsParam.Of("action", action), AnalyticsParam.Of("levels_completed", levels));

        /// <summary>kind: "optional" or "required"; action: "shown", "update", "later".</summary>
        public void UpdatePrompt(string kind, string action, string latest) =>
            Service.LogEvent("update_prompt", AnalyticsParam.Of("kind", kind), AnalyticsParam.Of("action", action), AnalyticsParam.Of("latest_version", latest ?? string.Empty));
    }
}
