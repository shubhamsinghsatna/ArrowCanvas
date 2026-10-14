using System.Collections.Generic;
using ArrowCanvas.Puzzle;
using NUnit.Framework;

namespace ArrowCanvas.Tests
{
    public static class TestBoards
    {
        public static ArrowPath A(int id, Direction head, params int[] xy)
        {
            var cells = new GridPos[xy.Length / 2];
            for (int i = 0; i < cells.Length; i++) cells[i] = new GridPos(xy[i * 2], xy[i * 2 + 1]);
            return new ArrowPath(id, cells, head);
        }

        public static LevelData Level(int w, int h, params ArrowPath[] arrows)
        {
            var level = new LevelData { id = "test", width = w, height = h, arrows = new ArrowData[arrows.Length] };
            for (int i = 0; i < arrows.Length; i++) level.arrows[i] = LevelConversion.ToData(arrows[i]);
            return level;
        }
    }

    public class PuzzleLogicTests
    {
        [Test]
        public void StraightArrow_WithClearRay_Escapes()
        {
            var board = new BoardModel(5, 5, new[] { TestBoards.A(1, Direction.Up, 2, 0, 2, 1, 2, 2) });
            Assert.IsTrue(board.TryRemove(0, out var r));
            Assert.IsTrue(r.CanEscape);
            Assert.AreEqual(2, r.FreeDistance);
            Assert.IsTrue(board.IsCleared);
            Assert.AreEqual(BoardModel.Empty, board.OccupantAt(2, 1), "occupancy must be cleared atomically");
        }

        [Test]
        public void CurvedArrow_UsesHeadDirectionOnly()
        {
            // L-shaped body; head points right with nothing on the row to its right.
            var curved = TestBoards.A(1, Direction.Right, 0, 3, 0, 2, 1, 2, 2, 2);
            var below = TestBoards.A(2, Direction.Down, 4, 4, 4, 3); // beside, not in the ray
            var board = new BoardModel(5, 5, new[] { curved, below });
            Assert.IsTrue(board.Evaluate(0).CanEscape);
        }

        [Test]
        public void BlockedArrow_StaysAndReportsFirstBlocker()
        {
            var blocked = TestBoards.A(1, Direction.Up, 1, 0, 1, 1);
            var near = TestBoards.A(2, Direction.Right, 0, 3, 1, 3, 2, 3);
            var far = TestBoards.A(3, Direction.Left, 2, 4, 1, 4);
            var board = new BoardModel(4, 5, new[] { blocked, near, far });
            Assert.IsFalse(board.TryRemove(0, out var r));
            Assert.AreEqual(MoveBlockReason.Arrow, r.Reason);
            Assert.AreEqual(1, r.BlockerIndex, "nearest arrow along the ray is reported");
            Assert.AreEqual(new GridPos(1, 3), r.BlockCell);
            Assert.AreEqual(1, r.FreeDistance);
            Assert.IsFalse(board.IsRemoved(0));
            Assert.AreEqual(3, board.RemainingCount);
            Assert.AreEqual(0, board.OccupantAt(1, 1), "a blocked tap must not corrupt the board");
        }

        [Test]
        public void Evaluate_DoesNotMutateState()
        {
            var board = new BoardModel(4, 4, new[] { TestBoards.A(1, Direction.Up, 0, 0, 0, 1) });
            for (int i = 0; i < 5; i++) board.Evaluate(0);
            Assert.AreEqual(1, board.RemainingCount);
            Assert.AreEqual(0, board.OccupantAt(0, 1));
        }

        [Test]
        public void HeadOnBoundary_EscapesImmediately()
        {
            var board = new BoardModel(4, 4, new[] { TestBoards.A(1, Direction.Right, 2, 1, 3, 1) });
            var r = board.Evaluate(0);
            Assert.IsTrue(r.CanEscape);
            Assert.AreEqual(0, r.FreeDistance);
        }

        [Test]
        public void Validator_RejectsHeadDirectionMismatch()
        {
            var level = TestBoards.Level(5, 5, TestBoards.A(1, Direction.Left, 0, 0, 0, 1));
            var report = LevelValidator.Validate(level);
            Assert.IsFalse(report.IsValid);
            StringAssert.Contains("head direction", report.ToString());
        }

        [Test]
        public void Validator_RejectsOutOfBounds()
        {
            var level = TestBoards.Level(3, 3, TestBoards.A(1, Direction.Up, 2, 1, 3, 1));
            Assert.IsFalse(LevelValidator.Validate(level).IsValid);
        }

        [Test]
        public void Validator_RejectsSelfIntersection()
        {
            var level = TestBoards.Level(5, 5, TestBoards.A(1, Direction.Up, 1, 1, 2, 1, 2, 2, 1, 2, 1, 1, 1, 2));
            var report = LevelValidator.Validate(level);
            Assert.IsFalse(report.IsValid);
            StringAssert.Contains("self-intersection", report.ToString());
        }

        [Test]
        public void Validator_RejectsBodyOverlap()
        {
            var level = TestBoards.Level(5, 5,
                TestBoards.A(1, Direction.Up, 1, 0, 1, 1),
                TestBoards.A(2, Direction.Right, 0, 1, 1, 1, 2, 1));
            var report = LevelValidator.Validate(level);
            Assert.IsFalse(report.IsValid);
            StringAssert.Contains("overlaps", report.ToString());
        }

