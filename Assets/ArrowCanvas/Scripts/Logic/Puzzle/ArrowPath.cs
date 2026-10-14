using System;
using System.Collections.Generic;

namespace ArrowCanvas.Puzzle
{
    /// <summary>
    /// Immutable logical arrow: an ordered list of orthogonally adjacent cells from tail to head.
    /// The head direction must equal the direction of the final segment.
    /// </summary>
    public sealed class ArrowPath
    {
        private readonly GridPos[] _cells;

        public int Id { get; }
        public Direction HeadDirection { get; }
        public int Theme { get; }
        public int Length => _cells.Length;
        public GridPos Head => _cells[_cells.Length - 1];
        public GridPos Tail => _cells[0];
        public IReadOnlyList<GridPos> Cells => _cells;
        public int TurnCount { get; }

        public ArrowPath(int id, IReadOnlyList<GridPos> cells, Direction headDirection, int theme = 0)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            Id = id;
            _cells = new GridPos[cells.Count];
            for (int i = 0; i < cells.Count; i++) _cells[i] = cells[i];
            HeadDirection = headDirection;
            Theme = theme;
            TurnCount = CountTurns(_cells);
        }

        public GridPos this[int index] => _cells[index];

        /// <summary>Direction of the segment from cell i to cell i+1. Only valid for well-formed paths.</summary>
        public Direction SegmentDirection(int i)
        {
            var a = _cells[i];
            var b = _cells[i + 1];
            return Directions.FromDelta(b.X - a.X, b.Y - a.Y);
        }

        public bool Contains(GridPos p)
        {
            for (int i = 0; i < _cells.Length; i++)
                if (_cells[i] == p) return true;
            return false;
        }

        private static int CountTurns(GridPos[] cells)
        {
            int turns = 0;
            for (int i = 1; i + 1 < cells.Length; i++)
            {
                int dx1 = cells[i].X - cells[i - 1].X, dy1 = cells[i].Y - cells[i - 1].Y;
                int dx2 = cells[i + 1].X - cells[i].X, dy2 = cells[i + 1].Y - cells[i].Y;
                if (dx1 != dx2 || dy1 != dy2) turns++;
            }
            return turns;
        }
    }
}
