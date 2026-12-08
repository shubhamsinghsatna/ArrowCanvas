using System.Collections.Generic;
using ArrowCanvas.Ads;
using ArrowCanvas.Core;
using ArrowCanvas.Economy;
using ArrowCanvas.Gameplay;
using ArrowCanvas.Modes;
using ArrowCanvas.Puzzle;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowCanvas.UI.Screens
{
    /// <summary>Gameplay HUD: top status bar, bottom action bar, combo and tutorial cards. The board is world-space.</summary>
    public sealed class GameplayScreen : UIScreen, IGameplayHud
    {
        private const float TopBarHeight = 190f;
        private const float BottomBarHeight = 210f;

        public override bool ShowsWorld => true;

        private TextMeshProUGUI _title, _tier, _remaining, _hintBadge, _combo, _tutorialText;
        private Image _tierBadge;
        private RectTransform _hearts;
        private readonly List<Image> _heartImages = new List<Image>();
        private Button _hintButton, _restartButton, _zoomButton;
        private GameObject _tutorialCard;
        private float _comboTimer;
        private PlayRequest _request;

        private GameplayController Gameplay => GameManager.Instance.Gameplay;

        protected override void Build()
        {
            // Top bar
            var top = UIFactory.Rect(Root, "TopBar");
            top.anchorMin = new Vector2(0, 1);
            top.anchorMax = new Vector2(1, 1);
            top.pivot = new Vector2(0.5f, 1);
            top.sizeDelta = new Vector2(0, TopBarHeight);
            UIFactory.Horizontal(top, 20, new RectOffset(32, 32, 24, 16), TextAnchor.MiddleLeft);
            UIFactory.IconButton(top, "pause", ButtonStyle.Surface, () => GameManager.Instance.Pause(), 110);
            var center = UIFactory.Rect(top, "Center");
            UIFactory.Vertical(center, 4, null, TextAnchor.MiddleCenter);
            UIFactory.Size(center, 0, 140, 1); // takes only the leftover width so the hearts never overflow
            _title = ScreenKit.Label(center, null, TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.Center, true, 64);
            _tierBadge = UIFactory.Image(center, "TierBadge", UIFactory.RoundedSmall, ThemeRole.Primary, 0.9f);
            UIFactory.Size(_tierBadge, -1, 46);
            var badgeFit = _tierBadge.gameObject.AddComponent<LayoutElement>();
            _tier = UIFactory.Text(_tierBadge.transform, null, TextSize.Caption, ThemeRole.OnPrimary, TextAlignmentOptions.Center, true);
            UIFactory.Stretch(_tier.rectTransform, 12, 12, 0, 0);
            var centerFitter = center.GetComponent<VerticalLayoutGroup>();
            centerFitter.childForceExpandWidth = false;
            centerFitter.childControlWidth = false;
            _title.rectTransform.sizeDelta = new Vector2(560, 64);
            _tierBadge.rectTransform.sizeDelta = new Vector2(250, 46);
            _hearts = UIFactory.Rect(top, "Hearts");
            UIFactory.Horizontal(_hearts, 6, null, TextAnchor.MiddleRight);
            UIFactory.Size(_hearts, 230, 100);

            // Combo label
            _combo = UIFactory.Text(Root, null, TextSize.Heading, ThemeRole.Reward, TextAlignmentOptions.Center, true);
            UIFactory.Anchor(_combo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -TopBarHeight - 10), new Vector2(700, 70));
            _combo.gameObject.SetActive(false);

            // Bottom bar
            var bottom = UIFactory.Panel(Root, "BottomBar", ThemeRole.Surface, 0.94f);
            var brt = bottom.rectTransform;
            brt.anchorMin = new Vector2(0, 0);
            brt.anchorMax = new Vector2(1, 0);
            brt.pivot = new Vector2(0.5f, 0);
            brt.sizeDelta = new Vector2(-40, BottomBarHeight - 20);
            brt.anchoredPosition = new Vector2(0, 16);
            UIFactory.Horizontal(brt, 18, new RectOffset(26, 26, 22, 22), TextAnchor.MiddleCenter);

            _hintButton = UIFactory.IconButton(brt, "hint", ButtonStyle.Reward, OnHintClicked, 140);
            _hintBadge = UIFactory.Text(_hintButton.transform, null, TextSize.Caption, ThemeRole.Text, TextAlignmentOptions.Center, true);
            var badgeBg = UIFactory.Image(_hintButton.transform, "BadgeBg", UIFactory.RoundedSmall, ThemeRole.Background, 0.95f);
            UIFactory.Anchor(badgeBg.rectTransform, new Vector2(1, 1), new Vector2(0.75f, 0.75f), Vector2.zero, new Vector2(92, 46));
            _hintBadge.transform.SetParent(badgeBg.transform, false);
            UIFactory.Stretch(_hintBadge.rectTransform);
            var badgeIgnore = badgeBg.gameObject.AddComponent<LayoutElement>();
            badgeIgnore.ignoreLayout = true;

            var mid = UIFactory.Rect(brt, "Remaining");
            UIFactory.Vertical(mid, 0, null, TextAnchor.MiddleCenter);
            UIFactory.Size(mid, -1, 150, 1);
            var midRow = UIFactory.Rect(mid, "Row");
            UIFactory.Horizontal(midRow, 10, null, TextAnchor.MiddleCenter);
            UIFactory.Icon(midRow, "arrow_count", ThemeRole.Primary, 54);
            _remaining = UIFactory.Text(midRow, null, TextSize.Title, ThemeRole.Text, TextAlignmentOptions.Center, true);
            UIFactory.Size(_remaining, 170, 80);
            ScreenKit.Label(mid, "hud.arrows_left", TextSize.Caption, ThemeRole.MutedText, TextAlignmentOptions.Center);

            _zoomButton = UIFactory.IconButton(brt, "zoom_reset", ButtonStyle.Surface, () => Gameplay.ResetZoom(), 124);
            _restartButton = UIFactory.IconButton(brt, "restart", ButtonStyle.Surface, OnRestartClicked, 124);

            // Tutorial card
            var tut = UIFactory.Panel(Root, "Tutorial", ThemeRole.SurfaceRaised, 0.97f);
            var trt = tut.rectTransform;
            trt.anchorMin = new Vector2(0, 0);
            trt.anchorMax = new Vector2(1, 0);
            trt.pivot = new Vector2(0.5f, 0);
            trt.sizeDelta = new Vector2(-80, 190);
            trt.anchoredPosition = new Vector2(0, BottomBarHeight + 24);
            UIFactory.Horizontal(trt, 20, new RectOffset(30, 20, 20, 20), TextAnchor.MiddleLeft);
            UIFactory.Icon(trt, "info", ThemeRole.Primary, 64);
            _tutorialText = UIFactory.Text(trt, null, TextSize.Small, ThemeRole.Text, TextAlignmentOptions.MidlineLeft);
            UIFactory.Size(_tutorialText, -1, 150, 1);
            UIFactory.IconButton(trt, "close", ButtonStyle.Ghost, HideTutorial, 84);
            _tutorialCard = tut.gameObject;
            _tutorialCard.SetActive(false);
        }

        public override void OnShow(object arg)
        {
            if (Services.State.State == GameState.Paused) Screens.ShowOverlay<PauseOverlay>();
            if (Gameplay != null && Gameplay.IsActive) Gameplay.RefitCamera();
        }

        public override bool OnBack()
        {
            GameManager.Instance.Pause();
            return true;
        }

        // ------------------------------------------------------------------ IGameplayHud

        public float TopInsetPixels
        {
            get
            {
                EnsureBuilt();
                float scale = Screens.Canvas.scaleFactor;
                return TopBarHeight * scale + (Screen.height - Screen.safeArea.yMax) + 50f * scale;
            }
        }

        public float BottomInsetPixels
        {
            get
            {
                EnsureBuilt();
                float scale = Screens.Canvas.scaleFactor;
                return BottomBarHeight * scale + Screen.safeArea.yMin + 30f * scale;
            }
        }

        public void Setup(PlayRequest request, PuzzleSession session)
        {
            EnsureBuilt();
            _request = request;
            var loc = Services.Localization;
            var level = request.Level;
            switch (request.Mode)
            {
                case LevelMode.Campaign: _title.text = loc.Format("hud.level", request.LevelNumber); break;
                case LevelMode.Daily: _title.text = loc.Format("hud.daily", request.DateKey); break;
                default: _title.text = loc.Format("hud.demo", request.Key.Substring(request.Key.IndexOf(':') + 1) is var n && int.TryParse(n, out int d) ? d + 1 : 1); break;
            }
            var tier = level.Tier;
            bool tutorial = request.Mode == LevelMode.Campaign && request.LevelNumber <= Content.CampaignPlan.TutorialLevels;
            _tier.text = loc.Get(tutorial ? "tier.intro" : LevelSelectScreen.TierKey(tier)) +
                         (level.IsPicture ? "  •  " + loc.Get("hud.picture") : string.Empty);
            Themed.Attach(_tierBadge, LevelSelectScreen.TierRole(tier), 0.9f);
            _combo.gameObject.SetActive(false);
            RebuildHearts(session);
        }

        private void RebuildHearts(PuzzleSession session)
        {
            UIFactory.Clear(_hearts);
            _heartImages.Clear();
            for (int i = 0; i < session.TotalChances; i++)
                _heartImages.Add(UIFactory.Icon(_hearts, "heart", ThemeRole.Error, 64));
        }

        public void UpdateStatus(PuzzleSession session, bool animating)
        {
            if (_remaining == null || session == null) return;
            _remaining.text = session.Board.RemainingCount.ToString();
            if (_heartImages.Count != session.TotalChances) RebuildHearts(session);
            for (int i = 0; i < _heartImages.Count; i++)
            {
                bool alive = i < session.ChancesRemaining;
                var themed = _heartImages[i].GetComponent<Themed>();
                themed.Role = alive ? ThemeRole.Error : ThemeRole.MutedText;
                themed.Alpha = alive ? 1f : 0.3f;
                themed.Apply();
                _heartImages[i].transform.localScale = Vector3.one * (alive ? 1f : 0.8f); // shape change, not colour only
            }
            bool playing = session.State == SessionState.Playing;
            _hintButton.interactable = playing && !animating;
            _restartButton.interactable = !animating || !playing;
            RefreshHintBadge();
        }

        public void OnMistake(PuzzleSession session)
        {
            int lost = session.ChancesRemaining;
            if (lost >= 0 && lost < _heartImages.Count)
            {
                var heart = _heartImages[lost].gameObject;
                UITween.Run(heart, 0.45f, t => heart.transform.localScale = Vector3.one * (1f + 0.4f * Mathf.Sin(t * Mathf.PI) - 0.2f * t));
            }
            // At zero the "out of chances" dialog follows immediately, so a toast would only flash behind it.
            if (session.ChancesRemaining == 1) Screens.Toast(Services.Localization.Get("hud.blocked_last"), 1.6f);
            else if (session.ChancesRemaining > 1) Screens.Toast(Services.Localization.Format("hud.blocked", session.ChancesRemaining), 1.2f);
        }

        public void ShowCombo(int combo)
        {
            _combo.text = Services.Localization.Format("hud.combo", combo);
            _combo.gameObject.SetActive(true);
            _comboTimer = 1.1f;
            var go = _combo.gameObject;
            UITween.Run(go, 0.3f, t => go.transform.localScale = Vector3.one * UITween.EaseOutBack(t));
        }

        public void ShowTutorial(string key)
        {
            EnsureBuilt();
            _tutorialText.text = Services.Localization.Get(key);
            _tutorialCard.SetActive(true);
        }

        public void HideTutorial()
        {
            if (_tutorialCard != null) _tutorialCard.SetActive(false);
        }

        /// <summary>"AD" while a rewarded ad is ready (every hint is an ad); otherwise saved hints "×n" or the coin price.</summary>
        private void RefreshHintBadge()
        {
            if (_hintBadge == null || Services == null) return;
            var currency = Services.Currency;
            string text = Services.Ads.Rewards.IsAvailable ? Services.Localization.Get("hint.badge_ad")
                : currency.FreeHints > 0 ? "×" + currency.FreeHints
                : EconomyRules.HintCost.ToString();
            if (_hintBadge.text != text) _hintBadge.text = text;
        }

        private void Update()
        {
            RefreshHintBadge(); // ad availability changes in the background
            if (_comboTimer > 0f)
            {
                _comboTimer -= Time.unscaledDeltaTime;
                if (_comboTimer <= 0f) _combo.gameObject.SetActive(false);
            }
            if (Gameplay != null && Gameplay.Session != null && _hintButton != null)
                _hintButton.interactable = Gameplay.CanUseHintNow;
        }

        // ------------------------------------------------------------------ actions

        /// <summary>
        /// Every hint is paid by a rewarded ad. Tapping plays the ad straight away; the hint appears once the SDK
        /// confirms the reward. Only when no ad is available can the player fall back to a saved hint or coins.
        /// </summary>
        private void OnHintClicked()
        {
            var loc = Services.Localization;
            switch (Gameplay.CheckHint())
            {
                case HintResult.NoMoveAvailable:
                    Screens.Toast(loc.Get("hint.none"));
                    return;
                case HintResult.AlreadyShown:
                    Screens.Toast(loc.Get("hint.already"), 1.6f);
                    return;
                case HintResult.Busy:
                    return;
            }
            var ads = Services.Ads;
            if (ads.Rewards.IsAvailable)
            {
                ads.Rewards.Request(AdPlacement.RewardedHint, Gameplay.RewardContext("hint" + Gameplay.Session.HintsUsed),
                    () =>
                    {
                        if (Gameplay.RequestHint(true) == HintResult.Shown) Services.Analytics.HintUsed("ad", Gameplay.Request?.LevelNumber ?? 0);
                        UpdateStatus(Gameplay.Session, Gameplay.IsAnimating);
                    },
                    o =>
                    {
                        if (o == RewardedOutcome.DismissedEarly) Screens.Toast(loc.Get("ads.dismissed"));
                        else OfferHintFallback(); // the ad failed to show: same fallback as "no ad available"
                    });
                return;
            }
            ads.Service.LoadRewarded();
            OfferHintFallback();
        }

        /// <summary>No rewarded ad available: offer a saved hint, coins or the shop. Nothing is charged until chosen.</summary>
        private void OfferHintFallback()
        {
            var loc = Services.Localization;
            var currency = Services.Currency;
            var buttons = new List<DialogButton>();
            if (currency.FreeHints > 0)
                buttons.Add(new DialogButton("hint.use_saved", ButtonStyle.Primary, "hint", () =>
                {
                    if (Gameplay.RequestHint() == HintResult.Shown) Services.Analytics.HintUsed("saved", Gameplay.Request?.LevelNumber ?? 0);
                    UpdateStatus(Gameplay.Session, Gameplay.IsAnimating);
                }));
            if (currency.Coins >= EconomyRules.HintCost)
                buttons.Add(new DialogButton("hint.use_coins", ButtonStyle.Secondary, "coin", () =>
                {
                    if (Gameplay.RequestHint(false, true) == HintResult.Shown) Services.Analytics.HintUsed("coins", Gameplay.Request?.LevelNumber ?? 0);
                    UpdateStatus(Gameplay.Session, Gameplay.IsAnimating);
                }));
            if (currency.FreeHints <= 0 && currency.Coins < EconomyRules.HintCost)
                buttons.Add(new DialogButton("hint.open_shop", ButtonStyle.Secondary, "shop", () => Screens.Show<ShopScreen>()));
            buttons.Add(new DialogButton("common.cancel", ButtonStyle.Ghost, null, null));
            DialogOverlay.Open(Screens, "hint.no_ad_title",
                loc.Format("hint.no_ad_body", currency.FreeHints, EconomyRules.HintCost, currency.Coins), buttons);
        }

        private void OnRestartClicked()
        {
            var session = Gameplay.Session;
            if (session == null) return;
            if (session.Board.RemainingCount == session.Board.ArrowCount && session.Mistakes == 0)
            {
                Gameplay.Restart();
                return;
            }
            DialogOverlay.Open(Screens, "restart.title", Services.Localization.Get("restart.body"), new List<DialogButton>
            {
                new DialogButton("restart.confirm", ButtonStyle.Primary, "restart", () => Gameplay.Restart()),
                new DialogButton("common.cancel", ButtonStyle.Ghost, null, null)
            });
        }
    }
}
