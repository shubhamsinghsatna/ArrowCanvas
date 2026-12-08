using System;
using ArrowCanvas.Analytics;
using ArrowCanvas.Config;
using ArrowCanvas.Core;
using ArrowCanvas.Services;
using UnityEngine;

namespace ArrowCanvas.RemoteConfig
{
    /// <summary>
    /// Store-update trigger driven by Remote Config (keys in <see cref="RemoteKeys"/>). Decides with
    /// <see cref="UpdatePolicy"/> and hands a pending prompt to the UI, which shows it only on menu screens.
    /// </summary>
    public sealed class UpdateChecker
    {
        private readonly IRemoteConfig _config;
        private readonly SaveManager _save;
        private readonly IClock _clock;
        private readonly GameAnalytics _analytics;

        public UpdateDecision Pending { get; private set; }
        public string LatestVersion => _config.GetString(RemoteKeys.UpdateLatestVersion);
        public string CustomMessage => _config.GetString(RemoteKeys.UpdateMessage);
        public event Action<UpdateDecision> PromptReady;

        public UpdateChecker(IRemoteConfig config, SaveManager save, IClock clock, GameAnalytics analytics)
        {
            _config = config;
            _save = save;
            _clock = clock;
            _analytics = analytics;
            _config.Updated += Evaluate;
        }

        /// <summary>Re-reads the active values (also called once at start-up with cached values).</summary>
        public void Evaluate()
        {
            var profile = _save.Data.profile;
            var decision = UpdatePolicy.Evaluate(Application.version,
                _config.GetString(RemoteKeys.UpdateMinVersion), _config.GetString(RemoteKeys.UpdateLatestVersion),
                profile.lastUpdatePromptVersion, profile.lastUpdatePromptUnix, _clock.UnixNow,
                _config.GetLong(RemoteKeys.UpdatePromptIntervalHours));
            if (decision == UpdateDecision.None || decision == Pending) return;
            Pending = decision;
            PromptReady?.Invoke(decision);
        }

        /// <summary>Called by the prompt when shown; optional prompts are then snoozed for this version.</summary>
        public void MarkShown(UpdateDecision decision)
        {
            _analytics?.UpdatePrompt(Kind(decision), "shown", LatestVersion);
            if (decision != UpdateDecision.Optional) return;
            var profile = _save.Data.profile;
            profile.lastUpdatePromptVersion = LatestVersion;
            profile.lastUpdatePromptUnix = _clock.UnixNow;
            _save.Save();
            Pending = UpdateDecision.None;
        }

        public void OpenStore(UpdateDecision decision)
        {
            _analytics?.UpdatePrompt(Kind(decision), "update", LatestVersion);
            string url = _config.GetString(RemoteKeys.UpdateUrl);
            if (string.IsNullOrWhiteSpace(url))
                url = Application.platform == RuntimePlatform.Android
                    ? "market://details?id=" + Application.identifier
                    : "https://play.google.com/store/apps/details?id=" + Application.identifier;
            Application.OpenURL(url);
        }

        public void Later(UpdateDecision decision) => _analytics?.UpdatePrompt(Kind(decision), "later", LatestVersion);

        private static string Kind(UpdateDecision d) => d == UpdateDecision.Required ? "required" : "optional";
    }
}
