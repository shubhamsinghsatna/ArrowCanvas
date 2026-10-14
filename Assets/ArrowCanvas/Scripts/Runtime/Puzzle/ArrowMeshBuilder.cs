using System.Collections.Generic;
using UnityEngine;

namespace ArrowCanvas.Gameplay
{
    /// <summary>
    /// Arc-length parameterised centre line with rounded corners. Built once per arrow (static path plus an optional
    /// straight extension used by the escape animation); any [start,end] window of it can be meshed.
    /// </summary>
    public sealed class SampledPath
    {
        public readonly List<Vector2> Points = new List<Vector2>(64);
        public readonly List<float> Lengths = new List<float>(64);
        public float TotalLength => Lengths.Count > 0 ? Lengths[Lengths.Count - 1] : 0f;

        /// <summary>Samples a polyline of cell centres, replacing every interior corner with a circular arc.</summary>
        public void Build(IReadOnlyList<Vector2> corners, float cornerRadius, int arcSegments = 6)
        {
            Points.Clear();
            Lengths.Clear();
            if (corners.Count == 0) return;
            Add(corners[0]);
            for (int i = 1; i < corners.Count - 1; i++)
            {
                Vector2 prev = corners[i - 1], cur = corners[i], next = corners[i + 1];
                Vector2 dIn = (cur - prev).normalized, dOut = (next - cur).normalized;
                if (Vector2.Dot(dIn, dOut) > 0.999f) { Add(cur); continue; } // straight continuation
                float r = Mathf.Min(cornerRadius, (cur - prev).magnitude * 0.5f, (next - cur).magnitude * 0.5f);
                Vector2 a = cur - dIn * r, b = cur + dOut * r;
                // Quarter circle centre is offset from 'a' perpendicular to dIn towards the turn side.
                Vector2 center = a + dOut * r;
                Vector2 fromC = a - center, toC = b - center;
                float a0 = Mathf.Atan2(fromC.y, fromC.x);
                float a1 = Mathf.Atan2(toC.y, toC.x);
                float delta = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, a1 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                Add(a);
                for (int s = 1; s < arcSegments; s++)
                {
                    float ang = a0 + delta * s / arcSegments;
                    Add(center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r);
                }
                Add(b);
            }
            if (corners.Count > 1) Add(corners[corners.Count - 1]);
        }

        public void Append(Vector2 p) => Add(p);

        private void Add(Vector2 p)
        {
            if (Points.Count > 0)
            {
                float d = Vector2.Distance(Points[Points.Count - 1], p);
                if (d < 1e-5f) return;
                Lengths.Add(Lengths[Lengths.Count - 1] + d);
            }
            else Lengths.Add(0f);
            Points.Add(p);
        }

        /// <summary>Position and unit tangent at arc length s (clamped).</summary>
        public void Evaluate(float s, out Vector2 position, out Vector2 tangent)
        {
            int n = Points.Count;
            if (n == 1) { position = Points[0]; tangent = Vector2.up; return; }
            if (s <= 0f) { position = Points[0]; tangent = (Points[1] - Points[0]).normalized; return; }
            if (s >= TotalLength) { position = Points[n - 1]; tangent = (Points[n - 1] - Points[n - 2]).normalized; return; }
            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (Lengths[mid] <= s) lo = mid; else hi = mid;
            }
            float seg = Lengths[hi] - Lengths[lo];
            float t = seg > 1e-6f ? (s - Lengths[lo]) / seg : 0f;
            position = Vector2.LerpUnclamped(Points[lo], Points[hi], t);
            tangent = (Points[hi] - Points[lo]).normalized;
        }

