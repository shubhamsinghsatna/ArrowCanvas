using System;
using System.Collections.Generic;
using System.Text;
using ArrowCanvas.Common;

namespace ArrowCanvas.Puzzle
{
    public sealed class GeneratorSettings
    {
        public int Width = 8;
        public int Height = 10;
        /// <summary>Allowed cells (row-major, y=0 bottom). Null = whole board.</summary>
        public bool[] Mask;
        public int MinLength = 2;
        public int MaxLength = 5;
        /// <summary>Chance (percent) of turning at each body growth step.</summary>
        public int TurnPercent = 30;
        /// <summary>Generation stops once this percentage of allowed cells is covered.</summary>
        public int TargetFillPercent = 80;
        /// <summary>Candidates below this fill are rejected.</summary>
        public int MinFillPercent = 50;
        public int MinArrows = 2;
        public int MaxArrows = 400;
        public int MinLongestChain = 1;
        public int MaxLongestChain = 1000;
        public int MinInitialFreePercent = 0;
        public int MaxInitialFreePercent = 100;
        /// <summary>Percent chance that a head prefers pointing towards its nearest edge (shorter rays = easier).</summary>
        public int OutwardBiasPercent = 0;
        /// <summary>Allow growing existing tails into leftover holes (improves silhouette coverage).</summary>
        public bool FillHolesWithTailExtension = true;
        public int MaxAttempts = 12;
        public int ThemeCount = 5;

        public GeneratorSettings Clone() => (GeneratorSettings)MemberwiseClone();

        public int AllowedCellCount()
        {
            if (Mask == null) return Width * Height;
            int n = 0;
            foreach (var b in Mask) if (b) n++;
            return n;
        }
    }

    public sealed class GenerationResult
    {
        public bool Success;
        public List<ArrowPath> Arrows = new List<ArrowPath>();
        /// <summary>Known valid removal order (arrow ids), the reverse of construction order.</summary>
        public int[] RemovalOrder = Array.Empty<int>();
        public DifficultyReport Difficulty;
        public int FillPercent;
        public int AttemptsUsed;
        public string Diagnostics = string.Empty;
    }

    /// <summary>
    /// Reverse-construction generator.
    /// Arrows are inserted one by one into a maintained removal order. A new arrow N may be inserted at position p
    /// when every arrow on N's exit ray is removed before N and every arrow whose ray crosses N's body is removed
    /// after N. Appending with an empty ray is the classic "exit ray clear in the current construction state" case;
    /// the generalisation lets later arrows fill pockets whose rays were already crossed, giving dense boards and
    /// recognisable silhouettes while always keeping a known valid removal sequence. The result is re-checked by the
    /// real gameplay solver. Integer-only arithmetic and <see cref="DeterministicRandom"/> make it reproducible.
    /// </summary>
    public static class LevelGenerator
    {
        public const int Version = 1;

        public static GenerationResult Generate(GeneratorSettings settings, ulong seed)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (settings.Mask != null && settings.Mask.Length != settings.Width * settings.Height)
                throw new ArgumentException("Mask length must equal Width * Height.");

            var rng = new DeterministicRandom(seed);
            var diagnostics = new StringBuilder();
            GenerationResult best = null;
            int bestPenalty = int.MaxValue;

            for (int attempt = 1; attempt <= Math.Max(1, settings.MaxAttempts); attempt++)
            {
                var builder = new Builder(settings, rng);
                builder.Build();
                var candidate = builder.ToResult();
                candidate.AttemptsUsed = attempt;
                int penalty = Penalty(settings, candidate, out string reason);
                if (penalty == 0)
                {
                    candidate.Success = true;
                    candidate.Diagnostics = diagnostics.Append($"attempt {attempt}: accepted").ToString();
                    return candidate;
                }
                diagnostics.Append($"attempt {attempt}: rejected ({reason}); ");
                if (penalty < bestPenalty && candidate.Arrows.Count > 0)
                {
                    bestPenalty = penalty;
                    best = candidate;
                }
            }

            best ??= new GenerationResult();
            best.Success = false;
            best.AttemptsUsed = settings.MaxAttempts;
            best.Diagnostics = diagnostics.ToString();
            return best;
        }

