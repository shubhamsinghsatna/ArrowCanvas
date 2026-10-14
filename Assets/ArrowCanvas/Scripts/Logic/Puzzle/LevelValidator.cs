using System.Collections.Generic;

namespace ArrowCanvas.Puzzle
{
    public sealed class ValidationReport
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public bool IsValid => Errors.Count == 0;
        public SolveResult Solve;

        public override string ToString() =>
            IsValid ? $"OK ({Warnings.Count} warnings)" : $"INVALID: {string.Join("; ", Errors)}";
    }

    /// <summary>Structural and solvability validation for level definitions.</summary>
    public static class LevelValidator
    {
        public const int MinBoardSize = 3;
        public const int MaxBoardSize = 32;

        public static ValidationReport Validate(LevelData level, bool requireSolvable = true)
        {
            var report = new ValidationReport();
            if (level == null) { report.Errors.Add("Level is null."); return report; }
            if (level.schemaVersion <= 0 || level.schemaVersion > LevelData.CurrentSchemaVersion)
                report.Errors.Add($"Unsupported schema version {level.schemaVersion}.");
            if (level.width < MinBoardSize || level.height < MinBoardSize || level.width > MaxBoardSize || level.height > MaxBoardSize)
            {
                report.Errors.Add($"Board size {level.width}x{level.height} outside {MinBoardSize}..{MaxBoardSize}.");
                return report;
            }
            if (level.arrows == null || level.arrows.Length == 0) { report.Errors.Add("Level has no arrows."); return report; }
            if (!string.IsNullOrEmpty(level.pictureMask) && level.pictureMask.Length != level.width * level.height)
                report.Errors.Add("Picture mask size does not match the board.");

            var occupancy = new int[level.width * level.height];
            for (int i = 0; i < occupancy.Length; i++) occupancy[i] = -1;
            var ids = new HashSet<int>();

            for (int i = 0; i + 1 < (level.obstacles?.Length ?? 0); i += 2)
            {
                int ox = level.obstacles[i], oy = level.obstacles[i + 1];
                if (ox < 0 || oy < 0 || ox >= level.width || oy >= level.height) report.Errors.Add($"Obstacle ({ox},{oy}) out of bounds.");
                else occupancy[oy * level.width + ox] = -2;
            }

            for (int a = 0; a < level.arrows.Length; a++)
            {
                var arrow = level.arrows[a];
                string tag = $"Arrow {arrow?.id}";
                if (arrow == null || arrow.path == null) { report.Errors.Add($"Arrow #{a} missing path."); continue; }
                if (!ids.Add(arrow.id)) report.Errors.Add($"{tag}: duplicate id.");
                if (arrow.path.Length % 2 != 0) { report.Errors.Add($"{tag}: odd coordinate count."); continue; }
                int n = arrow.path.Length / 2;
                if (n < 2) { report.Errors.Add($"{tag}: zero-length body (needs at least 2 cells)."); continue; }
                if (arrow.head < 0 || arrow.head > 3) { report.Errors.Add($"{tag}: invalid head direction {arrow.head}."); continue; }

                bool structural = true;
                var seen = new HashSet<long>();
                for (int c = 0; c < n; c++)
                {
                    int x = arrow.path[c * 2], y = arrow.path[c * 2 + 1];
                    if (x < 0 || y < 0 || x >= level.width || y >= level.height)
                    {
                        report.Errors.Add($"{tag}: cell ({x},{y}) out of bounds.");
                        structural = false;
                        continue;
                    }
                    if (!seen.Add(((long)x << 32) | (uint)y)) { report.Errors.Add($"{tag}: self-intersection at ({x},{y})."); structural = false; }
                    if (c > 0)
                    {
                        int px = arrow.path[c * 2 - 2], py = arrow.path[c * 2 - 1];
                        int d = System.Math.Abs(x - px) + System.Math.Abs(y - py);
                        if (d != 1) { report.Errors.Add($"{tag}: cells ({px},{py})->({x},{y}) are not adjacent."); structural = false; }
                    }
                    if (!level.MaskContains(x, y)) report.Warnings.Add($"{tag}: cell ({x},{y}) lies outside the picture mask.");
                    int idx = y * level.width + x;
                    if (occupancy[idx] == -2) { report.Errors.Add($"{tag}: overlaps obstacle at ({x},{y})."); structural = false; }
                    else if (occupancy[idx] >= 0 && occupancy[idx] != a) { report.Errors.Add($"{tag}: overlaps arrow {level.arrows[occupancy[idx]].id} at ({x},{y})."); structural = false; }
                    else occupancy[idx] = a;
                }
                if (!structural) continue;

                int hx = arrow.path[n * 2 - 2], hy = arrow.path[n * 2 - 1];
                int bx = arrow.path[n * 2 - 4], by = arrow.path[n * 2 - 3];
                if (!Directions.TryFromDelta(hx - bx, hy - by, out var segDir) || (int)segDir != arrow.head)
                    report.Errors.Add($"{tag}: head direction does not match the final segment.");

                // Forward exit ray must never cross the arrow's own body.
                var dir = (Direction)arrow.head;
                int rx = hx + dir.Dx(), ry = hy + dir.Dy();
                while (rx >= 0 && ry >= 0 && rx < level.width && ry < level.height)
                {
                    for (int c = 0; c < n; c++)
                        if (arrow.path[c * 2] == rx && arrow.path[c * 2 + 1] == ry)
                            report.Errors.Add($"{tag}: exit ray crosses its own body at ({rx},{ry}).");
                    rx += dir.Dx();
                    ry += dir.Dy();
                }
            }

            if (!string.IsNullOrEmpty(level.checksum) && !LevelChecksum.Matches(level))
                report.Errors.Add("Checksum mismatch: content was modified without recalculating the checksum.");

            if (!report.IsValid) return report;

            var board = LevelConversion.CreateBoard(level);
            report.Solve = PuzzleSolver.Solve(board);
            if (requireSolvable && !report.Solve.Solvable)
                report.Errors.Add($"Unsolvable: {report.Solve.DeadlockedIndices.Length} arrows deadlocked.");
            if (level.verifiedSolution != null && level.verifiedSolution.Length > 0 &&
                !PuzzleSolver.VerifySequence(board, level.verifiedSolution))
                report.Errors.Add("Stored verified solution does not clear the board.");
            if (AmbiguityCount(board) > 0)
                report.Warnings.Add($"{AmbiguityCount(board)} visually ambiguous head-to-tail joints.");
            return report;
        }

        /// <summary>
        /// Counts places where an arrowhead points straight into another arrow's tail whose first segment continues
        /// in the same direction - those two arrows read as a single line, which is visually ambiguous.
        /// </summary>
        public static int AmbiguityCount(BoardModel board)
        {
            int count = 0;
            for (int i = 0; i < board.ArrowCount; i++)
            {
                if (board.IsRemoved(i)) continue;
                var a = board.GetArrow(i);
                var ahead = a.Head.Step(a.HeadDirection);
                int occ = board.OccupantAt(ahead);
                if (occ < 0 || occ == i) continue;
                var other = board.GetArrow(occ);
                if (other.Tail == ahead && other.SegmentDirection(0) == a.HeadDirection) count++;
            }
            return count;
        }
    }
}
