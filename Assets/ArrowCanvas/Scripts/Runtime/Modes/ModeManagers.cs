using System;
using System.Collections.Generic;
using ArrowCanvas.Content;
using ArrowCanvas.Core;
using ArrowCanvas.Persistence;
using ArrowCanvas.Progression;
using ArrowCanvas.Puzzle;
using ArrowCanvas.Services;
using UnityEngine;

namespace ArrowCanvas.Modes
{
    /// <summary>Describes what to play; produced by the mode managers and consumed by the gameplay controller.</summary>
    public sealed class PlayRequest
    {
        public LevelMode Mode;
        public LevelData Level;
        /// <summary>Stable key used for resume ("campaign:12", "daily:2026-10-13", "demo:1").</summary>
        public string Key;
        public int LevelNumber;
        public string DateKey;
    }

    public sealed class JourneyManager
    {
        private readonly ContentRepository _content;
        private readonly CampaignProgression _progression;

        public JourneyManager(ContentRepository content, CampaignProgression progression)
        {
            _content = content;
            _progression = progression;
        }

        public static string Key(int level) => "campaign:" + level;

        public PlayRequest Create(int levelNumber)
        {
            if (!_progression.IsUnlocked(levelNumber)) return null;
            var level = _content.GetCampaignLevel(levelNumber);
            if (level == null) return null;
            return new PlayRequest { Mode = LevelMode.Campaign, Level = level, Key = Key(levelNumber), LevelNumber = levelNumber };
        }

        public bool HasNext(int levelNumber) => levelNumber < CampaignPlan.TotalLevels;
    }

    /// <summary>
    /// Daily Challenge: deterministic puzzle per local calendar date, historical records, streaks and one-time rewards.
    /// The generated puzzle's seed and checksum are stored on first open so a later generator change can never
    /// silently swap an in-progress day's puzzle.
    /// </summary>
    public sealed class DailyChallengeManager
    {
        private readonly ContentRepository _content;
        private readonly SaveManager _save;
        private readonly IClock _clock;
        private readonly Dictionary<string, LevelData> _cache = new Dictionary<string, LevelData>();

        public DailyChallengeManager(ContentRepository content, SaveManager save, IClock clock)
        {
            _content = content;
            _save = save;
            _clock = clock;
        }

        public string TodayKey => DailyChallenge.DateKey(_clock.LocalNow.Date);
        public DateTime Today => _clock.LocalNow.Date;
        private DailySave Data => _save.Data.daily;

        public static string Key(string dateKey) => "daily:" + dateKey;

        public DailyRecord Record(string dateKey) => Data.Find(dateKey);
        public bool IsCompleted(string dateKey) => Data.Find(dateKey)?.completed ?? false;

        public int CurrentStreak => StreakCalculator.Current(Data.StreakKeys(), Today);

        public int LongestStreak
        {
            get
            {
                int longest = Math.Max(Data.longestStreak, StreakCalculator.Longest(Data.StreakKeys()));
                if (longest != Data.longestStreak)
                {
                    Data.longestStreak = longest;
                    _save.MarkDirty();
                }
                return longest;
            }
        }

        /// <summary>Only today and past dates can be played (past dates are optional practice without streak effect).</summary>
        public bool CanPlay(string dateKey) =>
            DailyChallenge.TryParseDateKey(dateKey, out var d) && d.Date <= Today;

        public LevelData GetLevel(string dateKey)
        {
            if (_cache.TryGetValue(dateKey, out var cached)) return cached;
            var level = DailyChallenge.Create(dateKey, _content.Pictures, _content.DailyFallbacks, out bool fallback);
            if (fallback) Debug.LogWarning($"[Daily] Generation failed for {dateKey}; using bundled fallback.");
            _cache[dateKey] = level;
            return level;
        }

        public PlayRequest Create(string dateKey)
        {
            if (!CanPlay(dateKey)) return null;
            var level = GetLevel(dateKey);
            var record = Data.Find(dateKey);
            if (record == null)
            {
                record = new DailyRecord
                {
                    dateKey = dateKey,
                    generatorVersion = DailyChallenge.GeneratorVersion,
                    seed = level.seed,
                    checksum = level.checksum,
                    pictureId = level.pictureId
                };
                Data.records.Add(record);
                _save.MarkDirty();
            }
            else if (!string.IsNullOrEmpty(record.checksum) && record.checksum != level.checksum)
            {
                Debug.LogWarning($"[Daily] {dateKey} content differs from the stored record (generator v{record.generatorVersion}).");
            }
            return new PlayRequest { Mode = LevelMode.Daily, Level = level, Key = Key(dateKey), DateKey = dateKey };
        }

        public DailyRecord EnsureRecord(string dateKey) => Data.Find(dateKey);

        public bool CanClaimAdBonus => Data.lastAdBonusDateKey != TodayKey;

        public void MarkAdBonusClaimed()
        {
            Data.lastAdBonusDateKey = TodayKey;
            _save.MarkDirty();
        }
    }

    /// <summary>Picture collection: catalog, unlocked pictures, links to the campaign puzzles and special editions.</summary>
    public sealed class PicturePuzzleManager
    {
        private readonly ContentRepository _content;
        private readonly SaveManager _save;

        public PicturePuzzleManager(ContentRepository content, SaveManager save)
        {
            _content = content;
            _save = save;
        }

        public PictureCatalogData Catalog => _content.Pictures;

        public IEnumerable<PictureDefinition> InCategory(PictureCategory category)
        {
            if (category == PictureCategory.SpecialCollections)
            {
                foreach (var p in Catalog.pictures) yield return p; // special editions reuse the artwork
                yield break;
            }
            foreach (var p in Catalog.pictures)
                if (p.Category == category) yield return p;
        }

        public bool IsUnlocked(PictureDefinition def, PictureCategory viewCategory) =>
            viewCategory == PictureCategory.SpecialCollections
                ? _save.Data.pictures.specialEditions.Contains(def.id)
                : _save.Data.pictures.unlocked.Contains(def.id);

        public int UnlockedCount(PictureCategory category)
        {
            int n = 0;
            foreach (var p in InCategory(category)) if (IsUnlocked(p, category)) n++;
            return n;
        }

        public int TotalCount(PictureCategory category)
        {
            int n = 0;
            foreach (var _ in InCategory(category)) n++;
            return n;
        }

        public static string RevealSpriteName(PictureDefinition def) => def.assetStem + "_reveal";
        public static string MaskSpriteName(PictureDefinition def) => def.assetStem + "_mask";
    }
}
