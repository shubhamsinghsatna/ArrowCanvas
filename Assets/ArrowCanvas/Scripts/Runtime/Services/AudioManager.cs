using System.Collections.Generic;
using ArrowCanvas.Core;
using ArrowCanvas.Persistence;
using UnityEngine;

namespace ArrowCanvas.Services
{
    public enum Sfx
    {
        Tap, Escape, Blocked, Hint, Coin, LevelComplete, Perfect, Failed, PictureUnlock, ButtonClick, DailyReward,
        ChapterComplete, ThemeUnlock, Pause
    }

    /// <summary>Separate music, gameplay SFX and UI channels with independent volume and mute.</summary>
    public sealed class AudioManager : MonoBehaviour
    {
        private const int SfxVoices = 5;
        private readonly Dictionary<Sfx, AudioClip[]> _variants = new Dictionary<Sfx, AudioClip[]>();
        private readonly List<AudioClip> _music = new List<AudioClip>();
        private AudioSource _musicSource;
        private AudioSource _uiSource;
        private AudioSource[] _sfxSources;
        private int _nextVoice;
        private int _musicIndex;
        private SettingsSave _settings;
        private readonly System.Random _variation = new System.Random(); // cosmetic only

        public void Init(GameConfig config, SettingsSave settings)
        {
            _settings = settings;
            if (_musicSource != null)
            {
                ApplySettings(); // re-initialisation after a save import/reset only swaps the settings object
                return;
            }
            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.loop = false;
            _musicSource.playOnAwake = false;
            _musicSource.priority = 0;
            _uiSource = gameObject.AddComponent<AudioSource>();
            _uiSource.playOnAwake = false;
            _sfxSources = new AudioSource[SfxVoices];
            for (int i = 0; i < SfxVoices; i++)
            {
                _sfxSources[i] = gameObject.AddComponent<AudioSource>();
                _sfxSources[i].playOnAwake = false;
            }

            Map(config, Sfx.Tap, "sfx_tap", "sfx_tap_alt_01", "sfx_tap_alt_02");
            Map(config, Sfx.Escape, "sfx_escape_01", "sfx_escape_02", "sfx_escape_03");
            Map(config, Sfx.Blocked, "sfx_blocked_01", "sfx_blocked_02");
            Map(config, Sfx.Hint, "sfx_hint");
            Map(config, Sfx.Coin, "sfx_coin");
            Map(config, Sfx.LevelComplete, "sfx_complete");
            Map(config, Sfx.Perfect, "sfx_perfect");
            Map(config, Sfx.Failed, "sfx_failed");
            Map(config, Sfx.PictureUnlock, "sfx_picture_unlock");
            Map(config, Sfx.ButtonClick, "sfx_ui_click_01", "sfx_ui_click_02");
            Map(config, Sfx.DailyReward, "sfx_daily_streak", "sfx_reward");
            Map(config, Sfx.ChapterComplete, "sfx_chapter_complete");
            Map(config, Sfx.ThemeUnlock, "sfx_theme_unlock");
            Map(config, Sfx.Pause, "sfx_pause");
            foreach (var n in new[] { "music_ambient_loop_01_demo", "music_ambient_loop_02_demo", "music_ambient_loop_03_demo" })
            {
                var clip = config.GetClip(n);
                if (clip != null) _music.Add(clip);
            }
            ApplySettings();
        }

        private void Map(GameConfig config, Sfx sfx, params string[] names)
        {
            var list = new List<AudioClip>();
            foreach (var n in names)
            {
                var c = config.GetClip(n);
                if (c != null) list.Add(c);
            }
            _variants[sfx] = list.ToArray();
        }

        public void ApplySettings()
        {
            if (_settings == null || _musicSource == null) return;
            _musicSource.volume = _settings.musicMuted ? 0f : _settings.musicVolume * 0.55f;
            float sfx = _settings.sfxMuted ? 0f : _settings.sfxVolume;
            foreach (var s in _sfxSources) s.volume = sfx;
            _uiSource.volume = _settings.sfxMuted ? 0f : _settings.uiVolume;
            if (_settings.musicMuted || _settings.musicVolume <= 0.001f) _musicSource.Pause();
            else if (!_musicSource.isPlaying && _music.Count > 0) PlayNextMusic();
        }

        private void Update()
        {
            if (_musicSource == null || _settings == null || _settings.musicMuted || _music.Count == 0) return;
            if (!_musicSource.isPlaying && Application.isFocused) PlayNextMusic();
        }

        private void PlayNextMusic()
        {
            if (_music.Count == 0) return;
            _musicSource.clip = _music[_musicIndex % _music.Count];
            _musicIndex++;
            _musicSource.Play();
        }

        public void Play(Sfx sfx, float pitch = 1f)
        {
            if (_settings == null || _settings.sfxMuted) return;
            if (!_variants.TryGetValue(sfx, out var clips) || clips.Length == 0) return;
            var clip = clips[_variation.Next(clips.Length)];
            if (sfx == Sfx.ButtonClick)
            {
                _uiSource.pitch = 1f;
                _uiSource.PlayOneShot(clip);
                return;
            }
            var src = _sfxSources[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _sfxSources.Length;
            src.pitch = pitch;
            src.clip = clip;
            src.Play();
        }

        public void SetPaused(bool paused)
        {
            if (_musicSource == null) return;
            if (paused) _musicSource.Pause();
            else if (_settings != null && !_settings.musicMuted) _musicSource.UnPause();
        }
    }
}
