using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace ArrowCanvas.EditorTools
{
    /// <summary>
    /// Turns the game's Firebase code on or off automatically. When the Firebase SDK assemblies are present (imported
    /// from the .unitypackage files or as UPM packages) the matching scripting defines are added for Android; when
    /// they are removed, so are the defines. Without them the game uses console analytics and in-app config defaults.
    /// </summary>
    [InitializeOnLoad]
    internal static class FirebaseDefines
    {
        private static readonly (string Define, string Type)[] Map =
        {
            ("ARROWCANVAS_FIREBASE", "Firebase.FirebaseApp, Firebase.App"),
            ("ARROWCANVAS_FIREBASE_ANALYTICS", "Firebase.Analytics.FirebaseAnalytics, Firebase.Analytics"),
            ("ARROWCANVAS_FIREBASE_REMOTECONFIG", "Firebase.RemoteConfig.FirebaseRemoteConfig, Firebase.RemoteConfig"),
        };

        static FirebaseDefines() => EditorApplication.delayCall += Sync;

        [MenuItem("ArrowCanvas/Setup/Refresh Firebase Defines", priority = 7)]
        public static void Sync()
        {
            foreach (var target in new[] { NamedBuildTarget.Android, NamedBuildTarget.Standalone })
            {
                var defines = new List<string>(PlayerSettings.GetScriptingDefineSymbols(target)
                    .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
                bool changed = false;
                foreach (var (define, type) in Map)
                {
                    bool present = Type.GetType(type) != null;
                    if (present && !defines.Contains(define)) { defines.Add(define); changed = true; }
                    else if (!present && defines.Remove(define)) changed = true;
                }
                if (!changed) continue;
                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines.Distinct()));
                Debug.Log($"[Setup] Firebase defines for {target.TargetName}: {string.Join(", ", defines.Where(d => d.StartsWith("ARROWCANVAS_FIREBASE")))}");
            }
        }
    }
}
