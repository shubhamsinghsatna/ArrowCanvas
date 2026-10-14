using System;
using System.Collections.Generic;

namespace ArrowCanvas.Puzzle
{
    /// <summary>
    /// Logical puzzle state: arrows, an occupancy grid and the set of escaped arrows.
    /// All queries are side-effect free; <see cref="TryRemove"/> is the only mutating gameplay operation
    /// and it updates the occupancy grid atomically.
    /// </summary>
    public sealed class BoardModel
    {
        public const int Empty = -1;
        public const int Obstacle = -2;

        private readonly ArrowPath[] _arrows;
        private readonly int[] _occupancy;
        private readonly bool[] _removed;
        private readonly Dictionary<int, int> _indexById;

        public int Width { get; }
        public int Height { get; }
        public int ArrowCount => _arrows.Length;
        public int RemainingCount { get; private set; }
        public bool IsCleared => RemainingCount == 0;

        /// <summary>Raised after an arrow has been logically removed. Args: arrow index.</summary>
        public event Action<int> ArrowRemoved;

        /// <exception cref="ArgumentException">If geometry overlaps or leaves the board. Run <see cref="LevelValidator"/> first for diagnostics.</exception>
        public BoardModel(int width, int height, IReadOnlyList<ArrowPath> arrows, IReadOnlyList<GridPos> obstacles = null)
        {
            if (width <= 0 || height <= 0) throw new ArgumentException("Board dimensions must be positive.");
            Width = width;
            Height = height;
            _arrows = new ArrowPath[arrows.Count];
            _occupancy = new int[width * height];
            _removed = new bool[arrows.Count];
            _indexById = new Dictionary<int, int>(arrows.Count);
            for (int i = 0; i < _occupancy.Length; i++) _occupancy[i] = Empty;

            if (obstacles != null)
            {
                foreach (var o in obstacles)
                {
                    if (!InBounds(o)) throw new ArgumentException($"Obstacle {o} out of bounds.");
                    _occupancy[ToIndex(o)] = Obstacle;
                }
            }

            for (int a = 0; a < arrows.Count; a++)
            {
                var arrow = arrows[a];
                _arrows[a] = arrow;
                if (_indexById.ContainsKey(arrow.Id)) throw new ArgumentException($"Duplicate arrow id {arrow.Id}.");
                _indexById.Add(arrow.Id, a);
                for (int c = 0; c < arrow.Length; c++)
                {
                    var p = arrow[c];
                    if (!InBounds(p)) throw new ArgumentException($"Arrow {arrow.Id} cell {p} is out of bounds.");
                    int idx = ToIndex(p);
                    if (_occupancy[idx] != Empty)
                        throw new ArgumentException($"Arrow {arrow.Id} overlaps occupied cell {p}.");
                    _occupancy[idx] = a;
                }
            }
            RemainingCount = arrows.Count;
        }

        private BoardModel(BoardModel source)
        {
            Width = source.Width;
            Height = source.Height;
            _arrows = source._arrows; // ArrowPath is immutable, safe to share
            _occupancy = (int[])source._occupancy.Clone();
            _removed = (bool[])source._removed.Clone();
            _indexById = source._indexById; // never mutated after construction
            RemainingCount = source.RemainingCount;
        }

        public BoardModel Clone() => new BoardModel(this);

        public bool InBounds(GridPos p) => p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height;
        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public int ToIndex(GridPos p) => p.Y * Width + p.X;

        public ArrowPath GetArrow(int index) => _arrows[index];
        public bool IsRemoved(int index) => _removed[index];

        public int IndexOfId(int id) => _indexById.TryGetValue(id, out var i) ? i : -1;

        /// <summary>Arrow index at a cell, <see cref="Empty"/> or <see cref="Obstacle"/>.</summary>
        public int OccupantAt(GridPos p) => InBounds(p) ? _occupancy[ToIndex(p)] : Empty;
        public int OccupantAt(int x, int y) => InBounds(x, y) ? _occupancy[y * Width + x] : Empty;

        /// <summary>Pure validation; never mutates the board.</summary>
        public MoveResult Evaluate(int index) => MoveValidator.Evaluate(this, index);

        /// <summary>Validates and, if the ray is clear, removes the arrow atomically.</summary>
        public bool TryRemove(int index, out MoveResult result)
        {
            result = MoveValidator.Evaluate(this, index);
            if (!result.CanEscape) return false;
            ForceRemove(index);
            return true;
        }

        /// <summary>Removes without validation. Used to restore saved states and by the solver on clones.</summary>
        public void ForceRemove(int index)
        {
            if (_removed[index]) return;
            var arrow = _arrows[index];
            for (int c = 0; c < arrow.Length; c++) _occupancy[ToIndex(arrow[c])] = Empty;
            _removed[index] = true;
            RemainingCount--;
            ArrowRemoved?.Invoke(index);
        }

        /// <summary>Restores a mid-level state from escaped arrow ids. Unknown ids are ignored.</summary>
        public void ApplyRemovedIds(IEnumerable<int> removedIds)
        {
            if (removedIds == null) return;
            foreach (var id in removedIds)
            {
                int index = IndexOfId(id);
                if (index >= 0) ForceRemove(index);
            }
        }

        public int[] GetRemovedIds()
        {
            var list = new List<int>();
            for (int i = 0; i < _arrows.Length; i++)
                if (_removed[i]) list.Add(_arrows[i].Id);
            return list.ToArray();
        }

        public int OccupiedCellCount()
        {
            int n = 0;
            for (int i = 0; i < _occupancy.Length; i++) if (_occupancy[i] >= 0) n++;
            return n;
        }
    }
}
