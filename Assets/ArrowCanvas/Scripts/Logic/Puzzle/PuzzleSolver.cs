using System.Collections.Generic;

namespace ArrowCanvas.Puzzle
{
    public sealed class SolveResult
    {
        public bool Solvable;
        /// <summary>A complete removal sequence of arrow ids (only complete when <see cref="Solvable"/>).</summary>
        public int[] SolutionIds;
        /// <summary>Indices of arrows that can never escape (part of, or behind, a blocking cycle / obstacle).</summary>
        public int[] DeadlockedIndices;
        public int RemainingAtStart;
        public int InitiallyFree;
        public int DependencyEdges;
        /// <summary>Longest chain of arrows that must escape one after another (1 = no dependencies).</summary>
        public int LongestChain;
    }

    /// <summary>
    /// Standalone solver. Because escapes only ever free cells (removals are monotonic), an arrow that is removable
    /// stays removable, so a board is solvable exactly when its "is blocked by" graph is acyclic and no ray hits an
    /// obstacle. The solver therefore runs Kahn's topological sort over the dependency graph in O(arrows + edges).
    /// </summary>
    public static class PuzzleSolver
    {
        public static void GetRemovable(BoardModel board, List<int> result)
        {
            result.Clear();
            for (int i = 0; i < board.ArrowCount; i++)
            {
                if (board.IsRemoved(i)) continue;
                if (MoveValidator.Evaluate(board, i).CanEscape) result.Add(i);
            }
        }

        /// <summary>
        /// Builds blockers[i] = every remaining arrow on arrow i's exit ray. Removed arrows have null lists.
        /// </summary>
        public static List<int>[] BuildBlockers(BoardModel board, out bool[] obstacleBlocked)
        {
            int n = board.ArrowCount;
            var blockers = new List<int>[n];
            obstacleBlocked = new bool[n];
            var tmp = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (board.IsRemoved(i)) continue;
                MoveValidator.CollectRayBlockers(board, i, tmp);
                blockers[i] = new List<int>(tmp);
                obstacleBlocked[i] = MoveValidator.RayHitsObstacle(board, i);
            }
            return blockers;
        }

        public static SolveResult Solve(BoardModel board)
        {
            int n = board.ArrowCount;
            var blockers = BuildBlockers(board, out var obstacleBlocked);
            var dependents = new List<int>[n];
            var pending = new int[n];
            var depth = new int[n];
            int remaining = 0, edges = 0, initiallyFree = 0;

            for (int i = 0; i < n; i++)
            {
                if (blockers[i] == null) continue;
                remaining++;
                bool selfBlocked = false;
                foreach (int b in blockers[i])
                {
                    if (b == i) { selfBlocked = true; continue; }
                    (dependents[b] ??= new List<int>()).Add(i);
                    edges++;
                }
                pending[i] = blockers[i].Count + (obstacleBlocked[i] || selfBlocked ? 1 : 0);
                if (pending[i] == 0) initiallyFree++;
            }

            // Deterministic queue: always take the lowest index available.
            var ready = new SortedSet<int>();
            for (int i = 0; i < n; i++)
                if (blockers[i] != null && pending[i] == 0) { ready.Add(i); depth[i] = 1; }

            var order = new List<int>(remaining);
            while (ready.Count > 0)
            {
                int a = ready.Min;
                ready.Remove(a);
                order.Add(a);
                var deps = dependents[a];
                if (deps == null) continue;
                foreach (int d in deps)
                {
                    if (depth[a] + 1 > depth[d]) depth[d] = depth[a] + 1;
                    if (--pending[d] == 0) ready.Add(d);
                }
            }

            int longest = 0;
            foreach (int a in order) if (depth[a] > longest) longest = depth[a];

            var dead = new List<int>();
            if (order.Count < remaining)
            {
                var done = new bool[n];
                foreach (int a in order) done[a] = true;
                for (int i = 0; i < n; i++) if (blockers[i] != null && !done[i]) dead.Add(i);
            }

            var ids = new int[order.Count];
            for (int i = 0; i < ids.Length; i++) ids[i] = board.GetArrow(order[i]).Id;

            return new SolveResult
            {
                Solvable = dead.Count == 0,
                SolutionIds = ids,
                DeadlockedIndices = dead.ToArray(),
                RemainingAtStart = remaining,
                InitiallyFree = initiallyFree,
                DependencyEdges = edges,
                LongestChain = longest
            };
        }

        /// <summary>
        /// Returns a safe next move (any removable arrow is safe because removals never add blockers), preferring the
        /// arrow that directly unblocks the most others. Returns -1 when no move exists (cleared or deadlocked).
        /// </summary>
        public static int FindHint(BoardModel board)
        {
            int best = -1, bestScore = -1;
            var tmp = new List<int>();
            var unblocks = new int[board.ArrowCount];
            for (int i = 0; i < board.ArrowCount; i++)
            {
                if (board.IsRemoved(i)) continue;
                var r = MoveValidator.Evaluate(board, i);
                if (!r.CanEscape && r.Reason == MoveBlockReason.Arrow) unblocks[r.BlockerIndex]++;
            }
            for (int i = 0; i < board.ArrowCount; i++)
            {
                if (board.IsRemoved(i)) continue;
                if (!MoveValidator.Evaluate(board, i).CanEscape) continue;
                int score = unblocks[i];
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        /// <summary>Simulates the given id sequence on a clone. True if every move is legal and the board clears.</summary>
        public static bool VerifySequence(BoardModel board, IReadOnlyList<int> ids)
        {
            var sim = board.Clone();
            foreach (var id in ids)
            {
                int index = sim.IndexOfId(id);
                if (index < 0 || !sim.TryRemove(index, out _)) return false;
            }
            return sim.IsCleared;
        }
    }
}
