using System;
using System.Collections.Generic;
using System.Globalization;
using ArrowCanvas.Core;
using UnityEngine;

namespace ArrowCanvas.Services
{
    [Serializable]
    public sealed class LocalizationEntry
    {
        public string k;
        public string v;
    }

    [Serializable]
    public sealed class LocalizationTable
    {
        public string language;
        public string displayName;
        /// <summary>False until a font asset covering the script is bundled (e.g. Devanagari for Hindi).</summary>
        public bool fontReady = true;
        public List<LocalizationEntry> entries = new List<LocalizationEntry>();
    }

    /// <summary>
    /// String tables in Resources/Localization/{lang}.json. Controllers only ever reference keys; English is the
    /// fallback for missing keys, and a missing key renders as the key itself so gaps are visible during QA.
    /// </summary>
    public sealed class LocalizationManager
    {
        public static readonly string[] SupportedLanguages = { "en", "hi" };
        private readonly Dictionary<string, string> _active = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _fallback = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly EventBus _events;

        public string Language { get; private set; } = "en";
        public CultureInfo Culture { get; private set; } = CultureInfo.InvariantCulture;

        public LocalizationManager(EventBus events, string language)
        {
            _events = events;
            Load("en", _fallback);
            SetLanguage(language, false);
        }

        public static LocalizationTable LoadTable(string language)
        {
            var asset = Resources.Load<TextAsset>("Localization/" + language);
            if (asset == null) return null;
            try { return JsonUtility.FromJson<LocalizationTable>(asset.text); }
            catch (Exception e)
            {
                Debug.LogError($"[Localization] Failed to parse {language}: {e.Message}");
                return null;
            }
        }

        public bool IsLanguageUsable(string language)
        {
            var t = LoadTable(language);
            return t != null && t.fontReady;
        }

        private static void Load(string language, Dictionary<string, string> target)
        {
            target.Clear();
            var table = LoadTable(language);
            if (table?.entries == null) return;
            foreach (var e in table.entries)
                if (!string.IsNullOrEmpty(e.k)) target[e.k] = e.v ?? string.Empty;
        }

        public void SetLanguage(string language, bool notify = true)
        {
            if (string.IsNullOrEmpty(language) || !IsLanguageUsable(language)) language = "en";
            Language = language;
            Load(language, _active);
            try { Culture = CultureInfo.GetCultureInfo(language == "hi" ? "hi-IN" : "en-US"); }
            catch (CultureNotFoundException) { Culture = CultureInfo.InvariantCulture; }
            if (notify) _events?.Publish(new LanguageChangedEvent { Language = language });
        }

        public bool Has(string key) => _active.ContainsKey(key) || _fallback.ContainsKey(key);

        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            if (_active.TryGetValue(key, out var v)) return v;
            if (_fallback.TryGetValue(key, out v)) return v;
            return key;
        }

        public string Format(string key, params object[] args)
        {
            try { return string.Format(Culture, Get(key), args); }
            catch (FormatException) { return Get(key); }
        }

        public string FormatTime(long ms)
        {
            var t = TimeSpan.FromMilliseconds(Math.Max(0, ms));
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
        }
    }
}
