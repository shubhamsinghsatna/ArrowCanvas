using System.Collections.Generic;
using ArrowCanvas.Content;
using ArrowCanvas.Core;
using ArrowCanvas.Economy;
using ArrowCanvas.Persistence;
using ArrowCanvas.Puzzle;
using ArrowCanvas.Services;

namespace ArrowCanvas.Progression
{
    /// <summary>Soft currency (coins) and the daily free-hint allowance.</summary>
    public sealed class CurrencyManager
    {
        private readonly SaveManager _save;
        private readonly EventBus _events;
        private readonly IClock _clock;

        public CurrencyManager(SaveManager save, EventBus events, IClock clock = null)
        {
            _save = save;
            _events = events;
            _clock = clock ?? new SystemClock();
        }

        private PlayerProfile Profile => _save.Data.profile;
        private string TodayKey => DailyChallenge.DateKey(_clock.LocalNow.Date);
        public int Coins => Profile.coins;
        /// <summary>Free hints left today (<see cref="EconomyRules.FreeHintsPerDay"/> per local date).</summary>
        public int FreeHints => DailyHintAllowance.Remaining(Profile, TodayKey);

        public void Add(int amount)
        {
            if (amount <= 0) return;
            Profile.coins += amount;
            Profile.totalCoinsEarned += amount;
            _save.MarkDirty();
            _events.Publish(new CoinsChangedEvent { Coins = Profile.coins, Delta = amount });
        }

        public bool CanAfford(int amount) => Profile.coins >= amount;

        public bool TrySpend(int amount)
        {
            if (amount < 0 || Profile.coins < amount) return false;
            Profile.coins -= amount;
            _save.MarkDirty();
            _events.Publish(new CoinsChangedEvent { Coins = Profile.coins, Delta = -amount });
            return true;
        }

        public bool TryConsumeFreeHint()
        {
            if (!DailyHintAllowance.TryConsume(Profile, TodayKey)) return false;
            _save.MarkDirty();
            _events.Publish(new HintsChangedEvent { FreeHints = FreeHints });
            return true;
        }
    }

    /// <summary>Per-level records, stars, best times and unlocking of the next level.</summary>
    public sealed class CampaignProgression
    {
        private readonly SaveManager _save;
        public CampaignProgression(SaveManager save) => _save = save;

        private CampaignSave Data => _save.Data.campaign;
        public int HighestUnlocked => System.Math.Min(Data.highestUnlocked, CampaignPlan.TotalLevels);
        public bool IsUnlocked(int level) => level >= 1 && level <= HighestUnlocked;
        public LevelRecord Record(int level) => Data.Find(level);
        public int Stars(int level) => Data.Find(level)?.stars ?? 0;
        public bool IsCompleted(int level) => Data.Find(level)?.completed ?? false;
        public int CompletedCount => Data.CompletedCount();
        public int TotalStars => Data.TotalStars();

        /// <summary>Level the Continue button opens: first unlocked level that is not completed yet.</summary>
        public int ContinueLevel
        {
            get
            {
                for (int i = 1; i <= HighestUnlocked; i++) if (!IsCompleted(i)) return i;
                return HighestUnlocked;
            }
        }

        public int ChapterStars(int chapterIndex, out int maxStars)
        {
            int first = chapterIndex < 0 ? 1 : CampaignPlan.ChapterStartLevel(chapterIndex);
            int count = chapterIndex < 0 ? CampaignPlan.TutorialLevels : CampaignPlan.ChapterSize;
            maxStars = count * 3;
            int s = 0;
            for (int i = 0; i < count; i++) s += Stars(first + i);
            return s;
        }

        public bool IsChapterUnlocked(int chapterIndex) =>
            chapterIndex < 0 || IsUnlocked(CampaignPlan.ChapterStartLevel(chapterIndex));

