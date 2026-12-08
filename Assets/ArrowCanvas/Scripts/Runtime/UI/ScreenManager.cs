using System;
using System.Collections.Generic;
using ArrowCanvas.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#if ARROWCANVAS_URP
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#endif
using UnityEngine.UI;

namespace ArrowCanvas.UI
{
    /// <summary>Base class for full screens and overlays. Screens are built from code once, then shown/hidden.</summary>
    public abstract class UIScreen : MonoBehaviour
    {
        public ScreenManager Screens { get; private set; }
        public GameServices Services => GameServices.Current;
        public RectTransform Root => (RectTransform)transform;
        public CanvasGroup Group { get; private set; }
        public bool IsBuilt { get; private set; }

        /// <summary>Overlays render above screens and do not replace the current screen.</summary>
        public virtual bool IsOverlay => false;
        /// <summary>Whether a menu banner ad may be displayed while this screen is visible.</summary>
        public virtual bool AllowsMenuBanner => false;
        /// <summary>
        /// The screen leaves its own slot for the menu banner (instead of the whole screen being raised) and tells
        /// where the banner's bottom edge goes, via <see cref="BannerAnchorPixels"/>.
        /// </summary>
        public virtual bool HostsBanner => false;
        public virtual void SetBannerSlot(float canvasUnits) { }
        public virtual float BannerAnchorPixels() => 0f;
        /// <summary>Draws the themed background image behind this screen.</summary>
        public virtual string BackgroundName => null;
        /// <summary>True for the gameplay screen: the canvas background is hidden so the board camera is visible.</summary>
        public virtual bool ShowsWorld => false;

        internal void Setup(ScreenManager manager)
        {
            Screens = manager;
            Group = gameObject.AddComponent<CanvasGroup>();
        }

        internal void EnsureBuilt()
        {
            if (IsBuilt) return;
            IsBuilt = true;
            Build();
        }

        protected abstract void Build();
        public virtual void OnShow(object arg) { }
        public virtual void OnHide() { }
        /// <summary>Android back. Return true when handled.</summary>
        public virtual bool OnBack() => false;
        /// <summary>Called when theme or language changed while built.</summary>
        public virtual void Refresh() { }
    }

    /// <summary>
    /// Owns the canvas, a screen stack with fast fade/slide transitions, and an overlay stack for dialogs.
    /// </summary>
    public sealed class ScreenManager : MonoBehaviour
    {
        private readonly Dictionary<Type, UIScreen> _screens = new Dictionary<Type, UIScreen>();
        private readonly List<UIScreen> _stack = new List<UIScreen>();
        private readonly List<UIScreen> _overlays = new List<UIScreen>();
        private RectTransform _screenLayer, _overlayLayer, _toastLayer;
        private Image _background;
        private TextMeshProUGUI _toastText;
        private Image _toastPanel;
        private CanvasGroup _toastGroup;
        private float _toastTimer, _toastAge;
        private bool _toastInGameplay;
        private const float ToastFade = 0.18f;

        public Canvas Canvas { get; private set; }
        public RectTransform SafeRoot { get; private set; }
        public UIScreen Current => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;
        public UIScreen TopOverlay => _overlays.Count > 0 ? _overlays[_overlays.Count - 1] : null;
        public event Action<UIScreen> ScreenChanged;

        /// <summary>Camera drawing the UI when it is stacked on the board camera (URP); null for an overlay canvas.</summary>
        public Camera UICamera { get; private set; }

