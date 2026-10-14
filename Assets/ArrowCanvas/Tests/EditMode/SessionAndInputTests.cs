using System.Collections.Generic;
using ArrowCanvas.Content;
using ArrowCanvas.Gameplay;
using ArrowCanvas.Puzzle;
using NUnit.Framework;
using UnityEngine;

namespace ArrowCanvas.Tests
{
    public class SessionTests
    {
        private static LevelData Level() => CampaignBuilder.Build(2, null); // hand-authored, has a dependency

        private static int FindBlocked(PuzzleSession s)
        {
            for (int i = 0; i < s.Board.ArrowCount; i++)
                if (!s.Board.IsRemoved(i) && !s.Board.Evaluate(i).CanEscape) return i;
            return -1;
        }

        [Test]
        public void BlockedTaps_ConsumeChances_ThenFail()
        {
            var s = new PuzzleSession(Level());
            int blocked = FindBlocked(s);
            Assert.GreaterOrEqual(blocked, 0);
            Assert.AreEqual(TapKind.Blocked, s.Tap(blocked).Kind);
            Assert.AreEqual(2, s.ChancesRemaining);
            s.Tap(blocked);
            var last = s.Tap(blocked);
            Assert.IsTrue(last.FailedLevel);
            Assert.AreEqual(SessionState.Failed, s.State);
            Assert.AreEqual(TapKind.Ignored, s.Tap(blocked).Kind, "no input after failure");
        }

        [Test]
        public void SuccessfulMoves_DoNotConsumeChances_AndBuildCombo()
        {
            var s = new PuzzleSession(Level());
            foreach (var id in PuzzleSolver.Solve(s.Board).SolutionIds)
            {
                var o = s.Tap(s.Board.IndexOfId(id));
                Assert.AreEqual(TapKind.Escaped, o.Kind);
            }
            Assert.AreEqual(3, s.ChancesRemaining);
            Assert.AreEqual(SessionState.Won, s.State);
            Assert.AreEqual(s.Board.ArrowCount, s.BestCombo);
        }

        [Test]
        public void ExtraChance_ResumesFailedSession()
        {
            var s = new PuzzleSession(Level());
            int blocked = FindBlocked(s);
            for (int i = 0; i < 3; i++) s.Tap(blocked);
            Assert.IsTrue(s.CanGrantExtraChance);
            s.GrantExtraChance();
            Assert.AreEqual(SessionState.Playing, s.State);
            Assert.AreEqual(1, s.ChancesRemaining);
            Assert.IsTrue(s.UsedExtraChance);
        }

        [Test]
        public void RepeatedTapOnRemovedArrow_IsIgnored()
        {
            var s = new PuzzleSession(Level());
            int free = PuzzleSolver.FindHint(s.Board);
            Assert.AreEqual(TapKind.Escaped, s.Tap(free).Kind);
            Assert.AreEqual(TapKind.Ignored, s.Tap(free).Kind);
            Assert.AreEqual(0, s.Mistakes);
        }

        [Test]
        public void Restart_ResetsBoardAndCounters()
        {
            var s = new PuzzleSession(Level());
            s.Tap(PuzzleSolver.FindHint(s.Board));
            s.Tap(FindBlocked(s));
            s.Restart();
            Assert.AreEqual(s.Board.ArrowCount, s.Board.RemainingCount);
            Assert.AreEqual(0, s.Mistakes);
            Assert.AreEqual(SessionState.Playing, s.State);
        }

        [Test]
        public void Hint_IsNotOfferedWhenNoMoveExists()
        {
            var s = new PuzzleSession(Level());
            foreach (var id in PuzzleSolver.Solve(s.Board).SolutionIds) s.Tap(s.Board.IndexOfId(id));
            Assert.AreEqual(-1, s.FindHint(), "cleared board: nothing to charge for");
        }
    }

    public class GestureTests
    {
        private GestureRecognizer _g;
        private readonly List<string> _events = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _events.Clear();
            _g = new GestureRecognizer { SlopPixels = 20f };
            _g.Tap += (p, c) => _events.Add(c == 2 ? "double" : "tap");
            _g.Pan += d => _events.Add("pan");
            _g.Pinch += (c, f) => _events.Add("pinch");
            _g.LongPressStarted += p => _events.Add("long");
            _g.LongPressEnded += () => _events.Add("longEnd");
        }

        private void Send(float t, params PointerSample[] s) => _g.Process(s, t);
        private static PointerSample P(int id, float x, float y, PointerPhase ph) => new PointerSample(id, new Vector2(x, y), ph);

