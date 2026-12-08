using System;
using System.Collections.Generic;
using ArrowCanvas.Puzzle;

namespace ArrowCanvas.Economy
{
    /// <summary>Initial balancing values (see Docs/ECONOMY.md). All amounts are integers.</summary>
    public static class EconomyRules
    {
        public const int StartingCoins = 100;
        /// <summary>Free hints every day (local date); after that each hint is a rewarded ad. Hints are never sold.</summary>
        public const int FreeHintsPerDay = 3;
        public const int MaxMistakes = 3;
        public const int PerfectBonus = 10;
        public const int DailyBonus = 50;
        public const int PictureFirstClearBonus = 25;
        public const int DailyAdBonus = 30;

        public static int CompletionCoins(DifficultyTier tier)
        {
            switch (tier)
            {
                case DifficultyTier.Beginner: return 20;
                case DifficultyTier.Intermediate: return 30;
                case DifficultyTier.Advanced: return 40;
                default: return 50; // Expert and Special Picture
            }
        }

        /// <summary>
        /// 3 stars: no mistakes and no hints. 2 stars: exactly one mistake or one hint (and no extra chance).
        /// 1 star: any further assistance. Deterministic.
        /// </summary>
        public static int Stars(int mistakes, int hintsUsed, bool usedExtraChance)
        {
            if (usedExtraChance) return 1;
            int assists = Math.Max(0, mistakes) + Math.Max(0, hintsUsed);
            if (assists == 0) return 3;
            if (assists == 1) return 2;
            return 1;
        }

        public static bool IsPerfect(int mistakes, int hintsUsed, bool usedExtraChance) =>
            mistakes == 0 && hintsUsed == 0 && !usedExtraChance;
    }

    /// <summary>The daily free-hint allowance, stored on the profile as (date key, hints used that date).</summary>
    public static class DailyHintAllowance
    {
        public static int Remaining(Persistence.PlayerProfile profile, string todayKey) =>
            profile.freeHintDay == todayKey ? Math.Max(0, EconomyRules.FreeHintsPerDay - profile.freeHintsUsedToday) : EconomyRules.FreeHintsPerDay;

        /// <summary>Uses one of today's free hints; false when they are all used (a new date starts a fresh allowance).</summary>
        public static bool TryConsume(Persistence.PlayerProfile profile, string todayKey)
        {
            if (profile.freeHintDay != todayKey)
            {
                profile.freeHintDay = todayKey;
                profile.freeHintsUsedToday = 0;
            }
            if (profile.freeHintsUsedToday >= EconomyRules.FreeHintsPerDay) return false;
            profile.freeHintsUsedToday++;
            return true;
        }
    }

    public struct CompletionInput
    {
        public LevelMode Mode;
        public DifficultyTier Tier;
        public int Mistakes;
        public int HintsUsed;
        public bool UsedExtraChance;
        public bool IsPicture;
        /// <summary>Was the base completion reward for this level/date already granted earlier?</summary>
        public bool CompletionAlreadyRewarded;
        public bool PerfectAlreadyRewarded;
        public bool PictureAlreadyUnlocked;
    }

    public struct CompletionReward
    {
        public int Stars;
        public bool Perfect;
        public int BaseCoins;
        public int PerfectCoins;
        public int DailyCoins;
        public int PictureCoins;
        public int Total => BaseCoins + PerfectCoins + DailyCoins + PictureCoins;
        public bool GrantsCompletion;
        public bool GrantsPerfect;
    }

    public static class RewardCalculator
    {
        /// <summary>
        /// Pure reward computation. Replays and restarts never pay the same reward twice: base, daily and picture coins
        /// are paid once per level/date, the perfect bonus once per level.
        /// </summary>
        public static CompletionReward Calculate(CompletionInput input)
        {
            var r = new CompletionReward
            {
                Stars = EconomyRules.Stars(input.Mistakes, input.HintsUsed, input.UsedExtraChance),
                Perfect = EconomyRules.IsPerfect(input.Mistakes, input.HintsUsed, input.UsedExtraChance)
            };
            if (!input.CompletionAlreadyRewarded)
            {
                r.GrantsCompletion = true;
                r.BaseCoins = EconomyRules.CompletionCoins(input.Tier);
                if (input.Mode == LevelMode.Daily) r.DailyCoins = EconomyRules.DailyBonus;
                if (input.IsPicture && !input.PictureAlreadyUnlocked) r.PictureCoins = EconomyRules.PictureFirstClearBonus;
            }
            if (r.Perfect && !input.PerfectAlreadyRewarded)
            {
                r.GrantsPerfect = true;
                r.PerfectCoins = EconomyRules.PerfectBonus;
            }
            return r;
        }
    }

