using System;
using System.Collections.Generic;
using UnityEngine;
#if ARROWCANVAS_FIREBASE
using Firebase;
using Firebase.Extensions;
#endif

namespace ArrowCanvas.Analytics
{
    /// <summary>
    /// One-time Firebase start-up shared by Analytics and Remote Config. Without the Firebase SDK (or in the editor
    /// without google-services) every waiter is told "not available" and the game runs on local defaults.
    /// </summary>
    public static class FirebaseBootstrap
    {
        private static readonly List<Action<bool>> Waiters = new List<Action<bool>>();
        private static bool _started, _done, _available;

        public static bool IsAvailable => _available;

        public static void WhenReady(Action<bool> callback)
        {
            if (_done) { callback?.Invoke(_available); return; }
            if (callback != null) Waiters.Add(callback);
            if (_started) return;
            _started = true;
#if ARROWCANVAS_FIREBASE
            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                bool ok = !task.IsFaulted && !task.IsCanceled && task.Result == DependencyStatus.Available;
                if (!ok) Debug.LogWarning("[Firebase] Not available: " + (task.Exception?.GetBaseException().Message ?? task.Result.ToString()));
                else Debug.Log("[Firebase] Ready.");
                Finish(ok);
            });
#else
            Finish(false);
#endif
        }

        private static void Finish(bool available)
        {
            _available = available;
            _done = true;
            var list = Waiters.ToArray();
            Waiters.Clear();
            foreach (var w in list) w?.Invoke(available);
        }

        /// <summary>Tests only.</summary>
        public static void ResetForTests()
        {
            Waiters.Clear();
            _started = _done = _available = false;
        }
    }
}
