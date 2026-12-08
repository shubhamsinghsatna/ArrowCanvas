using System;
using System.Collections.Generic;
using System.IO;
using ArrowCanvas.Core;
using ArrowCanvas.Services;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowCanvas.UI.Screens
{
    public static class SettingsWidgets
    {
        public static Slider Slider(Transform parent, string key, float value, Action<float> onChanged)
        {
            var card = ScreenKit.Card(parent, 160);
            var col = ScreenKit.CardContent(card, 8, 26);
            ScreenKit.Label(col, key, TextSize.Small, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 46);
            var root = UIFactory.Rect(col, "Slider");
            UIFactory.Size(root, -1, 60);
            var slider = root.gameObject.AddComponent<Slider>();
            var bg = UIFactory.Image(root, "Track", UIFactory.RoundedSmall, ThemeRole.Background, 0.9f, true);
            UIFactory.Stretch(bg.rectTransform, 0, 0, 20, 20);
            var fillArea = UIFactory.Rect(root, "FillArea");
            UIFactory.Stretch(fillArea, 0, 0, 20, 20);
            var fill = UIFactory.Image(fillArea, "Fill", UIFactory.RoundedSmall, ThemeRole.Primary);
            UIFactory.Stretch(fill.rectTransform);
            var handleArea = UIFactory.Rect(root, "HandleArea");
            UIFactory.Stretch(handleArea, 24, 24, 0, 0);
            var handle = UIFactory.Image(handleArea, "Handle", UIFactory.Circle, ThemeRole.Text, 1f, true);
            handle.rectTransform.sizeDelta = new Vector2(56, 0);
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;
            slider.onValueChanged.AddListener(v => onChanged(v));
            return slider;
        }

        /// <summary>Row with a label and an On/Off pill (text + knob position, never colour alone).</summary>
        public static void Toggle(Transform parent, string key, string descriptionKey, Func<bool> get, Action<bool> set)
        {
            var card = ScreenKit.Card(parent, descriptionKey != null ? 170 : 130);
            var row = ScreenKit.CardContent(card, 20, 26, false, TextAnchor.MiddleLeft);
            var col = UIFactory.Rect(row, "Col");
            UIFactory.Vertical(col, 4, null, TextAnchor.MiddleLeft);
            UIFactory.Size(col, -1, descriptionKey != null ? 120 : 80, 1);
            ScreenKit.Label(col, key, TextSize.Small, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 46);
            if (descriptionKey != null) ScreenKit.Label(col, descriptionKey, TextSize.Caption, ThemeRole.MutedText, TextAlignmentOptions.MidlineLeft, false, 60);
            Button pill = null;
            pill = UIFactory.Button(row, null, ButtonStyle.Surface, () =>
            {
                set(!get());
                Restyle(pill, get());
                LocalizedText.RefreshAll();
            }, null, 84, TextSize.Small, () => UIContext.T(get() ? "settings.on" : "settings.off"));
            UIFactory.Size(pill, 190, 84);
            Restyle(pill, get());
        }

        private static void Restyle(Button pill, bool on)
        {
            var themed = pill.GetComponent<Themed>();
            themed.Role = on ? ThemeRole.Positive : ThemeRole.SurfaceRaised;
            themed.Apply();
            var label = pill.GetComponentInChildren<TextMeshProUGUI>();
            var lt = label != null ? label.GetComponent<Themed>() : null;
            if (lt != null) { lt.Role = on ? ThemeRole.OnPrimary : ThemeRole.Text; lt.Apply(); }
        }
    }

    public sealed class SettingsScreen : UIScreen
    {
        public override bool AllowsMenuBanner => false;
        private RectTransform _list;

        protected override void Build()
        {
            var body = ScreenKit.Layout(this, "settings.title");
            _list = UIFactory.ScrollList(body, "Settings", 18, new RectOffset(40, 40, 10, 80));
            UIFactory.Stretch((RectTransform)_list.parent.parent);
            Populate();
        }

        public override void Refresh()
        {
            if (_list == null) return;
            UIFactory.Clear(_list);
            Populate();
        }

        private void Populate()
        {
            var s = Services;
            var st = s.Save.Data.settings;
            void Changed()
            {
                s.Audio.ApplySettings();
                s.Save.MarkDirty();
                s.Events.Publish(new SettingsChangedEvent());
            }

            ScreenKit.Label(_list, "settings.audio", TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 80);
            SettingsWidgets.Slider(_list, "settings.music", st.musicVolume, v => { st.musicVolume = v; Changed(); });
            SettingsWidgets.Slider(_list, "settings.sfx", st.sfxVolume, v => { st.sfxVolume = v; Changed(); });
            SettingsWidgets.Slider(_list, "settings.ui", st.uiVolume, v => { st.uiVolume = v; Changed(); });
            SettingsWidgets.Toggle(_list, "settings.mute_music", null, () => st.musicMuted, v => { st.musicMuted = v; Changed(); });
            SettingsWidgets.Toggle(_list, "settings.mute_sfx", null, () => st.sfxMuted, v => { st.sfxMuted = v; Changed(); });
            SettingsWidgets.Toggle(_list, "settings.haptics", null, () => st.hapticsEnabled, v => { st.hapticsEnabled = v; Changed(); });

            ScreenKit.Label(_list, "settings.accessibility", TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 80);
            SettingsWidgets.Toggle(_list, "settings.reduced_motion", "settings.reduced_motion_desc", () => st.reducedMotion, v =>
            {
                st.reducedMotion = v;
                Changed();
                s.PushUIContext();
                GameManager.Instance.Gameplay.ApplyTheme();
            });
            SettingsWidgets.Toggle(_list, "settings.high_contrast", "settings.high_contrast_desc", () => st.highContrast, v =>
            {
                st.highContrast = v;
                Changed();
                s.Theme.Apply(s.Save.Data.themes.selected, v);
            });
            SettingsWidgets.Toggle(_list, "settings.combo", null, () => st.showCombo, v => { st.showCombo = v; Changed(); });

            ScreenKit.Label(_list, "settings.language", TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 80);
            foreach (var lang in LocalizationManager.SupportedLanguages)
            {
                var table = LocalizationManager.LoadTable(lang);
                if (table == null) continue;
                bool usable = table.fontReady;
                string code = lang;
                var btn = UIFactory.Button(_list, null, s.Localization.Language == lang ? ButtonStyle.Primary : ButtonStyle.Surface, () =>
                {
                    if (!usable) { Screens.Toast(UIContext.T("settings.language_soon")); return; }
                    st.language = code;
                    s.Save.Save();
                    s.Localization.SetLanguage(code);
                    Refresh();
                }, null, 110, TextSize.Body, () => usable ? table.displayName : table.displayName + " — " + UIContext.T("settings.coming_soon"));
                btn.interactable = true;
            }

            ScreenKit.Label(_list, "settings.more", TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 80);
            ScreenKit.RowButton(_list, "info", "settings.howto", null, () => Screens.Show<HowToPlayScreen>(), ThemeRole.Primary, 140);
            ScreenKit.RowButton(_list, "privacy", "settings.privacy", null, () => Screens.Show<PrivacyScreen>(), ThemeRole.Secondary, 140);
            var version = ScreenKit.Label(_list, null, TextSize.Caption, ThemeRole.MutedText, TextAlignmentOptions.Center, false, 60);
            version.text = $"ArrowCanvas: Tap Escape v{Application.version}";
        }

        public override void OnHide() => Services?.Save.SaveIfDirty();
    }

    public sealed class HowToPlayScreen : UIScreen
    {
        protected override void Build()
        {
            var body = ScreenKit.Layout(this, "howto.title", true, false);
            var list = UIFactory.ScrollList(body, "Steps", 20, new RectOffset(40, 40, 10, 80));
            UIFactory.Stretch((RectTransform)list.parent.parent);
            string[] icons = { "play", "close", "heart", "hint", "zoom", "gallery" };
            for (int i = 0; i < icons.Length; i++)
            {
                var card = ScreenKit.Card(list);
                var row = ScreenKit.CardContent(card, 24, 30, false, TextAnchor.MiddleLeft);
                UIFactory.Icon(row, icons[i], ThemeRole.Primary, 84);
                var col = UIFactory.Rect(row, "Col");
                UIFactory.Vertical(col, 6, null, TextAnchor.UpperLeft);
                UIFactory.Size(col, -1, -1, 1);
                ScreenKit.Label(col, $"howto.step{i + 1}.title", TextSize.Body, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 56);
                var d = UIFactory.Text(col, $"howto.step{i + 1}.body", TextSize.Small, ThemeRole.MutedText, TextAlignmentOptions.TopLeft);
                var f = d.gameObject.AddComponent<ContentSizeFitter>();
                f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var cf = card.gameObject.AddComponent<ContentSizeFitter>();
                cf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            ScreenKit.Label(list, "howto.demos", TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 80);
            for (int i = 0; i < 3; i++)
            {
                int demo = i;
                UIFactory.Button(list, $"howto.demo{i + 1}", ButtonStyle.Secondary, () => GameManager.Instance.PlayDemo(demo), "play", 120);
            }
            UIFactory.Button(list, "howto.start", ButtonStyle.Primary, () => GameManager.Instance.Continue(), "next", 140, TextSize.Heading);
        }
    }

    /// <summary>Privacy, ad preferences (UMP privacy options) and local data management (backup / reset).</summary>
    public sealed class PrivacyScreen : UIScreen
    {
        public const string PrivacyPolicyUrl = "https://shubhamsinghsatna.github.io/ArrowCanvas/privacy-policy.html";
        private RectTransform _list;

        protected override void Build()
        {
            var body = ScreenKit.Layout(this, "privacy.title", true, false);
            _list = UIFactory.ScrollList(body, "Privacy", 18, new RectOffset(40, 40, 10, 80));
            UIFactory.Stretch((RectTransform)_list.parent.parent);
        }

        public override void OnShow(object arg)
        {
            UIFactory.Clear(_list);
            var s = Services;
            var info = ScreenKit.Card(_list);
            var col = ScreenKit.CardContent(info, 10, 30);
            var t = UIFactory.Text(col, "privacy.body", TextSize.Small, ThemeRole.Text, TextAlignmentOptions.TopLeft);
            t.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            info.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScreenKit.Label(_list, "privacy.ads", TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 80);
            // US privacy choice, honoured by the ad SDK immediately and remembered on this device.
            SettingsWidgets.Toggle(_list, "privacy.do_not_sell", "privacy.do_not_sell_desc", () => s.Ads.DoNotSell, v =>
            {
                s.Ads.DoNotSell = v;
                s.ApplyAnalyticsPrivacy(); // also limits ad personalisation signals from analytics
                s.Save.Save();
            });
            // Anonymous usage statistics (Firebase Analytics); on by default, can be switched off at any time.
            SettingsWidgets.Toggle(_list, "privacy.analytics", "privacy.analytics_desc", () => s.Save.Data.settings.analyticsEnabled, v =>
            {
                s.Save.Data.settings.analyticsEnabled = v;
                s.ApplyAnalyticsPrivacy();
                s.Save.Save();
            });
            // The consent-form button only appears where a consent form applies (e.g. EEA/UK with a CMP installed).
            var consent = s.Ads.Consent;
            if (consent.PrivacyOptionsRequired)
            {
                UIFactory.Button(_list, "privacy.ad_options", ButtonStyle.Secondary, () =>
                    consent.ShowPrivacyOptions(_ => Screens.Toast(UIContext.T("privacy.updated"))), "privacy", 120);
                ScreenKit.Paragraph(_list, "privacy.ad_options_desc", TextSize.Caption, ThemeRole.MutedText, TextAlignmentOptions.MidlineLeft);
            }
            UIFactory.Button(_list, "privacy.policy", ButtonStyle.Surface, () => Application.OpenURL(PrivacyPolicyUrl), "info", 110);

            ScreenKit.Label(_list, "privacy.data", TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, 80);
            UIFactory.Button(_list, "privacy.export", ButtonStyle.Surface, Export, "share", 110);
            UIFactory.Button(_list, "privacy.import", ButtonStyle.Surface, Import, "restart", 110);
            UIFactory.Button(_list, "privacy.reset", ButtonStyle.Danger, ConfirmReset, "close", 110);
        }

        private void Export()
        {
            var s = Services;
            string json = s.Save.ExportJson();
            string path = Path.Combine(Application.persistentDataPath, $"arrowcanvas_backup_{DateTime.Now:yyyyMMdd_HHmmss}.json");
            try { File.WriteAllText(path, json); }
            catch (Exception e) { Debug.LogWarning("[Backup] " + e.Message); }
            GUIUtility.systemCopyBuffer = json;
            Screens.Toast(UIContext.T("privacy.exported"), 3f);
        }

        private void Import()
        {
            var s = Services;
            string json = GUIUtility.systemCopyBuffer;
            DialogOverlay.Open(Screens, "privacy.import_title", UIContext.T("privacy.import_body"), new List<DialogButton>
            {
                new DialogButton("privacy.import_confirm", ButtonStyle.Danger, "restart", () =>
                {
                    if (s.Save.ImportJson(json, out var error))
                    {
                        Screens.Toast(UIContext.T("privacy.imported"));
                        GameManager.Instance.GoHome();
                    }
                    else Screens.Toast(UIContext.T(error == "newer" ? "privacy.import_newer" : "privacy.import_invalid"), 3f);
                }),
                new DialogButton("common.cancel", ButtonStyle.Ghost, null, null)
            });
        }

        private void ConfirmReset()
        {
            DialogOverlay.Open(Screens, "privacy.reset_title", UIContext.T("privacy.reset_body"), new List<DialogButton>
            {
                new DialogButton("privacy.reset_confirm", ButtonStyle.Danger, "close", () =>
                    DialogOverlay.Open(Screens, "privacy.reset_title2", UIContext.T("privacy.reset_body2"), new List<DialogButton>
                    {
                        new DialogButton("privacy.reset_final", ButtonStyle.Danger, "close", () =>
                        {
                            Services.Save.ResetProgress();
                            Screens.Toast(UIContext.T("privacy.reset_done"));
                            GameManager.Instance.GoHome();
                        }),
                        new DialogButton("common.cancel", ButtonStyle.Ghost, null, null)
                    })),
                new DialogButton("common.cancel", ButtonStyle.Ghost, null, null)
            });
        }
    }
}
