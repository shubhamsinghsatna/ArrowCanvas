using System;
using ArrowCanvas.Core;
using ArrowCanvas.Puzzle;
using UnityEngine;

namespace ArrowCanvas.Gameplay
{
    /// <summary>
    /// Visual controller for one arrow while it is "dynamic" (escaping, bumping, highlighted). Idle arrows are drawn
    /// by the board's batched static mesh instead. All motion is visual only: the logical board was already updated
    /// before an escape starts, so the animation can never change the collision outcome.
    /// </summary>
    public sealed class ArrowView : MonoBehaviour
    {
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int SoftId = Shader.PropertyToID("_Soft");

        private MeshFilter _mainFilter, _glowFilter;
        private MeshRenderer _mainRenderer, _glowRenderer;
        private Mesh _mainMesh, _glowMesh;
        private MaterialPropertyBlock _mainBlock, _glowBlock;
        private readonly ArrowMeshBuilder _builder = new ArrowMeshBuilder();
        private readonly SampledPath _escapePath = new SampledPath();

        private SampledPath _restPath;
        private ArrowStyle _style;
        private AnimationTuning _tuning;
        private Vector2 _headDir;
        private float _restLength;

        // Animation state
        private bool _escaping;
        private float _escapeTime, _escapeDuration, _escapeDistance;
        private Action<ArrowView> _onEscaped;
        private float _bumpTime = -1f, _bumpDistance;
        private float _flashTime = -1f;
        private Color _flashColor;
        private bool _hint;
        private float _hintPhase;
        private bool _inspect;
        private bool _reducedMotion;

        public int Index { get; private set; }
        public bool IsEscaping => _escaping;
        public bool IsBusy => _escaping || _bumpTime >= 0f || _flashTime >= 0f || _hint || _inspect;

        public static ArrowView Create(Transform parent, Material material)
        {
            var go = new GameObject("ArrowView");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<ArrowView>();
            view.Setup(material);
            return view;
        }

        private void Setup(Material material)
        {
            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(transform, false);
            _glowFilter = glowGo.AddComponent<MeshFilter>();
            _glowRenderer = glowGo.AddComponent<MeshRenderer>();
            _glowRenderer.sharedMaterial = material;
            _glowMesh = new Mesh { name = "ArrowGlow" };
            _glowMesh.MarkDynamic();
            _glowFilter.sharedMesh = _glowMesh;

            _mainFilter = gameObject.AddComponent<MeshFilter>();
            _mainRenderer = gameObject.AddComponent<MeshRenderer>();
            _mainRenderer.sharedMaterial = material;
            _mainMesh = new Mesh { name = "Arrow" };
            _mainMesh.MarkDynamic();
            _mainFilter.sharedMesh = _mainMesh;

            foreach (var r in new[] { _mainRenderer, _glowRenderer })
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
            _mainBlock = new MaterialPropertyBlock();
            _glowBlock = new MaterialPropertyBlock();
        }

        public void Bind(int index, ArrowPath arrow, SampledPath restPath, ArrowStyle style, AnimationTuning tuning, bool reducedMotion)
        {
            Index = index;
            _restPath = restPath;
            _restLength = restPath.TotalLength;
            _style = style;
            _tuning = tuning;
            _reducedMotion = reducedMotion;
            _headDir = new Vector2(arrow.HeadDirection.Dx(), arrow.HeadDirection.Dy());
            _escaping = false;
            _bumpTime = -1f;
            _flashTime = -1f;
            _hint = false;
            _inspect = false;
            _onEscaped = null;
            transform.localPosition = Vector3.zero;
            transform.localScale = Vector3.one;
            SetOrder(10);
            RebuildRest();
            _glowRenderer.enabled = false;
            ApplyTint(Color.white);
            gameObject.SetActive(true);
        }

        public void SetStyle(ArrowStyle style)
        {
            _style = style;
            if (!_escaping) RebuildRest();
        }

        private void SetOrder(int order)
        {
            _glowRenderer.sortingOrder = order - 1;
            _mainRenderer.sortingOrder = order;
        }

        private void RebuildRest()
        {
            _builder.Clear();
            _builder.AddArrowShadow(_restPath, 0f, _restLength, _style, BoardView.ShadowOffset, BoardView.ShadowColor);
            _builder.AddArrow(_restPath, 0f, _restLength, _style);
            _builder.ApplyTo(_mainMesh);
        }

        private void ApplyTint(Color tint)
        {
            _mainBlock.SetColor(TintId, tint);
            _mainBlock.SetFloat(SoftId, 0f);
            _mainRenderer.SetPropertyBlock(_mainBlock);
        }

        private void SetGlow(Color color, float widthScale, float alpha)
        {
            _builder.Clear();
            var glowStyle = ArrowStyle.Scaled(_style, widthScale, color);
            if (_escaping) return;
            _builder.AddFlatArrow(_restPath, 0f, _restLength, glowStyle);
            _builder.ApplyTo(_glowMesh);
            _glowBlock.SetColor(TintId, new Color(1f, 1f, 1f, alpha));
            _glowBlock.SetFloat(SoftId, 1f);
            _glowRenderer.SetPropertyBlock(_glowBlock);
            _glowRenderer.enabled = alpha > 0.001f;
        }

