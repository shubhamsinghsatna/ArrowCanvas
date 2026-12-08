using System;
using ArrowCanvas.Core;
using ArrowCanvas.Services;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ArrowCanvas.UI
{
    /// <summary>Shared UI dependencies for builder code and widgets.</summary>
    public static class UIContext
    {
        public static ThemePalette Palette;
        public static LocalizationManager Loc;
        public static AudioManager Audio;
        public static HapticManager Haptics;
        public static GameConfig Config;
        public static bool ReducedMotion;

        public static string T(string key) => Loc != null ? Loc.Get(key) : key;
        public static string F(string key, params object[] args) => Loc != null ? Loc.Format(key, args) : key;
    }

    public enum ButtonStyle
    {
        Primary,
        Secondary,
        Reward,
        Positive,
        Danger,
        Ghost,
        Surface
    }

    public static class TextSize
    {
        public const float Hero = 78f;
        public const float Title = 60f;
        public const float Heading = 46f;
        public const float Body = 38f;
        public const float Small = 31f;
        public const float Caption = 26f;
    }

    /// <summary>Code-first uGUI builder. Every visual is theme-tinted and every label is a localization key.</summary>
    public static class UIFactory
    {
        private static Sprite _rounded, _roundedSmall, _circle, _ring, _elevated;

        public static Sprite Rounded => _rounded ??= MakeRounded(96, 40, "RoundedLarge");
        public static Sprite RoundedSmall => _roundedSmall ??= MakeRounded(64, 18, "RoundedSmall");
        public static Sprite Circle => _circle ??= MakeRounded(128, 64, "Circle", false);
        public static Sprite Ring => _ring ??= MakeRing(128, 10);
        /// <summary>Rounded card with a soft drop shadow baked into an 8-unit margin (cards, pills, buttons, dialogs).</summary>
        public static Sprite Elevated => _elevated ??= MakeElevated();

        public const int ElevationMargin = 8;

        /// <summary>
        /// White rounded rectangle (radius 40) inset by <see cref="ElevationMargin"/>, over a black soft shadow shifted
        /// down. Tinting the Image colours the card while the shadow stays black (black x tint = black), so one Image
        /// draws both. 9-sliced, so it stretches to any size without distorting the corners or the shadow.
        /// </summary>
        private static Sprite MakeElevated()
        {
            const int size = 160, radius = 40, margin = ElevationMargin;
            const float blur = 9f, drop = 3.5f, shadowAlpha = 0.30f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Elevated", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float lo = margin + radius, hi = size - margin - radius;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    // Signed distance to the rounded body (negative inside).
                    float cx = Mathf.Clamp(fx, lo, hi), cy = Mathf.Clamp(fy, lo, hi);
                    float body = Vector2.Distance(new Vector2(fx, fy), new Vector2(cx, cy)) - radius;
                    float a = Mathf.Clamp01(0.5f - body);
                    // Shadow: same shape shifted down, blurred.
                    float sy = Mathf.Clamp(fy + drop, lo, hi);
                    float sd = Vector2.Distance(new Vector2(fx, fy + drop), new Vector2(cx, sy)) - radius;
                    float s = shadowAlpha * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((sd + blur * 0.35f) / blur)));
                    float outA = a + s * (1f - a);
                    float rgb = outA > 0f ? a / outA : 0f;
                    byte c = (byte)(rgb * 255f);
                    px[y * size + x] = new Color32(c, c, c, (byte)(outA * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float border = margin + radius;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
        }

        private static Sprite MakeRounded(int size, int radius, string name, bool sliced = true)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var border = sliced ? new Vector4(radius, radius, radius, radius) : Vector4.zero;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        private static Sprite MakeRing(int size, int thickness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Ring", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    float outer = Mathf.Clamp01(r - d);
                    float inner = Mathf.Clamp01(d - (r - thickness));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Min(outer, inner) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        // ------------------------------------------------------------------ primitives

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static RectTransform Anchor(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Image(Transform parent, string name, Sprite sprite, ThemeRole role, float alpha = 1f, bool raycast = false)
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.raycastTarget = raycast;
            img.preserveAspect = sprite != null && sprite.border == Vector4.zero;
            Themed.Attach(img, role, alpha);
            return img;
        }

        /// <summary>Untinted image (artwork such as reveals, logos, backgrounds).</summary>
        public static Image Art(Transform parent, string name, Sprite sprite, bool preserveAspect = true)
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = preserveAspect;
            img.raycastTarget = false;
            img.enabled = sprite != null;
            return img;
        }

        public static Image Panel(Transform parent, string name, ThemeRole role = ThemeRole.Surface, float alpha = 1f)
        {
            var img = Image(parent, name, Elevated, role, alpha, true);
            return img;
        }

        private static TMP_FontAsset _ellipsisCheckedFont;
        private static TextOverflowModes _ellipsisMode = TextOverflowModes.Ellipsis;

        /// <summary>
        /// Ellipsis when the font (or one of its fallbacks) can draw U+2026, otherwise plain truncation. Checked once
        /// per font: without this TMP logs "The character used for Ellipsis is not available..." for every label
        /// (the static LiberationSans SDF atlas has no "…" and its dynamic fallback cannot always add it).
        /// </summary>
        private static TextOverflowModes EllipsisOverflow(TMP_FontAsset font)
        {
            if (font == null) return TextOverflowModes.Truncate;
            if (font != _ellipsisCheckedFont)
            {
                _ellipsisCheckedFont = font;
                bool has = font.HasCharacter('\u2026', true, true);
                _ellipsisMode = has ? TextOverflowModes.Ellipsis : TextOverflowModes.Truncate;
                if (!has) Debug.Log($"[UI] Font '{font.name}' has no ellipsis glyph; long labels are truncated instead.");
            }
            return _ellipsisMode;
        }

        public static TextMeshProUGUI Text(Transform parent, string key, float size, ThemeRole role = ThemeRole.Text,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = false, Func<string> formatter = null)
        {
            var rt = Rect(parent, "Text_" + (key ?? "dyn"));
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (UIContext.Config != null && UIContext.Config.font != null) t.font = UIContext.Config.font;
            t.fontSize = size;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = EllipsisOverflow(t.font);
            t.raycastTarget = false;
            if (bold) t.fontStyle = FontStyles.Bold;
            Themed.Attach(t, role);
            if (key != null || formatter != null) LocalizedText.Bind(t, key, formatter);
            return t;
        }

        public static Image Icon(Transform parent, string iconName, ThemeRole role, float size)
        {
            var sprite = UIContext.Config != null ? UIContext.Config.GetSprite("icon_" + iconName) : null;
            var img = Image(parent, "Icon_" + iconName, sprite, role);
            img.preserveAspect = true;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = size;
            le.preferredHeight = le.minHeight = size;
            if (sprite == null) img.enabled = false;
            return img;
        }

        public static ThemeRole Fill(ButtonStyle style)
        {
            switch (style)
            {
                case ButtonStyle.Primary: return ThemeRole.Primary;
                case ButtonStyle.Secondary: return ThemeRole.Secondary;
                case ButtonStyle.Reward: return ThemeRole.Reward;
                case ButtonStyle.Positive: return ThemeRole.Positive;
                case ButtonStyle.Danger: return ThemeRole.Error;
                case ButtonStyle.Surface: return ThemeRole.SurfaceRaised;
                default: return ThemeRole.Surface;
            }
        }

        public static ThemeRole Ink(ButtonStyle style) =>
            style == ButtonStyle.Ghost || style == ButtonStyle.Surface ? ThemeRole.Text : ThemeRole.OnPrimary;

        public static Button Button(Transform parent, string labelKey, ButtonStyle style, UnityAction onClick,
            string icon = null, float height = 128f, float fontSize = TextSize.Body, Func<string> formatter = null)
        {
            var bg = Image(parent, "Button_" + (labelKey ?? icon), style == ButtonStyle.Ghost ? Rounded : Elevated, Fill(style), style == ButtonStyle.Ghost ? 0.55f : 1f, true);
            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);
            bg.gameObject.AddComponent<ButtonFeedback>();
            var le = bg.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = height;

            var row = Rect(bg.transform, "Content");
            Stretch(row, 24, 24, 0, 0);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter;
            h.spacing = 16;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            h.childControlWidth = true;
            h.childControlHeight = true;
            if (!string.IsNullOrEmpty(icon)) Icon(row, icon, Ink(style), fontSize * 1.25f);
            if (labelKey != null || formatter != null)
            {
                var label = Text(row, labelKey, fontSize, Ink(style), TextAlignmentOptions.Center, true, formatter);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Overflow;
            }
            return btn;
        }

        /// <summary>Square icon-only button (with an accessible text label for screen readers via its name).</summary>
        public static Button IconButton(Transform parent, string icon, ButtonStyle style, UnityAction onClick, float size = 112f)
        {
            var btn = Button(parent, null, style, onClick, icon, size, size * 0.36f);
            var le = btn.GetComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = size;
            btn.GetComponent<RectTransform>().sizeDelta = new Vector2(size, size);
            return btn;
        }

        public static VerticalLayoutGroup Vertical(RectTransform rt, float spacing, RectOffset padding = null, TextAnchor align = TextAnchor.UpperCenter, bool expandWidth = true)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = padding ?? new RectOffset();
            v.childAlignment = align;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = expandWidth;
            v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup Horizontal(RectTransform rt, float spacing, RectOffset padding = null, TextAnchor align = TextAnchor.MiddleCenter, bool expandWidth = false)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = padding ?? new RectOffset();
            h.childAlignment = align;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = expandWidth;
            h.childForceExpandHeight = false;
            return h;
        }

        public static LayoutElement Size(Component c, float width = -1, float height = -1, float flexW = -1, float flexH = -1)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (width >= 0) le.minWidth = le.preferredWidth = width;
            if (height >= 0) le.minHeight = le.preferredHeight = height;
            if (flexW >= 0) le.flexibleWidth = flexW;
            if (flexH >= 0) le.flexibleHeight = flexH;
            return le;
        }

        public static RectTransform Spacer(Transform parent, float height = -1, float flex = 1)
        {
            var rt = Rect(parent, "Spacer");
            var le = rt.gameObject.AddComponent<LayoutElement>();
            if (height >= 0) le.minHeight = le.preferredHeight = height;
            le.flexibleHeight = flex;
            le.flexibleWidth = flex;
            return rt;
        }

        /// <summary>Vertical scroll view; returns the content transform (auto-sized by its layout).</summary>
        public static RectTransform ScrollList(Transform parent, string name, float spacing, RectOffset padding = null)
        {
            var root = Rect(parent, name);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            var viewport = Rect(root, "Viewport");
            Stretch(viewport);
            var mask = viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            var content = Rect(viewport, "Content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            Vertical(content, spacing, padding);
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            return content;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        /// <summary>Star row: filled stars plus outlined ones (shape-based, not colour-only).</summary>
        public static RectTransform Stars(Transform parent, int filled, int total, float size)
        {
            var row = Rect(parent, "Stars");
            Horizontal(row, size * 0.12f);
            for (int i = 0; i < total; i++)
            {
                var img = Icon(row, "star", i < filled ? ThemeRole.Reward : ThemeRole.MutedText, size);
                var themed = img.GetComponent<Themed>();
                if (i >= filled && themed != null) { themed.Alpha = 0.35f; themed.Apply(); }
            }
            Size(row, -1, size);
            return row;
        }
    }
}
