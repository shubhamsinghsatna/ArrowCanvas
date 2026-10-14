using System.Collections.Generic;
using ArrowCanvas.Persistence;

namespace ArrowCanvas.Economy
{
    public sealed class AchievementDefinition
    {
        public readonly string Id;
        public readonly int Target;
        public readonly System.Func<SaveData, int> Progress;

        public AchievementDefinition(string id, int target, System.Func<SaveData, int> progress)
        {
            Id = id;
            Target = target;
            Progress = progress;
        }

        public string NameKey => "achievement." + Id + ".name";
        public string DescriptionKey => "achievement." + Id + ".desc";
    }

    /// <summary>Local achievements derived purely from saved statistics.</summary>
    public static class AchievementRules
    {
        public static readonly AchievementDefinition[] All =
        {
            new AchievementDefinition("first_escape", 1, d => d.stats.arrowsRemoved),
            new AchievementDefinition("first_level", 1, d => d.stats.levelsCompleted),
            new AchievementDefinition("levels_25", 25, d => d.campaign.CompletedCount()),
            new AchievementDefinition("levels_100", 100, d => d.campaign.CompletedCount()),
            new AchievementDefinition("levels_200", 200, d => d.campaign.CompletedCount()),
            new AchievementDefinition("perfect_10", 10, d => d.stats.perfectClears),
            new AchievementDefinition("stars_150", 150, d => d.campaign.TotalStars()),
            new AchievementDefinition("arrows_1000", 1000, d => d.stats.arrowsRemoved),
            new AchievementDefinition("daily_7", 7, d => d.daily.longestStreak),
            new AchievementDefinition("daily_30", 30, d => d.stats.dailiesCompleted),
            new AchievementDefinition("pictures_5", 5, d => d.pictures.unlocked.Count),
            new AchievementDefinition("pictures_25", 25, d => d.pictures.unlocked.Count),
            new AchievementDefinition("combo_10", 10, d => d.stats.bestCombo)
        };

        /// <summary>Adds newly reached achievements to the save and returns their ids.</summary>
        public static List<string> Evaluate(SaveData data)
        {
            var unlocked = new List<string>();
            foreach (var a in All)
            {
                if (data.achievements.Contains(a.Id)) continue;
                if (a.Progress(data) >= a.Target)
                {
                    data.achievements.Add(a.Id);
                    unlocked.Add(a.Id);
                }
            }
            return unlocked;
        }
    }
}
