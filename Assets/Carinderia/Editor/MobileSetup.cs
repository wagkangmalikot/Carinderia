using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Carinderia.EditorTools
{
    /// Every build (APK, Google Play, web, or File > Build) gets the next number, so you can tell on the title
    /// screen which one a phone is running.
    class VersionStamp : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            int build = PlayerSettings.Android.bundleVersionCode + 1;
            PlayerSettings.Android.bundleVersionCode = build;
            PlayerSettings.iOS.buildNumber = build.ToString();
            PlayerSettings.bundleVersion = MobileSetup.VersionFor(build);
            AssetDatabase.SaveAssets();
            Debug.Log("[Kain Na] Building version " + PlayerSettings.bundleVersion);
        }
    }

    /// Sets up Player Settings for Android + iOS phone builds and makes sure a
    /// Main scene exists in the build list. Runs once automatically; can be
    /// re-run from the menu: Kain Na > Apply Mobile Settings.
    [InitializeOnLoad]
    public static class MobileSetup
    {
        public const string BundleId = "com.wagkangmalikot.kainna";
        public const string ScenePath = "Assets/Carinderia/Scenes/Main.unity";
        /// The first two numbers of the version players see (raise for a big release: 1.1, 2.0). The last number is
        /// the build number, which goes up by itself on every build (VersionStamp below): 1.0.3, 1.0.4 ...
        public const string Version = "1.0";
        public static string VersionFor(int build) => Version + "." + build;
        /// Google Play: new apps and updates must target Android 16 (API 36) since 31 Aug 2026.
        public const int TargetApi = 36;

        static MobileSetup()
        {
            // compile marker: lets a remote check see that the editor scripts compiled (the folder is git-ignored locally)
            try { if (Directory.Exists("Claude outputs")) File.WriteAllText("Claude outputs/editor_compiled.txt", System.DateTime.Now.ToString("s")); } catch { }
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                bool done = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android) == BundleId
                            && File.Exists(ScenePath);
                if (!done) Apply();
            };
        }

        [MenuItem("Kain Na/Apply Mobile Settings")]
        public static void Apply()
        {
            // Names
            PlayerSettings.companyName = "wagkangmalikot";
            PlayerSettings.productName = "Kain Na!";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            if (PlayerSettings.Android.bundleVersionCode < 1) PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.bundleVersion = VersionFor(PlayerSettings.Android.bundleVersionCode);
            if (string.IsNullOrEmpty(PlayerSettings.iOS.buildNumber) || PlayerSettings.iOS.buildNumber == "0")
                PlayerSettings.iOS.buildNumber = "1";

            // Landscape only (either way up)
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.useAnimatedAutorotation = true;

            // Android: 64-bit IL2CPP (required by Google Play), keep UI out of the notch
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.renderOutsideSafeArea = false;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;      // Android 8.0 and up
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)TargetApi;
            PlayerSettings.Android.forceInternetPermission = false;
            // No Unity hardware statistics: the privacy policy says nothing leaves the phone. (No public API for it in
            // Unity 6, so set the project setting "submitAnalytics" directly.)
            var psAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (psAsset != null && psAsset.Length > 0)
            {
                var so = new SerializedObject(psAsset[0]);
                var hw = so.FindProperty("submitAnalytics");
                if (hw != null && hw.boolValue) { hw.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
            }   // the phone build has no network code (see OnlineFeatures)

            // iOS: let Xcode handle signing with the user's Apple ID / team
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            PlayerSettings.statusBarHidden = true;

            ApplyBranding();
            EnsureMainScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[Kain Na] Mobile settings applied: " + BundleId + ", landscape, Main scene in build list.");
        }

        public const string SplashLogoPath = "Assets/Carinderia/Branding/splash_logo.png";
        public const string IconPath = "Assets/Carinderia/Branding/icon.png";
        // Android launcher icons: adaptive (gingham background + badge foreground, the launcher picks circle,
        // squircle ...) and the round one. Drawn by Tools/Logo/final.py.
        public const string AdaptiveBgPath = "Assets/Carinderia/Branding/icon_adaptive_bg.png";
        public const string AdaptiveFgPath = "Assets/Carinderia/Branding/icon_adaptive_fg.png";
        public const string RoundIconPath = "Assets/Carinderia/Branding/icon_round.png";
        public static readonly Color SplashBackground = new Color(1f, 0.965f, 0.898f);   // warm cream, same as the UI

        /// Splash screen (our "Kain Na!" logo on cream, no Unity logo) and the app icon.
        public static void ApplyBranding()
        {
            AssetDatabase.ImportAsset(SplashLogoPath);
            AssetDatabase.ImportAsset(IconPath);
            if (AssetImporter.GetAtPath(SplashLogoPath) is TextureImporter splash &&
                (splash.textureType != TextureImporterType.Sprite || splash.mipmapEnabled))
            {
                splash.textureType = TextureImporterType.Sprite;
                splash.spriteImportMode = SpriteImportMode.Single;
                splash.alphaIsTransparency = true;
                splash.mipmapEnabled = false;
                splash.textureCompression = TextureImporterCompression.Uncompressed;
                splash.SaveAndReimport();
            }
            if (AssetImporter.GetAtPath(IconPath) is TextureImporter icon &&
                (icon.textureCompression != TextureImporterCompression.Uncompressed || icon.mipmapEnabled))
            {
                icon.textureType = TextureImporterType.Default;
                icon.mipmapEnabled = false;
                icon.textureCompression = TextureImporterCompression.Uncompressed;
                icon.SaveAndReimport();
            }

            var logo = AssetDatabase.LoadAssetAtPath<Sprite>(SplashLogoPath);
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = SplashBackground;
            PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
            PlayerSettings.SplashScreen.overlayOpacity = 0f;
            if (logo != null)
                PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2.5f, logo) };

            var iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (iconTex != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Any);
            SetAndroidIcons(iconTex);
        }

        static Texture2D PrepIcon(string path)
        {
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter t &&
                (t.textureCompression != TextureImporterCompression.Uncompressed || t.mipmapEnabled || !t.alphaIsTransparency))
            {
                t.textureType = TextureImporterType.Default;
                t.mipmapEnabled = false;
                t.alphaIsTransparency = true;
                t.textureCompression = TextureImporterCompression.Uncompressed;
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// Every Android icon slot: adaptive = background + foreground layers, round = the round badge, legacy = the
        /// square icon. Without these, Android 8+ launchers shrink the square icon onto a white circle.
        static void SetAndroidIcons(Texture2D square)
        {
            var bg = PrepIcon(AdaptiveBgPath);
            var fg = PrepIcon(AdaptiveFgPath);
            var round = PrepIcon(RoundIconPath);
            if (square == null || bg == null || fg == null || round == null) return;
            try
            {
                var nt = NamedBuildTarget.Android;
                foreach (var kind in PlayerSettings.GetSupportedIconKinds(nt))
                {
                    var icons = PlayerSettings.GetPlatformIcons(nt, kind);
                    foreach (var ic in icons)
                    {
                        if (ic.maxLayerCount >= 2) ic.SetTextures(bg, fg);
                        else if (kind.ToString().Contains("Round")) ic.SetTexture(round);
                        else ic.SetTexture(square);
                    }
                    PlayerSettings.SetPlatformIcons(nt, kind, icons);
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[Kain Na] Android icons not set: " + e.Message); }
        }

        static void EnsureMainScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                // Empty scene is enough: GameManager.AutoStart builds the camera, light and stall at runtime.
                // Unity refuses an additive new scene while an untitled scene is open, so in that case
                // replace the untitled scene (nothing to lose) and keep Main open.
                var active = EditorSceneManager.GetActiveScene();
                bool untitled = string.IsNullOrEmpty(active.path);
                if (untitled && active.isDirty) return;   // don't throw away unsaved work; try again next load
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, untitled ? NewSceneMode.Single : NewSceneMode.Additive);
                EditorSceneManager.SaveScene(scene, ScenePath);
                if (!untitled) EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.Refresh();
            }

            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath))
            {
                scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
        }

        [MenuItem("Kain Na/Open Main Scene")]
        public static void OpenMain()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
