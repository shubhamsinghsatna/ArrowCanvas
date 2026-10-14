using ArrowCanvas.Core;
using ArrowCanvas.Economy;
using UnityEngine;

namespace ArrowCanvas.UI
{
    public enum ThemeRole
    {
        Background,
        Surface,
        SurfaceRaised,
        Primary,
        Secondary,
        Reward,
        Positive,
        Error,
        Text,
        MutedText,
        OnPrimary,
        Overlay,
        BoardPanel,
        GridDot
    }

    /// <summary>Resolved runtime palette for the selected cosmetic theme (+ accessibility adjustments).</summary>
    public sealed class ThemePalette
    {
        public string Id;
        public bool IsLight;
        public Color Background, Surface, SurfaceRaised, Primary, Secondary, Reward, Positive, Error, Text, MutedText, OnPrimary, Overlay, BoardPanel, GridDot;
        public Color[] Arrows = new Color[5];

        public Color Get(ThemeRole role)
        {
            switch (role)
            {
                case ThemeRole.Background: return Background;
                case ThemeRole.Surface: return Surface;
                case ThemeRole.SurfaceRaised: return SurfaceRaised;
                case ThemeRole.Primary: return Primary;
                case ThemeRole.Secondary: return Secondary;
                case ThemeRole.Reward: return Reward;
                case ThemeRole.Positive: return Positive;
                case ThemeRole.Error: return Error;
                case ThemeRole.Text: return Text;
                case ThemeRole.MutedText: return MutedText;
                case ThemeRole.OnPrimary: return OnPrimary;
                case ThemeRole.Overlay: return Overlay;
                case ThemeRole.BoardPanel: return BoardPanel;
                default: return GridDot;
            }
        }

        public Color ArrowColor(int theme) => Arrows[Mathf.Abs(theme) % Arrows.Length];

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        }

        public static ThemePalette From(ThemeDefinition def, bool highContrast)
        {
            var p = new ThemePalette
            {
                Id = def.id,
                IsLight = def.isLight,
                Background = Hex(def.background),
                Surface = Hex(def.surface),
                Primary = Hex(def.primary),
                Secondary = Hex(def.secondary),
                Reward = Hex(def.reward),
                Positive = Hex(def.positive),
                Error = Hex(def.error),
                Text = Hex(def.text),
                MutedText = Hex(def.mutedText)
            };
            p.SurfaceRaised = Color.Lerp(p.Surface, p.IsLight ? Color.black : Color.white, 0.06f);
            p.OnPrimary = p.IsLight ? Color.white : Hex("#0B1020");
            p.Overlay = new Color(0f, 0f, 0f, p.IsLight ? 0.45f : 0.62f);
            p.BoardPanel = Color.Lerp(p.Background, p.Surface, 0.55f);
            p.GridDot = new Color(p.MutedText.r, p.MutedText.g, p.MutedText.b, 0.28f);
            for (int i = 0; i < 5; i++) p.Arrows[i] = Hex(def.arrows[i % def.arrows.Length]);

            if (highContrast)
            {
                p.Background = p.IsLight ? Color.white : Color.black;
                p.BoardPanel = p.IsLight ? new Color(0.94f, 0.95f, 0.97f) : new Color(0.06f, 0.06f, 0.08f);
                p.Text = p.IsLight ? Color.black : Color.white;
                p.MutedText = p.IsLight ? new Color(0.15f, 0.15f, 0.2f) : new Color(0.85f, 0.88f, 0.95f);
                p.GridDot = new Color(p.MutedText.r, p.MutedText.g, p.MutedText.b, 0.45f);
                for (int i = 0; i < 5; i++)
                {
                    Color.RGBToHSV(p.Arrows[i], out float h, out float s, out float v);
                    p.Arrows[i] = Color.HSVToRGB(h, Mathf.Min(1f, s * 1.15f), p.IsLight ? Mathf.Min(v, 0.75f) : Mathf.Max(v, 0.95f));
                }
            }
            return p;
        }
    }

    public sealed class ThemeManager
    {
        private readonly EventBus _events;
        public ThemePalette Palette { get; private set; }
        public string ThemeId { get; private set; }
        public bool HighContrast { get; private set; }

        public ThemeManager(EventBus events, string themeId, bool highContrast)
        {
            _events = events;
            Apply(themeId, highContrast, false);
        }

        public void Apply(string themeId, bool highContrast, bool notify = true)
        {
            ThemeId = ThemeCatalog.Find(themeId).id;
            HighContrast = highContrast;
            Palette = ThemePalette.From(ThemeCatalog.Find(ThemeId), highContrast);
            if (Camera.main != null) Camera.main.backgroundColor = Palette.Background;
            if (notify) _events.Publish(new ThemeChangedEvent { ThemeId = ThemeId });
        }
    }
}
