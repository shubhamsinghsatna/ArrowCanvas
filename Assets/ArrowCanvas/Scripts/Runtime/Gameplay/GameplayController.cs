using System;
using System.Collections.Generic;
using ArrowCanvas.Ads;
using ArrowCanvas.Core;
using ArrowCanvas.Economy;
using ArrowCanvas.Modes;
using ArrowCanvas.Progression;
using ArrowCanvas.Puzzle;
using ArrowCanvas.Services;
using UnityEngine;

namespace ArrowCanvas.Gameplay
{
    /// <summary>View-side contract implemented by the gameplay HUD screen.</summary>
    public interface IGameplayHud
    {
        void Setup(PlayRequest request, PuzzleSession session);
        void UpdateStatus(PuzzleSession session, bool animating);
        void OnMistake(PuzzleSession session);
        void ShowCombo(int combo);
        void ShowTutorial(string key);
        void HideTutorial();
        float TopInsetPixels { get; }
        float BottomInsetPixels { get; }
    }

    public enum HintResult
    {
        Shown,
        /// <summary>The safe arrow is already highlighted (e.g. tutorial guidance); it is flashed again, nothing is charged.</summary>
        AlreadyShown,
        NoMoveAvailable,
        Busy,
        NeedsPayment
    }

    /// <summary>
    /// Runs one puzzle: routes gestures to the board, applies rules through <see cref="PuzzleSession"/>, plays
    /// feedback, persists after every committed move and drives completion / failure.
    /// </summary>
    public sealed class GameplayController : MonoBehaviour
    {
        private GameServices _s;
        private BoardView _view;
        private BoardCameraController _camera;
        private BoardInputController _input;
        private IGameplayHud _hud;

        private int[] _visualOccupancy;               // cells still visually covered by escaping arrows
        private readonly Dictionary<int, List<int>> _escapeFootprint = new Dictionary<int, List<int>>();
        private readonly List<int> _queuedTaps = new List<int>();
        private bool _paused;
        private bool _completionPending;
        private float _failDelay = -1f;
        private int _lastRemovedIndex = -1;
        private float _playTimeAccumulator;
        private bool _fullScreenAd;

        public PuzzleSession Session { get; private set; }
        public PlayRequest Request { get; private set; }
        public BoardView View => _view;
        public BoardCameraController CameraController => _camera;
        public BoardInputController Input => _input;
        public int AttemptId { get; private set; }
        public bool IsActive => Session != null;
        public bool IsAnimating => _view != null && _view.IsAnimating;

        public event Action<LevelResult> LevelCompleted;
        public event Action LevelFailed;

        public void Initialize(GameServices services, Camera cam)
        {
            _s = services;
            var boardGo = new GameObject("Board");
            boardGo.transform.SetParent(transform, false);
            _view = boardGo.AddComponent<BoardView>();
            _view.Initialize(services.Config);
            _camera = cam.gameObject.GetComponent<BoardCameraController>() ?? cam.gameObject.AddComponent<BoardCameraController>();
            _camera.Initialize(cam);
            _input = gameObject.AddComponent<BoardInputController>();
            _input.InputEnabled = false;
            _input.Gestures.Tap += OnTapGesture;
            _input.Gestures.Pan += d => { if (CanInteract) _camera.PanPixels(d); };
            _input.Gestures.Pinch += (c, f) => { if (CanInteract) _camera.ZoomAround(c, f); };
            _input.Gestures.LongPressStarted += OnLongPressStart;
            _input.Gestures.LongPressMoved += OnLongPressMove;
            _input.Gestures.LongPressEnded += OnLongPressEnd;
            _s.Ads.Service.FullScreenStateChanged += open =>
            {
                _fullScreenAd = open;
                _s.Audio.SetPaused(open);
            };
        }

        public void AttachHud(IGameplayHud hud) => _hud = hud;

        private bool CanInteract => Session != null && !_paused && !_fullScreenAd && Session.State == SessionState.Playing && !_completionPending;

