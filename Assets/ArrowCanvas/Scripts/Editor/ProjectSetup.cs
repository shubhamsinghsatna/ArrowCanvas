using System;
using System.Collections.Generic;
using System.IO;
using ArrowCanvas.Ads;
using ArrowCanvas.Core;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
#if ARROWCANVAS_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ArrowCanvas.EditorTools
{
    /// <summary>
    /// One-click (or CI) project configuration: Android player settings, TextMeshPro resources, materials, the
    /// GameConfig/AdsConfig assets, the picture catalog, the 200-level campaign and the scenes.
    /// Menu: ArrowCanvas > Setup > Run Full Project Setup.
    /// </summary>
    public static class ProjectSetup
    {
        public const string Root = "Assets/ArrowCanvas";
        public const string ArtPack = Root + "/Art/AssetPack";
        public const string GeneratedArt = Root + "/Art/Generated";
        public const string ResourcesDir = Root + "/Resources";
        public const string ConfigPath = ResourcesDir + "/ArrowCanvasConfig.asset";
        public const string AdsConfigPath = ResourcesDir + "/AdsConfig.asset";
        public const string MaterialPath = Root + "/Materials/ArrowStroke.mat";
        public const string SpriteMaterialPath = Root + "/Materials/SpriteUnlit.mat";
        public const string RenderingDir = Root + "/Rendering";
        public const string UrpAssetPath = RenderingDir + "/ArrowCanvas_URP.asset";
        public const string UrpRendererPath = RenderingDir + "/ArrowCanvas_URP_Renderer.asset";
        public const string MainScenePath = Root + "/Scenes/Main.unity";
        public const string DemoScenePath = Root + "/Scenes/Phase1Demo.unity";
        public const string PackageName = "in.tfptechnologies.arrowcanvas";
        public const string ProductName = "ArrowCanvas: Tap Escape";

        [MenuItem("ArrowCanvas/Setup/Run Full Project Setup", priority = 1)]
        public static void RunAllMenu()
        {
            RunAll(true);
            EditorUtility.DisplayDialog("ArrowCanvas", "Project setup finished. Open Assets/ArrowCanvas/Scenes/Main.unity and press Play.", "OK");
        }

        /// <summary>Batch-mode entry: Unity.exe -batchmode -executeMethod ArrowCanvas.EditorTools.ProjectSetup.RunFromCommandLine -quit</summary>
        /// <summary>
        /// Batch-mode entry that re-applies settings, import rules, config and scenes WITHOUT regenerating levels:
        /// Unity.exe -batchmode -executeMethod ArrowCanvas.EditorTools.ProjectSetup.RunAssetsFromCommandLine -quit
        /// </summary>
        public static void RunAssetsFromCommandLine()
        {
            try
            {
                RunAll(false);
                Debug.Log("[Setup] Assets, config and scenes refreshed (levels untouched).");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void RunFromCommandLine()
        {
            try
            {
                RunAll(true);
                Debug.Log("[Setup] Completed successfully.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void RunAll(bool generateContent)
        {
            ConfigurePlayerSettings();
            ConfigureInputHandling();
            ConfigureRenderPipeline();
            ImportTmpEssentials();
            ReimportArt();
            CreateMaterial();
            CreateAdsConfig();
            CreateGameConfig();
            SilhouetteImporter.ImportAll();
            if (generateContent && !BulkLevelGenerator.GenerateAll()) throw new Exception("Campaign generation reported invalid levels.");
            CreateScenes();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------------ player settings

        [MenuItem("ArrowCanvas/Setup/Configure Player Settings (Android)", priority = 2)]
        public static void ConfigurePlayerSettings()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "TFP Technologies";
            PlayerSettings.productName = ProductName;
            // Never move the release version backwards: only fill it in on a fresh project.
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "0.1")
                PlayerSettings.bundleVersion = "2.0.0";
            PlayerSettings.Android.bundleVersionCode = Math.Max(1, PlayerSettings.Android.bundleVersionCode);
            PlayerSettings.SetApplicationIdentifier(android, PackageName);
            // Predictive back makes Android stop sending the Back key to the game (logcat: "OnBackInvokedCallback is
            // enabled, drop Back Key Event"), so Back would do nothing on any screen. The game handles Back itself.
            PlayerSettings.Android.predictiveBackSupport = false;
            PlayerSettings.colorSpace = ColorSpace.Gamma; // exact hex colours for 2D UI/arrows and cheaper on budget GPUs

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.runInBackground = true; // volume panel / notification shade must not pause the game and its sound
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.Android.renderOutsideSafeArea = true;

            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(android, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26; // Unity 6.6 minimum (Android 8.0)
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Low);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.Android.forceInternetPermission = true; // ads only; gameplay never needs the network
            PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;
            PlayerSettings.gcIncremental = true;
            PlayerSettings.MTRendering = true;
            PlayerSettings.Android.optimizedFramePacing = true;
            EditorUserBuildSettings.buildAppBundle = true;

            PlayerSettings.SplashScreen.backgroundColor = new Color32(0x0B, 0x10, 0x20, 0xFF);
            PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
            var logo = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPack + "/Branding/arrowcanvas_logo_stacked.png");
            if (logo != null) PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(1.6f, logo) };

            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.antiAliasing = 0; // arrows use analytic shader AA
                QualitySettings.shadows = UnityEngine.ShadowQuality.Disable;
                QualitySettings.vSyncCount = 0;
                QualitySettings.realtimeReflectionProbes = false;
            }
            QualitySettings.SetQualityLevel(Mathf.Min(2, QualitySettings.names.Length - 1), true);

            AssignIcons();
            Debug.Log("[Setup] Player settings configured for Android.");
        }

        private static void AssignIcons()
        {
            var legacy = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPack + "/Publishing/icon_source_1024x1024.png");
            var fg = AssetDatabase.LoadAssetAtPath<Texture2D>(GeneratedArt + "/AppIcon/adaptive_foreground.png");
            var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(GeneratedArt + "/AppIcon/adaptive_background.png");
            if (legacy == null) return;
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { legacy }, IconKind.Application);
            // Unity 6.6 removed the Legacy/Round Android icon kinds; with min SDK 26 every device uses adaptive icons.
            if (fg != null && bg != null) SetPlatformIcons(UnityEditor.Android.AndroidPlatformIconKind.Adaptive, bg, fg);
            else Debug.LogWarning("[Setup] Adaptive icon layers missing in " + GeneratedArt + "/AppIcon; Android icon not set.");
        }

        private static void SetPlatformIcons(PlatformIconKind kind, Texture2D layer0, Texture2D layer1)
        {
            var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (var icon in icons)
            {
                icon.SetTexture(layer0, 0);
                if (layer1 != null && icon.maxLayerCount > 1) icon.SetTexture(layer1, 1);
            }
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }

        // ------------------------------------------------------------------ assets

        public static void ImportTmpEssentials()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) return;
            string package = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
            if (!File.Exists(package)) throw new FileNotFoundException("TMP Essential Resources package not found", package);
            // AssetDatabase.ImportPackage is asynchronous in batch mode; extract synchronously instead (GUIDs preserved).
            int files = UnityPackageExtractor.Extract(package, Directory.GetCurrentDirectory());
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"[Setup] Extracted TMP Essential Resources ({files} assets).");
        }

        public static void ReimportArt()
        {
            AssetDatabase.ImportAsset(Root + "/Art", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        }

        // ------------------------------------------------------------------ render pipeline

        /// <summary>
        /// Universal Render Pipeline (the Built-In pipeline is deprecated from Unity 6.5). The game is unlit 2D: one
        /// forward renderer with lighting, shadows, HDR, MSAA and depth/opaque textures off, SRP batcher on. The UI is
        /// drawn by a UI camera stacked on the board camera (see ScreenManager), not by the overlay-canvas path.
        /// </summary>
        [MenuItem("ArrowCanvas/Setup/Configure Render Pipeline (URP)", priority = 5)]
        public static void ConfigureRenderPipeline()
        {
#if ARROWCANVAS_URP
            Directory.CreateDirectory(RenderingDir);
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(UrpRendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, UrpRendererPath);
            }
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(asset, UrpAssetPath);
            }
            asset.msaaSampleCount = 1;
            asset.supportsHDR = false;
            asset.supportsCameraDepthTexture = false;
            asset.supportsCameraOpaqueTexture = false;
            asset.renderScale = 1f;
            asset.shadowDistance = 0f;
            asset.useSRPBatcher = true;
            var so = new SerializedObject(asset);
            SetInt(so, "m_MainLightRenderingMode", (int)LightRenderingMode.Disabled);
            SetInt(so, "m_AdditionalLightsRenderingMode", (int)LightRenderingMode.Disabled);
            SetBool(so, "m_MainLightShadowsSupported", false);
            SetBool(so, "m_AdditionalLightShadowsSupported", false);
            SetBool(so, "m_SoftShadowsSupported", false);
            SetBool(so, "m_SupportsTerrainHoles", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(rendererData);

            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, true);

            CreateSpriteMaterial();
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (cfg != null)
            {
                cfg.spriteMaterial = AssetDatabase.LoadAssetAtPath<Material>(SpriteMaterialPath);
                EditorUtility.SetDirty(cfg);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Universal Render Pipeline assigned (unlit 2D profile).");
#else
            Debug.LogWarning("[Setup] URP package (com.unity.render-pipelines.universal) is not installed.");
#endif
        }

