using System.Collections.Generic;
using System.Text;
using UnityEngine;
#if ARROWCANVAS_FIREBASE_ANALYTICS
using Firebase.Analytics;
#endif

namespace ArrowCanvas.Analytics
{
    /// <summary>One analytics parameter (string, integer or decimal).</summary>
    public readonly struct AnalyticsParam
    {
        public readonly string Name;
        public readonly string Text;
        public readonly long Number;
        public readonly double Decimal;
        public readonly int Kind; // 0 text, 1 integer, 2 decimal

        private AnalyticsParam(string name, string text, long number, double dec, int kind)
        {
            Name = name;
            Text = text;
            Number = number;
            Decimal = dec;
            Kind = kind;
        }

        public static AnalyticsParam Of(string name, string value) => new AnalyticsParam(name, value ?? string.Empty, 0, 0, 0);
        public static AnalyticsParam Of(string name, long value) => new AnalyticsParam(name, null, value, 0, 1);
        public static AnalyticsParam Of(string name, bool value) => new AnalyticsParam(name, null, value ? 1 : 0, 0, 1);
        public static AnalyticsParam Of(string name, double value) => new AnalyticsParam(name, null, 0, value, 2);

        public override string ToString() => Kind == 0 ? $"{Name}={Text}" : Kind == 1 ? $"{Name}={Number}" : $"{Name}={Decimal:0.######}";
    }

    public interface IAnalyticsService
    {
        string Name { get; }
        void LogEvent(string name, params AnalyticsParam[] parameters);
        void SetUserProperty(string name, string value);
        /// <summary>Player's choice in Privacy (and the US "do not sell/share" opt-out for ad personalisation).</summary>
        void ApplyPrivacy(bool collectionEnabled, bool allowAdPersonalization);
    }

    /// <summary>
    /// Used until the Firebase SDK is installed, and in the editor: events go to the console (development builds
    /// and editor only) so instrumentation can be checked without sending anything anywhere.
    /// </summary>
    public sealed class LogAnalyticsService : IAnalyticsService
    {
        private bool _enabled = true;
        public string Name => "Log";

        public void LogEvent(string name, params AnalyticsParam[] parameters)
        {
            if (!_enabled || !Debug.isDebugBuild) return;
            var sb = new StringBuilder("[Analytics] ").Append(name);
            if (parameters != null) foreach (var p in parameters) sb.Append(' ').Append(p);
            Debug.Log(sb.ToString());
        }

        public void SetUserProperty(string name, string value)
        {
            if (_enabled && Debug.isDebugBuild) Debug.Log($"[Analytics] user property {name}={value}");
        }

        public void ApplyPrivacy(bool collectionEnabled, bool allowAdPersonalization) => _enabled = collectionEnabled;
    }

#if ARROWCANVAS_FIREBASE_ANALYTICS
    /// <summary>Firebase Analytics. Events logged before Firebase is ready are queued and sent once it is.</summary>
    public sealed class FirebaseAnalyticsService : IAnalyticsService
    {
        private readonly Queue<System.Action> _pending = new Queue<System.Action>();
        private bool _ready;
        public string Name => "Firebase";

        public FirebaseAnalyticsService()
        {
            FirebaseBootstrap.WhenReady(ok =>
            {
                _ready = ok;
                if (!ok) { _pending.Clear(); return; }
                while (_pending.Count > 0) _pending.Dequeue()();
            });
        }

        private void Run(System.Action action)
        {
            if (_ready) action();
            else if (_pending.Count < 200) _pending.Enqueue(action);
        }

        public void LogEvent(string name, params AnalyticsParam[] parameters)
        {
            var list = new Parameter[parameters?.Length ?? 0];
            for (int i = 0; i < list.Length; i++)
            {
                var p = parameters[i];
                list[i] = p.Kind == 0 ? new Parameter(p.Name, p.Text) : p.Kind == 1 ? new Parameter(p.Name, p.Number) : new Parameter(p.Name, p.Decimal);
            }
            Run(() => FirebaseAnalytics.LogEvent(name, list));
        }

        public void SetUserProperty(string name, string value) => Run(() => FirebaseAnalytics.SetUserProperty(name, value));

        public void ApplyPrivacy(bool collectionEnabled, bool allowAdPersonalization)
        {
            Run(() =>
            {
                FirebaseAnalytics.SetAnalyticsCollectionEnabled(collectionEnabled);
                var personal = allowAdPersonalization ? ConsentStatus.Granted : ConsentStatus.Denied;
                FirebaseAnalytics.SetConsent(new Dictionary<ConsentType, ConsentStatus>
                {
                    { ConsentType.AnalyticsStorage, collectionEnabled ? ConsentStatus.Granted : ConsentStatus.Denied },
                    { ConsentType.AdStorage, personal },
                    { ConsentType.AdUserData, personal },
                    { ConsentType.AdPersonalization, personal },
                });
            });
        }
    }
#endif
}
