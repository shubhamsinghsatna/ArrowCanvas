using UnityEngine;

namespace ArrowCanvas.Gameplay
{
    /// <summary>
    /// Orthographic board camera: automatically fits and centres the board inside the free screen area between the
    /// HUD bars, supports pinch zoom around a point, clamped panning, smooth reset and a temporary "inspect" zoom.
    /// </summary>
    public sealed class BoardCameraController : MonoBehaviour
    {
        public Camera Camera { get; private set; }

        private Rect _boardBounds;
        private float _fitSize;
        private Vector2 _fitCenter;
        private float _targetSize;
        private Vector2 _targetCenter;
        private float _minSize;
        private bool _inspecting;
        private float _preInspectSize;
        private Vector2 _preInspectCenter;
        private float _topInsetPx, _bottomInsetPx;
        public bool ReducedMotion;

        public bool IsZoomedIn => _targetSize < _fitSize * 0.97f;
        public float FitSize => _fitSize;

        public void Initialize(Camera cam)
        {
            Camera = cam;
            Camera.orthographic = true;
            // Until the first board is fitted, hold the camera where it is. A zero target would shrink the
            // orthographic size towards 0 on the menus, which degenerates the projection ("Screen position out of
            // view frustum") and, under URP, the UI camera stacked on it.
            if (Camera.orthographicSize <= 0.01f) Camera.orthographicSize = 5f;
            _targetSize = _fitSize = Camera.orthographicSize;
            _minSize = _fitSize;
            _targetCenter = _fitCenter = Camera.transform.position;
        }

        /// <summary>Insets are the HUD heights in screen pixels (top bar and bottom bar, including safe areas).</summary>
        public void Fit(Rect boardBounds, float topInsetPx, float bottomInsetPx, bool instant)
        {
            _boardBounds = boardBounds;
            _topInsetPx = topInsetPx;
            _bottomInsetPx = bottomInsetPx;
            Recalculate();
            _targetSize = _fitSize;
            _targetCenter = _fitCenter;
            if (instant) Snap();
        }

        public void Refit(bool instant)
        {
            Recalculate();
            ResetZoom(instant);
        }

        private void Recalculate()
        {
            float sw = Mathf.Max(1, Camera.pixelWidth), sh = Mathf.Max(1, Camera.pixelHeight);
            float availH = Mathf.Max(sh * 0.3f, sh - _topInsetPx - _bottomInsetPx);
            float pad = 0.6f;
            float needH = _boardBounds.height + pad * 2f;
            float needW = _boardBounds.width + pad * 2f;
            // World units per pixel must satisfy both axes.
            float unitsPerPixel = Mathf.Max(needH / availH, needW / sw);
            _fitSize = unitsPerPixel * sh * 0.5f;
            // Shift so the board is centred in the free area, not the full screen.
            float availCenterY = _bottomInsetPx + availH * 0.5f;
            float offsetPx = availCenterY - sh * 0.5f;
            _fitCenter = _boardBounds.center - new Vector2(0f, offsetPx * unitsPerPixel);
            // Allow zooming until a cell is roughly 1/7 of the screen width.
            _minSize = Mathf.Min(_fitSize, Mathf.Max(1.6f, 7f * sh / sw * 0.5f));
        }

        public void ResetZoom(bool instant = false)
        {
            _inspecting = false;
            _targetSize = _fitSize;
            _targetCenter = _fitCenter;
            if (instant || ReducedMotion) Snap();
        }

        private void Snap()
        {
            if (Camera == null) return;
            Camera.orthographicSize = _targetSize;
            var p = Camera.transform.position;
            Camera.transform.position = new Vector3(_targetCenter.x, _targetCenter.y, p.z);
        }

        public Vector2 ScreenToWorld(Vector2 screen)
        {
            var w = Camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -Camera.transform.position.z));
            return new Vector2(w.x, w.y);
        }

        private float UnitsPerPixel => Camera.orthographicSize * 2f / Mathf.Max(1, Camera.pixelHeight);

        public void PanPixels(Vector2 deltaPx)
        {
            if (_inspecting) return;
            _targetCenter -= deltaPx * (_targetSize * 2f / Mathf.Max(1, Camera.pixelHeight));
            ClampTarget();
            Snap(); // panning tracks the finger exactly
        }

        public void ZoomAround(Vector2 screenPoint, float factor)
        {
            if (_inspecting || factor <= 0f) return;
            var before = ScreenToWorld(screenPoint);
            float newSize = Mathf.Clamp(_targetSize / factor, _minSize, _fitSize);
            // Keep the world point under the fingers fixed.
            float ratio = newSize / Mathf.Max(0.0001f, Camera.orthographicSize);
            var camCenter = (Vector2)Camera.transform.position;
            _targetCenter = before + (camCenter - before) * ratio;
            _targetSize = newSize;
            ClampTarget();
            Snap();
        }

        public void BeginInspect(Vector2 screenPoint)
        {
            if (_inspecting) return;
            _preInspectSize = _targetSize;
            _preInspectCenter = _targetCenter;
            _inspecting = true;
            var world = ScreenToWorld(screenPoint);
            _targetSize = Mathf.Max(_minSize * 0.85f, _targetSize * 0.5f);
            _targetCenter = world;
            if (ReducedMotion) Snap();
        }

        public void EndInspect()
        {
            if (!_inspecting) return;
            _inspecting = false;
            _targetSize = _preInspectSize;
            _targetCenter = _preInspectCenter;
            if (ReducedMotion) Snap();
        }

        private void ClampTarget()
        {
            // At full fit the board is centred; when zoomed, the view centre may roam anywhere over the board so
            // every edge can be brought to the middle of the screen, but the board can never be lost off-screen.
            if (_targetSize >= _fitSize * 0.999f)
            {
                _targetCenter = _fitCenter;
                return;
            }
            var b = _boardBounds;
            _targetCenter = new Vector2(Mathf.Clamp(_targetCenter.x, b.xMin, b.xMax), Mathf.Clamp(_targetCenter.y, b.yMin, b.yMax));
        }

        private void LateUpdate()
        {
            if (Camera == null || _targetSize <= 0.01f) return;
            float k = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
            Camera.orthographicSize = Mathf.Lerp(Camera.orthographicSize, _targetSize, k);
            var p = Camera.transform.position;
            var c = Vector2.Lerp(p, _targetCenter, k);
            Camera.transform.position = new Vector3(c.x, c.y, p.z);
        }

        /// <summary>Screen size of one board cell in pixels at the current zoom.</summary>
        public float CellSizePixels => 1f / Mathf.Max(1e-5f, UnitsPerPixel);
    }
}
