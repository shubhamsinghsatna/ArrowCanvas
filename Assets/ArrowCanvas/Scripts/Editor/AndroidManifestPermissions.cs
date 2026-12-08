#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEngine;

namespace ArrowCanvas.EditorTools
{
    /// <summary>
    /// Adds the permissions the game needs that Unity does not add on its own. VIBRATE: haptics go through the
    /// Android Vibrator over JNI, which Unity's script scan does not see, and without the permission every
    /// vibration is refused.
    /// </summary>
    public sealed class AndroidManifestPermissions : IPostGenerateGradleAndroidProject
    {
        private const string AndroidNs = "http://schemas.android.com/apk/res/android";
        private static readonly string[] Required = { "android.permission.VIBRATE" };

        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            string manifestPath = Path.Combine(unityLibraryPath, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath))
            {
                Debug.LogWarning("[Setup] AndroidManifest.xml not found at " + manifestPath);
                return;
            }
            var doc = new XmlDocument();
            doc.Load(manifestPath);
            var manifest = doc.DocumentElement;
            if (manifest == null) return;
            bool changed = false;
            foreach (string permission in Required)
            {
                bool present = false;
                foreach (XmlNode node in manifest.SelectNodes("uses-permission"))
                    if (node is XmlElement e && e.GetAttribute("name", AndroidNs) == permission) present = true;
                if (present) continue;
                var element = doc.CreateElement("uses-permission");
                element.SetAttribute("name", AndroidNs, permission);
                manifest.PrependChild(element);
                changed = true;
            }
            if (changed) doc.Save(manifestPath);
        }
    }
}
#endif
