using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Voss.Core;

namespace Voss.EditorTools
{
    /// <summary>
    /// Web (WebGL) player settings for desktop and mobile browsers, and a build for Firebase Hosting.
    /// Menu: Voss &gt; Mobile. Batch: -executeMethod Voss.EditorTools.VossWebBuild.BuildForFirebase
    /// (output in Builds/Web, which firebase.json at the project root serves).
    /// </summary>
    public static class VossWebBuild
    {
        public const string OutputFolder = "Builds/Web";
        private const string SimulateKey = "Voss.SimulateTouch";

        [MenuItem("Voss/Mobile/Simulate Touch Device (editor)")]
        private static void ToggleSimulate()
        {
            bool on = !EditorPrefs.GetBool(SimulateKey, false);
            EditorPrefs.SetBool(SimulateKey, on);
            DeviceProfile.ForceMobile = on ? true : (bool?)null;
            Debug.Log("[Voss] Touch layout simulation " + (on ? "ON" : "OFF") + " (applies the next time Play starts).");
        }

        [MenuItem("Voss/Mobile/Simulate Touch Device (editor)", true)]
        private static bool ToggleSimulateValidate()
        {
            Menu.SetChecked("Voss/Mobile/Simulate Touch Device (editor)", EditorPrefs.GetBool(SimulateKey, false));
            return true;
        }

        /// <summary>
        /// Settings that matter on phones, all compatible with desktop browsers:
        ///  - the VossMobile page template (full-screen touch page, capped pixel ratio, no browser gestures);
        ///  - gzip-compressed files served with Content-Encoding by Firebase (no JS decompression fallback,
        ///    which costs start-up time and a second copy of every file in memory);
        ///  - 256 MB initial heap so the heap does not repeatedly grow (and copy itself) while the first scene
        ///    loads, and a 1 GB ceiling: iOS Safari kills tabs that try to reserve much more;
        ///  - content-hashed file names so Firebase can cache the build for a year and updates still load.
        /// </summary>
        [MenuItem("Voss/Mobile/Apply Web Player Settings")]
        public static void ApplySettings()
        {
            PlayerSettings.WebGL.template = "PROJECT:VossMobile";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.initialMemorySize = 256;
            PlayerSettings.WebGL.maximumMemorySize = 1024;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
            PlayerSettings.WebGL.showDiagnostics = false;
            PlayerSettings.runInBackground = false; // a hidden tab stops rendering (battery, and iOS stability)
            AssetDatabase.SaveAssets();
            Debug.Log("[Voss] Web player settings applied (template VossMobile, gzip, 256 MB/1 GB heap, hashed names).");
        }

        [MenuItem("Voss/Mobile/Build Web for Firebase")]
        public static void BuildForFirebase()
        {
            ApplySettings();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (Directory.Exists(OutputFolder)) Directory.Delete(OutputFolder, true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputFolder,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });

            var s = report.summary;
            Debug.Log($"[Voss] Web build {s.result}: {s.totalSize / (1024f * 1024f):0.0} MB, {s.totalErrors} errors, {s.totalTime.TotalSeconds:0}s -> {OutputFolder}");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
