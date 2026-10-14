using System.Collections.Generic;
using ArrowCanvas.Content;
using ArrowCanvas.Puzzle;
using UnityEngine;

namespace ArrowCanvas.Services
{
    /// <summary>
    /// Loads bundled, pre-validated content from Resources: the 200 campaign levels, the picture catalog and daily
    /// fallback puzzles. Campaign levels are never generated at runtime.
    /// </summary>
    public sealed class ContentRepository
    {
        public const string PictureCatalogPath = "Pictures/picture_catalog";
        public const string DailyFallbackFolder = "Levels/DailyFallback";

        private readonly Dictionary<int, LevelData> _campaign = new Dictionary<int, LevelData>();
        private PictureCatalogData _catalog;
        private List<LevelData> _fallbacks;

        public PictureCatalogData Pictures => _catalog ??= LoadCatalog();

        public static PictureCatalogData LoadCatalog()
        {
            var asset = Resources.Load<TextAsset>(PictureCatalogPath);
            if (asset == null)
            {
                Debug.LogWarning("[Content] Picture catalog missing (run ArrowCanvas > Content > Import Silhouettes).");
                return new PictureCatalogData();
            }
            return JsonUtility.FromJson<PictureCatalogData>(asset.text) ?? new PictureCatalogData();
        }

        public static LevelData ParseLevel(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var level = JsonUtility.FromJson<LevelData>(json);
            if (level == null) return null;
            if (!string.IsNullOrEmpty(level.checksum) && !LevelChecksum.Matches(level))
            {
                Debug.LogError($"[Content] Level {level.id} failed checksum verification.");
                return null;
            }
            return level;
        }

        public LevelData GetCampaignLevel(int number)
        {
            if (_campaign.TryGetValue(number, out var cached)) return cached;
            var asset = Resources.Load<TextAsset>(CampaignPlan.ResourcePath(number));
            var level = asset != null ? ParseLevel(asset.text) : null;
            if (level == null) Debug.LogError($"[Content] Campaign level {number} missing or invalid.");
            else _campaign[number] = level;
            return level;
        }

        public bool HasCampaignLevel(int number) => Resources.Load<TextAsset>(CampaignPlan.ResourcePath(number)) != null;

        public IReadOnlyList<LevelData> DailyFallbacks
        {
            get
            {
                if (_fallbacks != null) return _fallbacks;
                _fallbacks = new List<LevelData>();
                foreach (var t in Resources.LoadAll<TextAsset>(DailyFallbackFolder))
                {
                    var l = ParseLevel(t.text);
                    if (l != null) _fallbacks.Add(l);
                }
                _fallbacks.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
                return _fallbacks;
            }
        }

        /// <summary>Phase 1 demo boards built from code (always available, independent of generated content).</summary>
        public static LevelData DemoLevel(int index)
        {
            var arrows = TutorialLevels.Demo(index, out int w, out int h);
            var level = new LevelData
            {
                id = "demo_" + index,
                mode = (int)LevelMode.Demo,
                width = w,
                height = h,
                tier = (int)DifficultyTier.Beginner,
                arrows = new ArrowData[arrows.Count]
            };
            for (int i = 0; i < arrows.Count; i++) level.arrows[i] = LevelConversion.ToData(arrows[i]);
            level.checksum = LevelChecksum.Compute(level);
            return level;
        }
    }
}