        // ------------------------------------------------------------------ lifecycle

        public void Begin(PlayRequest request, bool resume)
        {
            Request = request;
            Session = new PuzzleSession(request.Level);
            AttemptId++;
            bool restored = resume && Session.TryRestore(_s.Save.Data.activeBoard) && _s.Save.Data.activeBoard.levelKey == request.Key;
            if (!restored) Session = new PuzzleSession(request.Level);
            if (Session.State != SessionState.Playing) Session.Restart();
            if (request.Mode == LevelMode.Campaign) _s.Campaign.RecordAttempt(request.LevelNumber);

            _paused = false;
            _completionPending = false;
            _failDelay = -1f;
            _queuedTaps.Clear();
            _escapeFootprint.Clear();
            _visualOccupancy = new int[request.Level.width * request.Level.height];
            _view.gameObject.SetActive(true);
            _view.Build(request.Level, Session.Board, _s.Theme.Palette, _s.Save.Data.settings.reducedMotion);
            _view.PlayIntro();
            _camera.ReducedMotion = _s.Save.Data.settings.reducedMotion;
            _camera.Fit(_view.LocalBounds, _hud?.TopInsetPixels ?? 0f, _hud?.BottomInsetPixels ?? 0f, true);
            _hud?.Setup(request, Session);
            _hud?.UpdateStatus(Session, false);
            _input.InputEnabled = true;
            PersistSnapshot();

            if (!string.IsNullOrEmpty(request.Level.tutorialKey) && Session.Board.RemainingCount == Session.Board.ArrowCount)
            {
                _hud?.ShowTutorial(request.Level.tutorialKey);
                // The first two lessons point at a free arrow (free guidance, never counted as a hint).
                if (request.LevelNumber <= 2) _view.ShowHint(PuzzleSolver.FindHint(Session.Board));
            }
            else _hud?.HideTutorial();
        }

        /// <summary>Leaves the board (keeps the in-progress snapshot so it can be resumed later).</summary>
        public void End()
        {
            if (Session != null && Session.State == SessionState.Playing) PersistSnapshot();
            _input.InputEnabled = false;
            _view.Clear();
            _view.gameObject.SetActive(false);
            Session = null;
            Request = null;
        }

        public void SetPaused(bool paused)
        {
            _paused = paused;
            _input.InputEnabled = !paused && Session != null;
            if (paused) PersistSnapshot();
        }

        public void RefitCamera()
        {
            if (Session == null) return;
            _camera.Fit(_view.LocalBounds, _hud?.TopInsetPixels ?? 0f, _hud?.BottomInsetPixels ?? 0f, false);
        }

        public void ApplyTheme()
        {
            if (Session == null) return;
            _view.ApplyTheme(_s.Theme.Palette, _s.Save.Data.settings.reducedMotion);
            _camera.ReducedMotion = _s.Save.Data.settings.reducedMotion;
        }

        private void Update()
        {
            if (Session == null) return;
            bool ticking = !_paused && !_fullScreenAd && Session.State == SessionState.Playing && !_completionPending && Application.isFocused;
            if (ticking)
            {
                float dt = Time.unscaledDeltaTime;
                Session.Tick((long)(dt * 1000f));
                _playTimeAccumulator += dt;
                if (_playTimeAccumulator >= 5f)
                {
                    _s.Stats.AddPlayTime(_playTimeAccumulator);
                    _playTimeAccumulator = 0f;
                }
            }

            if (_queuedTaps.Count > 0 && CanInteract)
            {
                // Run queued taps in order, but only once each is truly free and clear of escaping arrows.
                for (int i = 0; i < _queuedTaps.Count; i++)
                {
                    int idx = _queuedTaps[i];
                    if (Session.Board.IsRemoved(idx)) { _queuedTaps.RemoveAt(i--); continue; }
                    if (Session.Preview(idx).CanEscape && !ConflictsWithEscaping(idx))
                    {
                        _queuedTaps.RemoveAt(i);
                        ExecuteTap(idx);
                        break;
                    }
                }
            }

            if (_failDelay >= 0f)
            {
                _failDelay -= Time.unscaledDeltaTime;
                if (_failDelay < 0f)
                {
                    _s.Audio.Play(Sfx.Failed);
                    _s.State.Force(GameState.LevelFailed);
                    LevelFailed?.Invoke();
                }
            }

            if (_completionPending && !_view.IsAnimating) FinishCompletion();
        }

