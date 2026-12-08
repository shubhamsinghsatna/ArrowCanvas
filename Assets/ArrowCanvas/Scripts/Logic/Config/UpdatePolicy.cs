using System;

namespace ArrowCanvas.Config
{
    /// <summary>Remote Config keys and their in-app defaults (used until a fetch succeeds, and offline).</summary>
    public static class RemoteKeys
    {
        /// <summary>Versions below this must update before playing (e.g. "1.0.3"). Empty = no forced update.</summary>
        public const string UpdateMinVersion = "update_min_version";
        /// <summary>Newest version on the store. Older versions get an optional prompt. Empty = no prompt.</summary>
        public const string UpdateLatestVersion = "update_latest_version";
        /// <summary>Hours before the optional prompt for the same version is shown again.</summary>
        public const string UpdatePromptIntervalHours = "update_prompt_interval_hours";
        /// <summary>Optional custom message for the prompt. Empty = the localized default text.</summary>
        public const string UpdateMessage = "update_message";
        /// <summary>Optional store link. Empty = this app's Google Play page.</summary>
        public const string UpdateUrl = "update_url";

        public static readonly (string Key, object Value)[] Defaults =
        {
            (UpdateMinVersion, ""),
            (UpdateLatestVersion, ""),
            (UpdatePromptIntervalHours, 72L),
            (UpdateMessage, ""),
            (UpdateUrl, ""),
        };
    }

    /// <summary>Dotted numeric versions ("1.2.10"); missing parts count as 0, anything after the digits is ignored.</summary>
    public readonly struct AppVersion : IComparable<AppVersion>
    {
        private readonly int _major, _minor, _patch;

        private AppVersion(int major, int minor, int patch)
        {
            _major = major;
            _minor = minor;
            _patch = patch;
        }

        public static bool TryParse(string text, out AppVersion version)
        {
            version = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var parts = text.Trim().TrimStart('v', 'V').Split('.');
            var n = new int[3];
            int used = 0;
            for (int i = 0; i < parts.Length && i < 3; i++)
            {
                string digits = string.Empty;
                foreach (char c in parts[i])
                {
                    if (c < '0' || c > '9') break;
                    digits += c;
                }
                if (digits.Length == 0) break;
                if (!int.TryParse(digits, out n[i])) return false;
                used++;
            }
            if (used == 0) return false;
            version = new AppVersion(n[0], n[1], n[2]);
            return true;
        }

        public int CompareTo(AppVersion other)
        {
            if (_major != other._major) return _major.CompareTo(other._major);
            if (_minor != other._minor) return _minor.CompareTo(other._minor);
            return _patch.CompareTo(other._patch);
        }

        public override string ToString() => $"{_major}.{_minor}.{_patch}";
    }

    public enum UpdateDecision
    {
        None,
        /// <summary>"Update available": Update or Later.</summary>
        Optional,
        /// <summary>"Update required": the game cannot continue on this version.</summary>
        Required
    }

    /// <summary>
    /// Store-update trigger rules (pure, unit-tested). Required when the installed version is below the minimum;
    /// optional when below the latest, at most once per latest version per interval; otherwise nothing.
    /// Malformed remote values never block the player.
    /// </summary>
    public static class UpdatePolicy
    {
        public static UpdateDecision Evaluate(string installed, string minVersion, string latestVersion,
            string lastPromptedVersion, long lastPromptUnix, long nowUnix, long intervalHours)
        {
            if (!AppVersion.TryParse(installed, out var current)) return UpdateDecision.None;
            if (AppVersion.TryParse(minVersion, out var min) && current.CompareTo(min) < 0) return UpdateDecision.Required;
            if (!AppVersion.TryParse(latestVersion, out var latest) || current.CompareTo(latest) >= 0) return UpdateDecision.None;

            bool sameVersionAsked = AppVersion.TryParse(lastPromptedVersion, out var asked) && asked.CompareTo(latest) == 0;
            if (!sameVersionAsked) return UpdateDecision.Optional;
            long interval = Math.Max(1L, intervalHours) * 3600L;
            return nowUnix - lastPromptUnix >= interval ? UpdateDecision.Optional : UpdateDecision.None;
        }
    }
}
