using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BoxBoxBox.EditorTools
{
    public static class BBBBuild
    {
        public const string Exe = "Builds/Win/BoxBoxBox.exe";

        [MenuItem("BBB/3 - Windows Build Al")]
        public static void BuildWindows()
        {
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { SceneBuilder.ScenePath },
                locationPathName = Exe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[BBB] Build: {report.summary.result} {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalTime.TotalSeconds:0}s, hata={report.summary.totalErrors}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        public static void RebuildSceneAndPlayer()
        {
            SceneBuilder.BuildAll();
            BuildWindows();
        }
    }
}