        private static int Penalty(GeneratorSettings s, GenerationResult r, out string reason)
        {
            var d = r.Difficulty;
            int penalty = 0;
            var sb = new StringBuilder();
            if (r.Arrows.Count == 0) { reason = "empty"; return int.MaxValue; }
            if (r.RemovalOrder.Length != r.Arrows.Count) { reason = "solver failed"; return int.MaxValue - 1; }
            if (r.FillPercent < s.MinFillPercent) { penalty += (s.MinFillPercent - r.FillPercent) * 10; sb.Append($"fill {r.FillPercent}% "); }
            if (d.arrowCount < s.MinArrows) { penalty += (s.MinArrows - d.arrowCount) * 10; sb.Append($"arrows {d.arrowCount} "); }
            if (d.arrowCount > s.MaxArrows) { penalty += (d.arrowCount - s.MaxArrows) * 10; sb.Append($"arrows {d.arrowCount} "); }
            if (d.longestChain < s.MinLongestChain) { penalty += (s.MinLongestChain - d.longestChain) * 20; sb.Append($"chain {d.longestChain} "); }
            if (d.longestChain > s.MaxLongestChain) { penalty += (d.longestChain - s.MaxLongestChain) * 20; sb.Append($"chain {d.longestChain} "); }
            int freePct = d.arrowCount > 0 ? d.initiallyFree * 100 / d.arrowCount : 0;
            if (freePct < s.MinInitialFreePercent) { penalty += (s.MinInitialFreePercent - freePct) * 3; sb.Append($"free {freePct}% "); }
            if (freePct > s.MaxInitialFreePercent) { penalty += (freePct - s.MaxInitialFreePercent) * 3; sb.Append($"free {freePct}% "); }
            reason = sb.ToString().Trim();
            return penalty;
        }

        /// <summary>Single construction attempt.</summary>
        private sealed class Builder
        {
            private readonly GeneratorSettings _s;
            private readonly DeterministicRandom _rng;
            private readonly int _w, _h;
            private readonly bool[] _allowed;
            private readonly int[] _occ;                 // arrow index or -1
            private readonly List<int>[] _rayCover;      // arrows whose exit ray passes through each cell
            private readonly int[] _failures;
            private readonly List<List<GridPos>> _bodies = new List<List<GridPos>>();
            private readonly List<Direction> _dirs = new List<Direction>();
            private readonly List<int> _order = new List<int>(); // index 0 escapes last, last element escapes first
            private int[] _rank = new int[64];
            private int _covered;
            private readonly int _allowedCount;

            public Builder(GeneratorSettings s, DeterministicRandom rng)
            {
                _s = s;
                _rng = rng;
                _w = s.Width;
                _h = s.Height;
                int n = _w * _h;
                _allowed = new bool[n];
                _occ = new int[n];
                _rayCover = new List<int>[n];
                _failures = new int[n];
                for (int i = 0; i < n; i++)
                {
                    _allowed[i] = s.Mask == null || s.Mask[i];
                    _occ[i] = -1;
                }
                _allowedCount = s.AllowedCellCount();
            }

            private bool InBounds(GridPos p) => p.X >= 0 && p.Y >= 0 && p.X < _w && p.Y < _h;
            private int Idx(GridPos p) => p.Y * _w + p.X;
            private bool IsFreeAllowed(GridPos p) => InBounds(p) && _allowed[Idx(p)] && _occ[Idx(p)] < 0;

            public void Build()
            {
                int target = _allowedCount * _s.TargetFillPercent / 100;
                var candidates = new List<int>();
                while (_covered < target && _bodies.Count < _s.MaxArrows)
                {
                    candidates.Clear();
                    for (int i = 0; i < _occ.Length; i++)
                        if (_allowed[i] && _occ[i] < 0 && _failures[i] < 3) candidates.Add(i);
                    if (candidates.Count == 0) break;

                    // Most-constrained-first: sample a few cells and take the one with the fewest free neighbours,
                    // so pockets get filled before they become unreachable.
                    int pick = -1, pickScore = int.MaxValue;
                    int samples = Math.Min(6, candidates.Count);
                    for (int k = 0; k < samples; k++)
                    {
                        int c = candidates[_rng.Next(candidates.Count)];
                        int score = FreeNeighbours(new GridPos(c % _w, c / _w)) * 4 + _rng.Next(4);
                        if (score < pickScore) { pickScore = score; pick = c; }
                    }

                    var cell = new GridPos(pick % _w, pick / _w);
                    if (FreeNeighbours(cell) == 0 || !TryPlaceArrowAt(cell)) _failures[pick]++;
                }

                if (_s.FillHolesWithTailExtension) ExtendTailsIntoHoles();
            }

