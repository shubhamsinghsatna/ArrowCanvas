using System.Collections.Generic;

namespace ArrowCanvas.Puzzle
{
    public enum MoveBlockReason : byte
    {
        None = 0,
        Arrow = 1,
        Obstacle = 2,
        Self = 3,
        AlreadyRemoved = 4,
        InvalidIndex = 5
    }

    public readonly struct MoveResult
    {
        public readonly bool CanEscape;
        public readonly MoveBlockReason Reason;
        /// <summary>Index of the first blocking arrow, -1 if none.</summary>
        public readonly int BlockerIndex;
        /// <summary>First blocked cell along the exit ray (valid when blocked).</summary>
        public readonly GridPos BlockCell;
        /// <summary>Number of free cells between the head and the boundary (or the blocker).</summary>
        public readonly int FreeDistance;

        public MoveResult(bool canEscape, MoveBlockReason reason, int blockerIndex, GridPos blockCell, int freeDistance)
        {
            CanEscape = canEscape;
            Reason = reason;
            BlockerIndex = blockerIndex;
            BlockCell = blockCell;
            FreeDistance = freeDistance;
        }

        public override string ToString() =>
            CanEscape ? $"Escape(free={FreeDistance})" : $"Blocked({Reason}, blocker={BlockerIndex}, at {BlockCell})";
    }

    /// <summary>Pure, deterministic exit-ray validation.</summary>
    public static class MoveValidator
    {
        public static MoveResult Evaluate(BoardModel board, int index)
        {
            if (index < 0 || index >= board.ArrowCount)
                return new MoveResult(false, MoveBlockReason.InvalidIndex, -1, default, 0);
            if (board.IsRemoved(index))
                return new MoveResult(false, MoveBlockReason.AlreadyRemoved, -1, default, 0);

            var arrow = board.GetArrow(index);
            var dir = arrow.HeadDirection;
            var p = arrow.Head.Step(dir);
            int free = 0;
            while (board.InBounds(p))
            {
                int occ = board.OccupantAt(p);
                if (occ == BoardModel.Obstacle)
                    return new MoveResult(false, MoveBlockReason.Obstacle, -1, p, free);
                if (occ == index)
                    return new MoveResult(false, MoveBlockReason.Self, index, p, free);
                if (occ >= 0)
                    return new MoveResult(false, MoveBlockReason.Arrow, occ, p, free);
                free++;
                p = p.Step(dir);
            }
            return new MoveResult(true, MoveBlockReason.None, -1, default, free);
        }

        /// <summary>Collects every distinct remaining arrow lying on the exit ray (not just the first).</summary>
        public static void CollectRayBlockers(BoardModel board, int index, List<int> result)
        {
            result.Clear();
            var arrow = board.GetArrow(index);
            var dir = arrow.HeadDirection;
            var p = arrow.Head.Step(dir);
            int last = -1;
            while (board.InBounds(p))
            {
                int occ = board.OccupantAt(p);
                if (occ >= 0 && occ != index && occ != last && !result.Contains(occ))
                {
                    result.Add(occ);
                    last = occ;
                }
                p = p.Step(dir);
            }
        }

        public static bool RayHitsObstacle(BoardModel board, int index)
        {
            var arrow = board.GetArrow(index);
            var p = arrow.Head.Step(arrow.HeadDirection);
            while (board.InBounds(p))
            {
                if (board.OccupantAt(p) == BoardModel.Obstacle) return true;
                p = p.Step(arrow.HeadDirection);
            }
            return false;
        }
    }
}