    [Serializable]
    public sealed class ThemeDefinition
    {
        public string id;
        public int price;
        public bool isLight;
        public string background;
        public string surface;
        public string primary;
        public string secondary;
        public string reward;
        public string positive;
        public string error;
        public string text;
        public string mutedText;
        /// <summary>Five arrow palette colours (hex).</summary>
        public string[] arrows;
    }

    public static class ThemeCatalog
    {
        public const string DefaultThemeId = "midnight_neon";

        public static readonly ThemeDefinition[] Themes =
        {
            new ThemeDefinition { id = "midnight_neon", price = 0, background = "#0B1020", surface = "#161D35", primary = "#26D9E7", secondary = "#7968FF", reward = "#FFC857", positive = "#34D399", error = "#FB7185", text = "#FFFFFF", mutedText = "#9AA6C8", arrows = new[] { "#26D9E7", "#7968FF", "#FFC857", "#34D399", "#FB7185" } },
            new ThemeDefinition { id = "calm_light", price = 0, isLight = true, background = "#F7F9FF", surface = "#FFFFFF", primary = "#3478F6", secondary = "#6C5CE7", reward = "#E3A600", positive = "#159A6C", error = "#E0435E", text = "#172033", mutedText = "#5B6785", arrows = new[] { "#3478F6", "#6C5CE7", "#E39A00", "#159A6C", "#E0435E" } },
            new ThemeDefinition { id = "ocean_blue", price = 500, background = "#063B59", surface = "#0B4C70", primary = "#4EE5D7", secondary = "#60A5FA", reward = "#FFC857", positive = "#34D399", error = "#FB7185", text = "#F7F9FF", mutedText = "#A5C8DB", arrows = new[] { "#4EE5D7", "#60A5FA", "#FFC857", "#A7F3D0", "#FB7185" } },
            new ThemeDefinition { id = "sunset_glow", price = 800, background = "#301E42", surface = "#432A58", primary = "#FFAD65", secondary = "#FB7185", reward = "#FFC857", positive = "#6EE7B7", error = "#FF6B8B", text = "#F7F9FF", mutedText = "#CDB6DB", arrows = new[] { "#FFAD65", "#FB7185", "#FFC857", "#C4B5FD", "#6EE7B7" } },
            new ThemeDefinition { id = "royal_gold", price = 1200, background = "#1F2030", surface = "#2C2D44", primary = "#F8CC68", secondary = "#B2A2E8", reward = "#FFC857", positive = "#34D399", error = "#FB7185", text = "#F7F9FF", mutedText = "#B9B9CF", arrows = new[] { "#F8CC68", "#B2A2E8", "#F59E0B", "#E5E7EB", "#FB7185" } },
            new ThemeDefinition { id = "forest_mint", price = 1000, background = "#102C29", surface = "#173D39", primary = "#75E2A1", secondary = "#5A8DCE", reward = "#FFC857", positive = "#75E2A1", error = "#FB7185", text = "#F7F9FF", mutedText = "#A9C9C0", arrows = new[] { "#75E2A1", "#5A8DCE", "#FFC857", "#2DD4BF", "#FB7185" } }
        };

        public static ThemeDefinition Find(string id)
        {
            foreach (var t in Themes) if (t.id == id) return t;
            return Themes[0];
        }
    }

    /// <summary>Idempotency ledger: a transaction id can be granted exactly once.</summary>
    public sealed class RewardLedger
    {
        public const int MaxRemembered = 200;
        private readonly List<string> _granted;

        public RewardLedger(List<string> backingList) => _granted = backingList ?? new List<string>();

        public bool WasGranted(string transactionId) => _granted.Contains(transactionId);

        /// <summary>Returns true the first time a transaction id is seen, false for any duplicate.</summary>
        public bool TryMarkGranted(string transactionId)
        {
            if (string.IsNullOrEmpty(transactionId) || _granted.Contains(transactionId)) return false;
            _granted.Add(transactionId);
            if (_granted.Count > MaxRemembered) _granted.RemoveRange(0, _granted.Count - MaxRemembered);
            return true;
        }
    }
}
