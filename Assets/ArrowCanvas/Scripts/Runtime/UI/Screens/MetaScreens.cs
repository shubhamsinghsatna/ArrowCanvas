using System.Collections.Generic;
using ArrowCanvas.Ads;
using ArrowCanvas.Content;
using ArrowCanvas.Core;
using ArrowCanvas.Economy;
using ArrowCanvas.Services;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowCanvas.UI.Screens
{
    /// <summary>Coin and theme shop: cosmetic themes, hint packs and an optional daily ad bonus.</summary>
    public sealed class ShopScreen : UIScreen
    {
        public const int HintPackSize = 3;
        public const int HintPackPrice = 300;

        public override string BackgroundName => "shop";
        public override bool AllowsMenuBanner => true;
        private RectTransform _list;

        protected override void Build()
        {
            var body = ScreenKit.Layout(this, "shop.title");
            _list = UIFactory.ScrollList(body, "Shop", 22, new RectOffset(40, 40, 10, 140));
            UIFactory.Stretch((RectTransform)_list.parent.parent);
        }

        public override void OnShow(object arg) => Refresh();

        public override void Refresh()
        {
            if (_list == null) return;
            UIFactory.Clear(_list);
            var s = Services;
            ScreenKit.Label(_list, "shop.themes", TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 80);
            ScreenKit.Label(_list, "shop.themes_note", TextSize.Caption, ThemeRole.MutedText, TextAlignmentOptions.MidlineLeft, false, 50);
            foreach (var theme in ThemeCatalog.Themes) BuildTheme(theme);

            ScreenKit.Label(_list, "shop.boosts", TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 80);
            ScreenKit.RowButton(_list, "hint", null, () => UIContext.F("shop.hints_owned", s.Currency.FreeHints), BuyHints,
                ThemeRole.Reward, 170, () => UIContext.F("shop.price", HintPackPrice), () => UIContext.F("shop.hint_pack", HintPackSize));
            if (s.Daily.CanClaimAdBonus)
                ScreenKit.RowButton(_list, "gift", "shop.free_coins", () => UIContext.T("ads.optional_note"), WatchForCoins,
                    ThemeRole.Positive, 170, () => "+" + EconomyRules.DailyAdBonus);
            LocalizedText.RefreshAll();
        }

        private void BuildTheme(ThemeDefinition theme)
        {
            var s = Services;
            bool owned = s.Save.Data.themes.owned.Contains(theme.id);
            bool selected = s.Save.Data.themes.selected == theme.id;
            var card = UIFactory.Panel(_list, theme.id, ThemeRole.Surface, 0.94f);
            UIFactory.Size(card, -1, 190);
            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = card;
            btn.onClick.AddListener(() => OnTheme(theme));
            card.gameObject.AddComponent<ButtonFeedback>();
            var row = UIFactory.Rect(card.transform, "Row");
            UIFactory.Stretch(row, 30, 30, 0, 0);
            UIFactory.Horizontal(row, 22, null, TextAnchor.MiddleLeft);

            // Swatch preview: theme background with its five arrow colours.
            var swatch = UIFactory.Art(row, "Swatch", UIFactory.Rounded, false);
            swatch.type = Image.Type.Sliced;
            swatch.color = Themes.ThemePaletteHex(theme.background);
            UIFactory.Size(swatch, 250, 130);
            var dots = UIFactory.Rect(swatch.transform, "Dots");
            UIFactory.Stretch(dots, 16, 16, 0, 0);
            UIFactory.Horizontal(dots, 8, null, TextAnchor.MiddleCenter);
            foreach (var hex in theme.arrows)
            {
                var d = UIFactory.Art(dots, "Dot", UIFactory.Circle);
                d.color = Themes.ThemePaletteHex(hex);
                UIFactory.Size(d, 36, 36);
            }
            var name = UIFactory.Text(row, "theme." + theme.id, TextSize.Body, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true);
            UIFactory.Size(name, -1, 80, 1);
            string status = selected ? UIContext.T("shop.selected") : owned ? UIContext.T("shop.select") : UIContext.F("shop.price", theme.price);
            var st = UIFactory.Text(row, null, TextSize.Small, selected ? ThemeRole.Positive : owned ? ThemeRole.Primary : ThemeRole.Reward, TextAlignmentOptions.MidlineRight, true);
            st.text = status;
            UIFactory.Size(st, 230, 80);
        }

        private void OnTheme(ThemeDefinition theme)
        {
            var s = Services;
            var data = s.Save.Data.themes;
            if (data.owned.Contains(theme.id))
            {
                Select(theme.id);
                return;
            }
            var loc = s.Localization;
            if (!s.Currency.CanAfford(theme.price))
            {
                Screens.Toast(loc.Format("shop.need_coins", theme.price - s.Currency.Coins));
                return;
            }
            DialogOverlay.Open(Screens, "shop.confirm_title", loc.Format("shop.confirm_theme", loc.Get("theme." + theme.id), theme.price), new List<DialogButton>
            {
                new DialogButton("shop.buy", ButtonStyle.Reward, "coin", () =>
                {
                    if (!s.Currency.TrySpend(theme.price)) return;
                    s.Analytics.ThemePurchased(theme.id, theme.price);
                    data.owned.Add(theme.id);
                    s.Audio.Play(Sfx.ThemeUnlock);
                    Select(theme.id);
                }),
                new DialogButton("common.cancel", ButtonStyle.Ghost, null, null)
            });
        }

        private void Select(string id)
        {
            var s = Services;
            s.Save.Data.themes.selected = id;
            s.Save.Save();
            s.Theme.Apply(id, s.Save.Data.settings.highContrast);
            Refresh();
        }

        private void BuyHints()
        {
            var s = Services;
            if (!s.Currency.TrySpend(HintPackPrice))
            {
                Screens.Toast(s.Localization.Format("shop.need_coins", HintPackPrice - s.Currency.Coins));
                return;
            }
            s.Save.Data.profile.freeHints += HintPackSize;
            s.Events.Publish(new HintsChangedEvent { FreeHints = s.Save.Data.profile.freeHints });
            s.Save.Save();
            s.Audio.Play(Sfx.Coin);
            Refresh();
        }

        private void WatchForCoins()
        {
            var s = Services;
            s.Ads.Rewards.Request(AdPlacement.RewardedDailyBonus, "dailybonus:" + s.Daily.TodayKey, () =>
            {
                s.Daily.MarkAdBonusClaimed();
                s.Currency.Add(EconomyRules.DailyAdBonus);
                s.Audio.Play(Sfx.DailyReward);
                s.Save.Save();
                Refresh();
            }, o => Screens.Toast(s.Localization.Get(o == RewardedOutcome.DismissedEarly ? "ads.dismissed" : "ads.unavailable")));
        }
    }

    internal static class Themes
    {
        public static Color ThemePaletteHex(string hex) => ThemePalette.Hex(hex);
    }

    public sealed class StatisticsScreen : UIScreen
    {
        public override string BackgroundName => "statistics";
        public override bool AllowsMenuBanner => true;
        private RectTransform _list;

        protected override void Build()
        {
            var body = ScreenKit.Layout(this, "stats.title");
            _list = UIFactory.ScrollList(body, "Stats", 18, new RectOffset(40, 40, 10, 140));
            UIFactory.Stretch((RectTransform)_list.parent.parent);
        }

        public override void OnShow(object arg) => Refresh();

        public override void Refresh()
        {
            if (_list == null) return;
            UIFactory.Clear(_list);
            var s = Services;
            var d = s.Save.Data;
            var loc = s.Localization;
            var grid = UIFactory.Rect(_list, "Grid");
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(484, 170);
            g.spacing = new Vector2(20, 20);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 2;
            var fit = grid.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Stat(grid, "stats.levels", $"{s.Campaign.CompletedCount}/{CampaignPlan.TotalLevels}", "check");
            Stat(grid, "stats.stars", s.Campaign.TotalStars.ToString("N0"), "star");
            Stat(grid, "stats.perfect", d.stats.perfectClears.ToString("N0"), "achievements");
            Stat(grid, "stats.arrows", d.stats.arrowsRemoved.ToString("N0"), "arrow_count");
            Stat(grid, "stats.mistakes", d.stats.mistakes.ToString("N0"), "close");
            Stat(grid, "stats.hints", d.stats.hintsUsed.ToString("N0"), "hint");
            Stat(grid, "stats.playtime", loc.FormatTime(d.stats.playSeconds * 1000L), "play");
            Stat(grid, "stats.dailies", d.stats.dailiesCompleted.ToString("N0"), "calendar");
            Stat(grid, "stats.streak", $"{s.Daily.CurrentStreak} / {s.Daily.LongestStreak}", "fire");
            Stat(grid, "stats.pictures", $"{d.pictures.unlocked.Count}/{PictureCatalogDefaults.Campaign.Length}", "gallery");
            Stat(grid, "stats.combo", d.stats.bestCombo.ToString(), "next");
            Stat(grid, "stats.fastest", d.stats.fastestLevelMs > 0 ? loc.FormatTime(d.stats.fastestLevelMs) : "—", "restart");

            ScreenKit.Label(_list, "stats.achievements", TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 90);
            foreach (var a in AchievementRules.All)
            {
                bool done = d.achievements.Contains(a.Id);
                int progress = Mathf.Min(a.Progress(d), a.Target);
                var card = ScreenKit.Card(_list, 150, done ? ThemeRole.SurfaceRaised : ThemeRole.Surface);
                var row = ScreenKit.CardContent(card, 20, 26, false, TextAnchor.MiddleLeft);
                UIFactory.Icon(row, done ? "achievements" : "lock", done ? ThemeRole.Reward : ThemeRole.MutedText, 70);
                var col = UIFactory.Rect(row, "Col");
                UIFactory.Vertical(col, 6, null, TextAnchor.MiddleLeft);
                UIFactory.Size(col, -1, 100, 1);
                ScreenKit.Label(col, a.NameKey, TextSize.Small, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 46);
                ScreenKit.Label(col, a.DescriptionKey, TextSize.Caption, ThemeRole.MutedText, TextAlignmentOptions.MidlineLeft, false, 40);
                var pt = UIFactory.Text(row, null, TextSize.Small, done ? ThemeRole.Positive : ThemeRole.MutedText, TextAlignmentOptions.MidlineRight, true);
                pt.text = done ? UIContext.T("stats.done") : $"{progress}/{a.Target}";
                UIFactory.Size(pt, 190, 80);
            }
        }

        private static void Stat(Transform parent, string key, string value, string icon)
        {
            var card = UIFactory.Panel(parent, key, ThemeRole.Surface, 0.92f);
            var row = UIFactory.Rect(card.transform, "Row");
            UIFactory.Stretch(row, 24, 20, 14, 14);
            UIFactory.Horizontal(row, 16, null, TextAnchor.MiddleLeft);
            UIFactory.Icon(row, icon, ThemeRole.Primary, 60);
            var col = UIFactory.Rect(row, "Col");
            UIFactory.Vertical(col, 2, null, TextAnchor.MiddleLeft);
            UIFactory.Size(col, -1, 130, 1);
            var v = ScreenKit.Label(col, null, TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 64);
            v.text = value;
            ScreenKit.Label(col, key, TextSize.Caption, ThemeRole.MutedText, TextAlignmentOptions.MidlineLeft, false, 40);
        }
    }
}
