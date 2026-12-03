using System;
using System.Collections.Generic;
using ArrowCanvas.Services;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArrowCanvas.UI
{
    /// <summary>Colours a Graphic from the active theme palette; refreshed automatically on theme changes.</summary>
    public sealed class Themed : MonoBehaviour
    {
        private static readonly HashSet<Themed> All = new HashSet<Themed>();
        public ThemeRole Role;
        public float Alpha = 1f;
        public Graphic Target;

        public static void Attach(Graphic g, ThemeRole role, float alpha = 1f)
        {
            var t = g.GetComponent<Themed>();
            if (t == null) t = g.gameObject.AddComponent<Themed>();
            t.Role = role;
            t.Alpha = alpha;
            t.Target = g;
            t.Apply();
        }

        private void Awake() => All.Add(this);
        private void OnDestroy() => All.Remove(this);

        public void Apply()
        {
            var palette = UIContext.Palette;
            if (Target == null || palette == null) return;
            var c = palette.Get(Role);
            c.a *= Alpha;
            Target.color = c;
        }

        public static void RefreshAll()
        {
            foreach (var t in All) t.Apply();
        }
    }

    /// <summary>Text bound to a localization key (with optional live formatting).</summary>
    public sealed class LocalizedText : MonoBehaviour
    {
        private static readonly HashSet<LocalizedText> All = new HashSet<LocalizedText>();
        public string Key;
        public Func<string> Formatter;
        private TMP_Text _text;

        public static LocalizedText Bind(TMP_Text text, string key, Func<string> formatter = null)
        {
            var l = text.GetComponent<LocalizedText>();
            if (l == null) l = text.gameObject.AddComponent<LocalizedText>();
            l._text = text;
            l.Key = key;
            l.Formatter = formatter;
            l.Refresh();
            return l;
        }

        private void Awake() => All.Add(this);
        private void OnDestroy() => All.Remove(this);

        public void Refresh()
        {
            if (_text == null) _text = GetComponent<TMP_Text>();
            if (_text == null) return;
            _text.text = Formatter != null ? Formatter() : UIContext.Loc?.Get(Key) ?? Key;
        }

        public static void RefreshAll()
        {
            foreach (var l in All) l.Refresh();
        }
    }

    /// <summary>Gentle press animation + click sound; disabled buttons are dimmed (state is visible, not colour-only).</summary>
    public sealed class ButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private Vector3 _baseScale = Vector3.one;
        private float _target = 1f;
        private Button _button;
        private CanvasGroup _group;
        public bool PlayClick = true;

        private void Awake()
        {
            _baseScale = transform.localScale;
            _button = GetComponent<Button>();
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            if (_button != null) _button.onClick.AddListener(OnClick);
        }

        private void OnClick()
        {
            if (PlayClick) UIContext.Audio?.Play(Sfx.ButtonClick);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_button == null || _button.interactable) _target = UIContext.ReducedMotion ? 1f : 0.94f;
        }

        public void OnPointerUp(PointerEventData e) => _target = 1f;
        public void OnPointerExit(PointerEventData e) => _target = 1f;

        private void Update()
        {
            // Write only on change: touching a RectTransform or CanvasGroup every frame forces the canvas to
            // re-batch, and every visible button runs this.
            float current = transform.localScale.x / Mathf.Max(0.0001f, _baseScale.x);
            if (!Mathf.Approximately(current, _target))
                transform.localScale = _baseScale * Mathf.MoveTowards(current, _target, Time.unscaledDeltaTime * 2.5f);
            if (_button != null)
            {
                float alpha = _button.interactable ? 1f : 0.42f;
                if (!Mathf.Approximately(_group.alpha, alpha)) _group.alpha = alpha;
            }
        }
    }

    /// <summary>Keeps content inside the device safe area (notches, rounded corners, gesture bars).</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private Rect _applied;
        private Vector2Int _screen;

        private void OnEnable() => Apply();

        private void Update()
        {
            if (Screen.safeArea != _applied || _screen.x != Screen.width || _screen.y != Screen.height) Apply();
        }

        private void Apply()
        {
            var rt = (RectTransform)transform;
            var area = Screen.safeArea;
            _applied = area;
            _screen = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var min = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            var max = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }

    /// <summary>Simple tween helpers driven by unscaled time (respects reduced motion).</summary>
    public sealed class UITween : MonoBehaviour
    {
        private float _time, _duration;
        private Action<float> _step;
        private Action _done;

        public static UITween Run(GameObject go, float duration, Action<float> step, Action done = null)
        {
            var t = go.GetComponent<UITween>();
            if (t == null) t = go.AddComponent<UITween>();
            t._time = 0f;
            t._duration = UIContext.ReducedMotion ? Mathf.Min(duration, 0.08f) : duration;
            t._step = step;
            t._done = done;
            t.enabled = true;
            step(0f);
            return t;
        }

        private void Update()
        {
            _time += Time.unscaledDeltaTime;
            float t = _duration <= 0f ? 1f : Mathf.Clamp01(_time / _duration);
            _step?.Invoke(t);
            if (t >= 1f)
            {
                enabled = false;
                var d = _done;
                _done = null;
                d?.Invoke();
            }
        }

        public static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        public static float EaseOutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
    }
}
