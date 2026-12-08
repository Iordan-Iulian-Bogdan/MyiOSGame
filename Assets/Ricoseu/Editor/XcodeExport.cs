using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Ricoseu.EditorTools
{
    /// <summary>
    /// Exports the iOS Xcode project on Windows. A Mac (here: a GitHub Actions macOS runner)
    /// compiles it into an unsigned .ipa, which Sideloadly signs with a free Apple ID.
    /// See Docs/IOS_SIDELOAD.md.
    /// </summary>
    public static class XcodeExport
    {
        public const string OutputDir = "Builds/iOS-Xcode";

        [MenuItem("Ricoseu/Export Xcode Project (iOS)")]
        public static void ExportFromMenu() => Debug.Log(Export(false));

        [MenuItem("Ricoseu/Export Xcode Project (iOS, Development)")]
        public static void ExportDevelopmentFromMenu() => Debug.Log(Export(true));

        /// <summary>Batch-mode entry point: unity run ... -- -executeMethod Ricoseu.EditorTools.XcodeExport.ExportBatch</summary>
        public static void ExportBatch()
        {
            var development = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-development") >= 0;
            var result = Export(development);
            Debug.Log(result);
            if (!result.StartsWith("Xcode project exported")) EditorApplication.Exit(1);
        }

        public static string Export(bool development)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);

            if (Directory.Exists(OutputDir)) Directory.Delete(OutputDir, true);

            // Signing happens later, in Sideloadly, so the Xcode project carries no team.
            PlayerSettings.iOS.appleEnableAutomaticSigning = false;
            PlayerSettings.iOS.appleDeveloperTeamID = "";

            var options = new BuildPlayerOptions
            {
                scenes = System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path),
                locationPathName = OutputDir,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = development ? BuildOptions.Development : BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            return summary.result == BuildResult.Succeeded
                ? $"Xcode project exported to {Path.GetFullPath(OutputDir)} in {summary.totalTime.TotalSeconds:F0} s"
                : $"Export FAILED: {summary.result}, {summary.totalErrors} errors";
        }
    }
}
