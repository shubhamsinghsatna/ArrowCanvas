using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ArrowCanvas.Gameplay
{
    /// <summary>
    /// Reads touches (device) or mouse (editor), ignores pointers that start on UI elements, and feeds the
    /// <see cref="GestureRecognizer"/>. Mouse wheel zooms in the editor.
    /// </summary>
    public sealed class BoardInputController : MonoBehaviour
    {
        public GestureRecognizer Gestures { get; } = new GestureRecognizer();
        public bool InputEnabled { get; set; } = true;

        private readonly List<PointerSample> _samples = new List<PointerSample>(8);
        private readonly HashSet<int> _uiPointers = new HashSet<int>();
        private bool _mouseDown;

        private void Awake()
        {
            float dpi = Screen.dpi > 1f ? Screen.dpi : 160f;
            Gestures.SlopPixels = Mathf.Clamp(dpi * 0.11f, 10f, 48f); // ~2.8 mm
        }

        private void Update()
        {
            _samples.Clear();
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var t = Input.GetTouch(i);
                    if (t.phase == TouchPhase.Began && IsOverUI(t.fingerId)) _uiPointers.Add(t.fingerId);
                    bool ending = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                    if (_uiPointers.Contains(t.fingerId))
                    {
                        if (ending) _uiPointers.Remove(t.fingerId);
                        continue;
                    }
                    _samples.Add(new PointerSample(t.fingerId, t.position, Map(t.phase)));
                }
            }
            else if (Input.mousePresent)
            {
                Vector2 pos = Input.mousePosition;
                if (Input.GetMouseButtonDown(0))
                {
                    if (IsOverUI(-1)) _uiPointers.Add(-1);
                    else
                    {
                        _mouseDown = true;
                        _samples.Add(new PointerSample(0, pos, PointerPhase.Began));
                    }
                }
                else if (Input.GetMouseButtonUp(0))
                {
                    _uiPointers.Remove(-1);
                    if (_mouseDown) _samples.Add(new PointerSample(0, pos, PointerPhase.Ended));
                    _mouseDown = false;
                }
                else if (_mouseDown && Input.GetMouseButton(0))
                {
                    _samples.Add(new PointerSample(0, pos, PointerPhase.Moved));
                }
                if (InputEnabled && !IsOverUI(-1)) Gestures.ProcessScroll(pos, Input.mouseScrollDelta.y);
            }

            if (!InputEnabled)
            {
                Gestures.Reset();
                _mouseDown = false;
                return;
            }
            Gestures.Process(_samples, Time.unscaledTime);
        }

        private static PointerPhase Map(TouchPhase phase)
        {
            switch (phase)
            {
                case TouchPhase.Began: return PointerPhase.Began;
                case TouchPhase.Moved: return PointerPhase.Moved;
                case TouchPhase.Stationary: return PointerPhase.Stationary;
                case TouchPhase.Ended: return PointerPhase.Ended;
                default: return PointerPhase.Canceled;
            }
        }

        private static bool IsOverUI(int pointerId)
        {
            var es = EventSystem.current;
            return es != null && es.IsPointerOverGameObject(pointerId);
        }

        private void OnDisable()
        {
            Gestures.Reset();
            _uiPointers.Clear();
            _mouseDown = false;
        }
    }
}
