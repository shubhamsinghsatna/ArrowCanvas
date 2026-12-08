using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ArrowCanvas.EditorTools
{
    /// <summary>
    /// Android builds. Release signing reads the keystore from environment variables so secrets never live in the
    /// project: ARROWCANVAS_KEYSTORE (path), ARROWCANVAS_KEYSTORE_PASS, ARROWCANVAS_KEY_ALIAS, ARROWCANVAS_KEY_PASS.
    /// Without them Unity signs with the debug key (fine for testing, not accepted by Google Play).
    /// </summary>
    public static class BuildScript
    {
        [MenuItem("ArrowCanvas/Build/Android App Bundle (Release AAB)", priority = 40)]
        public static void BuildAabMenu()
        {
            bool keystoreSet = PlayerSettings.Android.useCustomKeystore && File.Exists(PlayerSettings.Android.keystoreName);
            if (keystoreSet && (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass)))
            {
                // Unity forgets the passwords when the editor restarts; building now would silently fall back to the debug key.
                EditorUtility.DisplayDialog("Enter the keystore passwords",
                    "The upload keystore is selected but its passwords are empty (Unity forgets them when the editor restarts).\n\n" +
                    "Open Edit > Project Settings > Player > Android > Publishing Settings, enter the keystore and key passwords, then build again.",
                    "OK");
                SettingsService.OpenProjectSettings("Project/Player");
                return;
            }
            if (!keystoreSet && !EditorUtility.DisplayDialog("Upload key not configured",
                    "No release keystore is set in Player Settings > Publishing Settings. The AAB will be signed with the DEBUG key and Google Play will reject it.\n\nBuild anyway?",
                    "Build (debug-signed)", "Cancel"))
                return;
            if (Build(true, false, "Builds/Android/ArrowCanvas.aab"))
                EditorUtility.RevealInFinder("Builds/Android/ArrowCanvas.aab");
        }

        [MenuItem("ArrowCanvas/Build/Android APK (Development)", priority = 41)]
        public static void BuildApkMenu() => Build(false, true, "Builds/Android/ArrowCanvas-dev.apk");

        /// <summary>CLI: -executeMethod ArrowCanvas.EditorTools.BuildScript.BuildFromCommandLine [-aab|-apk] [-dev] [-out path]</summary>
        public static void BuildFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            bool aab = Array.IndexOf(args, "-apk") < 0;
            bool dev = Array.IndexOf(args, "-dev") >= 0;
            string output = aab ? "Builds/Android/ArrowCanvas.aab" : "Builds/Android/ArrowCanvas.apk";
            int outIndex = Array.IndexOf(args, "-out");
            if (outIndex >= 0 && outIndex + 1 < args.Length) output = args[outIndex + 1];
            int vcIndex = Array.IndexOf(args, "-versionCode");
            if (vcIndex >= 0 && vcIndex + 1 < args.Length && int.TryParse(args[vcIndex + 1], out int code))
                PlayerSettings.Android.bundleVersionCode = code;
            int vnIndex = Array.IndexOf(args, "-versionName");
            if (vnIndex >= 0 && vnIndex + 1 < args.Length) PlayerSettings.bundleVersion = args[vnIndex + 1];
            var ok = Build(aab, dev, output);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private const string AdMobAdapterDeps = "Assets/LevelPlay/Editor/ISAdMobAdapterDependencies.xml";
        private const string MediatedNetworkSettings = "Assets/LevelPlay/Resources/LevelPlayMediatedNetworkSettings.asset";

        /// <summary>
        /// The Google Mobile Ads SDK (pulled in by LevelPlay's AdMob adapter) crashes the app on launch when the AdMob
        /// App ID is missing from the manifest. LevelPlay writes it from Mediated Network Settings, so refuse to build
        /// without it rather than ship a build that cannot start.
        /// </summary>
        public static string CheckAdMobAppId()
        {
            if (!File.Exists(AdMobAdapterDeps)) return null;
            var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>(MediatedNetworkSettings);
            if (settings != null)
            {
                var so = new SerializedObject(settings);
                bool enabled = so.FindProperty("EnableAdmob")?.boolValue ?? false;
                string id = so.FindProperty("AdmobAndroidAppId")?.stringValue ?? string.Empty;
                if (enabled && id.StartsWith("ca-app-pub-") && id.Contains("~")) return null;
            }
            return "The LevelPlay AdMob adapter is installed but no AdMob Android App ID is set, so the app would crash on launch.\n\n" +
                   "Open Ads Mediation > Developer Settings > Mediated Network Settings, tick AdMob and paste the App ID " +
                   "(ca-app-pub-...~...), or remove the AdMob adapter in Ads Mediation > Network Manager.";
        }

        public static bool Build(bool appBundle, bool development, string outputPath)
        {
            // URP-only shaders are stripped (and render magenta) when no pipeline asset is assigned.
            if (!RenderPipelineAutoSetup.EnsureAssigned())
            {
                Debug.LogError("[Build] No URP render pipeline asset could be assigned; arrows would render magenta. Run ArrowCanvas > Setup > Configure Render Pipeline (URP).");
                return false;
            }
            string admobProblem = CheckAdMobAppId();
            if (admobProblem != null)
            {
                Debug.LogError("[Build] " + admobProblem);
                if (!Application.isBatchMode) EditorUtility.DisplayDialog("AdMob App ID missing", admobProblem, "OK");
                return false;
            }
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = appBundle;
            ConfigureSigning();
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.MainScenePath },
                locationPathName = outputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = development ? BuildOptions.Development : BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[Build] Version {PlayerSettings.bundleVersion} ({PlayerSettings.Android.bundleVersionCode}), package {PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android)}, signed with {(PlayerSettings.Android.useCustomKeystore ? "upload key" : "DEBUG key")}.");
            Debug.Log($"[Build] {summary.result}: {summary.outputPath} ({summary.totalSize / (1024f * 1024f):0.0} MB) in {summary.totalTime}, {summary.totalErrors} errors, {summary.totalWarnings} warnings.");
            return summary.result == BuildResult.Succeeded;
        }

        private static void ConfigureSigning()
        {
            string keystore = Environment.GetEnvironmentVariable("ARROWCANVAS_KEYSTORE");
            if (!string.IsNullOrEmpty(keystore) && !File.Exists(keystore))
                throw new FileNotFoundException("Release keystore not found", keystore); // never silently fall back to debug
            if (string.IsNullOrEmpty(keystore))
            {
                // Respect a keystore set up in Player Settings > Publishing Settings (passwords entered in the editor).
                if (PlayerSettings.Android.useCustomKeystore && File.Exists(PlayerSettings.Android.keystoreName) &&
                    !string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) && !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                {
                    Debug.Log($"[Build] Signing with the keystore from Publishing Settings: {PlayerSettings.Android.keystoreName}");
                    return;
                }
                PlayerSettings.Android.useCustomKeystore = false;
                Debug.LogWarning("[Build] No release keystore configured; using the debug key (not valid for Google Play uploads).");
                return;
            }
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystore;
            PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("ARROWCANVAS_KEYSTORE_PASS");
            PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("ARROWCANVAS_KEY_ALIAS");
            PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("ARROWCANVAS_KEY_PASS");
        }
    }
}