            private int FreeNeighbours(GridPos p)
            {
                int n = 0;
                foreach (var d in Directions.All) if (IsFreeAllowed(p.Step(d))) n++;
                return n;
            }

            private bool TryPlaceArrowAt(GridPos head)
            {
                var dirs = new List<Direction>(Directions.All);
                _rng.Shuffle(dirs);
                if (_s.OutwardBiasPercent > 0 && _rng.Chance(_s.OutwardBiasPercent))
                {
                    var outward = NearestEdgeDirection(head);
                    dirs.Remove(outward);
                    dirs.Insert(0, outward);
                }

                foreach (var d in dirs)
                {
                    var second = head.Step(d.Opposite());
                    if (!IsFreeAllowed(second)) continue;
                    if (HeadIsAmbiguous(head, d)) continue;

                    // Bias towards the upper half of the length range so boards are not dominated by stubs.
                    int lower = Math.Max(_s.MinLength, (_s.MinLength + _s.MaxLength) / 2);
                    int targetLength = _rng.Chance(25) ? _rng.Range(_s.MinLength, _s.MaxLength + 1) : _rng.Range(lower, _s.MaxLength + 1);
                    var body = GrowBody(head, d, targetLength); // head first
                    if (body.Count < _s.MinLength) continue;

                    // Try progressively shorter bodies: removing cells from the tail can only relax the constraints.
                    while (body.Count >= Math.Max(2, _s.MinLength))
                    {
                        if (TailIsAmbiguous(body)) { body.RemoveAt(body.Count - 1); continue; }
                        if (TryCommit(body, d)) return true;
                        body.RemoveAt(body.Count - 1);
                    }
                }
                return false;
            }

            private Direction NearestEdgeDirection(GridPos p)
            {
                int left = p.X, right = _w - 1 - p.X, down = p.Y, up = _h - 1 - p.Y;
                int min = Math.Min(Math.Min(left, right), Math.Min(down, up));
                if (min == up) return Direction.Up;
                if (min == right) return Direction.Right;
                if (min == down) return Direction.Down;
                return Direction.Left;
            }

            /// <summary>Grows a body from the head backwards. Returned list is ordered head -> tail.</summary>
            private List<GridPos> GrowBody(GridPos head, Direction headDir, int targetLength)
            {
                var body = new List<GridPos> { head, head.Step(headDir.Opposite()) };
                var growDir = headDir.Opposite();
                var options = new Direction[3];
                while (body.Count < targetLength)
                {
                    var current = body[body.Count - 1];
                    bool turnFirst = _rng.Chance(_s.TurnPercent);
                    bool leftFirst = _rng.Chance(50);
                    var straight = growDir;
                    var l = growDir.TurnLeft();
                    var r = growDir.TurnRight();
                    if (turnFirst)
                    {
                        options[0] = leftFirst ? l : r;
                        options[1] = leftFirst ? r : l;
                        options[2] = straight;
                    }
                    else
                    {
                        options[0] = straight;
                        options[1] = leftFirst ? l : r;
                        options[2] = leftFirst ? r : l;
                    }

                    bool grown = false;
                    foreach (var o in options)
                    {
                        var next = current.Step(o);
                        if (!IsFreeAllowed(next) || body.Contains(next) || OnRay(head, headDir, next)) continue;
                        body.Add(next);
                        growDir = o;
                        grown = true;
                        break;
                    }
                    if (!grown) break;
                }
                return body;
            }