        /// <summary>Records a completion; returns whether reward flags were already set before this run.</summary>
        public LevelRecord RecordCompletion(int level, int stars, long timeMs, int mistakes, int hints)
        {
            var r = Data.GetOrCreate(level);
            r.completed = true;
            r.plays++;
            if (stars > r.stars) r.stars = stars;
            if (r.bestTimeMs == 0 || timeMs < r.bestTimeMs) r.bestTimeMs = (int)System.Math.Min(int.MaxValue, timeMs);
            if (r.fewestMistakes < 0 || mistakes < r.fewestMistakes) r.fewestMistakes = mistakes;
            if (r.fewestHints < 0 || hints < r.fewestHints) r.fewestHints = hints;
            if (level >= Data.highestUnlocked && level < CampaignPlan.TotalLevels) Data.highestUnlocked = level + 1;
            _save.MarkDirty();
            return r;
        }

        public void RecordAttempt(int level)
        {
            Data.GetOrCreate(level);
            _save.MarkDirty();
        }
    }

    public sealed class AchievementManager
    {
        private readonly SaveManager _save;
        private readonly EventBus _events;

        public AchievementManager(SaveManager save, EventBus events)
        {
            _save = save;
            _events = events;
        }

        public void Evaluate()
        {
            foreach (var id in AchievementRules.Evaluate(_save.Data))
            {
                _save.MarkDirty();
                _events.Publish(new AchievementUnlockedEvent { Id = id });
            }
        }

        public bool IsUnlocked(string id) => _save.Data.achievements.Contains(id);
    }

    public struct LevelResult
    {
        public LevelMode Mode;
        public int LevelNumber;
        public string DateKey;
        public string PictureId;
        public DifficultyTier Tier;
        public int Mistakes;
        public int HintsUsed;
        public bool UsedExtraChance;
        public long TimeMs;
        public int ArrowsRemoved;
        public int BestCombo;
        public CompletionReward Reward;
        public bool NewBestTime;
        public bool PictureNewlyUnlocked;
        public bool FirstCompletion;
    }

    /// <summary>
    /// Applies completion rewards exactly once per level/date and updates stars, statistics, picture collection and
    /// achievements. Restarting or replaying never pays the same reward twice.
    /// </summary>
    public sealed class RewardManager
    {
        private readonly SaveManager _save;
        private readonly CurrencyManager _currency;
        private readonly CampaignProgression _campaign;
        private readonly AchievementManager _achievements;

        public RewardManager(SaveManager save, CurrencyManager currency, CampaignProgression campaign, AchievementManager achievements)
        {
            _save = save;
            _currency = currency;
            _campaign = campaign;
            _achievements = achievements;
        }

        public LevelResult CompleteCampaign(LevelData level, PuzzleSession session)
        {
            var data = _save.Data;
            var existing = _campaign.Record(level.levelNumber);
            bool picture = level.IsPicture;
            bool pictureKnown = picture && data.pictures.unlocked.Contains(level.pictureId);
            var reward = RewardCalculator.Calculate(new CompletionInput
            {
                Mode = LevelMode.Campaign,
                Tier = level.Tier,
                Mistakes = session.Mistakes,
                HintsUsed = session.HintsUsed,
                UsedExtraChance = session.UsedExtraChance,
                IsPicture = picture,
                CompletionAlreadyRewarded = existing?.rewardedCompletion ?? false,
                PerfectAlreadyRewarded = existing?.rewardedPerfect ?? false,
                PictureAlreadyUnlocked = pictureKnown
            });
            int prevBest = existing?.bestTimeMs ?? 0;
            bool first = !(existing?.completed ?? false);
            var record = _campaign.RecordCompletion(level.levelNumber, reward.Stars, session.ElapsedMs, session.Mistakes, session.HintsUsed);
            if (reward.GrantsCompletion) record.rewardedCompletion = true;
            if (reward.GrantsPerfect) record.rewardedPerfect = true;
            bool newPicture = picture && !pictureKnown;
            if (newPicture)
            {
                data.pictures.unlocked.Add(level.pictureId);
                data.stats.picturesCollected = data.pictures.unlocked.Count;
            }
            var result = Finish(level, session, reward, first);
            result.LevelNumber = level.levelNumber;
            result.PictureNewlyUnlocked = newPicture;
            result.NewBestTime = prevBest == 0 || session.ElapsedMs < prevBest;
            return result;
        }

