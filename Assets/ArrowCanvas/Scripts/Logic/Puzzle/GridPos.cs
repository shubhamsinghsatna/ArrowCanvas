using System;

namespace ArrowCanvas.Puzzle
{
    /// <summary>Integer grid coordinate. (0,0) is the bottom-left cell.</summary>
    [Serializable]
    public readonly struct GridPos : IEquatable<GridPos>
    {
        public readonly int X;
        public readonly int Y;

        public GridPos(int x, int y)
        {
            X = x;
            Y = y;
        }

        public GridPos Step(Direction d) => new GridPos(X + d.Dx(), Y + d.Dy());
        public GridPos Step(Direction d, int count) => new GridPos(X + d.Dx() * count, Y + d.Dy() * count);

        public bool IsAdjacentTo(GridPos other)
        {
            int dx = Math.Abs(X - other.X);
            int dy = Math.Abs(Y - other.Y);
            return dx + dy == 1;
        }

        public bool Equals(GridPos other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is GridPos other && Equals(other);
        public override int GetHashCode() => unchecked((X * 73856093) ^ (Y * 19349663));
        public static bool operator ==(GridPos a, GridPos b) => a.Equals(b);
        public static bool operator !=(GridPos a, GridPos b) => !a.Equals(b);
        public override string ToString() => $"({X},{Y})";
    }
}