            private static bool OnRay(GridPos head, Direction d, GridPos p)
            {
                switch (d)
                {
                    case Direction.Up: return p.X == head.X && p.Y > head.Y;
                    case Direction.Down: return p.X == head.X && p.Y < head.Y;
                    case Direction.Right: return p.Y == head.Y && p.X > head.X;
                    default: return p.Y == head.Y && p.X < head.X;
                }
            }

            private bool HeadIsAmbiguous(GridPos head, Direction d)
            {
                var ahead = head.Step(d);
                if (!InBounds(ahead)) return false;
                int occ = _occ[Idx(ahead)];
                if (occ < 0) return false;
                var other = _bodies[occ];
                return other[0] == ahead && other.Count > 1 && Dir(other[0], other[1]) == d;
            }

            /// <summary>Body ordered head->tail. Checks the cell behind the tail is not a collinear arrowhead.</summary>
            private bool TailIsAmbiguous(List<GridPos> bodyHeadFirst)
            {
                var tail = bodyHeadFirst[bodyHeadFirst.Count - 1];
                var beforeTail = bodyHeadFirst[bodyHeadFirst.Count - 2];
                var forward = Dir(tail, beforeTail);
                var behind = tail.Step(forward.Opposite());
                if (!InBounds(behind)) return false;
                int occ = _occ[Idx(behind)];
                if (occ < 0) return false;
                var other = _bodies[occ];
                return other[other.Count - 1] == behind && _dirs[occ] == forward;
            }

            private static Direction Dir(GridPos from, GridPos to) => Directions.FromDelta(to.X - from.X, to.Y - from.Y);

            private bool TryCommit(List<GridPos> bodyHeadFirst, Direction d)
            {
                var head = bodyHeadFirst[0];
                // Arrows on our exit ray must escape before us => our rank < their ranks.
                int minRay = _order.Count;
                var p = head.Step(d);
                while (InBounds(p))
                {
                    int occ = _occ[Idx(p)];
                    if (occ >= 0 && _rank[occ] < minRay) minRay = _rank[occ];
                    p = p.Step(d);
                }
                // Arrows whose rays cross our body must escape after us => our rank > their ranks.
                int maxCover = -1;
                foreach (var c in bodyHeadFirst)
                {
                    var list = _rayCover[Idx(c)];
                    if (list == null) continue;
                    foreach (int a in list) if (_rank[a] > maxCover) maxCover = _rank[a];
                }
                if (maxCover >= minRay) return false;

                int position = _rng.Range(maxCover + 1, minRay + 1);
                int index = _bodies.Count;
                var tailFirst = new List<GridPos>(bodyHeadFirst);
                tailFirst.Reverse();
                _bodies.Add(tailFirst);
                _dirs.Add(d);
                foreach (var c in tailFirst) _occ[Idx(c)] = index;
                _covered += tailFirst.Count;

                p = head.Step(d);
                while (InBounds(p))
                {
                    (_rayCover[Idx(p)] ??= new List<int>()).Add(index);
                    p = p.Step(d);
                }

                _order.Insert(position, index);
                if (_rank.Length < _bodies.Count) Array.Resize(ref _rank, _rank.Length * 2);
                for (int i = 0; i < _order.Count; i++) _rank[_order[i]] = i;
                return true;
            }

            private void ExtendTailsIntoHoles()
            {
                int maxLen = _s.MaxLength + 1;
                bool changed = true;
                int guard = 0;
                var cells = new List<int>();
                while (changed && guard++ < 64)
                {
                    changed = false;
                    cells.Clear();
                    for (int i = 0; i < _occ.Length; i++) if (_allowed[i] && _occ[i] < 0) cells.Add(i);
                    _rng.Shuffle(cells);
                    foreach (int ci in cells)
                    {
                        if (_occ[ci] >= 0) continue;
                        var c = new GridPos(ci % _w, ci / _w);
                        foreach (var d in Directions.All)
                        {
                            var n = c.Step(d);
                            if (!InBounds(n)) continue;
                            int t = _occ[Idx(n)];
                            if (t < 0) continue;
                            var body = _bodies[t];
                            if (body[0] != n || body.Count >= maxLen) continue;

                            // New first segment runs c -> n in direction d; the cell behind c must not be a collinear head.
                            var behind = c.Step(d.Opposite());
                            if (InBounds(behind))
                            {
                                int bo = _occ[Idx(behind)];
                                if (bo >= 0 && _bodies[bo][_bodies[bo].Count - 1] == behind && _dirs[bo] == d) continue;
                            }
                            // Every arrow whose ray crosses c must escape after t (also rejects t's own ray).
                            var cover = _rayCover[ci];
                            bool ok = true;
                            if (cover != null)
                                foreach (int a in cover)
                                    if (_rank[a] >= _rank[t]) { ok = false; break; }
                            if (!ok) continue;

                            body.Insert(0, c);
                            _occ[ci] = t;
                            _covered++;
                            changed = true;
                            break;
                        }
                    }
                }
            }