        // ------------------------------------------------------------------ input

        private void OnTapGesture(Vector2 screenPos, int count)
        {
            if (!CanInteract) return;
            var world = _camera.ScreenToWorld(screenPos);
            var local = (Vector2)_view.transform.InverseTransformPoint(world);
            float tolerance = _camera.CellSizePixels < 60f ? 0.75f : 0.6f; // larger reach on dense/zoomed-out boards
            int index = _view.PickArrow(local, tolerance);
            if (index < 0)
            {
                if (count == 2) _camera.ResetZoom();
                return;
            }
            HandleArrowTap(index);
        }

        /// <summary>Public entry used by the input pipeline and by automated tests.</summary>
        public void HandleArrowTap(int index)
        {
            if (!CanInteract || index < 0 || index >= Session.Board.ArrowCount || Session.Board.IsRemoved(index)) return;
            if (_queuedTaps.Contains(index)) return;
            var preview = Session.Preview(index);
            if (_queuedTaps.Count > 0 || (preview.CanEscape && ConflictsWithEscaping(index)))
            {
                // Queued taps are commitments: judge this tap as if they had already left, so a fast, correct
                // sequence is never penalised just because an earlier arrow is still animating out.
                if (FreeAfterQueued(index))
                {
                    _queuedTaps.Add(index);
                    return;
                }
            }
            ExecuteTap(index);
        }

        private bool FreeAfterQueued(int index)
        {
            if (_queuedTaps.Count == 0) return Session.Preview(index).CanEscape;
            var sim = Session.Board.Clone();
            foreach (int q in _queuedTaps) sim.ForceRemove(q);
            return sim.Evaluate(index).CanEscape;
        }

        private bool ConflictsWithEscaping(int index)
        {
            if (_escapeFootprint.Count == 0) return false;
            var arrow = Session.Board.GetArrow(index);
            var p = arrow.Head.Step(arrow.HeadDirection);
            while (Session.Board.InBounds(p))
            {
                if (_visualOccupancy[Session.Board.ToIndex(p)] > 0) return true;
                p = p.Step(arrow.HeadDirection);
            }
            return false;
        }

        private void ExecuteTap(int index)
        {
            var outcome = Session.Tap(index);
            switch (outcome.Kind)
            {
                case TapKind.Escaped: OnEscaped(outcome); break;
                case TapKind.Blocked: OnBlocked(outcome); break;
            }
        }

        private void OnEscaped(TapOutcome outcome)
        {
            int index = outcome.ArrowIndex;
            _lastRemovedIndex = index;
            if (_view.HintIndex == index) _view.ClearHint();
            _hud?.HideTutorial();
            AddFootprint(index);
            _view.PlayEscape(index, OnEscapeFinished);
            float pitch = 1f + Mathf.Min(outcome.Combo, 8) * 0.025f;
            _s.Audio.Play(Sfx.Escape, pitch);
            _s.Haptics.Play(HapticKind.Soft);
            _s.Stats.ArrowRemoved(outcome.Combo);
            if (_s.Save.Data.settings.showCombo && outcome.Combo >= 3) _hud?.ShowCombo(outcome.Combo);
            _hud?.UpdateStatus(Session, true);

            if (outcome.CompletedLevel)
            {
                _completionPending = true;
                _input.InputEnabled = false;
                _s.Save.Data.activeBoard = new Persistence.ActiveBoardSave();
                _s.Save.Save();
            }
            else PersistSnapshot();
        }