        public LevelResult CompleteDaily(LevelData level, PuzzleSession session, DailyRecord record)
        {
            var data = _save.Data;
            var reward = RewardCalculator.Calculate(new CompletionInput
            {
                Mode = LevelMode.Daily,
                Tier = level.Tier,
                Mistakes = session.Mistakes,
                HintsUsed = session.HintsUsed,
                UsedExtraChance = session.UsedExtraChance,
                IsPicture = false, // the Sunday picture adds a special edition, not the campaign picture bonus
                CompletionAlreadyRewarded = record.rewarded,
                PerfectAlreadyRewarded = record.rewarded && record.perfect
            });
            bool first = !record.completed;
            if (first) data.stats.dailiesCompleted++;
            record.completed = true;
            record.rewarded = true;
            if (reward.Perfect) record.perfect = true;
            if (reward.Stars > record.stars) record.stars = reward.Stars;
            if (record.timeMs == 0 || session.ElapsedMs < record.timeMs) record.timeMs = (int)session.ElapsedMs;
            record.mistakes = session.Mistakes;
            bool newSpecial = false;
            if (level.IsPicture && !data.pictures.specialEditions.Contains(level.pictureId))
            {
                data.pictures.specialEditions.Add(level.pictureId);
                newSpecial = true;
            }
            var result = Finish(level, session, reward, first);
            result.DateKey = record.dateKey;
            result.PictureNewlyUnlocked = newSpecial;
            return result;
        }

        public LevelResult CompleteDemo(LevelData level, PuzzleSession session)
        {
            var reward = RewardCalculator.Calculate(new CompletionInput
            {
                Mode = LevelMode.Demo, Tier = level.Tier, Mistakes = session.Mistakes, HintsUsed = session.HintsUsed,
                UsedExtraChance = session.UsedExtraChance, CompletionAlreadyRewarded = true, PerfectAlreadyRewarded = true
            });
            return new LevelResult { Mode = LevelMode.Demo, Reward = reward, TimeMs = session.ElapsedMs, Mistakes = session.Mistakes, HintsUsed = session.HintsUsed };
        }

        private LevelResult Finish(LevelData level, PuzzleSession session, CompletionReward reward, bool first)
        {
            var stats = _save.Data.stats;
            if (first) stats.levelsCompleted++;
            if (reward.Perfect) stats.perfectClears++;
            if (stats.fastestLevelMs == 0 || session.ElapsedMs < stats.fastestLevelMs) stats.fastestLevelMs = (int)session.ElapsedMs;
            _currency.Add(reward.Total);
            _save.Data.activeBoard = new ActiveBoardSave();
            _achievements.Evaluate();
            _save.Save();
            return new LevelResult
            {
                Mode = level.Mode,
                PictureId = level.pictureId,
                Tier = level.Tier,
                Mistakes = session.Mistakes,
                HintsUsed = session.HintsUsed,
                UsedExtraChance = session.UsedExtraChance,
                TimeMs = session.ElapsedMs,
                ArrowsRemoved = session.ArrowsRemovedThisSession,
                BestCombo = session.BestCombo,
                Reward = reward,
                FirstCompletion = first
            };
        }

        /// <summary>Rewarded "double coins": grants the same coins again once (ledger-protected by the caller).</summary>
        public void GrantBonusCoins(int amount)
        {
            _currency.Add(amount);
            _save.Save();
        }
    }

    /// <summary>Persists per-move gameplay statistics.</summary>
    public sealed class StatisticsTracker
    {
        private readonly SaveManager _save;
        public StatisticsTracker(SaveManager save) => _save = save;
        private StatsSave Stats => _save.Data.stats;

        public void ArrowRemoved(int combo)
        {
            Stats.arrowsRemoved++;
            if (combo > Stats.bestCombo) Stats.bestCombo = combo;
        }

        public void Mistake() => Stats.mistakes++;
        public void HintUsed() => Stats.hintsUsed++;
        public void AddPlayTime(float seconds) => Stats.playSeconds += (long)seconds;
    }
}
