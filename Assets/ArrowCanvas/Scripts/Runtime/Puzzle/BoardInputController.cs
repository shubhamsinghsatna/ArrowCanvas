using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using ETouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace ArrowCanvas.Gameplay
{
    /// <summary>
    /// Reads touches (device) or mouse (editor) through the Input System package, ignores pointers that start on UI
    /// elements, and feeds the <see cref="GestureRecognizer"/>. Mouse wheel zooms in the editor.
    /// </summary>
    public sealed class BoardInputController : MonoBehaviour
    {
        public GestureRecognizer Gestures { get; } = new GestureRecognizer();
        public bool InputEnabled { get; set; } = true;

        /// <summary>Input System scroll units per wheel notch (Windows reports 120; macOS sends smaller deltas).</summary>
        private const float ScrollUnitsPerNotch = 120f;
        private const int MousePointerId = -1;

        private readonly List<PointerSample> _samples = new List<PointerSample>(8);
        private readonly HashSet<int> _uiPointers = new HashSet<int>();
        private readonly List<RaycastResult> _hits = new List<RaycastResult>(8);
        private PointerEventData _probe;
        private EventSystem _probeOwner;
        private bool _mouseDown;

        private void Awake()
        {
            float dpi = Screen.dpi > 1f ? Screen.dpi : 160f;
            Gestures.SlopPixels = Mathf.Clamp(dpi * 0.11f, 10f, 48f); // ~2.8 mm
        }

        private void OnEnable()
        {
            if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
        }

        private void Update()
        {
            _samples.Clear();
            var touches = ETouch.activeTouches;
            if (touches.Count > 0)
            {
                for (int i = 0; i < touches.Count; i++)
                {
                    var t = touches[i];
                    int id = t.touchId;
                    if (t.phase == ETouchPhase.Began && IsOverUI(t.screenPosition)) _uiPointers.Add(id);
                    bool ending = t.phase == ETouchPhase.Ended || t.phase == ETouchPhase.Canceled;
                    if (_uiPointers.Contains(id))
                    {
                        if (ending) _uiPointers.Remove(id);
                        continue;
                    }
                    _samples.Add(new PointerSample(id, t.screenPosition, Map(t.phase)));
                }
            }
            else if (Mouse.current != null)
            {
                var mouse = Mouse.current;
                Vector2 pos = mouse.position.ReadValue();
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (IsOverUI(pos)) _uiPointers.Add(MousePointerId);
                    else
                    {
                        _mouseDown = true;
                        _samples.Add(new PointerSample(0, pos, PointerPhase.Began));
                    }
                }
                else if (mouse.leftButton.wasReleasedThisFrame)
                {
                    _uiPointers.Remove(MousePointerId);
                    if (_mouseDown) _samples.Add(new PointerSample(0, pos, PointerPhase.Ended));
                    _mouseDown = false;
                }
                else if (_mouseDown && mouse.leftButton.isPressed)
                {
                    _samples.Add(new PointerSample(0, pos, PointerPhase.Moved));
                }
                float scroll = mouse.scroll.ReadValue().y / ScrollUnitsPerNotch;
                if (InputEnabled && scroll != 0f && !IsOverUI(pos)) Gestures.ProcessScroll(pos, scroll);
            }

            if (!InputEnabled)
            {
                Gestures.Reset();
                _mouseDown = false;
                return;
            }
            Gestures.Process(_samples, Time.unscaledTime);
        }

        private static PointerPhase Map(ETouchPhase phase)
        {
            switch (phase)
            {
                case ETouchPhase.Began: return PointerPhase.Began;
                case ETouchPhase.Moved: return PointerPhase.Moved;
                case ETouchPhase.Stationary: return PointerPhase.Stationary;
                case ETouchPhase.Ended: return PointerPhase.Ended;
                default: return PointerPhase.Canceled;
            }
        }

        /// <summary>
        /// UI hit test by screen position. A direct raycast against the UI is independent of the input module's
        /// pointer ids (EventSystem.IsPointerOverGameObject is unreliable from Update with the Input System).
        /// </summary>
        private bool IsOverUI(Vector2 screenPosition)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            if (_probe == null || _probeOwner != es)
            {
                _probe = new PointerEventData(es);
                _probeOwner = es;
            }
            _probe.position = screenPosition;
            _hits.Clear();
            es.RaycastAll(_probe, _hits);
            return _hits.Count > 0;
        }

        private void OnDisable()
        {
            Gestures.Reset();
            _uiPointers.Clear();
            _mouseDown = false;
        }
    }
}
