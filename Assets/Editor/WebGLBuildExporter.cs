using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BoatGame.EditorTools
{
    public static class WebGLBuildExporter
    {
        [MenuItem("Boat Game/Export WebGL To Portfolio")]
        public static void ExportWebGL()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            {
                bool switched = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
                if (!switched)
                {
                    Debug.LogError("WEBGL_BUILD_FAILED: Could not switch active build target to WebGL.");
                    return;
                }
            }

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;

            string tempRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "WebGL_Temp", "Build"));
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, true);
            Directory.CreateDirectory(tempRoot);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                locationPathName = tempRoot,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"WEBGL_BUILD_SUCCESS: Built in {report.summary.totalTime.TotalSeconds:F1}s ({report.summary.totalSize / (1024f * 1024f):F2} MB) at {tempRoot}");
            }
            else
            {
                Debug.LogError($"WEBGL_BUILD_FAILED: {report.summary.result} with {report.summary.totalErrors} errors.");
            }
        }
    }
}
