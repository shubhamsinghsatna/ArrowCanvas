using System;
using System.Collections.Generic;
using ArrowCanvas.Core;
using ArrowCanvas.Puzzle;
using ArrowCanvas.UI;
using UnityEngine;

namespace ArrowCanvas.Gameplay
{
    /// <summary>
    /// Renders a board: background panel, grid dots, silhouette hint, all idle arrows batched into one mesh, and pooled
    /// <see cref="ArrowView"/>s for arrows that are currently animating. Also provides precise touch picking.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        private GameConfig _config;
        private BoardModel _board;
        private LevelData _level;
        private ThemePalette _palette;
        private bool _reducedMotion;

        private readonly List<SampledPath> _paths = new List<SampledPath>();
        private readonly List<ArrowStyle> _styles = new List<ArrowStyle>();
        private readonly Dictionary<int, ArrowView> _active = new Dictionary<int, ArrowView>();
        private readonly Stack<ArrowView> _pool = new Stack<ArrowView>();
        private readonly List<int> _releaseBuffer = new List<int>();
        private readonly ArrowMeshBuilder _builder = new ArrowMeshBuilder();
        private readonly List<SpriteRenderer> _markers = new List<SpriteRenderer>();
        private readonly List<float> _markerTimes = new List<float>();
        private readonly List<float> _markerScales = new List<float>();

        private Mesh _staticMesh, _backgroundMesh;
        private MeshRenderer _staticRenderer, _backgroundRenderer;
        private bool _staticDirty;
        private int _hintIndex = -1;
        private int _inspectIndex = -1;
        private float _rippleTime = -1f;
        private Vector2 _rippleOrigin;

        /// <summary>Soft drop shadow under every arrow (shared with <see cref="ArrowView"/>), set from the theme.</summary>
        public static Color ShadowColor = new Color(0f, 0f, 0f, 0.4f);
        public static readonly Vector2 ShadowOffset = new Vector2(0.035f, -0.065f);

        private const float IntroDuration = 0.5f;
        private float _introTime = -1f;
        private MaterialPropertyBlock _introBlock;
        private static readonly int TintId = Shader.PropertyToID("_Tint");

        public int Width => _board?.Width ?? 0;
        public int Height => _board?.Height ?? 0;
        public int AnimatingCount { get; private set; }
        public bool IsAnimating => AnimatingCount > 0;

        /// <summary>Board extents in local/world units (cell size 1), including a half-cell border.</summary>
        public Rect LocalBounds => new Rect(-Width * 0.5f, -Height * 0.5f, Width, Height);

        public void Initialize(GameConfig config)
        {
            _config = config;
            _backgroundRenderer = CreateMeshRenderer("Background", 0, out _backgroundMesh);
            _staticRenderer = CreateMeshRenderer("StaticArrows", 5, out _staticMesh);
        }

        private MeshRenderer CreateMeshRenderer(string name, int order, out Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _config.arrowMaterial;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            filter.sharedMesh = mesh;
            return renderer;
        }

        public Vector2 CellToLocal(GridPos p) => new Vector2(p.X - (Width - 1) * 0.5f, p.Y - (Height - 1) * 0.5f);
        public Vector2 CellToLocal(int x, int y) => new Vector2(x - (Width - 1) * 0.5f, y - (Height - 1) * 0.5f);

        public void Build(LevelData level, BoardModel board, ThemePalette palette, bool reducedMotion)
        {
            ReleaseAll();
            _level = level;
            _board = board;
            _palette = palette;
            _reducedMotion = reducedMotion;
            ShadowColor = ShadowFor(palette);
            _hintIndex = -1;
            _inspectIndex = -1;
            _rippleTime = -1f;
            _paths.Clear();
            _styles.Clear();
            var corners = new List<Vector2>(32);
            for (int i = 0; i < board.ArrowCount; i++)
            {
                var arrow = board.GetArrow(i);
                corners.Clear();
                for (int c = 0; c < arrow.Length; c++) corners.Add(CellToLocal(arrow[c]));
                // Let the arrowhead tip reach towards the edge of its head cell.
                var dir = new Vector2(arrow.HeadDirection.Dx(), arrow.HeadDirection.Dy());
                corners[corners.Count - 1] += dir * 0.36f;
                var path = new SampledPath();
                path.Build(corners, _config.cornerRadius);
                _paths.Add(path);
                _styles.Add(StyleFor(arrow.Theme));
            }
            BuildBackground(0f);
            _staticDirty = true;
        }

