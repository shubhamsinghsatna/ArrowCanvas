using System;
using ArrowCanvas.Ads;
using ArrowCanvas.Content;
using ArrowCanvas.Core;
using ArrowCanvas.Economy;
using ArrowCanvas.Puzzle;
using ArrowCanvas.Services;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowCanvas.UI.Screens
{
    /// <summary>Monthly calendar with completed / perfect / missed markers, streaks, today's puzzle and bonuses.</summary>
    public sealed class DailyCalendarScreen : UIScreen
    {
        public override string BackgroundName => "daily_challenge";
        public override bool AllowsMenuBanner => true;

        private DateTime _month;
        private TextMeshProUGUI _monthLabel, _streak, _best, _todayTitle, _todaySub;
        private RectTransform _grid;
        private Button _playToday, _bonus, _reminder;

        protected override void Build()
        {
            var body = ScreenKit.Layout(this, "daily.title");
            var content = UIFactory.ScrollList(body, "Content", 22, new RectOffset(40, 40, 6, 140));
            UIFactory.Stretch((RectTransform)content.parent.parent);

            // Streak card
            var streakCard = ScreenKit.Card(content, 150);
            var sRow = ScreenKit.CardContent(streakCard, 20, 26, false, TextAnchor.MiddleCenter);
            UIFactory.Icon(sRow, "fire", ThemeRole.Error, 80);
            _streak = UIFactory.Text(sRow, null, TextSize.Body, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true);
            UIFactory.Size(_streak, -1, 90, 1);
            _best = UIFactory.Text(sRow, null, TextSize.Small, ThemeRole.MutedText, TextAlignmentOptions.MidlineRight);
            UIFactory.Size(_best, -1, 90, 1);

            // Today card
            var today = ScreenKit.Card(content);
            var tCol = ScreenKit.CardContent(today, 14, 32, true, TextAnchor.UpperCenter);
            _todayTitle = ScreenKit.Label(tCol, null, TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.Center, true, 66);
            _todaySub = ScreenKit.Label(tCol, null, TextSize.Small, ThemeRole.MutedText, TextAlignmentOptions.Center, false, 50);
            _playToday = UIFactory.Button(tCol, null, ButtonStyle.Primary, () => GameManager.Instance.PlayDaily(Services.Daily.TodayKey), "play", 140, TextSize.Heading,
                () => UIContext.T(Services.Daily.IsCompleted(Services.Daily.TodayKey) ? "daily.replay_today" : "daily.play_today"));
            _bonus = UIFactory.Button(tCol, null, ButtonStyle.Reward, ClaimBonus, "gift", 110, TextSize.Small,
                () => UIContext.F("daily.ad_bonus", EconomyRules.DailyAdBonus));
            var tfit = today.gameObject.AddComponent<ContentSizeFitter>();
            tfit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Month navigation
            var nav = UIFactory.Rect(content, "MonthNav");
            UIFactory.Horizontal(nav, 16, null, TextAnchor.MiddleCenter);
            UIFactory.Size(nav, -1, 110);
            UIFactory.IconButton(nav, "back", ButtonStyle.Surface, () => ChangeMonth(-1), 96);
            _monthLabel = UIFactory.Text(nav, null, TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.Center, true);
            UIFactory.Size(_monthLabel, -1, 90, 1);
            UIFactory.IconButton(nav, "next", ButtonStyle.Surface, () => ChangeMonth(1), 96);

            var weekdays = UIFactory.Rect(content, "Weekdays");
            var wg = weekdays.gameObject.AddComponent<GridLayoutGroup>();
            wg.cellSize = new Vector2(132, 50);
            wg.spacing = new Vector2(8, 0);
            wg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            wg.constraintCount = 7;
            wg.childAlignment = TextAnchor.MiddleCenter;
            UIFactory.Size(weekdays, -1, 50);
            for (int i = 0; i < 7; i++) UIFactory.Text(weekdays, "day.short." + i, TextSize.Caption, ThemeRole.MutedText, TextAlignmentOptions.Center, true);

            _grid = UIFactory.Rect(content, "Days");
            var g = _grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(132, 132);
            g.spacing = new Vector2(8, 8);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 7;
            g.childAlignment = TextAnchor.UpperCenter;
            UIFactory.Size(_grid, -1, 6 * 140);

            ScreenKit.Label(content, "daily.legend", TextSize.Caption, ThemeRole.MutedText, TextAlignmentOptions.Center, false, 90);
            _reminder = UIFactory.Button(content, null, ButtonStyle.Surface, ToggleReminder, "calendar", 110, TextSize.Small,
                () => UIContext.T(Services.Save.Data.daily.reminderEnabled ? "daily.reminder_on" : "daily.reminder_off"));
        }

        public override void OnShow(object arg)
        {
            var today = Services.Daily.Today;
            _month = new DateTime(today.Year, today.Month, 1);
            Refresh();
        }

        public override void Refresh()
        {
            if (_grid == null) return;
            var s = Services;
            var loc = s.Localization;
            _streak.text = loc.Format("daily.streak", s.Daily.CurrentStreak);
            _best.text = loc.Format("daily.best", s.Daily.LongestStreak);
            var todayKey = s.Daily.TodayKey;
            var tier = DailyChallenge.TierFor(s.Daily.Today.DayOfWeek);
            _todayTitle.text = loc.Format("daily.today", s.Daily.Today.ToString("d MMMM", loc.Culture));
            _todaySub.text = loc.Format("daily.today_sub", loc.Get("weekday." + (int)s.Daily.Today.DayOfWeek), loc.Get(LevelSelectScreen.TierKey(tier)));
            _bonus.gameObject.SetActive(s.Daily.CanClaimAdBonus && s.Ads.Rewards.IsAvailable);
            _monthLabel.text = _month.ToString("MMMM yyyy", loc.Culture);
            BuildDays();
            LocalizedText.RefreshAll();
        }

        private void ChangeMonth(int delta)
        {
            var candidate = _month.AddMonths(delta);
            var today = Services.Daily.Today;
            if (candidate > new DateTime(today.Year, today.Month, 1)) return; // future months have nothing to show
            if (candidate < new DateTime(2024, 1, 1)) return;
            _month = candidate;
            Refresh();
        }

        private void BuildDays()
        {
            UIFactory.Clear(_grid);
            var s = Services;
            var today = s.Daily.Today;
            int offset = ((int)_month.DayOfWeek + 6) % 7; // Monday-first grid
            for (int i = 0; i < offset; i++) UIFactory.Rect(_grid, "Empty");
            int days = DateTime.DaysInMonth(_month.Year, _month.Month);
            for (int d = 1; d <= days; d++)
            {
                var date = new DateTime(_month.Year, _month.Month, d);
                string key = DailyChallenge.DateKey(date);
                var record = s.Daily.Record(key);
                bool completed = record != null && record.completed;
                bool perfect = completed && record.perfect;
                bool isToday = date == today;
                bool future = date > today;
                bool missed = !completed && !future && !isToday;

                ThemeRole fill = completed ? ThemeRole.Positive : isToday ? ThemeRole.Primary : ThemeRole.Surface;
                float alpha = completed ? 0.9f : isToday ? 0.95f : future ? 0.35f : 0.75f;
                var cell = UIFactory.Panel(_grid, "Day" + d, fill, alpha);
                var btn = cell.gameObject.AddComponent<Button>();
                btn.targetGraphic = cell;
                btn.interactable = !future;
                btn.onClick.AddListener(() => GameManager.Instance.PlayDaily(key));
                cell.gameObject.AddComponent<ButtonFeedback>();
                var num = UIFactory.Text(cell.transform, null, TextSize.Body, completed || isToday ? ThemeRole.OnPrimary : ThemeRole.Text, TextAlignmentOptions.Center, true);
                UIFactory.Stretch(num.rectTransform, 0, 0, 10, 40);
                num.text = d.ToString();
                // Shape markers so status never depends on colour alone.
                string marker = perfect ? "star" : completed ? "check" : missed ? "close" : null;
                if (marker != null)
                {
                    var ic = UIFactory.Icon(cell.transform, marker, completed ? ThemeRole.OnPrimary : ThemeRole.MutedText, 36);
                    UIFactory.Anchor(ic.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 10), new Vector2(36, 36));
                    if (missed) { var th = ic.GetComponent<Themed>(); th.Alpha = 0.6f; th.Apply(); }
                }
            }
        }

        private void ClaimBonus()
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

        private void ToggleReminder()
        {
            var s = Services;
            var daily = s.Save.Data.daily;
            if (daily.reminderEnabled)
            {
                daily.reminderEnabled = false;
                s.Notifications.DisableDailyReminder();
                s.Save.Save();
                LocalizedText.RefreshAll();
                return;
            }
            StartCoroutine(s.Notifications.EnableDailyReminder(daily.reminderHour, s.Localization.Get("notify.title"),
                s.Localization.Get("notify.body"), granted =>
                {
                    daily.reminderEnabled = granted;
                    if (!granted) Screens.Toast(s.Localization.Get("daily.reminder_denied"));
                    s.Save.Save();
                    LocalizedText.RefreshAll();
                }));
        }
    }
}
