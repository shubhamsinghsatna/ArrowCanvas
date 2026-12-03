using System;
using ArrowCanvas.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ArrowCanvas.UI.Screens
{
    /// <summary>Live coin balance pill that updates through the event bus.</summary>
    public sealed class CoinPill : MonoBehaviour
    {
        private TextMeshProUGUI _text;
        private EventBus _events;
        private int _shown;

        public static CoinPill Create(Transform parent)
        {
            var bg = UIFactory.Panel(parent, "CoinPill", ThemeRole.SurfaceRaised, 0.9f);
            UIFactory.Size(bg, 250, 92);
            var row = UIFactory.Rect(bg.transform, "Row");
            UIFactory.Stretch(row, 18, 22, 0, 0);
            UIFactory.Horizontal(row, 10, null, TextAnchor.MiddleCenter);
            UIFactory.Icon(row, "coin", ThemeRole.Reward, 52);
            var pill = bg.gameObject.AddComponent<CoinPill>();
            pill._text = UIFactory.Text(row, null, TextSize.Body, ThemeRole.Text, TextAlignmentOptions.MidlineRight, true);
            UIFactory.Size(pill._text, 150, 80);
            return pill;
        }

        private void OnEnable()
        {
            var s = GameServices.Current;
            if (s == null) return;
            _events = s.Events;
            _events.Subscribe<CoinsChangedEvent>(OnCoins);
            _shown = s.Currency.Coins;
            _text.text = _shown.ToString("N0");
        }

        private void OnDisable() => _events?.Unsubscribe<CoinsChangedEvent>(OnCoins);

        private void OnCoins(CoinsChangedEvent e)
        {
            int from = _shown;
            _shown = e.Coins;
            if (!isActiveAndEnabled) return;
            UITween.Run(gameObject, 0.6f, t => _text.text = Mathf.RoundToInt(Mathf.Lerp(from, e.Coins, t)).ToString("N0"));
            if (e.Delta > 0)
                UITween.Run(_text.gameObject, 0.35f, t => _text.transform.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(t * Mathf.PI)));
        }
    }

    public static class ScreenKit
    {
        public const float HeaderHeight = 150f;

        /// <summary>Standard screen layout: header bar + body that fills the rest. Returns the body.</summary>
        public static RectTransform Layout(UIScreen screen, string titleKey, bool back = true, bool coins = true, Func<string> titleFormatter = null)
        {
            var header = UIFactory.Rect(screen.Root, "Header");
            header.anchorMin = new Vector2(0, 1);
            header.anchorMax = new Vector2(1, 1);
            header.pivot = new Vector2(0.5f, 1);
            header.sizeDelta = new Vector2(0, HeaderHeight);
            header.anchoredPosition = Vector2.zero;
            UIFactory.Horizontal(header, 18, new RectOffset(36, 36, 20, 20), TextAnchor.MiddleLeft);
            if (back) UIFactory.IconButton(header, "back", ButtonStyle.Surface, () => screen.Screens.Back(), 104);
            var title = UIFactory.Text(header, titleKey, TextSize.Heading, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, titleFormatter);
            UIFactory.Size(title, -1, 110, 1);
            if (coins) CoinPill.Create(header);

            var body = UIFactory.Rect(screen.Root, "Body");
            UIFactory.Stretch(body, 0, 0, HeaderHeight, 0);
            return body;
        }

        public static Image Card(Transform parent, float height = -1, ThemeRole role = ThemeRole.Surface, float alpha = 0.92f)
        {
            var card = UIFactory.Panel(parent, "Card", role, alpha);
            if (height > 0) UIFactory.Size(card, -1, height);
            return card;
        }

        public static RectTransform CardContent(Image card, float spacing = 14, int pad = 32, bool vertical = true, TextAnchor align = TextAnchor.UpperLeft)
        {
            var rt = card.rectTransform;
            if (vertical) UIFactory.Vertical(rt, spacing, new RectOffset(pad, pad, pad, pad), align);
            else UIFactory.Horizontal(rt, spacing, new RectOffset(pad, pad, pad, pad), align);
            return rt;
        }

        /// <summary>A tappable card row: icon, title, subtitle and an optional trailing label.</summary>
        public static Button RowButton(Transform parent, string icon, string titleKey, Func<string> subtitle, UnityAction onClick,
            ThemeRole accent = ThemeRole.Primary, float height = 170f, Func<string> trailing = null, Func<string> titleFormatter = null)
        {
            var card = UIFactory.Panel(parent, "Row_" + titleKey, ThemeRole.Surface, 0.92f);
            UIFactory.Size(card, -1, height);
            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = card;
            if (onClick != null) btn.onClick.AddListener(onClick);
            card.gameObject.AddComponent<ButtonFeedback>();
            var row = UIFactory.Rect(card.transform, "Row");
            UIFactory.Stretch(row, 30, 30, 0, 0);
            UIFactory.Horizontal(row, 26, null, TextAnchor.MiddleLeft);
            var iconBg = UIFactory.Image(row, "IconBg", UIFactory.Circle, accent, 0.18f);
            UIFactory.Size(iconBg, 108, 108);
            var ic = UIFactory.Icon(iconBg.transform, icon, accent, 62);
            UIFactory.Anchor(ic.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(62, 62));
            var texts = UIFactory.Rect(row, "Texts");
            UIFactory.Vertical(texts, 4, null, TextAnchor.MiddleLeft);
            UIFactory.Size(texts, -1, height - 30, 1);
            var t = UIFactory.Text(texts, titleKey, TextSize.Body, ThemeRole.Text, TextAlignmentOptions.MidlineLeft, true, titleFormatter);
            UIFactory.Size(t, -1, 56);
            if (subtitle != null)
            {
                var st = UIFactory.Text(texts, null, TextSize.Caption, ThemeRole.MutedText, TextAlignmentOptions.MidlineLeft, false, subtitle);
                UIFactory.Size(st, -1, 44);
            }
            if (trailing != null)
            {
                var tr = UIFactory.Text(row, null, TextSize.Small, accent, TextAlignmentOptions.MidlineRight, true, trailing);
                UIFactory.Size(tr, 200, 60);
            }
            return btn;
        }

        public static TextMeshProUGUI Label(Transform parent, string key, float size, ThemeRole role = ThemeRole.Text,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, bool bold = false, float height = -1, Func<string> formatter = null)
        {
            var t = UIFactory.Text(parent, key, size, role, align, bold, formatter);
            UIFactory.Size(t, -1, height > 0 ? height : size * 1.5f);
            return t;
        }

        /// <summary>
        /// Wrapping text whose height follows its content (no fixed LayoutElement height), for sentences that may
        /// take two or three lines depending on language and screen width. Use inside vertical layout groups.
        /// </summary>
        public static TextMeshProUGUI Paragraph(Transform parent, string key, float size, ThemeRole role = ThemeRole.MutedText,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var t = UIFactory.Text(parent, key, size, role, align);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        /// <summary>Dimmed full-screen backdrop + centred dialog card for overlays. Returns the card content.</summary>
        public static RectTransform Dialog(UIScreen overlay, float width = 940f, bool closeOnBackdrop = false)
        {
            var backdrop = UIFactory.Image(overlay.Root, "Backdrop", null, ThemeRole.Overlay, 1f, true);
            UIFactory.Stretch(backdrop.rectTransform);
            if (closeOnBackdrop)
            {
                var b = backdrop.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => overlay.Screens.CloseOverlay(overlay));
            }
            var card = UIFactory.Panel(overlay.Root, "Dialog", ThemeRole.Surface, 1f);
            var rt = card.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, 0);
            UIFactory.Vertical(rt, 24, new RectOffset(48, 48, 52, 48), TextAnchor.UpperCenter);
            var fitter = card.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }
    }
}
