using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ArrowCanvas.EditorTools
{
    /// <summary>
    /// Third-party .unitypackages (Firebase 14.x and its iOS/tvOS plugin stubs) ship plugin .meta files written by an
    /// old Unity ("PluginImporter object at version 1, below the supported minimum (2)"). Unity 6.6 warns about every
    /// one of them on each domain reload until the file is re-saved. This re-saves them once, automatically, through
    /// the importer itself, so the settings (platforms, CPU, labels used by the Google Version Handler) are kept.
    /// </summary>
    [InitializeOnLoad]
    public static class PluginMetaUpgrader
    {
        private static readonly string[] Roots = { "Assets/Firebase", "Assets/Plugins", "Assets/ExternalDependencyManager" };
        private static readonly Regex OldFormat = new Regex(@"^PluginImporter:\r?\n\s+serializedVersion: 1\r?$", RegexOptions.Multiline);

        static PluginMetaUpgrader()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (FindOutdated().Count > 0) UpgradeAll();
            };
        }

        [MenuItem("ArrowCanvas/Setup/Upgrade Old Plugin Meta Files")]
        public static void UpgradeAll()
        {
            var outdated = FindOutdated();
            if (outdated.Count == 0)
            {
                Debug.Log("[Setup] All plugin .meta files are already in the current format.");
                return;
            }
            int upgraded = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var assetPath in outdated)
                {
                    if (!(AssetImporter.GetAtPath(assetPath) is PluginImporter importer)) continue;
                    EditorUtility.SetDirty(importer);
                    importer.SaveAndReimport();
                    upgraded++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            int left = FindOutdated().Count;
            Debug.Log($"[Setup] Re-saved {upgraded} plugin .meta file(s) in the current format" + (left > 0 ? $"; {left} still outdated." : "."));
        }

        private static List<string> FindOutdated()
        {
            var result = new List<string>();
            foreach (var root in Roots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (var meta in Directory.GetFiles(root, "*.meta", SearchOption.AllDirectories))
                {
                    string text;
                    try { text = File.ReadAllText(meta); }
                    catch (IOException) { continue; }
                    if (!OldFormat.IsMatch(text)) continue;
                    result.Add(meta.Substring(0, meta.Length - ".meta".Length).Replace('\\', '/'));
                }
            }
            return result;
        }
    }
}
