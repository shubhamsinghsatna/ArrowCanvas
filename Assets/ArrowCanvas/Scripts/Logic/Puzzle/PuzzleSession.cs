using System;
using System.Collections.Generic;
using ArrowCanvas.Economy;
using ArrowCanvas.Persistence;

namespace ArrowCanvas.Puzzle
{
    public enum SessionState
    {
        Playing,
        Won,
        Failed
    }

    public enum TapKind
    {
        Ignored,
        Escaped,
        Blocked
    }

    public readonly struct TapOutcome
    {
        public readonly TapKind Kind;
        public readonly int ArrowIndex;
        public readonly MoveResult Move;
        public readonly bool CompletedLevel;
        public readonly bool FailedLevel;
        public readonly int Combo;

        public TapOutcome(TapKind kind, int arrowIndex, MoveResult move, bool completed, bool failed, int combo)
        {
            Kind = kind;
            ArrowIndex = arrowIndex;
            Move = move;
            CompletedLevel = completed;
            FailedLevel = failed;
            Combo = combo;
        }
    }

    /// <summary>
    /// Rules of a single play-through, independent of rendering: blocked taps cost a chance, successful escapes never
    /// do, the level completes when the board is empty and fails when chances run out. Snapshots are taken only after
    /// a move is committed so a resumed board is always consistent.
    /// </summary>
    public sealed class PuzzleSession
    {
        public LevelData Level { get; }
        public BoardModel Board { get; private set; }
        public int MaxMistakes { get; }
        public int Mistakes { get; private set; }
        public int HintsUsed { get; private set; }
        public int ExtraChancesUsed { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public int ArrowsRemovedThisSession { get; private set; }
        public long ElapsedMs { get; private set; }
        public SessionState State { get; private set; }
        public int ChancesRemaining => Math.Max(0, MaxMistakes + ExtraChancesUsed - Mistakes);
        public int TotalChances => MaxMistakes + ExtraChancesUsed;
        public bool UsedExtraChance => ExtraChancesUsed > 0;

        public PuzzleSession(LevelData level, int maxMistakes = EconomyRules.MaxMistakes)
        {
            Level = level ?? throw new ArgumentNullException(nameof(level));
            MaxMistakes = maxMistakes;
            Board = LevelConversion.CreateBoard(level);
            State = SessionState.Playing;
        }

        public void Tick(long deltaMs)
        {
            if (State == SessionState.Playing && deltaMs > 0) ElapsedMs += deltaMs;
        }

        /// <summary>Pure preview of a tap; never mutates.</summary>
        public MoveResult Preview(int arrowIndex) => Board.Evaluate(arrowIndex);

        public TapOutcome Tap(int arrowIndex)
        {
            if (State != SessionState.Playing || arrowIndex < 0 || arrowIndex >= Board.ArrowCount || Board.IsRemoved(arrowIndex))
                return new TapOutcome(TapKind.Ignored, arrowIndex, default, false, false, Combo);

            if (Board.TryRemove(arrowIndex, out var move))
            {
                Combo++;
                ArrowsRemovedThisSession++;
                if (Combo > BestCombo) BestCombo = Combo;
                bool won = Board.IsCleared;
                if (won) State = SessionState.Won;
                return new TapOutcome(TapKind.Escaped, arrowIndex, move, won, false, Combo);
            }

            Combo = 0;
            Mistakes++;
            bool failed = ChancesRemaining <= 0;
            if (failed) State = SessionState.Failed;
            return new TapOutcome(TapKind.Blocked, arrowIndex, move, false, failed, 0);
        }

        /// <summary>Finds a safe move without charging anything. -1 if none.</summary>
        public int FindHint() => State == SessionState.Playing ? PuzzleSolver.FindHint(Board) : -1;

        /// <summary>Call only after the hint was paid for and shown.</summary>
        public void RegisterHintUsed() => HintsUsed++;

        public bool CanGrantExtraChance => State == SessionState.Failed;

        public void GrantExtraChance()
        {
            if (State != SessionState.Failed) return;
            ExtraChancesUsed++;
            State = SessionState.Playing;
        }

        public void Restart()
        {
            Board = LevelConversion.CreateBoard(Level);
            Mistakes = 0;
            HintsUsed = 0;
            ExtraChancesUsed = 0;
            Combo = 0;
            ElapsedMs = 0;
            State = SessionState.Playing;
        }

        public ActiveBoardSave Snapshot(string levelKey)
        {
            return new ActiveBoardSave
            {
                active = State == SessionState.Playing,
                levelKey = levelKey,
                levelChecksum = Level.checksum,
                removedArrowIds = new List<int>(Board.GetRemovedIds()),
                mistakes = Mistakes,
                hintsUsed = HintsUsed,
                extraChancesUsed = ExtraChancesUsed,
                elapsedMs = (int)Math.Min(int.MaxValue, ElapsedMs),
                combo = Combo
            };
        }

        /// <summary>Restores a saved mid-level state if it belongs to this exact level content.</summary>
        public bool TryRestore(ActiveBoardSave save)
        {
            if (save == null || !save.active || save.levelChecksum != Level.checksum) return false;
            Restart();
            Board.ApplyRemovedIds(save.removedArrowIds);
            Mistakes = Math.Max(0, save.mistakes);
            HintsUsed = Math.Max(0, save.hintsUsed);
            ExtraChancesUsed = Math.Max(0, save.extraChancesUsed);
            ElapsedMs = Math.Max(0, save.elapsedMs);
            Combo = Math.Max(0, save.combo);
            if (Board.IsCleared) State = SessionState.Won;
            else if (ChancesRemaining <= 0) State = SessionState.Failed;
            return true;
        }
    }
}