        private void AddFootprint(int index)
        {
            var arrow = Session.Board.GetArrow(index);
            var cells = new List<int>(arrow.Length + 8);
            for (int i = 0; i < arrow.Length; i++) cells.Add(Session.Board.ToIndex(arrow[i]));
            var p = arrow.Head.Step(arrow.HeadDirection);
            while (Session.Board.InBounds(p))
            {
                cells.Add(Session.Board.ToIndex(p));
                p = p.Step(arrow.HeadDirection);
            }
            foreach (int c in cells) _visualOccupancy[c]++;
            _escapeFootprint[index] = cells;
        }

        private void OnEscapeFinished(int index)
        {
            if (Session == null) return;
            if (_escapeFootprint.TryGetValue(index, out var cells))
            {
                foreach (int c in cells) _visualOccupancy[c] = Mathf.Max(0, _visualOccupancy[c] - 1);
                _escapeFootprint.Remove(index);
            }
            _hud?.UpdateStatus(Session, _view.IsAnimating);
        }

        private void OnBlocked(TapOutcome outcome)
        {
            _view.PlayBlocked(outcome.ArrowIndex, outcome.Move);
            _s.Audio.Play(Sfx.Blocked);
            _s.Haptics.Play(HapticKind.Warning);
            _s.Stats.Mistake();
            _hud?.OnMistake(Session);
            _hud?.UpdateStatus(Session, _view.IsAnimating);
            if (outcome.FailedLevel)
            {
                _input.InputEnabled = false;
                _failDelay = 0.55f;
            }
            PersistSnapshot();
        }

        private void OnLongPressStart(Vector2 screen)
        {
            if (!CanInteract) return;
            _camera.BeginInspect(screen);
            var local = (Vector2)_view.transform.InverseTransformPoint(_camera.ScreenToWorld(screen));
            _view.SetInspect(_view.PickArrow(local, 0.5f));
        }

        private void OnLongPressMove(Vector2 screen)
        {
            if (Session == null) return;
            var local = (Vector2)_view.transform.InverseTransformPoint(_camera.ScreenToWorld(screen));
            _view.SetInspect(_view.PickArrow(local, 0.5f));
        }

        private void OnLongPressEnd()
        {
            _camera.EndInspect();
            _view.SetInspect(-1);
        }

        // ------------------------------------------------------------------ actions

        /// <summary>
        /// Finds a safe move first; nothing is charged if none exists. Payment order: free starter hints, then coins.
        /// Returns NeedsPayment when the player can neither use a free hint nor afford coins (UI offers an ad).
        /// </summary>
        /// <param name="paidByAd">The hint was earned by a rewarded ad (free).</param>
        /// <param name="payWithCoins">The player chose to spend coins. Coins are never spent silently: once the free
        /// hints are used up, <see cref="HintResult.NeedsPayment"/> lets the HUD offer "watch an ad" or "use coins".</param>
        public HintResult RequestHint(bool paidByAd = false, bool payWithCoins = false)
        {
            if (!CanInteract || _view.IsAnimating) return HintResult.Busy;
            int hint = Session.FindHint();
            if (hint < 0) return HintResult.NoMoveAvailable;
            if (_view.HintIndex == hint)
            {
                _view.FlashHint(); // already highlighted: point at it again, never charge twice
                _s.Audio.Play(Sfx.Hint);
                return HintResult.AlreadyShown;
            }
            if (!paidByAd && !_s.Currency.TryConsumeFreeHint() && !(payWithCoins && _s.Currency.TrySpend(EconomyRules.HintCost)))
                return HintResult.NeedsPayment;
            Session.RegisterHintUsed();
            _view.ShowHint(hint);
            _s.Audio.Play(Sfx.Hint);
            _s.Stats.HintUsed();
            _hud?.UpdateStatus(Session, _view.IsAnimating);
            PersistSnapshot();
            return HintResult.Shown;
        }

        public bool CanUseHintNow => CanInteract && !_view.IsAnimating;

