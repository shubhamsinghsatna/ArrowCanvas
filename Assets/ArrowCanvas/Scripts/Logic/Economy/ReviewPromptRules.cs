using ArrowCanvas.Persistence;

namespace ArrowCanvas.Economy
{
    /// <summary>
    /// When to ask for a store review: after the 5th completed level since install, then again every 3 completed
    /// levels until the player taps "Rate now". Every completed level counts (campaign, daily and picture puzzles).
    /// Google Play never reports whether a review was actually written, so tapping "Rate now" ends the asking.
    /// </summary>
    public static class ReviewPromptRules
    {
        public const int FirstAfterLevels = 5;
        public const int RepeatEveryLevels = 3;

        public static void OnLevelCompleted(PlayerProfile p)
        {
            if (p.reviewDone) return;
            p.reviewLevelsCompleted++;
            if (p.reviewNextAt <= 0) p.reviewNextAt = FirstAfterLevels;
        }

        public static bool IsDue(PlayerProfile p) =>
            !p.reviewDone && p.reviewLevelsCompleted >= (p.reviewNextAt > 0 ? p.reviewNextAt : FirstAfterLevels);

        /// <summary>"Later" or dismissed: ask again after another 3 completed levels.</summary>
        public static void OnLater(PlayerProfile p) => p.reviewNextAt = p.reviewLevelsCompleted + RepeatEveryLevels;

        public static void OnRated(PlayerProfile p) => p.reviewDone = true;
    }
}