        public void Initialize(Camera worldCamera = null)
        {
            var canvasGo = new GameObject("UICanvas", typeof(RectTransform)) { layer = 5 }; // UI layer
            canvasGo.transform.SetParent(transform, false);
            Canvas = canvasGo.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
            scaler.matchWidthOrHeight = aspect > 0.62f ? 1f : 0f; // tablets match height, phones match width
            canvasGo.AddComponent<GraphicRaycaster>();
#if ARROWCANVAS_URP
            if (worldCamera != null && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
                UseStackedUICamera(worldCamera);
#endif

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.transform.SetParent(transform, false);
                // Input System UI module; created from code, so it needs its default UI actions assigned explicitly.
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            var bg = UIFactory.Rect(canvasGo.transform, "ScreenBackground");
            UIFactory.Stretch(bg);
            _background = bg.gameObject.AddComponent<Image>();
            _background.raycastTarget = false;
            _background.preserveAspect = false;

            SafeRoot = UIFactory.Rect(canvasGo.transform, "SafeArea");
            SafeRoot.gameObject.AddComponent<SafeAreaFitter>();
            _screenLayer = UIFactory.Stretch(UIFactory.Rect(SafeRoot, "Screens"));
            _overlayLayer = UIFactory.Stretch(UIFactory.Rect(canvasGo.transform, "Overlays"));
            // Toasts sit above dialogs (feedback such as "ad unavailable" comes from inside them) in their own safe area.
            _toastLayer = UIFactory.Rect(canvasGo.transform, "Toasts");
            _toastLayer.gameObject.AddComponent<SafeAreaFitter>();
            BuildToast();
        }

#if ARROWCANVAS_URP
        /// <summary>
        /// URP: draw the canvas with a dedicated orthographic UI camera stacked (Overlay) on the board camera, instead
        /// of URP's "Screen Space - Overlay" path, which drew nothing on some Vulkan devices (Adreno 619) with no
        /// error. The UI is then ordinary geometry in the camera stack: board first, UI on top, one render target.
        /// </summary>
        private void UseStackedUICamera(Camera worldCamera)
        {
            const int uiLayer = 5;
            var camGo = new GameObject("UICamera") { layer = uiLayer };
            camGo.transform.SetParent(transform, false);
            camGo.transform.position = new Vector3(0f, 0f, -500f); // far from the board; culling keeps them apart anyway
            UICamera = camGo.AddComponent<Camera>();
            UICamera.orthographic = true;
            UICamera.orthographicSize = 5f;
            UICamera.nearClipPlane = 0.01f;
            UICamera.farClipPlane = 10f;
            UICamera.cullingMask = 1 << uiLayer;
            UICamera.clearFlags = CameraClearFlags.Depth;
            UICamera.allowHDR = false;
            UICamera.allowMSAA = false;
            UICamera.eventMask = 0; // uGUI input goes through the EventSystem, not legacy OnMouse* raycasts
            var uiData = UICamera.GetUniversalAdditionalCameraData();
            uiData.renderType = CameraRenderType.Overlay;
            uiData.renderShadows = false;
            var baseData = worldCamera.GetUniversalAdditionalCameraData();
            if (!baseData.cameraStack.Contains(UICamera)) baseData.cameraStack.Add(UICamera);
            worldCamera.cullingMask &= ~(1 << uiLayer);

            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.worldCamera = UICamera;
            Canvas.planeDistance = 1f;
        }
#endif

        private void BuildToast()
        {
            _toastPanel = UIFactory.Panel(_toastLayer, "Toast", ThemeRole.SurfaceRaised, 1f);
            _toastPanel.raycastTarget = false;
            _toastGroup = _toastPanel.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.blocksRaycasts = false;
            _toastGroup.interactable = false;
            _toastText = UIFactory.Text(_toastPanel.transform, null, TextSize.Small, ThemeRole.Text);
            UIFactory.Stretch(_toastText.rectTransform, 36, 36, 12, 12);
            _toastText.enableAutoSizing = true;
            _toastText.fontSizeMin = TextSize.Caption;
            _toastText.fontSizeMax = TextSize.Small;
            _toastPanel.gameObject.SetActive(false);
        }

        /// <summary>
        /// Short non-blocking message (taps pass through it). On menus it drops over the header bar like a
        /// notification, so it never hides the screen's content; during gameplay it sits just above the action bar.
        /// </summary>
        public void Toast(string message, float seconds = 2.2f)
        {
            _toastText.text = message;
            var rt = _toastPanel.rectTransform;
            bool gameplay = Current != null && Current.ShowsWorld && TopOverlay == null;
            _toastInGameplay = gameplay;
            if (gameplay) UIFactory.Anchor(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 250), new Vector2(920, 116));
            else UIFactory.Anchor(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -16), new Vector2(1000, 118));
            _toastPanel.gameObject.SetActive(true);
            _toastTimer = seconds;
            _toastAge = 0f;
            ApplyToastFade(gameplay ? -1f : 1f);
        }

