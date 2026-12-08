using System;
using ArrowCanvas.Persistence;
using UnityEngine;

namespace ArrowCanvas.Services
{
    public enum HapticKind
    {
        /// <summary>Lightest: menu and HUD button taps.</summary>
        Tick,
        /// <summary>An arrow escapes.</summary>
        Soft,
        /// <summary>A blocked move.</summary>
        Warning,
        /// <summary>Level complete.</summary>
        Celebration
    }

    /// <summary>
    /// Haptic feedback through the Android Vibrator (needs the VIBRATE permission, added to the manifest by
    /// Editor/AndroidManifestPermissions). Uses the system's predefined click/tick effects on Android 10+ (crisp on
    /// phones with a good motor), short one-shots before that. Nothing happens on devices without a vibrator
    /// (<see cref="IsSupported"/>), or when the player turns Vibration off in Settings.
    /// </summary>
    public sealed class HapticManager
    {
        private const float MinTickInterval = 0.05f;

        private readonly SettingsSave _settings;
        private float _lastTick = -1f;
#if UNITY_ANDROID && !UNITY_EDITOR
        // android.os.VibrationEffect predefined effect ids
        private const int EffectClick = 0, EffectDoubleClick = 1, EffectTick = 2;
        private AndroidJavaObject _vibrator;
        private int _sdk;
        private bool _initialised;
#endif

        public HapticManager(SettingsSave settings) => _settings = settings;

        /// <summary>False on devices without a vibration motor; the Vibration setting is hidden there.</summary>
        public bool IsSupported
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try { EnsureInit(); } catch (Exception) { _vibrator = null; }
                return _vibrator != null;
#elif UNITY_EDITOR
                return true; // keep the setting visible for layout work
#else
                return SystemInfo.supportsVibration;
#endif
            }
        }

        public void Play(HapticKind kind)
        {
            if (_settings == null || !_settings.hapticsEnabled) return;
            if (kind == HapticKind.Tick)
            {
                // Rapid taps would otherwise blur into one long buzz.
                float now = Time.unscaledTime;
                if (now - _lastTick < MinTickInterval) return;
                _lastTick = now;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                EnsureInit();
                if (_vibrator == null) return;
                switch (kind)
                {
                    case HapticKind.Tick: Predefined(EffectTick, 10, 40); break;
                    case HapticKind.Soft: Predefined(EffectClick, 18, 80); break;
                    case HapticKind.Warning: Predefined(EffectDoubleClick, 55, 170); break;
                    default: Waveform(new long[] { 0, 40, 60, 70 }, new[] { 0, 200, 0, 255 }); break;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Haptics] " + e.Message);
                _vibrator = null; // e.g. missing permission: stop trying for this session
            }
#else
            if (kind == HapticKind.Celebration && Application.isMobilePlatform) Handheld.Vibrate();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void EnsureInit()
        {
            if (_initialised) return;
            _initialised = true;
            using (var version = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = version.GetStatic<int>("SDK_INT");
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            if (_vibrator != null && !_vibrator.Call<bool>("hasVibrator")) _vibrator = null;
            Debug.Log(_vibrator != null ? $"[Haptics] Vibrator ready (API {_sdk})." : "[Haptics] No vibrator on this device.");
        }

        /// <summary>System click/tick effect on Android 10+, otherwise a short one-shot of the given strength.</summary>
        private void Predefined(int effectId, long fallbackMs, int fallbackAmplitude)
        {
            if (_sdk >= 29)
            {
                using (var effect = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var e = effect.CallStatic<AndroidJavaObject>("createPredefined", effectId))
                    _vibrator.Call("vibrate", e);
            }
            else OneShot(fallbackMs, fallbackAmplitude);
        }

        private void OneShot(long ms, int amplitude)
        {
            if (_sdk >= 26)
            {
                using (var effect = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var e = effect.CallStatic<AndroidJavaObject>("createOneShot", ms, amplitude))
                    _vibrator.Call("vibrate", e);
            }
            else _vibrator.Call("vibrate", ms);
        }

        private void Waveform(long[] timings, int[] amplitudes)
        {
            if (_sdk >= 26)
            {
                using (var effect = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var e = effect.CallStatic<AndroidJavaObject>("createWaveform", timings, amplitudes, -1))
                    _vibrator.Call("vibrate", e);
            }
            else _vibrator.Call("vibrate", timings, -1);
        }
#endif
    }
}