        /// <summary>
        /// Checks whether a new hint can be given, without charging anything: Busy, NoMoveAvailable, AlreadyShown (the
        /// highlighted arrow is flashed again) or NeedsPayment (a hint is available once paid by ad, saved hint or coins).
        /// </summary>
        public HintResult CheckHint()
        {
            if (!CanInteract || _view.IsAnimating) return HintResult.Busy;
            int hint = Session.FindHint();
            if (hint < 0) return HintResult.NoMoveAvailable;
            if (_view.HintIndex == hint)
            {
                _view.FlashHint();
                _s.Audio.Play(Sfx.Hint);
                return HintResult.AlreadyShown;
            }
            return HintResult.NeedsPayment;
        }

        public void Restart()
        {
            if (Session == null) return;
            AttemptId++;
            _queuedTaps.Clear();
            _escapeFootprint.Clear();
            _completionPending = false;
            _failDelay = -1f;
            Session.Restart();
            Array.Clear(_visualOccupancy, 0, _visualOccupancy.Length);
            _view.Build(Request.Level, Session.Board, _s.Theme.Palette, _s.Save.Data.settings.reducedMotion);
            _view.PlayIntro();
            _camera.ResetZoom(true);
            _hud?.Setup(Request, Session);
            _hud?.UpdateStatus(Session, false);
            _input.InputEnabled = !_paused;
            _s.State.Force(GameState.Playing);
            PersistSnapshot();
        }

        public void ResetZoom() => _camera.ResetZoom();

        /// <summary>Continue after failure (granted after a confirmed rewarded ad).</summary>
        public void GrantExtraChance()
        {
            if (Session == null || !Session.CanGrantExtraChance) return;
            Session.GrantExtraChance();
            _failDelay = -1f;
            _input.InputEnabled = !_paused;
            _s.State.Force(GameState.Playing);
            _hud?.UpdateStatus(Session, _view.IsAnimating);
            PersistSnapshot();
        }

        public string RewardContext(string action) => $"{Request?.Key}:{action}:a{AttemptId}:x{Session?.ExtraChancesUsed}";

        private void FinishCompletion()
        {
            _completionPending = false;
            var arrow = _lastRemovedIndex >= 0 ? Session.Board.GetArrow(_lastRemovedIndex) : null;
            _view.PlayCompletionRipple(arrow != null ? _view.CellToLocal(arrow.Head) : Vector2.zero);
            _s.Audio.Play(Session.Mistakes == 0 && Session.HintsUsed == 0 ? Sfx.Perfect : Sfx.LevelComplete);
            _s.Haptics.Play(HapticKind.Celebration);
            if (_playTimeAccumulator > 0f)
            {
                _s.Stats.AddPlayTime(_playTimeAccumulator);
                _playTimeAccumulator = 0f;
            }

            LevelResult result;
            switch (Request.Mode)
            {
                case LevelMode.Campaign:
                    result = _s.Rewards.CompleteCampaign(Request.Level, Session);
                    break;
                case LevelMode.Daily:
                    var record = _s.Daily.EnsureRecord(Request.DateKey);
                    if (record == null)
                    {
                        _s.Daily.Create(Request.DateKey);
                        record = _s.Daily.EnsureRecord(Request.DateKey);
                    }
                    if (Request.DateKey == _s.Daily.TodayKey) record.onTime = true;
                    result = _s.Rewards.CompleteDaily(Request.Level, Session, record);
                    _ = _s.Daily.LongestStreak; // refresh persisted longest streak
                    _s.Save.Save();
                    break;
                default:
                    result = _s.Rewards.CompleteDemo(Request.Level, Session);
                    break;
            }
            _s.State.Force(GameState.LevelComplete);
            _s.Events.Publish(new ProgressChangedEvent());
            LevelCompleted?.Invoke(result);
        }

        /// <summary>Writes the in-progress state after a committed move (or on pause/background).</summary>
        public void PersistSnapshot()
        {
            if (Session == null || Request == null) return;
            if (Session.State == SessionState.Won) return;
            _s.Save.Data.activeBoard = Session.Snapshot(Request.Key);
            _s.Save.Save();
        }
    }
}