        public void HideToast()
        {
            _toastTimer = 0f;
            if (_toastPanel != null) _toastPanel.gameObject.SetActive(false);
        }

        private void ApplyToastFade(float slideSign)
        {
            float fadeIn = UIContext.ReducedMotion ? 1f : Mathf.Clamp01(_toastAge / ToastFade);
            float fadeOut = Mathf.Clamp01(_toastTimer / ToastFade);
            float a = Mathf.Min(fadeIn, fadeOut);
            _toastGroup.alpha = a;
            if (!UIContext.ReducedMotion)
                _toastPanel.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, UITween.EaseOutCubic(fadeIn));
        }

        private CanvasScaler _scaler;

        private Vector2Int _scalerScreen;

        private void UpdateScalerMatch()
        {
            if (_scaler == null) _scaler = Canvas.GetComponent<CanvasScaler>();
            var px = Canvas.pixelRect;
            var size = new Vector2Int((int)px.width, (int)px.height);
            if (size == _scalerScreen) return; // only on resize, rotation or render-target change
            _scalerScreen = size;
            float aspect = px.width / Mathf.Max(1f, px.height);
            float match = aspect > 0.62f ? 1f : 0f; // tablets match height, phones match width
            if (!Mathf.Approximately(_scaler.matchWidthOrHeight, match)) _scaler.matchWidthOrHeight = match;
        }

        private void Update()
        {
            UpdateScalerMatch();
            ApplyBottomInsetFromSource();
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                _toastAge += Time.unscaledDeltaTime;
                if (_toastTimer <= 0f) _toastPanel.gameObject.SetActive(false);
                else ApplyToastFade(0f);
            }
            if (_backRequested)
            {
                _backRequested = false;
                // Leave only after the key-up has reached the game: moving to the background on key-down lets the
                // unconsumed key-up fall through to Android's default Back, which finishes the activity (cold start).
                if (!Back()) _leaveAppAt = Time.unscaledTime + 0.3f;
            }
            if (_leaveAppAt > 0f && Time.unscaledTime >= _leaveAppAt)
            {
                _leaveAppAt = -1f;
                LeaveAppFromRoot();
            }
        }

        private float _leaveAppAt = -1f;

        // Android's Back button (and the back gesture) arrives as the Escape key. Android sends key-down and key-up
        // a few milliseconds apart, often inside one frame, so polling escapeKey.wasPressedThisFrame misses it; an
        // input action sees every press event.
        private InputAction _backAction;
        private bool _backRequested;

        private void OnEnable()
        {
            _backAction ??= new InputAction("Back", InputActionType.Button, "<Keyboard>/escape");
            _backAction.performed += OnBackPerformed;
            _backAction.Enable();
        }

        private void OnDisable()
        {
            if (_backAction == null) return;
            _backAction.performed -= OnBackPerformed;
            _backAction.Disable();
        }

        private void OnDestroy() => _backAction?.Dispose();

        private void OnBackPerformed(InputAction.CallbackContext _) => _backRequested = true;

        /// <summary>Back on the root screen (Home): send the app to the background, as Android apps do.</summary>
        private static void LeaveAppFromRoot()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    activity.Call<bool>("moveTaskToBack", true);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UI] Back from Home: " + e.Message);
            }
