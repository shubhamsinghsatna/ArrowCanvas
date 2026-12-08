using ArrowCanvas.Content;
using ArrowCanvas.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowCanvas.UI.Screens
{
    public sealed class SplashScreen : UIScreen
    {
        public override string BackgroundName => "splash";
        private Image _bar, _logo;
        private float _t;

        protected override void Build()
        {
            var logo = _logo = UIFactory.Art(Root, "Logo", UIContext.Config?.GetSprite("logo_stacked"));
            UIFactory.Anchor(logo.rectTransform, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620, 650));
            var track = UIFactory.Image(Root, "Track", UIFactory.RoundedSmall, ThemeRole.Surface, 0.8f);
            UIFactory.Anchor(track.rectTransform, new Vector2(0.5f, 0.25f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 22));
            _bar = UIFactory.Image(track.transform, "Bar", UIFactory.RoundedSmall, ThemeRole.Primary);
            var brt = _bar.rectTransform;
            brt.anchorMin = new Vector2(0, 0);
            brt.anchorMax = new Vector2(0, 1);
            brt.pivot = new Vector2(0, 0.5f);
            brt.sizeDelta = new Vector2(0, 0);
            var tag = UIFactory.Text(Root, "splash.tagline", TextSize.Small, ThemeRole.MutedText);
            UIFactory.Anchor(tag.rectTransform, new Vector2(0.5f, 0.2f), new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(900, 60));
        }

        public override void OnShow(object arg) => _t = 0f;

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(_t / 0.9f);
            _bar.rectTransform.sizeDelta = new Vector2(520f * UITween.EaseOutCubic(p), 0);
            // Logo fades and settles in; with reduced motion it simply appears.
            float a = UIContext.ReducedMotion ? 1f : UITween.EaseOutCubic(Mathf.Clamp01(_t / 0.35f));
            var c = _logo.color;
            if (!Mathf.Approximately(c.a, a))
            {
                c.a = a;
                _logo.color = c;
                _logo.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, a);
            }
        }

        public override bool OnBack() => true;
    }

    public sealed class HomeScreen : UIScreen
    {
        public override string BackgroundName => "home";
        public override bool AllowsMenuBanner => true;
        private TextMeshProUGUI _continueSub;
        private RectTransform _body, _bottomRow;
        private float _bannerSlotUnits = -1f;
        private const float BottomRowHeight = 130f, BottomRowMargin = 36f, BodyGap = 14f;
        private string _journeySub = string.Empty, _dailySub = string.Empty, _pictureSub = string.Empty;

        protected override void Build()
        {
            var top = UIFactory.Rect(Root, "Top");
            top.anchorMin = new Vector2(0, 1);
            top.anchorMax = new Vector2(1, 1);
            top.pivot = new Vector2(0.5f, 1);
            top.sizeDelta = new Vector2(0, 140);
            UIFactory.Horizontal(top, 16, new RectOffset(36, 36, 24, 10), TextAnchor.MiddleLeft);
            UIFactory.Spacer(top);
            CoinPill.Create(top);
            UIFactory.IconButton(top, "settings", ButtonStyle.Surface, () => Screens.Show<SettingsScreen>(), 96);

            var body = UIFactory.Rect(Root, "Body");
            _body = body;
            UIFactory.Stretch(body, 48, 48, 150, BottomRowMargin + BottomRowHeight + BodyGap);
            UIFactory.Vertical(body, 26, null, TextAnchor.UpperCenter);

            // Symbol + live wordmark instead of the pre-rendered horizontal logo: that PNG is cropped at the top and
            // its white lettering disappears on the light theme. The text follows the theme's text colour.
            var logo = UIFactory.Rect(body, "Logo");
            UIFactory.Horizontal(logo, 22, null, TextAnchor.MiddleCenter);
            UIFactory.Size(logo, -1, 200);
            var symbol = UIFactory.Art(logo, "Symbol", UIContext.Config?.GetSprite("symbol"));
            UIFactory.Size(symbol, 170, 170);
            var wordmark = UIFactory.Text(logo, "app.wordmark", TextSize.Hero, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true);
            wordmark.textWrappingMode = TextWrappingModes.NoWrap;
            wordmark.overflowMode = TextOverflowModes.Overflow;
            wordmark.characterSpacing = 4f;
            UIFactory.Spacer(body, 10, 0.5f);

            UIFactory.Button(body, "home.continue", ButtonStyle.Primary, () => GameManager.Instance.Continue(), "play", 190, TextSize.Title);
            _continueSub = UIFactory.Text(body, null, TextSize.Small, ThemeRole.MutedText);
            UIFactory.Size(_continueSub, -1, 50);

            UIFactory.Spacer(body, 6, 0.2f);
            ScreenKit.RowButton(body, "play", "home.journey", () => _journeySub, () => Screens.Show<ChapterMapScreen>(), ThemeRole.Primary);
            ScreenKit.RowButton(body, "calendar", "home.daily", () => _dailySub, () => Screens.Show<DailyCalendarScreen>(), ThemeRole.Reward);
            ScreenKit.RowButton(body, "gallery", "home.pictures", () => _pictureSub, () => Screens.Show<PictureCategoriesScreen>(), ThemeRole.Secondary);

            // Bottom row docked to the bottom edge; the menu banner (when shown) sits in a slot just above it.
            var bottom = UIFactory.Rect(Root, "BottomRow");
            _bottomRow = bottom;
            bottom.anchorMin = new Vector2(0f, 0f);
            bottom.anchorMax = new Vector2(1f, 0f);
            bottom.pivot = new Vector2(0.5f, 0f);
            bottom.offsetMin = new Vector2(48f, BottomRowMargin);
            bottom.offsetMax = new Vector2(-48f, BottomRowMargin + BottomRowHeight);
            UIFactory.Horizontal(bottom, 20, null, TextAnchor.MiddleCenter, true);
            UIFactory.Button(bottom, "home.themes", ButtonStyle.Surface, () => Screens.Show<ShopScreen>(), "shop", 120, TextSize.Small);
            UIFactory.Button(bottom, "home.stats", ButtonStyle.Surface, () => Screens.Show<StatisticsScreen>(), "statistics", 120, TextSize.Small);
            UIFactory.Button(bottom, "home.howto", ButtonStyle.Surface, () => Screens.Show<HowToPlayScreen>(), "info", 120, TextSize.Small);
        }

        public override void OnShow(object arg) => Refresh();

        public override bool HostsBanner => true;
        private static readonly Vector3[] Corners = new Vector3[4];

        /// <summary>Opens (or closes) the space between the menu and the bottom row for the banner.</summary>
        public override void SetBannerSlot(float canvasUnits)
        {
            if (_body == null || Mathf.Abs(canvasUnits - _bannerSlotUnits) < 0.5f) return;
            _bannerSlotUnits = canvasUnits;
            _body.offsetMin = new Vector2(_body.offsetMin.x, BottomRowMargin + BottomRowHeight + BodyGap + canvasUnits);
        }

        /// <summary>Top edge of the bottom row in screen pixels (from the bottom): where the banner's bottom goes.</summary>
        public override float BannerAnchorPixels()
        {
            if (_bottomRow == null) return 0f;
            var corners = Corners;
            _bottomRow.GetWorldCorners(corners);
            var canvas = Screens.Canvas;
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            float gap = 8f * (canvas != null ? canvas.scaleFactor : 1f);
            return RectTransformUtility.WorldToScreenPoint(cam, corners[1]).y + gap;
        }

        public override void Refresh()
        {
            var s = Services;
            if (s == null || _continueSub == null) return;
            var loc = s.Localization;
            if (GameManager.Instance.HasResumableBoard(out var key))
                _continueSub.text = loc.Get("home.continue_resume");
            else
            {
                int lvl = s.Campaign.ContinueLevel;
                _continueSub.text = loc.Format("home.continue_level", lvl, ChapterName(lvl));
            }
            _journeySub = loc.Format("home.journey_sub", s.Campaign.CompletedCount, CampaignPlan.TotalLevels, s.Campaign.TotalStars);
            _dailySub = s.Daily.IsCompleted(s.Daily.TodayKey) ? loc.Get("home.daily_done") : loc.Get("home.daily_ready");
            _pictureSub = loc.Format("home.pictures_sub", s.Save.Data.pictures.unlocked.Count, PictureCatalogDefaults.Campaign.Length);
            LocalizedText.RefreshAll();
        }

        public static string ChapterName(int level)
        {
            var slot = CampaignPlan.GetSlot(level);
            return slot.ChapterIndex < 0 ? UIContext.T("chapter.intro") : UIContext.T("chapter.name." + slot.ChapterIndex);
        }

        // No OnBack override: Back on Home is unhandled here, so ScreenManager sends the app to the background
        // (moveTaskToBack) instead of quitting it, and the next launch resumes warm.
    }
}
