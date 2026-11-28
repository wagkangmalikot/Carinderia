using System;
using System.IO;
using UnityEditor;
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

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
