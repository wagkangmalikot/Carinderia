using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Carinderia.EditorTools
{
    /// Entry point for the cloud Android build (.github/workflows/android.yml).
    /// Applies the same phone settings as Kain Na > Apply Mobile Settings, then builds an APK.
    /// Local use: Unity.exe -batchmode -projectPath . -executeMethod Carinderia.EditorTools.CIBuild.BuildAndroid
    public static class CIBuild
    {
        public static void BuildAndroid()
        {
            int code = 1;
            try
            {
                MobileSetup.Apply();

                string path = Arg("-customBuildPath") ?? "build/Android/KainNa.apk";
                if (!path.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) path = Path.Combine(path, "KainNa.apk");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));

                EditorUserBuildSettings.buildAppBundle = false; // APK for direct install
                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { MobileSetup.ScenePath },
                    locationPathName = path,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None,
                };
                BuildReport report = BuildPipeline.BuildPlayer(opts);
                var s = report.summary;
                Debug.Log($"[Kain Na] Android build {s.result}: {path} ({s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors)");
                code = s.result == BuildResult.Succeeded ? 0 : 1;
            }
            catch (Exception e)
            {
                Debug.LogError("[Kain Na] Android build crashed: " + e);
            }
            EditorApplication.Exit(code);
        }

        /// Same build from inside the open editor: Kain Na > Build Android APK. Writes build/Android/KainNa.apk and a
        /// one-line result to build/Android/build_result.txt.
        [MenuItem("Kain Na/Build Android APK")]
        public static void BuildAndroidFromMenu()
        {
            string path = "build/Android/KainNa.apk";
            string result;
            try
            {
                MobileSetup.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                EditorUserBuildSettings.buildAppBundle = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { MobileSetup.ScenePath },
                    locationPathName = path,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None,
                });
                var s = report.summary;
                result = $"{s.result} {s.totalSize / (1024 * 1024)}MB errors={s.totalErrors} time={s.totalTime.TotalSeconds:0}s";
                if (s.result != BuildResult.Succeeded)
                    foreach (var step in report.steps)
                        foreach (var m in step.messages)
                            if (m.type == LogType.Error || m.type == LogType.Exception) result += "\n" + m.content;
            }
            catch (Exception e) { result = "Crashed " + e; }
            Directory.CreateDirectory("build/Android");
            File.WriteAllText("build/Android/build_result.txt", result);
            Debug.Log("[Kain Na] " + result);
        }

        /// The Google Play upload: Kain Na > Build Google Play (AAB). Signed with YOUR upload key, set once in
        /// Edit > Project Settings > Player > Android > Publishing Settings (Custom Keystore). Unity forgets the two
        /// passwords when it closes, so type them there again before each Play build. Every build gets the next
        /// build number (Google Play refuses a number it has seen). Writes build/GooglePlay/KainNa-<version>-<n>.aab
        /// and a one-line result to build/GooglePlay/build_result.txt.
        [MenuItem("Kain Na/Build Google Play (AAB)")]
        public static void BuildGooglePlayFromMenu()
        {
            const string dir = "build/GooglePlay";
            Directory.CreateDirectory(dir);
            string result;
            try
            {
                MobileSetup.Apply();
                var a = PlayerSettings.Android.useCustomKeystore;
                if (!a || string.IsNullOrEmpty(PlayerSettings.Android.keystoreName) || !File.Exists(PlayerSettings.Android.keystoreName)
                    || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasName)
                    || string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                {
                    result = "No upload key yet. Open Edit > Project Settings > Player > Android > Publishing Settings, tick " +
                             "Custom Keystore, pick (or create) your keystore, choose the key, and type both passwords. Then build again.";
                    EditorUtility.DisplayDialog("Kain Na! - Google Play build", result, "OK");
                    SettingsService.OpenProjectSettings("Project/Player");
                }
                else
                {
                    PlayerSettings.Android.bundleVersionCode += 1;
                    int code = PlayerSettings.Android.bundleVersionCode;
                    string path = $"{dir}/KainNa-{PlayerSettings.bundleVersion}-{code}.aab";
                    EditorUserBuildSettings.buildAppBundle = true;
                    EditorUserBuildSettings.development = false;
                    AssetDatabase.SaveAssets();
                    var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                    {
                        scenes = new[] { MobileSetup.ScenePath },
                        locationPathName = path,
                        target = BuildTarget.Android,
                        targetGroup = BuildTargetGroup.Android,
                        options = BuildOptions.None,
                    });
                    EditorUserBuildSettings.buildAppBundle = false;   // the test APK menu stays an APK
                    var s = report.summary;
                    result = $"{s.result} {path} version {PlayerSettings.bundleVersion} ({code}) {s.totalSize / (1024 * 1024)}MB errors={s.totalErrors} time={s.totalTime.TotalSeconds:0}s";
                    if (s.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(path);   // opens the folder
                    else
                    {
                        PlayerSettings.Android.bundleVersionCode -= 1;   // nothing uploaded: reuse the number
                        foreach (var step in report.steps)
                            foreach (var m in step.messages)
                                if (m.type == LogType.Error || m.type == LogType.Exception) result += "\n" + m.content;
                    }
                }
            }
            catch (Exception e) { result = "Crashed " + e; }
            File.WriteAllText($"{dir}/build_result.txt", result);
            Debug.Log("[Kain Na] Google Play " + result);
        }

        /// Browser build for iPhone / any phone: Kain Na > Build Web (WebGL). Writes build/WebGL (index.html + Build/)
        /// and build/WebGL_result.txt. Gzip with the decompression fallback so it runs on plain static hosting such as
        /// GitHub Pages, which doesn't send the Content-Encoding headers Unity's compressed files need.
        [MenuItem("Kain Na/Build Web (WebGL)")]
        public static void BuildWebFromMenu()
        {
            string path = "build/WebGL";
            string result;
            try
            {
                MobileSetup.Apply();
                PlayerSettings.WebGL.template = "PROJECT:KainNa";
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.dataCaching = true;
                PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
                PlayerSettings.WebGL.nameFilesAsHashes = true;     // new file names every build: phones never mix an old cached file with a new one
                PlayerSettings.WebGL.maximumMemorySize = 1024;                         // iPhone Safari kills tabs that grow too big
                PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);
                PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.WebGL, Il2CppCompilerConfiguration.Master); // fastest code
                PlayerSettings.gpuSkinning = true;                                     // animate characters on the GPU, not the CPU
                EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.ASTC;  // phones decode ASTC natively
                if (Directory.Exists(path)) Directory.Delete(path, true);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { MobileSetup.ScenePath },
                    locationPathName = path,
                    target = BuildTarget.WebGL,
                    targetGroup = BuildTargetGroup.WebGL,
                    options = BuildOptions.None,
                });
                var s = report.summary;
                result = $"{s.result} {s.totalSize / (1024 * 1024)}MB errors={s.totalErrors} time={s.totalTime.TotalSeconds:0}s";
                if (s.result != BuildResult.Succeeded)
                    foreach (var step in report.steps)
                        foreach (var m in step.messages)
                            if (m.type == LogType.Error || m.type == LogType.Exception) result += "\n" + m.content;
                if (s.result == BuildResult.Succeeded) File.WriteAllText(Path.Combine(path, ".nojekyll"), "");   // GitHub Pages: serve files as-is
            }
            catch (Exception e) { result = "Crashed " + e; }
            Directory.CreateDirectory("build");
            File.WriteAllText("build/WebGL_result.txt", result);
            Debug.Log("[Kain Na] Web " + result);
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
