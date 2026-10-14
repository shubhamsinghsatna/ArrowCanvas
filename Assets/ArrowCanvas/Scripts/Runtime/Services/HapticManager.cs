using System;
using ArrowCanvas.Persistence;
using UnityEngine;

namespace ArrowCanvas.Services
{
    public enum HapticKind
    {
        Soft,
        Warning,
        Celebration
    }

    /// <summary>Android vibration via VibrationEffect (API 26+) with a legacy fallback. Fully optional in settings.</summary>
    public sealed class HapticManager
    {
        private readonly SettingsSave _settings;
#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _vibrator;
        private int _sdk;
        private bool _initialised;
#endif

        public HapticManager(SettingsSave settings) => _settings = settings;

        public void Play(HapticKind kind)
        {
            if (_settings == null || !_settings.hapticsEnabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                EnsureInit();
                if (_vibrator == null) return;
                switch (kind)
                {
                    case HapticKind.Soft: Vibrate(18, 60); break;
                    case HapticKind.Warning: Vibrate(55, 170); break;
                    default: VibratePattern(new long[] { 0, 40, 60, 70 }, new[] { 0, 200, 0, 255 }); break;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Haptics] " + e.Message);
                _vibrator = null;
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
        }

        private void Vibrate(long ms, int amplitude)
        {
            if (_sdk >= 26)
            {
                using (var effect = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var e = effect.CallStatic<AndroidJavaObject>("createOneShot", ms, amplitude))
                    _vibrator.Call("vibrate", e);
            }
            else _vibrator.Call("vibrate", ms);
        }

        private void VibratePattern(long[] timings, int[] amplitudes)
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