        /// <summary>
        /// Starts the ribbon-like escape: the head travels along the straight exit extension and the body follows the
        /// same centre line by arc length, so bends flow around their corners until the arrow leaves the board.
        /// </summary>
        public void Escape(float distanceToEdge, Action<ArrowView> onEscaped)
        {
            _hint = false;
            _inspect = false;
            _flashTime = -1f;
            _bumpTime = -1f;
            transform.localPosition = Vector3.zero;
            _glowRenderer.enabled = false;
            ApplyTint(Color.white);
            SetOrder(40);

            _escapePath.Points.Clear();
            _escapePath.Lengths.Clear();
            for (int i = 0; i < _restPath.Points.Count; i++) _escapePath.Append(_restPath.Points[i]);
            var tip = _restPath.Points[_restPath.Points.Count - 1];
            _escapeDistance = distanceToEdge + _restLength + 1.5f;
            _escapePath.Append(tip + _headDir * _escapeDistance);

            float speed = Mathf.Max(1f, _tuning.escapeSpeed);
            _escapeDuration = _reducedMotion
                ? _tuning.reducedMotionEscapeDuration
                : Mathf.Clamp(_escapeDistance / speed, _tuning.minEscapeDuration, _tuning.maxEscapeDuration);
            _escapeTime = 0f;
            _escaping = true;
            _onEscaped = onEscaped;
            UpdateEscape(0f);
        }

        /// <summary>Blocked tap: nudge towards the blocker and spring back with a short shake. Purely cosmetic.</summary>
        public void Bump(int freeCells)
        {
            if (_escaping) return;
            _bumpDistance = _reducedMotion ? 0f : Mathf.Min(freeCells + 0.28f, 0.55f);
            _bumpTime = 0f;
            SetOrder(30);
        }

        public void Flash(Color color)
        {
            if (_escaping) return;
            _flashColor = color;
            _flashTime = 0f;
            SetOrder(25);
        }

        public void SetHint(bool on, Color glowColor)
        {
            if (_escaping) return;
            _hint = on;
            _hintPhase = 0f;
            if (on) SetGlow(glowColor, 2.4f, 0.6f);
            else if (!_inspect) _glowRenderer.enabled = false;
        }

        public void SetInspect(bool on, Color glowColor)
        {
            if (_escaping) return;
            _inspect = on;
            if (on) SetGlow(glowColor, 2.0f, 0.55f);
            else if (!_hint) _glowRenderer.enabled = false;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_escaping)
            {
                _escapeTime += dt;
                UpdateEscape(Mathf.Clamp01(_escapeTime / _escapeDuration));
                if (_escapeTime >= _escapeDuration)
                {
                    _escaping = false;
                    var cb = _onEscaped;
                    _onEscaped = null;
                    gameObject.SetActive(false);
                    cb?.Invoke(this);
                }
                return;
            }

            if (_bumpTime >= 0f)
            {
                _bumpTime += dt;
                float t = Mathf.Clamp01(_bumpTime / Mathf.Max(0.05f, _tuning.blockedBumpDuration));
                float forward = _tuning.blockedBump.Evaluate(t) * _bumpDistance;
                var perp = new Vector2(-_headDir.y, _headDir.x);
                float shake = _reducedMotion ? 0f : Mathf.Sin(t * Mathf.PI * 7f) * _tuning.shakeAmplitude * (1f - t);
                var offset = _headDir * forward + perp * shake;
                transform.localPosition = new Vector3(offset.x, offset.y, 0f);
                if (t >= 1f)
                {
                    _bumpTime = -1f;
                    transform.localPosition = Vector3.zero;
                }
            }

            if (_flashTime >= 0f)
            {
                _flashTime += dt;
                float dur = Mathf.Max(0.05f, _tuning.blockerFlashDuration);
                float t = Mathf.Clamp01(_flashTime / dur);
                float pulse = _reducedMotion ? 1f - t : Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f)) * (1f - t * 0.6f);
                ApplyTint(Color.Lerp(Color.white, _flashColor, pulse));
                SetGlow(_flashColor, 2.2f, pulse * 0.55f);
                if (t >= 1f)
                {
                    _flashTime = -1f;
                    ApplyTint(Color.white);
                    if (!_hint && !_inspect) _glowRenderer.enabled = false;
                }
            }

            if (_hint && _flashTime < 0f)
            {
                _hintPhase += dt * _tuning.hintPulseSpeed;
                float a = _reducedMotion ? 0.55f : 0.35f + 0.3f * (0.5f + 0.5f * Mathf.Sin(_hintPhase));
                _glowBlock.SetColor(TintId, new Color(1f, 1f, 1f, a));
                _glowRenderer.SetPropertyBlock(_glowBlock);
            }
        }

        private void UpdateEscape(float t)
        {
            float eased = _reducedMotion ? t : _tuning.escapeEasing.Evaluate(t);
            float s = eased * (_escapeDistance + 0.0f);
            float end = Mathf.Min(s + _restLength, _escapePath.TotalLength);
            _builder.Clear();
            _builder.AddArrowShadow(_escapePath, s, end, _style, BoardView.ShadowOffset, BoardView.ShadowColor);
            _builder.AddArrow(_escapePath, s, end, _style);
            _builder.ApplyTo(_mainMesh);
            float fade = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
            ApplyTint(new Color(1f, 1f, 1f, Mathf.Clamp01(fade)));
        }

        public void ForceStop()
        {
            _escaping = false;
            _onEscaped = null;
            _bumpTime = -1f;
            _flashTime = -1f;
            _hint = false;
            _inspect = false;
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_mainMesh != null) Destroy(_mainMesh);
            if (_glowMesh != null) Destroy(_glowMesh);
        }
    }
}