        /// <summary>Collects the centre line between two arc lengths (inclusive end points).</summary>
        public void Window(float start, float end, List<Vector2> result)
        {
            result.Clear();
            Evaluate(start, out var p0, out _);
            result.Add(p0);
            for (int i = 0; i < Points.Count; i++)
            {
                float l = Lengths[i];
                if (l <= start + 1e-4f) continue;
                if (l >= end - 1e-4f) break;
                result.Add(Points[i]);
            }
            Evaluate(end, out var p1, out _);
            if ((p1 - result[result.Count - 1]).sqrMagnitude > 1e-8f) result.Add(p1);
        }
    }

    public struct ArrowStyle
    {
        public float HalfWidth;
        public float HeadLength;
        public float HeadHalfWidth;
        public Color Color;

        public static ArrowStyle Scaled(ArrowStyle s, float widthScale, Color color)
        {
            s.HalfWidth *= widthScale;
            // Keep the head proportionate: a halo should hug the arrowhead, not balloon into a wedge.
            s.HeadHalfWidth *= Mathf.Lerp(1f, widthScale, 0.35f);
            s.HeadLength *= Mathf.Lerp(1f, widthScale, 0.25f);
            s.Color = color;
            return s;
        }
    }

    /// <summary>Builds anti-aliased stroke meshes: body strip + round tail cap + triangular head.</summary>
    public sealed class ArrowMeshBuilder
    {
        private static readonly Vector3 NoEdge = new Vector3(1f, 1f, 1f);
        private readonly List<Vector3> _verts = new List<Vector3>(256);
        private readonly List<Color32> _colors = new List<Color32>(256);
        private readonly List<Vector2> _uv = new List<Vector2>(256);
        private readonly List<Vector3> _bary = new List<Vector3>(256);
        private readonly List<int> _tris = new List<int>(512);
        private readonly List<Vector2> _window = new List<Vector2>(128);

        public void Clear()
        {
            _verts.Clear();
            _colors.Clear();
            _uv.Clear();
            _bary.Clear();
            _tris.Clear();
        }

        /// <summary>
        /// Adds the arrow occupying [start, end] of the path. The head tip sits at 'end'; the stroke stops at the head
        /// base so the triangle reads cleanly.
        /// </summary>
        public void AddArrow(SampledPath path, float start, float end, ArrowStyle style, bool drawHead = true)
        {
            if (end - start < 1e-3f) return;
            float headLen = drawHead ? Mathf.Min(style.HeadLength, (end - start) * 0.9f) : 0f;
            float bodyEnd = end - headLen * 0.55f;
            if (bodyEnd > start + 1e-3f)
            {
                path.Window(start, bodyEnd, _window);
                AddStroke(_window, style.HalfWidth, style.Color);
                AddCap(_window[0], _window.Count > 1 ? (_window[0] - _window[1]).normalized : Vector2.down, style.HalfWidth, style.Color);
            }
            if (drawHead)
            {
                path.Evaluate(end, out var tip, out var tangent);
                Vector2 basePoint = tip - tangent * headLen;
                Vector2 normal = new Vector2(-tangent.y, tangent.x);
                AddTriangle(tip, basePoint + normal * style.HeadHalfWidth, basePoint - normal * style.HeadHalfWidth, style.Color);
            }
        }

        /// <summary>A filled disc (grid dots, effects).</summary>
        public void AddDisc(Vector2 center, float radius, Color color, int segments = 12)
        {
            int c = _verts.Count;
            Push(center, Vector2.zero, NoEdge, color);
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Push(center + dir * radius, dir, NoEdge, color);
            }
            for (int i = 0; i < segments; i++) { _tris.Add(c); _tris.Add(c + 1 + i); _tris.Add(c + 2 + i); }
        }

        /// <summary>A solid axis-aligned quad without edge anti-aliasing (board panel).</summary>
        public void AddQuad(Vector2 min, Vector2 max, Color color)
        {
            int c = _verts.Count;
            Push(new Vector2(min.x, min.y), Vector2.zero, NoEdge, color);
            Push(new Vector2(min.x, max.y), Vector2.zero, NoEdge, color);
            Push(new Vector2(max.x, max.y), Vector2.zero, NoEdge, color);
            Push(new Vector2(max.x, min.y), Vector2.zero, NoEdge, color);
            _tris.Add(c); _tris.Add(c + 1); _tris.Add(c + 2);
            _tris.Add(c); _tris.Add(c + 2); _tris.Add(c + 3);
        }

        private void AddStroke(List<Vector2> pts, float halfWidth, Color color)
        {
            if (pts.Count < 2) return;
            int start = _verts.Count;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 dir;
                if (i == 0) dir = (pts[1] - pts[0]).normalized;
                else if (i == pts.Count - 1) dir = (pts[i] - pts[i - 1]).normalized;
                else dir = ((pts[i] - pts[i - 1]).normalized + (pts[i + 1] - pts[i]).normalized).normalized;
                var n = new Vector2(-dir.y, dir.x);
                // Miter compensation keeps the width constant through the sampled arcs.
                float miter = 1f;
                if (i > 0 && i < pts.Count - 1)
                {
                    var segN = new Vector2(-(pts[i] - pts[i - 1]).normalized.y, (pts[i] - pts[i - 1]).normalized.x);
                    float dot = Vector2.Dot(n, segN);
                    miter = dot > 0.5f ? 1f / dot : 2f;
                }
                Push(pts[i] + n * halfWidth * miter, new Vector2(0f, 1f), NoEdge, color);
                Push(pts[i] - n * halfWidth * miter, new Vector2(0f, -1f), NoEdge, color);
            }
            for (int i = 0; i < pts.Count - 1; i++)
            {
                int a = start + i * 2;
                _tris.Add(a); _tris.Add(a + 2); _tris.Add(a + 1);
                _tris.Add(a + 1); _tris.Add(a + 2); _tris.Add(a + 3);
            }
        }

        private void AddCap(Vector2 center, Vector2 outward, float radius, Color color, int segments = 8)
        {
            int c = _verts.Count;
            Push(center, Vector2.zero, NoEdge, color);
            float baseAngle = Mathf.Atan2(outward.y, outward.x) - Mathf.PI * 0.5f;
            for (int i = 0; i <= segments; i++)
            {
                float a = baseAngle + Mathf.PI * i / segments;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Push(center + dir * radius, dir, NoEdge, color);
            }
            for (int i = 0; i < segments; i++) { _tris.Add(c); _tris.Add(c + 1 + i); _tris.Add(c + 2 + i); }
        }

        private void AddTriangle(Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            int i = _verts.Count;
            Push(a, Vector2.zero, new Vector3(1, 0, 0), color);
            Push(b, Vector2.zero, new Vector3(0, 1, 0), color);
            Push(c, Vector2.zero, new Vector3(0, 0, 1), color);
            _tris.Add(i); _tris.Add(i + 1); _tris.Add(i + 2);
        }

        private void Push(Vector2 p, Vector2 uv, Vector3 bary, Color color)
        {
            _verts.Add(new Vector3(p.x, p.y, 0f));
            _uv.Add(uv);
            _bary.Add(bary);
            _colors.Add(color);
        }

        public void ApplyTo(Mesh mesh)
        {
            mesh.Clear(false);
            mesh.SetVertices(_verts);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uv);
            mesh.SetUVs(1, _bary);
            mesh.SetTriangles(_tris, 0, true);
        }
    }
}