        [Test]
        public void QuickTap_IsTap()
        {
            Send(0f, P(0, 100, 100, PointerPhase.Began));
            Send(0.1f, P(0, 104, 102, PointerPhase.Moved));
            Send(0.15f, P(0, 104, 102, PointerPhase.Ended));
            CollectionAssert.AreEqual(new[] { "tap" }, _events);
        }

        [Test]
        public void Drag_NeverProducesTap()
        {
            Send(0f, P(0, 100, 100, PointerPhase.Began));
            Send(0.05f, P(0, 140, 100, PointerPhase.Moved));
            Send(0.1f, P(0, 160, 100, PointerPhase.Ended));
            CollectionAssert.DoesNotContain(_events, "tap");
            CollectionAssert.Contains(_events, "pan");
        }

        [Test]
        public void LongPress_StartsAndEnds_WithoutTap()
        {
            Send(0f, P(0, 100, 100, PointerPhase.Began));
            Send(0.6f, P(0, 101, 100, PointerPhase.Stationary));
            Send(0.9f, P(0, 101, 100, PointerPhase.Ended));
            CollectionAssert.AreEqual(new[] { "long", "longEnd" }, _events);
        }

        [Test]
        public void Pinch_CancelsTap_AndLiftingOneFingerDoesNotTap()
        {
            Send(0f, P(0, 100, 100, PointerPhase.Began));
            Send(0.02f, P(1, 200, 200, PointerPhase.Began));
            Send(0.05f, P(0, 90, 90, PointerPhase.Moved), P(1, 220, 220, PointerPhase.Moved));
            Send(0.1f, P(1, 220, 220, PointerPhase.Ended));
            Send(0.15f, P(0, 90, 90, PointerPhase.Ended));
            CollectionAssert.Contains(_events, "pinch");
            CollectionAssert.DoesNotContain(_events, "tap");
        }

        [Test]
        public void TwoQuickTaps_AreDoubleTap()
        {
            Send(0f, P(0, 100, 100, PointerPhase.Began));
            Send(0.05f, P(0, 100, 100, PointerPhase.Ended));
            Send(0.2f, P(0, 102, 101, PointerPhase.Began));
            Send(0.25f, P(0, 102, 101, PointerPhase.Ended));
            CollectionAssert.AreEqual(new[] { "tap", "double" }, _events);
        }

        [Test]
        public void SlowTap_IsNotTap()
        {
            Send(0f, P(0, 100, 100, PointerPhase.Began));
            Send(0.3f, P(0, 100, 100, PointerPhase.Stationary));
            Send(0.42f, P(0, 100, 100, PointerPhase.Ended));
            CollectionAssert.DoesNotContain(_events, "tap");
        }
    }

    public class MeshBuilderTests
    {
        [Test]
        public void SampledPath_RoundsCornersAndPreservesEnds()
        {
            var path = new SampledPath();
            path.Build(new List<Vector2> { new Vector2(0, 0), new Vector2(0, 2), new Vector2(2, 2) }, 0.4f);
            Assert.Greater(path.Points.Count, 3, "corner replaced by an arc");
            Assert.AreEqual(Vector2.zero, path.Points[0]);
            Assert.AreEqual(new Vector2(2, 2), path.Points[path.Points.Count - 1]);
            // Arc length of a rounded L is shorter than the 4-unit polyline.
            Assert.Less(path.TotalLength, 4f);
            Assert.Greater(path.TotalLength, 3.5f);
            path.Evaluate(path.TotalLength * 0.5f, out var mid, out var tangent);
            Assert.AreEqual(1f, tangent.magnitude, 1e-3f);
        }

        [Test]
        public void ArrowMesh_HasGeometryForEveryWindow()
        {
            var path = new SampledPath();
            path.Build(new List<Vector2> { new Vector2(0, 0), new Vector2(0, 3), new Vector2(3, 3), new Vector2(3, 10) }, 0.4f);
            var builder = new ArrowMeshBuilder();
            var mesh = new Mesh();
            var style = new ArrowStyle { HalfWidth = 0.2f, HeadLength = 0.45f, HeadHalfWidth = 0.35f, Color = Color.cyan };
            for (float s = 0; s < 6; s += 0.5f)
            {
                builder.Clear();
                builder.AddArrow(path, s, s + 4f, style);
                builder.ApplyTo(mesh);
                Assert.Greater(mesh.vertexCount, 6, $"window {s}");
                Assert.AreEqual(0, mesh.triangles.Length % 3);
            }
            Object.DestroyImmediate(mesh);
        }
    }
}