#if ARROWCANVAS_URP
        private static void SetInt(SerializedObject so, string name, int value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.intValue = value;
            else Debug.LogWarning("[Setup] URP property not found: " + name);
        }

        private static void SetBool(SerializedObject so, string name, bool value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.boolValue = value;
            else Debug.LogWarning("[Setup] URP property not found: " + name);
        }

        public static void CreateSpriteMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) throw new Exception("URP Sprite-Unlit-Default shader not found.");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(SpriteMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "SpriteUnlit" };
                AssetDatabase.CreateAsset(mat, SpriteMaterialPath);
            }
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
        }
#endif

        // ------------------------------------------------------------------ input

        /// <summary>Input System package only (the legacy Input Manager is marked for deprecation).</summary>
        [MenuItem("ArrowCanvas/Setup/Configure Input (Input System)", priority = 6)]
        public static void ConfigureInputHandling()
        {
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings == null || settings.Length == 0) return;
            var so = new SerializedObject(settings[0]);
            var handler = so.FindProperty("activeInputHandler");
            if (handler != null && handler.intValue != 1)
            {
                handler.intValue = 1; // 0 = Input Manager, 1 = Input System package, 2 = both
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("[Setup] Active input handling set to the Input System package (editor restart needed when interactive).");
            }
        }

        public static void CreateMaterial()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath));
            var shader = Shader.Find("ArrowCanvas/ArrowStroke");
            if (shader == null) throw new Exception("ArrowCanvas/ArrowStroke shader not found.");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "ArrowStroke" };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            mat.shader = shader;
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
        }

        public static void CreateAdsConfig()
        {
            Directory.CreateDirectory(ResourcesDir);
            if (AssetDatabase.LoadAssetAtPath<AdsConfig>(AdsConfigPath) != null) return;
            var cfg = ScriptableObject.CreateInstance<AdsConfig>();
            AssetDatabase.CreateAsset(cfg, AdsConfigPath);
        }

        [MenuItem("ArrowCanvas/Setup/Rebuild Game Config Asset", priority = 3)]
        public static void CreateGameConfig()
        {
            Directory.CreateDirectory(ResourcesDir);
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<GameConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigPath);
            }
            cfg.arrowMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            cfg.spriteMaterial = AssetDatabase.LoadAssetAtPath<Material>(SpriteMaterialPath);
            cfg.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            cfg.sprites = new List<NamedSprite>();
            void AddSprite(string name, string path)
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (s == null) Debug.LogWarning($"[Setup] Sprite missing: {path}");
                else cfg.sprites.Add(new NamedSprite { name = name, sprite = s });
            }

            // Only art the game actually shows: everything listed here is loaded with the config and stays resident.
            AddSprite("logo_stacked", ArtPack + "/Branding/arrowcanvas_logo_stacked.png");
            AddSprite("symbol", ArtPack + "/Branding/arrowcanvas_symbol.png");
            foreach (var theme in new[] { "Dark", "Light" })
                foreach (var f in Directory.GetFiles($"{ArtPack}/Backgrounds/{theme}", "*.png"))
                {
                    string stem = Path.GetFileNameWithoutExtension(f).Replace("_1080x1920", "");
                    if (stem == "gameplay") continue; // gameplay shows the board camera, never a background image
                    AddSprite($"bg_{theme.ToLowerInvariant()}_{stem}", f.Replace('\\', '/'));
                }
            foreach (var f in Directory.GetFiles(GeneratedArt + "/Icons", "icon_*.png"))
                AddSprite(Path.GetFileNameWithoutExtension(f), f.Replace('\\', '/'));
            AddSprite("fx_blocked_flash", ArtPack + "/Gameplay/Effects/fx_blocked_flash.png");
            AddSprite("frame_locked", ArtPack + "/UI/Frames/gallery_frame_locked.png");
            AddSprite("frame_unlocked", ArtPack + "/UI/Frames/gallery_frame_unlocked.png");
            AddSprite("frame_featured", ArtPack + "/UI/Frames/gallery_frame_featured.png");
            foreach (var f in Directory.GetFiles(ArtPack + "/PicturePuzzles/Reveals", "*_reveal.png"))
                AddSprite(Path.GetFileNameWithoutExtension(f), f.Replace('\\', '/'));
            foreach (var f in Directory.GetFiles(ArtPack + "/PicturePuzzles/Silhouettes", "*_mask.png"))
                AddSprite(Path.GetFileNameWithoutExtension(f), f.Replace('\\', '/'));

            cfg.clips = new List<NamedClip>();
            foreach (var dir in new[] { ArtPack + "/Audio/SFX", ArtPack + "/Audio/Music" })
                foreach (var f in Directory.GetFiles(dir, "*.wav"))
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(f.Replace('\\', '/'));
                    if (clip != null) cfg.clips.Add(new NamedClip { name = Path.GetFileNameWithoutExtension(f), clip = clip });
                }
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Setup] GameConfig: {cfg.sprites.Count} sprites, {cfg.clips.Count} clips.");
        }

        // ------------------------------------------------------------------ scenes

        [MenuItem("ArrowCanvas/Setup/Create Scenes", priority = 4)]
        public static void CreateScenes()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MainScenePath));
            CreateScene(MainScenePath, -1);
            CreateScene(DemoScenePath, 0);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
            Debug.Log("[Setup] Scenes created; Main.unity is the only build scene.");
        }

        private static void CreateScene(string path, int demoIndex)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 8f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x0B, 0x10, 0x20, 0xFF);
            cam.transform.position = new Vector3(0, 0, -10);
            cam.allowMSAA = false;
            cam.allowHDR = false;
            camGo.AddComponent<AudioListener>(); // required for any sound to be heard
            var boot = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            boot.startDemoIndex = demoIndex;
            RenderSettings.ambientMode = AmbientMode.Flat;
            EditorSceneManager.SaveScene(scene, path);
        }
    }
}
