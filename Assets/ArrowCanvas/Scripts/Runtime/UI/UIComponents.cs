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

    /// <summary>
    /// Gentle press animation + click sound; disabled buttons are dimmed (state is visible, not colour-only).
    /// Also plays the staggered "pop in" when its screen opens (<see cref="PlayEntrance"/>).
    /// </summary>
    public sealed class ButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float EntranceDuration = 0.34f;

        private Vector3 _baseScale = Vector3.one;
        private float _press = 1f, _target = 1f;
        private float _entranceDelay, _entranceTime = -1f, _entrance = 1f;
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
            if (!PlayClick) return;
            UIContext.Audio?.Play(Sfx.ButtonClick);
            UIContext.Haptics?.Play(HapticKind.Tick);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_button == null || _button.interactable) _target = UIContext.ReducedMotion ? 1f : 0.94f;
        }

        public void OnPointerUp(PointerEventData e) => _target = 1f;
        public void OnPointerExit(PointerEventData e) => _target = 1f;

        /// <summary>Starts the pop-in after <paramref name="delay"/> seconds (fade + slight overshoot scale).</summary>
        public void PlayEntrance(float delay)
        {
            if (UIContext.ReducedMotion) return;
            _entranceDelay = delay;
            _entranceTime = 0f;
            _entrance = 0f;
            Apply(true);
        }

        private void Update()
        {
            bool changed = false;
            if (!Mathf.Approximately(_press, _target))
            {
                _press = Mathf.MoveTowards(_press, _target, Time.unscaledDeltaTime * 2.5f);
                changed = true;
            }
            if (_entranceTime >= 0f)
            {
                _entranceTime += Time.unscaledDeltaTime;
                _entrance = Mathf.Clamp01((_entranceTime - _entranceDelay) / EntranceDuration);
                if (_entrance >= 1f) _entranceTime = -1f;
                changed = true;
            }
            // Write only on change: touching a RectTransform or CanvasGroup every frame forces the canvas to
            // re-batch, and every visible button runs this.
            Apply(changed);
        }

        private void Apply(bool scaleChanged)
        {
            if (scaleChanged)
            {
                float pop = _entrance >= 1f ? 1f : Mathf.LerpUnclamped(0.86f, 1f, UITween.EaseOutBack(_entrance));
                transform.localScale = _baseScale * (_press * pop);
            }
            float alpha = (_button == null || _button.interactable ? 1f : 0.42f) * UITween.EaseOutCubic(_entrance);
            if (!Mathf.Approximately(_group.alpha, alpha)) _group.alpha = alpha;
        }

        /// <summary>Pops in every button/card of a screen, top to bottom, with a short stagger.</summary>
        public static void PlayEntranceFor(Transform root)
        {
            if (UIContext.ReducedMotion || root == null) return;
            var items = root.GetComponentsInChildren<ButtonFeedback>(false);
            if (items.Length == 0) return;
            System.Array.Sort(items, (a, b) => b.transform.position.y.CompareTo(a.transform.position.y));
            for (int i = 0; i < items.Length; i++) items[i].PlayEntrance(Mathf.Min(i * 0.035f, 0.35f));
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

    /// <summary>
    /// Celebration burst: rounded confetti pieces shoot up from a point, tumble and fall under gravity, then fade.
    /// One component animates every piece (no per-piece scripts); skipped entirely with reduced motion.
    /// </summary>
    public sealed class ConfettiBurst : MonoBehaviour
    {
        private const float Lifetime = 2.1f;
        private RectTransform[] _pieces;
        private Image[] _images;
        private Vector2[] _velocity;
        private float[] _spin, _flip;
        private float _time;

        public static void Play(Transform parent, Vector2 origin, Color[] colors, int count = 46)
        {
            if (UIContext.ReducedMotion || parent == null || colors == null || colors.Length == 0) return;
            var root = UIFactory.Rect(parent, "Confetti");
            UIFactory.Stretch(root);
            root.SetAsLastSibling();
            var burst = root.gameObject.AddComponent<ConfettiBurst>();
            burst._pieces = new RectTransform[count];
            burst._images = new Image[count];
            burst._velocity = new Vector2[count];
            burst._spin = new float[count];
            burst._flip = new float[count];
            for (int i = 0; i < count; i++)
            {
                var rt = UIFactory.Rect(root, "Piece");
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = origin;
                rt.sizeDelta = new Vector2(UnityEngine.Random.Range(16f, 24f), UnityEngine.Random.Range(26f, 38f));
                rt.localRotation = Quaternion.Euler(0, 0, UnityEngine.Random.Range(0f, 360f));
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = UIFactory.RoundedSmall;
                img.type = Image.Type.Sliced;
                img.raycastTarget = false;
                img.color = colors[i % colors.Length];
                float angle = UnityEngine.Random.Range(55f, 125f) * Mathf.Deg2Rad;
                float speed = UnityEngine.Random.Range(1100f, 2100f);
                burst._pieces[i] = rt;
                burst._images[i] = img;
                burst._velocity[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                burst._spin[i] = UnityEngine.Random.Range(-540f, 540f);
                burst._flip[i] = UnityEngine.Random.Range(4f, 9f);
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _time += dt;
            float fade = Mathf.Clamp01((Lifetime - _time) / 0.5f);
            for (int i = 0; i < _pieces.Length; i++)
            {
                var v = _velocity[i];
                v.y -= 2600f * dt;          // gravity
                v *= 1f - 1.6f * dt;        // air drag keeps the fall gentle
                _velocity[i] = v;
                var rt = _pieces[i];
                rt.anchoredPosition += v * dt;
                rt.localRotation = Quaternion.Euler(0, 0, rt.localEulerAngles.z + _spin[i] * dt);
                // Paper "flip": squash the width over time so pieces look like they tumble in 3D.
                float w = Mathf.Abs(Mathf.Cos(_time * _flip[i]));
                rt.localScale = new Vector3(0.25f + 0.75f * w, 1f, 1f);
                var c = _images[i].color;
                c.a = fade;
                _images[i].color = c;
            }
            if (_time >= Lifetime) Destroy(gameObject);
        }

        // If the dialog closes mid-burst, never resume the old burst the next time it opens.
        private void OnDisable() => Destroy(gameObject);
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