            public GenerationResult ToResult()
            {
                var result = new GenerationResult();
                int count = _bodies.Count;
                var themes = AssignThemes();
                for (int i = 0; i < count; i++)
                    result.Arrows.Add(new ArrowPath(i + 1, _bodies[i], _dirs[i], themes[i]));

                result.FillPercent = _allowedCount > 0 ? _covered * 100 / _allowedCount : 0;
                if (count == 0)
                {
                    result.Difficulty = new DifficultyReport();
                    return result;
                }

                var board = new BoardModel(_w, _h, result.Arrows);
                var removal = new int[count];
                for (int i = 0; i < count; i++) removal[i] = _order[count - 1 - i] + 1;
                // Independent verification with the real gameplay rules.
                bool constructedOk = PuzzleSolver.VerifySequence(board, removal);
                var solve = PuzzleSolver.Solve(board);
                result.RemovalOrder = constructedOk && solve.Solvable ? removal : Array.Empty<int>();
                result.Difficulty = DifficultyEvaluator.Evaluate(board, _allowedCount);
                return result;
            }

            /// <summary>Greedy colouring so touching arrows get different palette slots where possible.</summary>
            private int[] AssignThemes()
            {
                int count = _bodies.Count;
                int k = Math.Max(1, _s.ThemeCount);
                var themes = new int[count];
                var used = new int[k];
                for (int i = 0; i < count; i++)
                {
                    Array.Clear(used, 0, k);
                    foreach (var c in _bodies[i])
                    {
                        foreach (var d in Directions.All)
                        {
                            var n = c.Step(d);
                            if (!InBounds(n)) continue;
                            int o = _occ[Idx(n)];
                            if (o >= 0 && o < i) used[themes[o]]++;
                        }
                    }
                    int start = _rng.Next(k), chosen = start, least = int.MaxValue;
                    for (int j = 0; j < k; j++)
                    {
                        int t = (start + j) % k;
                        if (used[t] < least) { least = used[t]; chosen = t; }
                    }
                    themes[i] = chosen;
                }
                return themes;
            }
        }

        /// <summary>Wraps a generation result into a serializable level with derived metadata and checksum.</summary>
        public static LevelData ToLevelData(GenerationResult result, GeneratorSettings settings, string id, LevelMode mode,
            int levelNumber, DifficultyTier tier, int chapterIndex, long seed, string pictureId = "", string tutorialKey = "")
        {
            var level = new LevelData
            {
                generatorVersion = Version,
                id = id,
                mode = (int)mode,
                levelNumber = levelNumber,
                tier = (int)tier,
                chapterIndex = chapterIndex,
                width = settings.Width,
                height = settings.Height,
                seed = seed,
                pictureId = pictureId ?? string.Empty,
                pictureMask = settings.Mask != null ? MaskToString(settings.Mask) : string.Empty,
                tutorialKey = tutorialKey ?? string.Empty,
                difficulty = result.Difficulty,
                verifiedSolution = result.RemovalOrder
            };
            level.arrows = new ArrowData[result.Arrows.Count];
            for (int i = 0; i < result.Arrows.Count; i++) level.arrows[i] = LevelConversion.ToData(result.Arrows[i]);
            level.checksum = LevelChecksum.Compute(level);
            return level;
        }

        public static string MaskToString(bool[] mask)
        {
            var chars = new char[mask.Length];
            for (int i = 0; i < mask.Length; i++) chars[i] = mask[i] ? '1' : '0';
            return new string(chars);
        }
    }
}
