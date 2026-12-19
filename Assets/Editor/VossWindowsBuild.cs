using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Voss.EditorTools
{
    /// <summary>
    /// Windows test build: a folder with TheVossExperiment.exe that runs on any Windows PC.
    /// Menu: Voss &gt; Build Windows Test. Batch: -executeMethod Voss.EditorTools.VossWindowsBuild.Build
    /// (output folder from the VOSS_BUILD_OUT environment variable, default Builds/Windows).
    /// </summary>
    public static class VossWindowsBuild
    {
        public const string DefaultFolder = "Builds/Windows";
        public const string ExeName = "TheVossExperiment.exe";

        [MenuItem("Voss/Build Windows Test")]
        public static void Build()
        {
            string folder = Environment.GetEnvironmentVariable("VOSS_BUILD_OUT");
            if (string.IsNullOrEmpty(folder)) folder = DefaultFolder;
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(folder, ExeName),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });

            var s = report.summary;
            Debug.Log($"[Voss] Windows build {s.result}: {s.totalSize / (1024f * 1024f):0.0} MB, {s.totalErrors} errors, {s.totalTime.TotalSeconds:0}s -> {folder}");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
