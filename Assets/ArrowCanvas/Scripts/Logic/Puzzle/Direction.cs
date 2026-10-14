using System;

namespace ArrowCanvas.Puzzle
{
    /// <summary>Cardinal arrowhead direction. Grid Y grows upwards (row 0 is the bottom row).</summary>
    public enum Direction : byte
    {
        Up = 0,
        Right = 1,
        Down = 2,
        Left = 3
    }

    public static class Directions
    {
        public static readonly Direction[] All = { Direction.Up, Direction.Right, Direction.Down, Direction.Left };

        public static int Dx(this Direction d)
        {
            switch (d)
            {
                case Direction.Right: return 1;
                case Direction.Left: return -1;
                default: return 0;
            }
        }

        public static int Dy(this Direction d)
        {
            switch (d)
            {
                case Direction.Up: return 1;
                case Direction.Down: return -1;
                default: return 0;
            }
        }

        public static Direction Opposite(this Direction d) => (Direction)(((int)d + 2) & 3);
        public static Direction TurnRight(this Direction d) => (Direction)(((int)d + 1) & 3);
        public static Direction TurnLeft(this Direction d) => (Direction)(((int)d + 3) & 3);

        public static bool TryFromDelta(int dx, int dy, out Direction direction)
        {
            if (dx == 0 && dy == 1) { direction = Direction.Up; return true; }
            if (dx == 1 && dy == 0) { direction = Direction.Right; return true; }
            if (dx == 0 && dy == -1) { direction = Direction.Down; return true; }
            if (dx == -1 && dy == 0) { direction = Direction.Left; return true; }
            direction = Direction.Up;
            return false;
        }

        public static Direction FromDelta(int dx, int dy)
        {
            if (!TryFromDelta(dx, dy, out var d))
                throw new ArgumentException($"({dx},{dy}) is not a unit orthogonal step.");
            return d;
        }
    }
}
