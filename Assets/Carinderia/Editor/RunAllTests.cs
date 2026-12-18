using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Carinderia.EditorTools
{
    /// <summary>
    /// Menu "Kain Na/Run All Play Tests": runs every PlayMode test and writes a plain-text report to
    /// TestResults/playmode.txt in the project folder (plus a summary line in the Console).
    /// </summary>
    [InitializeOnLoad]
    public static class RunAllTests
    {
        public const string ReportPath = "TestResults/playmode.txt";

        // Play mode reloads the scripting domain, so the report callback is registered again after
        // every reload. That also means runs started from the Test Runner window write the report.
        static RunAllTests()
        {
            ScriptableObject.CreateInstance<TestRunnerApi>().RegisterCallbacks(new Report());
        }

        [MenuItem("Kain Na/Run All Play Tests")]
        public static void Run()
        {
            ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter { testMode = TestMode.PlayMode }));
        }

        [MenuItem("Kain Na/Preview Store Extension")]
        public static void PreviewExtension()
        {
            ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter
            {
                testMode = TestMode.PlayMode,
                testNames = new[] { "Carinderia.Tests.CarinderiaPlayTests.Z_Preview_Extension" },
            }));
        }

        [MenuItem("Kain Na/Play Test: Full Counter")]
        public static void PlayFullCounter()
        {
            ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter
            {
                testMode = TestMode.PlayMode,
                testNames = new[] { "Carinderia.Tests.CarinderiaPlayTests.Z_Play_FullCounter" },
            }));
        }

        [MenuItem("Kain Na/Play Test: Full Restaurant")]
        public static void PlayFullRestaurant()
        {
            ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter
            {
                testMode = TestMode.PlayMode,
                testNames = new[] { "Carinderia.Tests.CarinderiaPlayTests.Z_Play_FullRestaurant" },
            }));
        }

        [MenuItem("Kain Na/Preview Kids Guide + Loan")]
        public static void PreviewKidsGuide()
        {
            ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter
            {
                testMode = TestMode.PlayMode,
                testNames = new[] { "Carinderia.Tests.CarinderiaPlayTests.Z_Preview_KidsGuide_Loan" },
            }));
        }

        [MenuItem("Kain Na/Preview Restaurant")]
        public static void PreviewRestaurant()
        {
            ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter
            {
                testMode = TestMode.PlayMode,
                testNames = new[] { "Carinderia.Tests.CarinderiaPlayTests.Z_Preview_Restaurant" },
            }));
        }

        [MenuItem("Kain Na/Preview Renovation")]
        public static void PreviewRenovation()
        {
            ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter
            {
                testMode = TestMode.PlayMode,
                testNames = new[] { "Carinderia.Tests.CarinderiaPlayTests.Z_Preview_Renovation" },
            }));
        }

        class Report : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun)
            {
                if (testsToRun.TestMode != TestMode.PlayMode) return;
                Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
                File.WriteAllText(ReportPath, "RUNNING " + testsToRun.TestCaseCount + " tests\n");
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                if (result.Test.TestMode != TestMode.PlayMode) return;
                var sb = new StringBuilder();
                sb.AppendLine($"DONE passed={result.PassCount} failed={result.FailCount} skipped={result.SkipCount} time={result.Duration:F1}s");
                Collect(result, sb);
                File.WriteAllText(ReportPath, sb.ToString());
                Debug.Log($"[Kain Na] Play tests: {result.PassCount} passed, {result.FailCount} failed. Report: {ReportPath}");
            }

            static void Collect(ITestResultAdaptor r, StringBuilder sb)
            {
                if (!r.HasChildren)
                {
                    sb.AppendLine($"{r.TestStatus,-8} {r.Name} ({r.Duration:F1}s)");
                    if (r.TestStatus == TestStatus.Failed)
                    {
                        sb.AppendLine("    " + (r.Message ?? "").Trim().Replace("\n", "\n    "));
                        sb.AppendLine("    " + (r.StackTrace ?? "").Trim().Replace("\n", "\n    "));
                    }
                    return;
                }
                foreach (var c in r.Children) Collect(c, sb);
            }

            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
        }
    }
}
