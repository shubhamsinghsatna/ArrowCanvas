namespace ArrowCanvas.Puzzle
{
    /// <summary>
    /// Integer-only difficulty metrics (no floating point, so scores are identical on all devices).
    /// The score blends many signals; arrow count alone never determines difficulty.
    /// </summary>
    public static class DifficultyEvaluator
    {
        public static DifficultyReport Evaluate(BoardModel board, int playableCells = -1)
        {
            var solve = PuzzleSolver.Solve(board);
            int arrows = 0, cells = 0, turns = 0;
            for (int i = 0; i < board.ArrowCount; i++)
            {
                if (board.IsRemoved(i)) continue;
                var a = board.GetArrow(i);
                arrows++;
                cells += a.Length;
                turns += a.TurnCount;
            }

            int boardCells = board.Width * board.Height;
            int area = playableCells > 0 ? playableCells : boardCells;
            var r = new DifficultyReport
            {
                arrowCount = arrows,
                boardCells = boardCells,
                occupiedCells = cells,
                occupancyPercent = area > 0 ? cells * 100 / area : 0,
                visualDensityPercent = boardCells > 0 ? cells * 100 / boardCells : 0,
                averageLengthX100 = arrows > 0 ? cells * 100 / arrows : 0,
                averageTurnsX100 = arrows > 0 ? turns * 100 / arrows : 0,
                initiallyFree = solve.InitiallyFree,
                dependencyEdges = solve.DependencyEdges,
                longestChain = solve.LongestChain,
                distractors = arrows - solve.InitiallyFree
            };
            r.score = Score(r);
            return r;
        }

        public static int Score(DifficultyReport r)
        {
            if (r.arrowCount == 0) return 0;
            int freeRatio = r.initiallyFree * 100 / r.arrowCount;          // high = easy
            int distractorRatio = r.distractors * 100 / r.arrowCount;      // high = hard
            int edgesPerArrowX100 = r.dependencyEdges * 100 / r.arrowCount;
            int score = 0;
            score += r.arrowCount * 3;
            score += r.longestChain * 12;
            score += edgesPerArrowX100 / 4;
            score += distractorRatio / 2;
            score -= freeRatio / 4;
            score += r.averageTurnsX100 / 8;
            score += r.averageLengthX100 / 25;
            score += r.occupancyPercent / 3;
            return score < 0 ? 0 : score;
        }
    }
}