        private ArrowStyle StyleFor(int theme) => new ArrowStyle
        {
            HalfWidth = _config.arrowHalfWidth,
            HeadLength = _config.arrowHeadLength,
            HeadHalfWidth = _config.arrowHeadHalfWidth,
            Color = _palette.ArrowColor(theme)
        };

        private static Color ShadowFor(ThemePalette palette) =>
            palette != null && palette.IsLight ? new Color(0.1f, 0.12f, 0.2f, 0.18f) : new Color(0f, 0f, 0f, 0.42f);

        /// <summary>
        /// Level-start animation: the board settles in from slightly smaller while fading up (skipped with reduced
        /// motion). Picking stays exact because it is computed in board-local space.
        /// </summary>
        public void PlayIntro()
        {
            if (_reducedMotion || GameBootstrap.SkipSplashDelay) // tests capture/act immediately
            {
                _introTime = -1f;
                SetBoardAlpha(1f);
                transform.localScale = Vector3.one;
                return;
            }
            _introTime = 0f;
            SetBoardAlpha(0f);
            transform.localScale = Vector3.one * 0.9f;
        }

        private void SetBoardAlpha(float alpha)
        {
            _introBlock ??= new MaterialPropertyBlock();
            _introBlock.SetColor(TintId, new Color(1f, 1f, 1f, alpha));
            _staticRenderer.SetPropertyBlock(_introBlock);
            _backgroundRenderer.SetPropertyBlock(_introBlock);
        }

        public void ApplyTheme(ThemePalette palette, bool reducedMotion)
        {
            _palette = palette;
            _reducedMotion = reducedMotion;
            ShadowColor = ShadowFor(palette);
            if (_board == null) return;
            for (int i = 0; i < _styles.Count; i++) _styles[i] = StyleFor(_board.GetArrow(i).Theme);
            foreach (var kv in _active) kv.Value.SetStyle(_styles[kv.Key]);
            BuildBackground(0f);
            _staticDirty = true;
        }

