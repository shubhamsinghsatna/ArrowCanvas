using System;
using System.Collections.Generic;
using ArrowCanvas.Ads;
using ArrowCanvas.Content;
using ArrowCanvas.Core;
using ArrowCanvas.Modes;
using ArrowCanvas.Progression;
using ArrowCanvas.Puzzle;
using ArrowCanvas.Services;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowCanvas.UI.Screens
{
    public readonly struct DialogButton
    {
        public readonly string LabelKey;
        public readonly ButtonStyle Style;
        public readonly string Icon;
        public readonly Action OnClick;

        public DialogButton(string labelKey, ButtonStyle style, string icon, Action onClick)
        {
            LabelKey = labelKey;
            Style = style;
            Icon = icon;
            OnClick = onClick;
        }
    }

    /// <summary>Generic modal dialog (confirmations, purchase offers, notices).</summary>
    public sealed class DialogOverlay : UIScreen
    {
        public override bool IsOverlay => true;
        private RectTransform _content;
        private TextMeshProUGUI _title, _body;
        private RectTransform _buttons;

        private sealed class Request
        {
            public string TitleKey;
            public string Body;
            public List<DialogButton> Buttons;
        }

        public static void Open(ScreenManager screens, string titleKey, string body, List<DialogButton> buttons) =>
            screens.ShowOverlay<DialogOverlay>(new Request { TitleKey = titleKey, Body = body, Buttons = buttons });

        protected override void Build()
        {
            _content = ScreenKit.Dialog(this, 920, true);
            _title = ScreenKit.Label(_content, null, TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.Center, true, 80);
            _body = UIFactory.Text(_content, null, TextSize.Small, ThemeRole.MutedText);
            var fit = _body.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _buttons = UIFactory.Rect(_content, "Buttons");
            UIFactory.Vertical(_buttons, 18);
        }

        public override void OnShow(object arg)
        {
            if (!(arg is Request r)) return;
            _title.text = UIContext.T(r.TitleKey);
            _body.text = r.Body ?? string.Empty;
            UIFactory.Clear(_buttons);
            foreach (var b in r.Buttons)
            {
                var button = b;
                UIFactory.Button(_buttons, button.LabelKey, button.Style, () =>
                {
                    Screens.CloseOverlay(this);
                    button.OnClick?.Invoke();
                }, button.Icon, 120, TextSize.Body);
            }
        }
    }

    public sealed class PauseOverlay : UIScreen
    {
        public override bool IsOverlay => true;

        protected override void Build()
        {
            var c = ScreenKit.Dialog(this, 900);
            ScreenKit.Label(c, "pause.title", TextSize.Title, ThemeRole.Text, TextAlignmentOptions.Center, true, 90);
            UIFactory.Button(c, "pause.resume", ButtonStyle.Primary, () => GameManager.Instance.Resume(), "play", 140, TextSize.Heading);
            UIFactory.Button(c, "pause.restart", ButtonStyle.Secondary, () =>
            {
                GameManager.Instance.Resume();
                GameManager.Instance.Gameplay.Restart();
            }, "restart", 120);
            // Quick toggles are full-width rows with a name and state ("Music: On"), not bare "On" chips.
            var toggles = UIFactory.Rect(c, "Toggles");
            UIFactory.Vertical(toggles, 12);
            Toggle(toggles, "music", "pause.music", () => !Services.Save.Data.settings.musicMuted, () => { var st = Services.Save.Data.settings; st.musicMuted = !st.musicMuted; });
            Toggle(toggles, "sound", "pause.sounds", () => !Services.Save.Data.settings.sfxMuted, () => { var st = Services.Save.Data.settings; st.sfxMuted = !st.sfxMuted; });
            if (Services.Haptics.IsSupported)
                Toggle(toggles, "vibration", "pause.vibration", () => Services.Save.Data.settings.hapticsEnabled, () => { var st = Services.Save.Data.settings; st.hapticsEnabled = !st.hapticsEnabled; });
            UIFactory.Button(c, "pause.settings", ButtonStyle.Surface, () => Screens.Show<SettingsScreen>(), "settings", 110);
            UIFactory.Button(c, "pause.home", ButtonStyle.Ghost, () => GameManager.Instance.GoHome(), "home", 110);
        }

        private void Toggle(Transform parent, string icon, string nameKey, Func<bool> isOn, Action toggle)
        {
            UIFactory.Button(parent, null, ButtonStyle.Surface, () =>
            {
                toggle();
                Services.Audio.ApplySettings();
                Services.Save.Save();
                LocalizedText.RefreshAll();
            }, icon, 100, TextSize.Small, () => UIContext.F("pause.toggle", UIContext.T(nameKey), UIContext.T(isOn() ? "settings.on" : "settings.off")));
        }

        public override void OnShow(object arg) => LocalizedText.RefreshAll();

        public override bool OnBack()
        {
            GameManager.Instance.Resume();
            return true;
        }
    }

    public sealed class LevelCompleteOverlay : UIScreen
    {
        public override bool IsOverlay => true;
        private TextMeshProUGUI _title, _coins, _details, _best;
        private RectTransform _starsHost;
        private Button _next, _double;
        private LevelResult _result;
        private bool _doubled;

        protected override void Build()
        {
            var c = ScreenKit.Dialog(this, 940);
            _title = ScreenKit.Label(c, null, TextSize.Title, ThemeRole.Text, TextAlignmentOptions.Center, true, 96);
            _starsHost = UIFactory.Rect(c, "StarsHost");
            UIFactory.Horizontal(_starsHost, 0, null, TextAnchor.MiddleCenter);
            UIFactory.Size(_starsHost, -1, 140);
            var coinRow = UIFactory.Rect(c, "Coins");
            UIFactory.Horizontal(coinRow, 12, null, TextAnchor.MiddleCenter);
            UIFactory.Size(coinRow, -1, 90);
            UIFactory.Icon(coinRow, "coin", ThemeRole.Reward, 70);
            _coins = UIFactory.Text(coinRow, null, TextSize.Title, ThemeRole.Reward, TextAlignmentOptions.MidlineLeft, true);
            UIFactory.Size(_coins, 320, 90);
            _details = ScreenKit.Label(c, null, TextSize.Small, ThemeRole.MutedText, TextAlignmentOptions.Center, false, 110);
            _best = ScreenKit.Label(c, null, TextSize.Small, ThemeRole.Positive, TextAlignmentOptions.Center, true, 50);
            _double = UIFactory.Button(c, "complete.double", ButtonStyle.Reward, OnDouble, "play", 120);
            _next = UIFactory.Button(c, "complete.next", ButtonStyle.Primary, () => GameManager.Instance.NextLevel(), "next", 140, TextSize.Heading);
            var row = UIFactory.Rect(c, "Row");
            UIFactory.Horizontal(row, 18, null, TextAnchor.MiddleCenter, true);
            UIFactory.Size(row, -1, 120);
            UIFactory.Button(row, "complete.replay", ButtonStyle.Surface, () => GameManager.Instance.Replay(), "restart", 116);
            UIFactory.Button(row, "complete.home", ButtonStyle.Surface, () => GameManager.Instance.GoHomeAfterLevel(), "home", 116);
        }

        public override void OnShow(object arg)
        {
            if (arg is LevelResult r) _result = r;
            _doubled = false;
            var loc = Services.Localization;
            var reward = _result.Reward;
            _title.text = loc.Get(reward.Perfect ? "complete.perfect" : "complete.title");
            UIFactory.Clear(_starsHost);
            var stars = UIFactory.Stars(_starsHost, reward.Stars, 3, 120);
            for (int i = 0; i < stars.childCount; i++)
            {
                var star = stars.GetChild(i).gameObject;
                float delay = i * 0.12f;
                UITween.Run(star, 0.45f + delay, t =>
                {
                    float k = Mathf.Clamp01((t * (0.45f + delay) - delay) / 0.45f);
                    star.transform.localScale = Vector3.one * UITween.EaseOutBack(k);
                });
            }
            int total = reward.Total;
            UITween.Run(_coins.gameObject, 0.8f, t => _coins.text = "+" + Mathf.RoundToInt(total * t));
            if (reward.Stars > 0) ConfettiBurst.Play(Root, new Vector2(0f, 260f), CelebrationColors(), reward.Perfect ? 64 : 42);
            if (total > 0) Services.Audio.Play(Sfx.Coin);
            var parts = new List<string> { loc.Format("complete.time", loc.FormatTime(_result.TimeMs)) };
            parts.Add(reward.Perfect ? loc.Get("complete.accuracy_perfect") : loc.Format("complete.accuracy", _result.Mistakes, _result.HintsUsed));
            if (!reward.GrantsCompletion && total == 0) parts.Add(loc.Get("complete.no_repeat_reward"));
            _details.text = string.Join("\n", parts);
            _best.text = _result.NewBestTime && _result.Mode == LevelMode.Campaign && !_result.FirstCompletion ? loc.Get("complete.new_best") : string.Empty;
            _double.gameObject.SetActive(total > 0 && Services.Ads.Rewards.IsAvailable);
            bool hasNext = _result.Mode == LevelMode.Campaign && _result.LevelNumber < CampaignPlan.TotalLevels;
            var nextLabel = _next.GetComponentInChildren<LocalizedText>();
            if (nextLabel != null)
            {
                nextLabel.Key = hasNext ? "complete.next" : "complete.continue";
                nextLabel.Refresh();
            }
        }

        /// <summary>Confetti in the theme's arrow colours plus the reward gold.</summary>
        public static Color[] CelebrationColors()
        {
            var p = UIContext.Palette;
            if (p == null) return new[] { Color.white };
            return new[] { p.ArrowColor(0), p.ArrowColor(1), p.ArrowColor(2), p.ArrowColor(3), p.ArrowColor(4), p.Reward };
        }

        private void OnDouble()
        {
            if (_doubled) return;
            int amount = _result.Reward.Total;
            string ctx = $"double:{GameManager.Instance.Gameplay.Request?.Key}:{Services.Save.Data.stats.levelsCompleted}:{Services.Save.Data.saveCounter}";
            Services.Ads.Rewards.Request(AdPlacement.RewardedDoubleCoins, ctx, () =>
            {
                _doubled = true;
                Services.Rewards.GrantBonusCoins(amount);
                _coins.text = "+" + amount * 2;
                _double.gameObject.SetActive(false);
                Services.Audio.Play(Sfx.Coin);
            }, o => Screens.Toast(Services.Localization.Get(o == RewardedOutcome.DismissedEarly ? "ads.dismissed" : "ads.unavailable")));
        }

        public override bool OnBack()
        {
            GameManager.Instance.GoHomeAfterLevel();
            return true;
        }
    }

    public sealed class LevelFailedOverlay : UIScreen
    {
        public override bool IsOverlay => true;
        private Button _ad;
        private TextMeshProUGUI _adNote;

        protected override void Build()
        {
            var c = ScreenKit.Dialog(this, 920);
            var icon = UIFactory.Icon(c, "heart", ThemeRole.Error, 130);
            ScreenKit.Label(c, "failed.title", TextSize.Title, ThemeRole.Text, TextAlignmentOptions.Center, true, 90);
            ScreenKit.Paragraph(c, "failed.body", TextSize.Small);
            UIFactory.Button(c, "failed.retry", ButtonStyle.Primary, () =>
            {
                Screens.CloseOverlay(this);
                GameManager.Instance.Gameplay.Restart();
            }, "restart", 140, TextSize.Heading);
            _ad = UIFactory.Button(c, "failed.extra_chance", ButtonStyle.Reward, OnExtraChance, "play", 120);
            _adNote = ScreenKit.Label(c, "ads.optional_note", TextSize.Caption, ThemeRole.MutedText, TextAlignmentOptions.Center, false, 50);
            UIFactory.Button(c, "complete.home", ButtonStyle.Ghost, () => GameManager.Instance.GoHome(), "home", 110);
        }

        public override void OnShow(object arg)
        {
            bool available = Services.Ads.Rewards.IsAvailable;
            _ad.gameObject.SetActive(available);
            _adNote.gameObject.SetActive(available);
            if (!available) Services.Ads.Service.LoadRewarded();
        }

        private void OnExtraChance()
        {
            var gp = GameManager.Instance.Gameplay;
            Services.Ads.Rewards.Request(AdPlacement.RewardedExtraChance, gp.RewardContext("chance"), () =>
            {
                Screens.CloseOverlay(this);
                gp.GrantExtraChance();
            }, o => Screens.Toast(Services.Localization.Get(o == RewardedOutcome.DismissedEarly ? "ads.dismissed" : "ads.unavailable")));
        }

        public override bool OnBack() => true; // must choose an option; nothing is lost either way
    }

    /// <summary>Picture milestone reveal: colourful collectible artwork, name, rewards and share.</summary>
    public sealed class PictureRevealOverlay : UIScreen
    {
        public override bool IsOverlay => true;
        private Image _art, _ring;
        private TextMeshProUGUI _name, _sub;
        private LevelResult _result;

        protected override void Build()
        {
            var backdrop = UIFactory.Image(Root, "Backdrop", null, ThemeRole.Overlay, 1f, true);
            UIFactory.Stretch(backdrop.rectTransform);
            var col = UIFactory.Rect(Root, "Column");
            UIFactory.Stretch(col, 60, 60, 160, 120);
            UIFactory.Vertical(col, 26, null, TextAnchor.MiddleCenter);
            ScreenKit.Label(col, "reveal.title", TextSize.Heading, ThemeRole.Reward, TextAlignmentOptions.Center, true, 80);
            // The frame reserves room for the ring (art 640 + ring margin) so it never covers the title or the name.
            var frame = UIFactory.Rect(col, "Frame");
            UIFactory.Size(frame, 720, 720);
            _ring = UIFactory.Image(frame, "Ring", UIFactory.Ring, ThemeRole.Reward, 0.8f);
            UIFactory.Stretch(_ring.rectTransform);
            var artHost = UIFactory.Rect(frame, "ArtHost");
            UIFactory.Stretch(artHost, 40, 40, 40, 40);
            _art = UIFactory.Art(artHost, "Art", null);
            UIFactory.Stretch(_art.rectTransform);
            _name = ScreenKit.Label(col, null, TextSize.Title, ThemeRole.Text, TextAlignmentOptions.Center, true, 90);
            _sub = ScreenKit.Label(col, null, TextSize.Small, ThemeRole.MutedText, TextAlignmentOptions.Center, false, 60);
            var row = UIFactory.Rect(col, "Row");
            UIFactory.Horizontal(row, 20, null, TextAnchor.MiddleCenter, true);
            UIFactory.Size(row, -1, 130);
            UIFactory.Button(row, "reveal.share", ButtonStyle.Secondary, Share, "share", 126);
            UIFactory.Button(row, "reveal.continue", ButtonStyle.Primary, Continue, "next", 126);
        }

        public override void OnShow(object arg)
        {
            if (arg is LevelResult r) _result = r;
            var def = Services.Pictures.Catalog.Find(_result.PictureId);
            var loc = Services.Localization;
            _art.sprite = def != null ? UIContext.Config.GetSprite(PicturePuzzleManager.RevealSpriteName(def)) : null;
            _art.enabled = _art.sprite != null;
            _name.text = def != null ? loc.Get(def.nameKey) : _result.PictureId;
            _sub.text = _result.PictureNewlyUnlocked
                ? loc.Get(_result.Mode == LevelMode.Daily ? "reveal.special_unlocked" : "reveal.unlocked")
                : loc.Get("reveal.already");
            Services.Audio.Play(Sfx.PictureUnlock);
            ConfettiBurst.Play(Root, new Vector2(0f, 120f), LevelCompleteOverlay.CelebrationColors(), 70);
            var art = _art.gameObject;
            var ring = _ring.gameObject;
            UITween.Run(art, 0.7f, t => art.transform.localScale = Vector3.one * UITween.EaseOutBack(t));
            UITween.Run(ring, 1.2f, t =>
            {
                ring.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, UITween.EaseOutCubic(t));
                ring.transform.localRotation = Quaternion.Euler(0, 0, t * 40f);
            });
        }

        private void Share()
        {
            var loc = Services.Localization;
            var def = Services.Pictures.Catalog.Find(_result.PictureId);
            string name = def != null ? loc.Get(def.nameKey) : _result.PictureId;
            string text = loc.Format("share.picture", name, _result.Reward.Stars, loc.FormatTime(_result.TimeMs));
            ShareService.ShareText(loc.Get("share.subject"), text);
        }

        private void Continue()
        {
            Screens.CloseOverlay(this);
            Screens.ShowOverlay<LevelCompleteOverlay>(_result);
        }

        public override bool OnBack()
        {
            Continue();
            return true;
        }
    }
}
