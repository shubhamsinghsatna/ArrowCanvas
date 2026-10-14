using System;
using System.Collections.Generic;
using System.Text;
using ArrowCanvas.Common;

namespace ArrowCanvas.Puzzle
{
    public enum DifficultyTier
    {
        Beginner = 0,
        Intermediate = 1,
        Advanced = 2,
        Expert = 3,
        SpecialPicture = 4
    }

    public enum LevelMode
    {
        Campaign = 0,
        Daily = 1,
        Picture = 2,
        Demo = 3
    }

    /// <summary>
    /// Serialized level definition (schema documented in Docs/LEVEL_SCHEMA.md). Plain public fields so that both
    /// UnityEngine.JsonUtility and any other serializer can read it.
    /// </summary>
    [Serializable]
    public sealed class LevelData
    {
        public const int CurrentSchemaVersion = 1;

        public int schemaVersion = CurrentSchemaVersion;
        public int generatorVersion;
        public string id;
        public int mode;
        public int levelNumber;
        public int tier;
        public int chapterIndex = -1;
        public int width;
        public int height;
        public long seed;
        /// <summary>Picture id from the picture catalog, empty for normal levels.</summary>
        public string pictureId = string.Empty;
        /// <summary>Row-major silhouette mask, '1' = inside, rows from bottom (y=0) to top. Empty if no mask.</summary>
        public string pictureMask = string.Empty;
        /// <summary>Optional localization key for tutorial guidance shown when the level starts.</summary>
        public string tutorialKey = string.Empty;
        public ArrowData[] arrows = Array.Empty<ArrowData>();
        /// <summary>Obstacle cells as flattened x,y pairs. Version 1 content does not use obstacles.</summary>
        public int[] obstacles = Array.Empty<int>();
        public DifficultyReport difficulty = new DifficultyReport();
        /// <summary>Test/QA-only verified removal sequence (arrow ids). Gameplay never depends on it.</summary>
        public int[] verifiedSolution = Array.Empty<int>();
        public string checksum = string.Empty;

        public LevelMode Mode => (LevelMode)mode;
        public DifficultyTier Tier => (DifficultyTier)tier;
        public bool IsPicture => !string.IsNullOrEmpty(pictureId);

        public bool MaskContains(int x, int y)
        {
            if (string.IsNullOrEmpty(pictureMask)) return true;
            int i = y * width + x;
            return i >= 0 && i < pictureMask.Length && pictureMask[i] == '1';
        }
    }

    [Serializable]
    public sealed class ArrowData
    {
        public int id;
        /// <summary>Flattened x,y pairs ordered from tail to head.</summary>
        public int[] path = Array.Empty<int>();
        /// <summary><see cref="Direction"/> as int.</summary>
        public int head;
        /// <summary>Visual palette slot, purely cosmetic.</summary>
        public int theme;

        public int CellCount => path.Length / 2;
    }

    [Serializable]
    public sealed class DifficultyReport
    {
        public int arrowCount;
        public int boardCells;
        public int occupiedCells;
        public int occupancyPercent;
        public int averageLengthX100;
        public int averageTurnsX100;
        public int initiallyFree;
        public int dependencyEdges;
        public int longestChain;
        public int distractors;
        public int visualDensityPercent;
        public int score;
    }

    public static class LevelConversion
    {
        public static ArrowPath ToPath(ArrowData data)
        {
            var cells = new GridPos[data.path.Length / 2];
            for (int i = 0; i < cells.Length; i++) cells[i] = new GridPos(data.path[i * 2], data.path[i * 2 + 1]);
            return new ArrowPath(data.id, cells, (Direction)data.head, data.theme);
        }

        public static ArrowData ToData(ArrowPath path)
        {
            var flat = new int[path.Length * 2];
            for (int i = 0; i < path.Length; i++)
            {
                flat[i * 2] = path[i].X;
                flat[i * 2 + 1] = path[i].Y;
            }
            return new ArrowData { id = path.Id, path = flat, head = (int)path.HeadDirection, theme = path.Theme };
        }

        public static List<ArrowPath> ToPaths(LevelData level)
        {
            var list = new List<ArrowPath>(level.arrows.Length);
            foreach (var a in level.arrows) list.Add(ToPath(a));
            return list;
        }

        public static List<GridPos> ToObstacles(LevelData level)
        {
            var list = new List<GridPos>();
            if (level.obstacles == null) return list;
            for (int i = 0; i + 1 < level.obstacles.Length; i += 2) list.Add(new GridPos(level.obstacles[i], level.obstacles[i + 1]));
            return list;
        }

        /// <summary>Creates a board. Throws if geometry is invalid; use <see cref="LevelValidator"/> for diagnostics.</summary>
        public static BoardModel CreateBoard(LevelData level) =>
            new BoardModel(level.width, level.height, ToPaths(level), ToObstacles(level));
    }

    /// <summary>Content checksum over the gameplay-relevant geometry (ignores cosmetic theme and metadata).</summary>
    public static class LevelChecksum
    {
        public static string Compute(LevelData level)
        {
            var sb = new StringBuilder(256);
            sb.Append(level.width).Append('x').Append(level.height).Append('|');
            foreach (var a in level.arrows)
            {
                sb.Append(a.id).Append(':').Append(a.head).Append(':');
                for (int i = 0; i < a.path.Length; i++) sb.Append(a.path[i]).Append(',');
                sb.Append('|');
            }
            if (level.obstacles != null)
                for (int i = 0; i < level.obstacles.Length; i++) sb.Append(level.obstacles[i]).Append(';');
            return Fnv1a.Hex64(sb.ToString());
        }

        public static bool Matches(LevelData level) => string.Equals(level.checksum, Compute(level), StringComparison.Ordinal);
    }
}
