using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Carinderia.EditorTools
{
    /// Sets up Player Settings for Android + iOS phone builds and makes sure a
    /// Main scene exists in the build list. Runs once automatically; can be
    /// re-run from the menu: Kain Na > Apply Mobile Settings.
    [InitializeOnLoad]
    public static class MobileSetup
    {
        public const string BundleId = "com.wagkangmalikot.kainna";
        public const string ScenePath = "Assets/Carinderia/Scenes/Main.unity";

        static MobileSetup()
        {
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
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            if (PlayerSettings.Android.bundleVersionCode < 1) PlayerSettings.Android.bundleVersionCode = 1;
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
