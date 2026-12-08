using System;
using System.Collections.Generic;
using ArrowCanvas.Analytics;
using ArrowCanvas.Config;
using UnityEngine;
#if ARROWCANVAS_FIREBASE_REMOTECONFIG
using Firebase.Extensions;
using Firebase.RemoteConfig;
#endif

namespace ArrowCanvas.RemoteConfig
{
    public interface IRemoteConfig
    {
        string Name { get; }
        string GetString(string key);
        long GetLong(string key);
        /// <summary>Fetches and activates the latest values (throttled by the backend); onDone(true) when new values are active.</summary>
        void Refresh(Action<bool> onDone);
        /// <summary>Raised after new values become active.</summary>
        event Action Updated;
    }

    /// <summary>In-app defaults only (no SDK, editor, offline before the first fetch).</summary>
    public sealed class DefaultRemoteConfig : IRemoteConfig
    {
        private readonly Dictionary<string, object> Values = new Dictionary<string, object>();
        public string Name => "Defaults";
        public event Action Updated { add { } remove { } }

        public DefaultRemoteConfig()
        {
            foreach (var (key, value) in RemoteKeys.Defaults) Values[key] = value;
        }

        public string GetString(string key) => Values.TryGetValue(key, out var v) ? Convert.ToString(v) ?? string.Empty : string.Empty;
        public long GetLong(string key) => Values.TryGetValue(key, out var v) && long.TryParse(Convert.ToString(v), out long n) ? n : 0L;
        public void Refresh(Action<bool> onDone) => onDone?.Invoke(false);

        /// <summary>Editor/QA override, e.g. to preview the update prompt.</summary>
        public void Set(string key, object value) => Values[key] = value;
    }

#if ARROWCANVAS_FIREBASE_REMOTECONFIG
    /// <summary>
    /// Firebase Remote Config with the same in-app defaults. Values are cached by Firebase between launches, so the
    /// last fetched configuration applies even offline. Fetches are throttled (1 hour in release, 0 in dev builds).
    /// </summary>
    public sealed class FirebaseRemoteConfigService : IRemoteConfig
    {
        private bool _ready;
        public string Name => "Firebase";
        public event Action Updated;

        private static FirebaseRemoteConfig Rc => FirebaseRemoteConfig.DefaultInstance;

        public string GetString(string key) => _ready ? Rc.GetValue(key).StringValue : Fallback.GetString(key);
        public long GetLong(string key) => _ready ? Rc.GetValue(key).LongValue : Fallback.GetLong(key);

        private static readonly DefaultRemoteConfig Fallback = new DefaultRemoteConfig();

        public void Refresh(Action<bool> onDone)
        {
            FirebaseBootstrap.WhenReady(ok =>
            {
                if (!ok) { onDone?.Invoke(false); return; }
                var defaults = new Dictionary<string, object>();
                foreach (var (key, value) in RemoteKeys.Defaults) defaults[key] = value;
                var settings = new ConfigSettings
                {
                    MinimumFetchIntervalInMilliseconds = Debug.isDebugBuild ? 0UL : 3600UL * 1000UL,
                    FetchTimeoutInMilliseconds = 15000UL
                };
                Rc.SetConfigSettingsAsync(settings).ContinueWithOnMainThread(_ =>
                Rc.SetDefaultsAsync(defaults).ContinueWithOnMainThread(__ =>
                {
                    _ready = true; // cached values from the last session are active now
                    Rc.FetchAndActivateAsync().ContinueWithOnMainThread(task =>
                    {
                        bool changed = !task.IsFaulted && !task.IsCanceled && task.Result;
                        if (task.IsFaulted) Debug.LogWarning("[RemoteConfig] Fetch failed: " + task.Exception?.GetBaseException().Message);
                        else Debug.Log("[RemoteConfig] Fetched" + (changed ? " (new values active)." : " (no changes)."));
                        if (changed) Updated?.Invoke();
                        onDone?.Invoke(changed);
                    });
                }));
            });
        }
    }
#endif
}
