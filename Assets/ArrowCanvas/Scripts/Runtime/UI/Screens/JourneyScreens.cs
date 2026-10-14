using System.Collections.Generic;
using ArrowCanvas.Content;
using ArrowCanvas.Core;
using ArrowCanvas.Puzzle;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowCanvas.UI.Screens
{
    /// <summary>Classic Journey: introduction + 24 themed chapters with progress and locks.</summary>
    public sealed class ChapterMapScreen : UIScreen
    {
        public override string BackgroundName => "chapter_map";
        public override bool AllowsMenuBanner => true;
        private RectTransform _list;

        protected override void Build()
        {
            var body = ScreenKit.Layout(this, "journey.title");
            _list = UIFactory.ScrollList(body, "Chapters", 22, new RectOffset(40, 40, 10, 140));
            UIFactory.Stretch((RectTransform)_list.parent.parent);
        }

        public override void OnShow(object arg) => Rebuild();
        public override void Refresh() => Rebuild();

        private void Rebuild()
        {
            if (_list == null) return;
            UIFactory.Clear(_list);
            var s = Services;
            for (int c = -1; c < CampaignPlan.ChapterCount; c++)
            {
                int chapter = c;
                bool unlocked = s.Campaign.IsChapterUnlocked(chapter);
                int stars = s.Campaign.ChapterStars(chapter, out int max);
                int first = chapter < 0 ? 1 : CampaignPlan.ChapterStartLevel(chapter);
                int last = chapter < 0 ? CampaignPlan.TutorialLevels : first + CampaignPlan.ChapterSize - 1;
                string title = chapter < 0 ? UIContext.T("chapter.intro") : UIContext.T("chapter.name." + chapter);
                string sub = chapter < 0
                    ? UIContext.F("journey.levels_range", first, last)
                    : UIContext.F("journey.chapter_sub", chapter + 1, first, last);
                var btn = ScreenKit.RowButton(_list, unlocked ? (stars >= max ? "check" : "play") : "lock", null,
                    () => sub, () =>
                    {
                        if (!unlocked) { Screens.Toast(UIContext.T("toast.chapter_locked")); return; }
                        Screens.Show<LevelSelectScreen>(chapter);
                    }, unlocked ? ThemeRole.Primary : ThemeRole.MutedText, 180, () => UIContext.F("journey.stars", stars, max), () => title);
                if (!unlocked) btn.GetComponent<CanvasGroup>().alpha = 0.6f;
            }
        }
    }

    /// <summary>Eight levels of a chapter with tier, stars, best time and picture finale marker.</summary>
    public sealed class LevelSelectScreen : UIScreen
    {
        public override string BackgroundName => "chapter_map";
        public override bool AllowsMenuBanner => true;
        private int _chapter;
        private RectTransform _grid;
        private TextMeshProUGUI _subtitle;

        protected override void Build()
        {
            var body = ScreenKit.Layout(this, null, true, true, () => _chapter < 0 ? UIContext.T("chapter.intro") : UIContext.T("chapter.name." + _chapter));
            UIFactory.Vertical(body, 24, new RectOffset(40, 40, 10, 40), TextAnchor.UpperCenter);
            _subtitle = ScreenKit.Label(body, null, TextSize.Small, ThemeRole.MutedText, TextAlignmentOptions.Center);
            _grid = UIFactory.Rect(body, "Grid");
            var grid = _grid.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(230, 300);
            grid.spacing = new Vector2(22, 26);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.childAlignment = TextAnchor.UpperCenter;
            UIFactory.Size(_grid, -1, 660);
            var legend = ScreenKit.Label(body, "levels.legend", TextSize.Caption, ThemeRole.MutedText, TextAlignmentOptions.Center, false, 90);
            legend.textWrappingMode = TextWrappingModes.Normal;
        }

        public override void OnShow(object arg)
        {
            if (arg is int c) _chapter = c;
            Rebuild();
            LocalizedText.RefreshAll();
        }

        public override void Refresh() => Rebuild();

        private void Rebuild()
        {
            if (_grid == null) return;
            UIFactory.Clear(_grid);
            int first = _chapter < 0 ? 1 : CampaignPlan.ChapterStartLevel(_chapter);
            int count = _chapter < 0 ? CampaignPlan.TutorialLevels : CampaignPlan.ChapterSize;
            int stars = Services.Campaign.ChapterStars(_chapter, out int max);
            _subtitle.text = UIContext.F("levels.subtitle", stars, max);
            for (int i = 0; i < count; i++) BuildTile(first + i);
        }

        private void BuildTile(int level)
        {
            var s = Services;
            var slot = CampaignPlan.GetSlot(level);
            bool unlocked = s.Campaign.IsUnlocked(level);
            var record = s.Campaign.Record(level);
            var tile = UIFactory.Panel(_grid, "Level" + level, unlocked ? ThemeRole.SurfaceRaised : ThemeRole.Surface, unlocked ? 1f : 0.6f);
            var btn = tile.gameObject.AddComponent<Button>();
            btn.targetGraphic = tile;
            btn.onClick.AddListener(() =>
            {
                if (unlocked) GameManager.Instance.PlayCampaign(level);
                else Screens.Toast(UIContext.T("toast.level_locked"));
            });
            tile.gameObject.AddComponent<ButtonFeedback>();
            var col = tile.rectTransform;
            UIFactory.Vertical(col, 6, new RectOffset(12, 12, 18, 14), TextAnchor.UpperCenter);

            var tierRole = TierRole(slot.Tier);
            var badge = UIFactory.Image(col, "Tier", UIFactory.RoundedSmall, tierRole, 0.9f);
            UIFactory.Size(badge, -1, 44);
            var bt = UIFactory.Text(badge.transform, slot.IsTutorial ? "tier.intro" : TierKey(slot.Tier), TextSize.Caption * 0.85f, ThemeRole.OnPrimary, TextAlignmentOptions.Center, true);
            UIFactory.Stretch(bt.rectTransform, 4, 4, 0, 0);

            var num = UIFactory.Text(col, null, TextSize.Title, ThemeRole.Text, TextAlignmentOptions.Center, true);
            num.text = level.ToString();
            UIFactory.Size(num, -1, 96);

            if (!unlocked) UIFactory.Icon(col, "lock", ThemeRole.MutedText, 54);
            else if (slot.IsPicture) UIFactory.Icon(col, "gallery", ThemeRole.Secondary, 54);
            else UIFactory.Spacer(col, 54, 0);

            UIFactory.Stars(col, record?.stars ?? 0, 3, 40);
            var time = UIFactory.Text(col, null, TextSize.Caption * 0.8f, ThemeRole.MutedText);
            time.text = record != null && record.bestTimeMs > 0 ? s.Localization.FormatTime(record.bestTimeMs) : " ";
            UIFactory.Size(time, -1, 30);
        }

        public static ThemeRole TierRole(DifficultyTier tier)
        {
            switch (tier)
            {
                case DifficultyTier.Beginner: return ThemeRole.Positive;
                case DifficultyTier.Intermediate: return ThemeRole.Primary;
                case DifficultyTier.Advanced: return ThemeRole.Secondary;
                case DifficultyTier.Expert: return ThemeRole.Error;
                default: return ThemeRole.Reward;
            }
        }

        public static string TierKey(DifficultyTier tier) => "tier." + tier.ToString().ToLowerInvariant();
    }
}
