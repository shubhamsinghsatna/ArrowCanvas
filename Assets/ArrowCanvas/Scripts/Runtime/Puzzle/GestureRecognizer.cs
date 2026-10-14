using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowCanvas.Gameplay
{
    public enum PointerPhase
    {
        Began,
        Moved,
        Stationary,
        Ended,
        Canceled
    }

    public struct PointerSample
    {
        public int Id;
        public Vector2 Position;
        public PointerPhase Phase;

        public PointerSample(int id, Vector2 position, PointerPhase phase)
        {
            Id = id;
            Position = position;
            Phase = phase;
        }
    }

    /// <summary>
    /// Converts raw pointer samples into Tap / DoubleTap / LongPress / Pan / Pinch. A gesture becomes a pan as soon as
    /// it moves beyond the slop distance, and any second finger turns it into a pinch, so movement gestures can never
    /// produce an arrow tap. Independent of Unity input APIs so it can be unit tested with synthetic samples.
    /// </summary>
    public sealed class GestureRecognizer
    {
        private enum State { Idle, Pending, Panning, LongPressing, Pinching, Cancelled }

        public float SlopPixels = 18f;
        public float TapMaxSeconds = 0.4f;
        public float LongPressSeconds = 0.45f;
        public float DoubleTapSeconds = 0.32f;

        public event Action<Vector2, int> Tap;              // position, tap count (1 or 2)
        public event Action<Vector2> LongPressStarted;
        public event Action<Vector2> LongPressMoved;
        public event Action LongPressEnded;
        public event Action<Vector2> Pan;                   // delta in pixels
        public event Action<Vector2, float> Pinch;          // centre, scale factor (>1 = fingers apart)
        public event Action GestureEnded;

        private State _state = State.Idle;
        private readonly Dictionary<int, Vector2> _pointers = new Dictionary<int, Vector2>();
        private int _primaryId = -1;
        private Vector2 _startPos, _lastPos;
        private float _startTime;
        private float _lastPinchDistance;
        private float _lastTapTime = -10f;
        private Vector2 _lastTapPos;

        public bool IsBusy => _state == State.Panning || _state == State.Pinching || _state == State.LongPressing;

        public void Reset()
        {
            _pointers.Clear();
            _state = State.Idle;
            _primaryId = -1;
        }

        public void Process(IReadOnlyList<PointerSample> samples, float time)
        {
            foreach (var s in samples)
            {
                switch (s.Phase)
                {
                    case PointerPhase.Began: OnBegan(s, time); break;
                    case PointerPhase.Moved:
                    case PointerPhase.Stationary: OnMoved(s, time); break;
                    default: OnEnded(s, time); break;
                }
            }
            if (_state == State.Pending && time - _startTime >= LongPressSeconds)
            {
                _state = State.LongPressing;
                LongPressStarted?.Invoke(_lastPos);
            }
        }

        /// <summary>Mouse wheel / trackpad zoom in the editor.</summary>
        public void ProcessScroll(Vector2 position, float scrollDelta)
        {
            if (Mathf.Abs(scrollDelta) > 0.001f) Pinch?.Invoke(position, 1f + scrollDelta * 0.1f);
        }

        private void OnBegan(PointerSample s, float time)
        {
            _pointers[s.Id] = s.Position;
            if (_pointers.Count == 1)
            {
                _primaryId = s.Id;
                _startPos = _lastPos = s.Position;
                _startTime = time;
                _state = State.Pending;
            }
            else if (_pointers.Count == 2)
            {
                if (_state == State.LongPressing) LongPressEnded?.Invoke();
                _state = State.Pinching;
                _lastPinchDistance = PinchDistance(out _);
            }
        }

        private void OnMoved(PointerSample s, float time)
        {
            if (!_pointers.ContainsKey(s.Id)) return;
            _pointers[s.Id] = s.Position;
            switch (_state)
            {
                case State.Pending:
                    if (s.Id != _primaryId) break;
                    if ((s.Position - _startPos).magnitude > SlopPixels)
                    {
                        _state = State.Panning;
                        Pan?.Invoke(s.Position - _lastPos);
                    }
                    _lastPos = s.Position;
                    break;
                case State.Panning:
                    if (s.Id != _primaryId) break;
                    Pan?.Invoke(s.Position - _lastPos);
                    _lastPos = s.Position;
                    break;
                case State.LongPressing:
                    if (s.Id != _primaryId) break;
                    _lastPos = s.Position;
                    LongPressMoved?.Invoke(s.Position);
                    break;
                case State.Pinching:
                    if (_pointers.Count >= 2)
                    {
                        float d = PinchDistance(out var center);
                        if (_lastPinchDistance > 1f && d > 1f) Pinch?.Invoke(center, d / _lastPinchDistance);
                        _lastPinchDistance = d;
                    }
                    break;
            }
        }

        private void OnEnded(PointerSample s, float time)
        {
            if (!_pointers.ContainsKey(s.Id)) return;
            _pointers[s.Id] = s.Position;
            var state = _state;
            _pointers.Remove(s.Id);

            if (state == State.Pinching)
            {
                // Lifting one finger must not turn the remaining one into a tap or pan.
                _state = _pointers.Count == 0 ? State.Idle : State.Cancelled;
                if (_pointers.Count == 0) GestureEnded?.Invoke();
                return;
            }
            if (s.Id != _primaryId)
            {
                if (_pointers.Count == 0) _state = State.Idle;
                return;
            }

            if (state == State.Pending && s.Phase == PointerPhase.Ended && time - _startTime <= TapMaxSeconds)
            {
                int count = 1;
                if (time - _lastTapTime <= DoubleTapSeconds && (s.Position - _lastTapPos).magnitude <= SlopPixels * 2f)
                {
                    count = 2;
                    _lastTapTime = -10f;
                }
                else
                {
                    _lastTapTime = time;
                    _lastTapPos = s.Position;
                }
                Tap?.Invoke(s.Position, count);
            }
            else if (state == State.LongPressing)
            {
                LongPressEnded?.Invoke();
            }
            if (_pointers.Count == 0)
            {
                _state = State.Idle;
                GestureEnded?.Invoke();
            }
            else _state = State.Cancelled;
        }

        private float PinchDistance(out Vector2 center)
        {
            Vector2 a = Vector2.zero, b = Vector2.zero;
            int i = 0;
            foreach (var kv in _pointers)
            {
                if (i == 0) a = kv.Value;
                else if (i == 1) b = kv.Value;
                i++;
            }
            center = (a + b) * 0.5f;
            return Vector2.Distance(a, b);
        }
    }
}