#endif
        }

        public T Get<T>() where T : UIScreen
        {
            if (_screens.TryGetValue(typeof(T), out var s)) return (T)s;
            var rt = UIFactory.Rect(_screenLayer, typeof(T).Name);
            var screen = rt.gameObject.AddComponent<T>();
            screen.Setup(this);
            if (screen.IsOverlay)
            {
                rt.SetParent(_overlayLayer, false);
            }
            UIFactory.Stretch(rt);
            rt.gameObject.SetActive(false);
            _screens[typeof(T)] = screen;
            return screen;
        }

        /// <summary>Shows a full screen. If replace is true, the stack is cleared (e.g. going Home).</summary>
        public T Show<T>(object arg = null, bool replace = false) where T : UIScreen
        {
            var screen = Get<T>();
            if (screen.IsOverlay) return ShowOverlay<T>(arg);
            CloseAllOverlays();
            var previous = Current;
            if (replace)
            {
                foreach (var s in _stack) if (s != screen) HideScreen(s);
                _stack.Clear();
            }
            else if (previous != null && previous != screen) HideScreen(previous);
            _stack.Remove(screen);
            _stack.Add(screen);
            ShowScreen(screen, arg, true);
            return screen;
        }

        public bool Back()
        {
            if (TopOverlay != null)
            {
                if (!TopOverlay.OnBack()) CloseOverlay(TopOverlay);
                return true;
            }
            var current = Current;
            if (current == null) return false;
            if (current.OnBack()) return true;
            if (_stack.Count <= 1) return false;
            Pop();
            return true;
        }

        public void Pop()
        {
            if (_stack.Count <= 1) return;
            var top = _stack[_stack.Count - 1];
            _stack.RemoveAt(_stack.Count - 1);
            HideScreen(top);
            ShowScreen(Current, null, false);
        }

        public T ShowOverlay<T>(object arg = null) where T : UIScreen
        {
            var overlay = Get<T>();
            if (_toastInGameplay) HideToast(); // e.g. "Blocked!" is stale once a dialog opens; achievements stay
            _overlays.Remove(overlay);
            _overlays.Add(overlay);
            overlay.transform.SetAsLastSibling();
            ShowScreen(overlay, arg, true);
            return overlay;
        }

        public void CloseOverlay(UIScreen overlay)
        {
            if (overlay == null || !_overlays.Remove(overlay)) return;
            HideScreen(overlay);
            ScreenChanged?.Invoke(Current);
        }

        public void CloseAllOverlays()
        {
            for (int i = _overlays.Count - 1; i >= 0; i--) HideScreen(_overlays[i]);
            _overlays.Clear();
        }

        public bool IsOverlayOpen<T>() where T : UIScreen =>
            _screens.TryGetValue(typeof(T), out var s) && _overlays.Contains(s);

        private void ShowScreen(UIScreen screen, object arg, bool animate)
        {
            if (screen == null) return;
            screen.EnsureBuilt();
            screen.gameObject.SetActive(true);
            screen.Group.interactable = true;
            screen.Group.blocksRaycasts = true;
            if (!screen.IsOverlay) UpdateBackground(screen);
            screen.OnShow(arg);
            if (animate && !UIContext.ReducedMotion)
            {
                Canvas.ForceUpdateCanvases(); // lay out first so the stagger runs top to bottom
                ButtonFeedback.PlayEntranceFor(screen.Root);
            }
            if (animate)
            {
                var rt = screen.Root;
                UITween.Run(screen.gameObject, 0.18f, t =>
                {
                    float e = UITween.EaseOutCubic(t);
                    screen.Group.alpha = e;
                    if (!screen.IsOverlay) rt.anchoredPosition = new Vector2(0f, (1f - e) * -40f);
                    else rt.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, e);
                }, () =>
                {
                    rt.anchoredPosition = Vector2.zero;
                    rt.localScale = Vector3.one;
                    screen.Group.alpha = 1f;
                });
            }
            else screen.Group.alpha = 1f;
            ScreenChanged?.Invoke(Current);
        }

        private void HideScreen(UIScreen screen)
        {
            if (screen == null || !screen.gameObject.activeSelf) return;
            screen.OnHide();
            screen.gameObject.SetActive(false);
        }

        private void UpdateBackground(UIScreen screen)
        {
            var palette = UIContext.Palette;
            if (screen.ShowsWorld)
            {
                _background.enabled = false; // the board camera renders behind the overlay canvas
                return;
            }
            _background.enabled = true;
            Sprite sprite = null;
            string name = screen.BackgroundName;
            if (!HighContrast && !string.IsNullOrEmpty(name) && UIContext.Config != null && palette != null)
                sprite = UIContext.Config.GetSprite((palette.IsLight ? "bg_light_" : "bg_dark_") + name);
            _background.sprite = sprite;
            if (sprite == null) _background.color = palette?.Background ?? Color.black;
            else if (palette.IsLight || palette.Id == "midnight_neon") _background.color = Color.white;
            else _background.color = Color.Lerp(Color.white, palette.Background, 0.55f); // tint art towards the theme
        }

        public bool HighContrast { get; set; }

        /// <summary>
        /// Keeps screens clear of a native banner drawn over the bottom of the game: the screen layer is raised by
        /// the banner's height (screen pixels; 0 removes the inset). Overlays and toasts are unaffected.
        /// </summary>
        /// <summary>
        /// Optional provider of the banner's reserved height (screen pixels), polled every frame so the menus follow
        /// the banner however and whenever it appears (no reliance on event timing).
        /// </summary>
        public Func<float> BottomInsetSource;
        /// <summary>Height of the banner itself (screen pixels, 0 when hidden), for screens that host it in a slot.</summary>
        public Func<float> BannerSlotSource;
        /// <summary>Receives where the banner's bottom edge should be (screen pixels from the bottom; 0 = default).</summary>
        public Action<float> BannerAnchorSink;
        private float _appliedInset = -1f, _appliedAnchor = -1f;

        private void ApplyBottomInsetFromSource()
        {
            if (BottomInsetSource == null || _screenLayer == null) return;
            var current = Current;
            bool hosted = current != null && current.HostsBanner && TopOverlay == null;
            float px = hosted ? 0f : BottomInsetSource();
            if (current != null && current.HostsBanner)
            {
                float slot = BannerSlotSource?.Invoke() ?? 0f;
                current.SetBannerSlot(Canvas != null && Canvas.scaleFactor > 0f ? slot / Canvas.scaleFactor : 0f);
            }
            float anchor = hosted && BottomInsetSource() > 0f ? current.BannerAnchorPixels() : 0f;
            if (Mathf.Abs(anchor - _appliedAnchor) >= 1f)
            {
                _appliedAnchor = anchor;
                BannerAnchorSink?.Invoke(anchor);
            }
            if (Mathf.Abs(px - _appliedInset) < 0.5f) return;
            _appliedInset = px;
            SetBottomInsetPixels(px);
            Debug.Log($"[UI] Screens raised by {px:0}px for the banner (canvas scale {(Canvas != null ? Canvas.scaleFactor : 0f):0.###}).");
        }

        public void SetBottomInsetPixels(float pixels)
        {
            float units = Canvas != null && Canvas.scaleFactor > 0f ? pixels / Canvas.scaleFactor : 0f;
            _screenLayer.offsetMin = new Vector2(_screenLayer.offsetMin.x, units);
        }

        /// <summary>Re-applies theme/language to everything built so far.</summary>
        public void RefreshAll()
        {
            Themed.RefreshAll();
            LocalizedText.RefreshAll();
            foreach (var s in _screens.Values) if (s.IsBuilt) s.Refresh();
            if (Current != null) UpdateBackground(Current);
        }
    }
}