        private void BuildBackground(float rippleRadius)
        {
            if (_board == null) return;
            _builder.Clear();
            // Rounded panel floating on a soft shadow.
            var panelMin = new Vector2(-Width * 0.5f - 0.3f, -Height * 0.5f - 0.3f);
            var shadow = ShadowFor(_palette);
            shadow.a *= 0.9f;
            _builder.AddRoundedRect(panelMin - new Vector2(0.35f, 0.35f), -panelMin + new Vector2(0.35f, 0.35f), 0.9f, shadow, 1f, new Vector2(0f, -0.14f));
            _builder.AddRoundedRect(panelMin, -panelMin, 0.5f, _palette.BoardPanel);
            bool hasMask = !string.IsNullOrEmpty(_level.pictureMask);
            var maskTint = new Color(_palette.Primary.r, _palette.Primary.g, _palette.Primary.b, 0.07f);
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    var p = CellToLocal(x, y);
                    bool inMask = _level.MaskContains(x, y);
                    if (hasMask && inMask) _builder.AddQuad(p - new Vector2(0.5f, 0.5f), p + new Vector2(0.5f, 0.5f), maskTint);
                    var dot = _palette.GridDot;
                    if (hasMask && !inMask) dot.a *= 0.45f;
                    float r = 0.055f;
                    if (rippleRadius > 0f)
                    {
                        float d = Mathf.Abs(Vector2.Distance(p, _rippleOrigin) - rippleRadius);
                        float k = Mathf.Clamp01(1f - d / 1.6f);
                        r += 0.11f * k;
                        dot = Color.Lerp(dot, _palette.Primary, k);
                    }
                    _builder.AddDisc(p, r, dot, 8);
                }
            }
            _builder.ApplyTo(_backgroundMesh);
        }

        private void LateUpdate()
        {
            if (_board == null) return;

            if (_introTime >= 0f)
            {
                _introTime += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(_introTime / IntroDuration);
                transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.9f, 1f, UITween.EaseOutBack(t));
                SetBoardAlpha(Mathf.Clamp01(t * 2.2f));
                if (t >= 1f)
                {
                    _introTime = -1f;
                    transform.localScale = Vector3.one;
                    SetBoardAlpha(1f);
                }
            }

            // Return arrows that finished their effects to the static batch.
            _releaseBuffer.Clear();
            foreach (var kv in _active)
                if (!kv.Value.IsBusy) _releaseBuffer.Add(kv.Key);
            foreach (int i in _releaseBuffer) Release(i);

            if (_staticDirty) RebuildStatic();

            for (int i = 0; i < _markers.Count; i++)
            {
                if (!_markers[i].gameObject.activeSelf) continue;
                _markerTimes[i] += Time.unscaledDeltaTime;
                float t = _markerTimes[i] / 0.8f;
                var c = _markers[i].color;
                c.a = Mathf.Clamp01(1f - t);
                _markers[i].color = c;
                _markers[i].transform.localScale = Vector3.one * Mathf.Lerp(0.9f, 1.25f, t) * _markerScales[i];
                if (t >= 1f) _markers[i].gameObject.SetActive(false);
            }

            if (_rippleTime >= 0f)
            {
                _rippleTime += Time.unscaledDeltaTime;
                float dur = Mathf.Max(0.1f, _config.animation.completionRippleDuration);
                float maxR = Mathf.Sqrt(Width * Width + Height * Height);
                if (_rippleTime >= dur)
                {
                    _rippleTime = -1f;
                    BuildBackground(0f);
                }
                else BuildBackground(maxR * _rippleTime / dur);
            }
        }

        private void RebuildStatic()
        {
            _staticDirty = false;
            _builder.Clear();
            // All shadows first, then all arrows, so no shadow ever darkens a neighbouring arrow.
            for (int i = 0; i < _paths.Count; i++)
            {
                if (_board.IsRemoved(i) || _active.ContainsKey(i)) continue;
                _builder.AddArrowShadow(_paths[i], 0f, _paths[i].TotalLength, _styles[i], ShadowOffset, ShadowColor);
            }
            for (int i = 0; i < _paths.Count; i++)
            {
                if (_board.IsRemoved(i) || _active.ContainsKey(i)) continue;
                _builder.AddArrow(_paths[i], 0f, _paths[i].TotalLength, _styles[i]);
            }
            _builder.ApplyTo(_staticMesh);
        }

        private ArrowView Acquire(int index)
        {
            if (_active.TryGetValue(index, out var view)) return view;
            view = _pool.Count > 0 ? _pool.Pop() : ArrowView.Create(transform, _config.arrowMaterial);
            view.Bind(index, _board.GetArrow(index), _paths[index], _styles[index], _config.animation, _reducedMotion);
            _active[index] = view;
            _staticDirty = true;
            return view;
        }

        private void Release(int index)
        {
            if (!_active.TryGetValue(index, out var view)) return;
            _active.Remove(index);
            view.ForceStop();
            _pool.Push(view);
            _staticDirty = true;
        }

        private void ReleaseAll()
        {
            _releaseBuffer.Clear();
            _releaseBuffer.AddRange(_active.Keys);
            foreach (var i in _releaseBuffer) Release(i);
            AnimatingCount = 0;
            foreach (var m in _markers) m.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ effects

        /// <summary>Animates an arrow that the board model has already removed.</summary>
        public void PlayEscape(int index, Action<int> onFinished)
        {
            if (_hintIndex == index) _hintIndex = -1;
            if (_inspectIndex == index) _inspectIndex = -1;
            var view = Acquire(index);
            var arrow = _board.GetArrow(index);
            float distance = DistanceToEdge(arrow.Head, arrow.HeadDirection) + 0.5f;
            AnimatingCount++;
            view.Escape(distance, v =>
            {
                AnimatingCount = Mathf.Max(0, AnimatingCount - 1);
                Release(index);
                onFinished?.Invoke(index);
            });
        }

        public float DistanceToEdge(GridPos head, Direction dir)
        {
            switch (dir)
            {
                case Direction.Up: return Height - 1 - head.Y;
                case Direction.Down: return head.Y;
                case Direction.Right: return Width - 1 - head.X;
                default: return head.X;
            }
        }

        public void PlayBlocked(int index, MoveResult move)
        {
            Acquire(index).Bump(move.FreeDistance);
            if (move.BlockerIndex >= 0 && move.BlockerIndex != index) Acquire(move.BlockerIndex).Flash(_palette.Error);
            ShowMarker(move.BlockCell);
        }

        private void ShowMarker(GridPos cell)
        {
            var sprite = _config.GetSprite("fx_blocked_flash");
            if (sprite == null) return;
            SpriteRenderer marker = null;
            int slot = -1;
            for (int i = 0; i < _markers.Count; i++)
                if (!_markers[i].gameObject.activeSelf) { marker = _markers[i]; slot = i; break; }
            if (marker == null)
            {
                var go = new GameObject("BlockMarker");
                go.transform.SetParent(transform, false);
                marker = go.AddComponent<SpriteRenderer>();
                // Explicit unlit sprite material: the board has no lights, and URP's default sprite material is lit.
                if (_config.spriteMaterial != null) marker.sharedMaterial = _config.spriteMaterial;
                marker.sortingOrder = 60;
                _markers.Add(marker);
                _markerTimes.Add(0f);
                _markerScales.Add(1f);
                slot = _markers.Count - 1;
            }
            marker.sprite = sprite;
            marker.color = _palette.Error;
            var p = CellToLocal(cell);
            marker.transform.localPosition = new Vector3(p.x, p.y, 0f);
            float unitsPerSprite = sprite.bounds.size.x;
            _markerScales[slot] = unitsPerSprite > 0 ? 1.1f / unitsPerSprite : 1f;
            marker.transform.localScale = Vector3.one * _markerScales[slot];
            _markerTimes[slot] = 0f;
            marker.gameObject.SetActive(true);
        }

        public void ShowHint(int index)
        {
            ClearHint();
            if (index < 0 || _board.IsRemoved(index)) return;
            _hintIndex = index;
            Acquire(index).SetHint(true, _palette.Reward);
        }

        public void ClearHint()
        {
            if (_hintIndex >= 0 && _active.TryGetValue(_hintIndex, out var v)) v.SetHint(false, _palette.Reward);
            _hintIndex = -1;
        }

        public int HintIndex => _hintIndex;

        /// <summary>Flashes the currently hinted arrow so a repeated hint tap visibly points at it again.</summary>
        public void FlashHint()
        {
            if (_hintIndex >= 0 && !_board.IsRemoved(_hintIndex)) Acquire(_hintIndex).Flash(_palette.Reward);
        }

        public void SetInspect(int index)
        {
            if (_inspectIndex == index) return;
            if (_inspectIndex >= 0 && _active.TryGetValue(_inspectIndex, out var old)) old.SetInspect(false, _palette.Secondary);
            _inspectIndex = index;
            if (index >= 0 && !_board.IsRemoved(index)) Acquire(index).SetInspect(true, _palette.Secondary);
        }

        public void PlayCompletionRipple(Vector2 localOrigin)
        {
            if (_reducedMotion) return;
            _rippleOrigin = localOrigin;
            _rippleTime = 0f;
        }

        // ------------------------------------------------------------------ picking

        /// <summary>
        /// Precise picking: the touched cell's occupant wins; otherwise the nearest occupied cell centre within
        /// <paramref name="tolerance"/> cells. Removed and escaping arrows can never be picked.
        /// </summary>
        public int PickArrow(Vector2 local, float tolerance = 0.62f)
        {
            if (_board == null) return -1;
            float fx = local.x + (Width - 1) * 0.5f, fy = local.y + (Height - 1) * 0.5f;
            int cx = Mathf.RoundToInt(fx), cy = Mathf.RoundToInt(fy);
            int occ = _board.OccupantAt(cx, cy);
            if (occ >= 0) return occ;
            int best = -1;
            float bestDist = tolerance * tolerance;
            int reach = Mathf.CeilToInt(tolerance);
            for (int dy = -reach; dy <= reach; dy++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    int o = _board.OccupantAt(x, y);
                    if (o < 0) continue;
                    float ddx = fx - x, ddy = fy - y;
                    float d = ddx * ddx + ddy * ddy;
                    if (d < bestDist) { bestDist = d; best = o; }
                }
            return best;
        }

        public bool IsInsideBoard(Vector2 local)
        {
            var b = LocalBounds;
            return local.x >= b.xMin && local.x <= b.xMax && local.y >= b.yMin && local.y <= b.yMax;
        }

        public void Clear()
        {
            ReleaseAll();
            _board = null;
            _staticMesh.Clear();
            _backgroundMesh.Clear();
        }
    }
}
