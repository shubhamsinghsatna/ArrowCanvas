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
        public static void BuildAabMenu() => Build(true, false, "Builds/Android/ArrowCanvas.aab");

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
            var ok = Build(aab, dev, output);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Build(bool appBundle, bool development, string outputPath)
        {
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
            Debug.Log($"[Build] {summary.result}: {summary.outputPath} ({summary.totalSize / (1024f * 1024f):0.0} MB) in {summary.totalTime}, {summary.totalErrors} errors, {summary.totalWarnings} warnings.");
            return summary.result == BuildResult.Succeeded;
        }

        private static void ConfigureSigning()
        {
            string keystore = Environment.GetEnvironmentVariable("ARROWCANVAS_KEYSTORE");
            if (string.IsNullOrEmpty(keystore) || !File.Exists(keystore))
            {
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
