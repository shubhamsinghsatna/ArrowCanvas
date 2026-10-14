using System.Collections.Generic;
using ArrowCanvas.Puzzle;

namespace ArrowCanvas.Content
{
    /// <summary>Hand-authored introductory boards (levels 1-3) plus three Phase 1 demo puzzles.</summary>
    public static class TutorialLevels
    {
        public static bool IsHandAuthored(int levelNumber) => levelNumber >= 1 && levelNumber <= 3;

        public static List<ArrowPath> Arrows(int levelNumber, out int width, out int height)
        {
            var list = new List<ArrowPath>();
            switch (levelNumber)
            {
                case 1: // Every arrow is free: learn to tap.
                    width = 5; height = 6;
                    list.Add(A(1, Direction.Up, 0, 1, 1, 1, 2, 1, 3));
                    list.Add(A(2, Direction.Right, 1, 2, 4, 3, 4));
                    list.Add(A(3, Direction.Down, 2, 3, 2, 3, 1, 3, 0));
                    break;
                case 2: // One arrow waits for another.
                    width = 5; height = 6;
                    list.Add(A(1, Direction.Up, 0, 2, 0, 2, 1, 2, 2));
                    list.Add(A(2, Direction.Right, 1, 1, 4, 2, 4, 3, 4));
                    list.Add(A(3, Direction.Up, 2, 0, 0, 0, 1, 0, 2));
                    list.Add(A(4, Direction.Down, 3, 4, 2, 4, 1));
                    break;
                case 3: // Curved bodies follow their head.
                    width = 6; height = 7;
                    list.Add(A(1, Direction.Up, 0, 0, 0, 1, 0, 1, 1, 1, 2));
                    list.Add(A(2, Direction.Left, 1, 4, 1, 4, 2, 4, 3, 3, 3, 2, 3, 1, 3));
                    list.Add(A(3, Direction.Left, 2, 5, 6, 5, 5, 5, 4, 4, 4));
                    list.Add(A(4, Direction.Down, 3, 2, 6, 3, 6, 3, 5));
                    list.Add(A(5, Direction.Up, 4, 5, 0, 5, 1, 5, 2));
                    break;
                default:
                    width = 0; height = 0;
                    break;
            }
            return list;
        }

        /// <summary>Phase 1 demo puzzles (straight, curved, winding).</summary>
        public static List<ArrowPath> Demo(int index, out int width, out int height)
        {
            var list = new List<ArrowPath>();
            switch (index)
            {
                case 0:
                    return Arrows(2, out width, out height);
                case 1:
                    return Arrows(3, out width, out height);
                default:
                    width = 7; height = 8;
                    list.Add(A(1, Direction.Up, 0, 0, 0, 1, 0, 2, 0, 2, 1, 2, 2, 2, 3));
                    list.Add(A(2, Direction.Left, 1, 6, 5, 5, 5, 4, 5, 3, 5, 2, 5));
                    list.Add(A(3, Direction.Up, 2, 0, 2, 0, 3, 0, 4, 0, 5, 0, 6));
                    list.Add(A(4, Direction.Right, 3, 1, 7, 2, 7, 3, 7, 3, 6, 4, 6, 5, 6, 6, 6));
                    list.Add(A(5, Direction.Up, 4, 4, 0, 4, 1, 5, 1, 5, 2, 5, 3, 5, 4));
                    list.Add(A(6, Direction.Up, 0, 3, 2, 3, 3, 4, 3, 4, 4));
                    list.Add(A(7, Direction.Down, 1, 6, 4, 6, 3, 6, 2, 6, 1, 6, 0));
                    return list;
            }
        }

        private static ArrowPath A(int id, Direction head, int theme, params int[] xy)
        {
            var cells = new GridPos[xy.Length / 2];
            for (int i = 0; i < cells.Length; i++) cells[i] = new GridPos(xy[i * 2], xy[i * 2 + 1]);
            return new ArrowPath(id, cells, head, theme);
        }
    }
}
