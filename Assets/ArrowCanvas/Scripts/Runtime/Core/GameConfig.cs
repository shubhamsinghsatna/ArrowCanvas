using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowCanvas.Core
{
    [Serializable]
    public sealed class NamedSprite
    {
        public string name;
        public Sprite sprite;
    }

    [Serializable]
    public sealed class NamedClip
    {
        public string name;
        public AudioClip clip;
    }

    [Serializable]
    public sealed class AnimationTuning
    {
        [Tooltip("Cells per second while an arrow escapes.")]
        public float escapeSpeed = 16f;
        public float minEscapeDuration = 0.28f;
        public float maxEscapeDuration = 0.95f;
        public AnimationCurve escapeEasing = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 1.6f), new Keyframe(1f, 1f, 1.1f, 0f));
        public float blockedBumpDuration = 0.32f;
        public AnimationCurve blockedBump = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f));
        public float shakeAmplitude = 0.12f;
        public float blockerFlashDuration = 0.75f;
        public float hintPulseSpeed = 3.2f;
        public float tapPopScale = 1.12f;
        public float completionRippleDuration = 0.9f;
        public float reducedMotionEscapeDuration = 0.18f;
    }

    /// <summary>
    /// Immutable project configuration and asset references, created by the editor setup step
    /// (ArrowCanvas > Setup > Run Full Project Setup) and loaded from Resources at boot.
    /// </summary>
    [CreateAssetMenu(menuName = "ArrowCanvas/Game Config", fileName = "ArrowCanvasConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        public const string ResourcePath = "ArrowCanvasConfig";

        public Material arrowMaterial;
        [Tooltip("Unlit sprite material for world-space sprites (URP's default sprite material is lit).")]
        public Material spriteMaterial;
        public TMPro.TMP_FontAsset font;
        public AnimationTuning animation = new AnimationTuning();
        [Tooltip("Arrow stroke half width in cells.")]
        public float arrowHalfWidth = 0.11f;
        public float arrowHeadLength = 0.32f;
        public float arrowHeadHalfWidth = 0.27f;
        public float cornerRadius = 0.42f;
        public List<NamedSprite> sprites = new List<NamedSprite>();
        public List<NamedClip> clips = new List<NamedClip>();

        private Dictionary<string, Sprite> _spriteLookup;
        private Dictionary<string, AudioClip> _clipLookup;

        public Sprite GetSprite(string name)
        {
            if (_spriteLookup == null)
            {
                _spriteLookup = new Dictionary<string, Sprite>(StringComparer.Ordinal);
                foreach (var s in sprites) if (s != null && s.sprite != null) _spriteLookup[s.name] = s.sprite;
            }
            return name != null && _spriteLookup.TryGetValue(name, out var sprite) ? sprite : null;
        }

        public AudioClip GetClip(string name)
        {
            if (_clipLookup == null)
            {
                _clipLookup = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
                foreach (var c in clips) if (c != null && c.clip != null) _clipLookup[c.name] = c.clip;
            }
            return name != null && _clipLookup.TryGetValue(name, out var clip) ? clip : null;
        }

        public static GameConfig Load()
        {
            var cfg = Resources.Load<GameConfig>(ResourcePath);
            if (cfg == null)
            {
                Debug.LogWarning("[ArrowCanvas] GameConfig missing; run ArrowCanvas > Setup > Run Full Project Setup. Using defaults.");
                cfg = CreateInstance<GameConfig>();
            }
            return cfg;
        }
    }
}