        [Test]
        public void Validator_RejectsZeroLengthAndNonAdjacentCells()
        {
            Assert.IsFalse(LevelValidator.Validate(TestBoards.Level(5, 5, TestBoards.A(1, Direction.Up, 2, 2))).IsValid);
            Assert.IsFalse(LevelValidator.Validate(TestBoards.Level(5, 5, TestBoards.A(1, Direction.Up, 2, 0, 2, 2))).IsValid);
        }

        [Test]
        public void Validator_RejectsExitRayThroughOwnBody()
        {
            // Hook-shaped arrow: the head points down (matching its last segment) straight back at its own tail.
            var level = TestBoards.Level(5, 7, TestBoards.A(1, Direction.Down, 1, 1, 2, 1, 2, 2, 2, 3, 2, 4, 2, 5, 1, 5, 1, 4));
            var report = LevelValidator.Validate(level);
            Assert.IsFalse(report.IsValid);
            Assert.AreEqual(1, report.Errors.Count, report.ToString());
            StringAssert.Contains("own body", report.ToString());
        }

        [Test]
        public void Solver_EnumeratesMultipleValidMoves()
        {
            var board = new BoardModel(5, 5, new[]
            {
                TestBoards.A(1, Direction.Up, 0, 0, 0, 1),
                TestBoards.A(2, Direction.Down, 4, 4, 4, 3),
                TestBoards.A(3, Direction.Right, 1, 2, 2, 2)
            });
            var free = new List<int>();
            PuzzleSolver.GetRemovable(board, free);
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, free);
        }

        [Test]
        public void Solver_DetectsDeadlockCycle()
        {
            // Two arrows facing each other's bodies: each blocks the other forever.
            var board = new BoardModel(5, 5, new[]
            {
                TestBoards.A(1, Direction.Right, 0, 2, 1, 2),
                TestBoards.A(2, Direction.Left, 4, 2, 3, 2)
            });
            var result = PuzzleSolver.Solve(board);
            Assert.IsFalse(result.Solvable);
            Assert.AreEqual(2, result.DeadlockedIndices.Length);
            Assert.AreEqual(-1, PuzzleSolver.FindHint(board), "no hint may be offered on a deadlocked board");
        }

        [Test]
        public void Solver_FindsCompleteSolution_AndVerifiesIt()
        {
            var board = new BoardModel(6, 6, new[]
            {
                TestBoards.A(1, Direction.Up, 2, 0, 2, 1, 2, 2),
                TestBoards.A(2, Direction.Right, 1, 4, 2, 4, 3, 4),
                TestBoards.A(3, Direction.Up, 5, 0, 5, 1, 5, 2, 5, 3),
                TestBoards.A(4, Direction.Down, 4, 5, 4, 4)
            });
            var result = PuzzleSolver.Solve(board);
            Assert.IsTrue(result.Solvable);
            Assert.AreEqual(4, result.SolutionIds.Length);
            Assert.IsTrue(PuzzleSolver.VerifySequence(board, result.SolutionIds));
            Assert.AreEqual(4, board.RemainingCount, "solving works on a clone");
            Assert.GreaterOrEqual(result.LongestChain, 2);
        }

        [Test]
        public void Solver_EvaluatesMidLevelState()
        {
            var board = new BoardModel(5, 6, new[]
            {
                TestBoards.A(1, Direction.Up, 2, 0, 2, 1, 2, 2),
                TestBoards.A(2, Direction.Right, 1, 4, 2, 4, 3, 4)
            });
            board.ApplyRemovedIds(new[] { 2 });
            Assert.IsTrue(board.Evaluate(0).CanEscape);
            Assert.IsTrue(PuzzleSolver.Solve(board).Solvable);
        }

        [Test]
        public void Hint_IsAlwaysCurrentlyRemovable()
        {
            var board = new BoardModel(6, 6, new[]
            {
                TestBoards.A(1, Direction.Up, 2, 0, 2, 1, 2, 2),
                TestBoards.A(2, Direction.Right, 1, 4, 2, 4, 3, 4),
                TestBoards.A(3, Direction.Left, 5, 0, 4, 0)
            });
            while (!board.IsCleared)
            {
                int hint = PuzzleSolver.FindHint(board);
                Assert.GreaterOrEqual(hint, 0);
                Assert.IsTrue(board.TryRemove(hint, out _));
            }
        }

        [Test]
        public void Removal_IsMonotonic_NeverAddsBlockers()
        {
            var level = Content.CampaignBuilder.Build(30, null);
            var board = LevelConversion.CreateBoard(level);
            var solution = PuzzleSolver.Solve(board).SolutionIds;
            foreach (var id in solution)
            {
                var before = new bool[board.ArrowCount];
                for (int i = 0; i < board.ArrowCount; i++) before[i] = !board.IsRemoved(i) && board.Evaluate(i).CanEscape;
                Assert.IsTrue(board.TryRemove(board.IndexOfId(id), out _));
                for (int i = 0; i < board.ArrowCount; i++)
                    if (before[i] && !board.IsRemoved(i)) Assert.IsTrue(board.Evaluate(i).CanEscape, "a free arrow became blocked");
            }
        }
    }
}
