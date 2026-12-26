using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BoxBoxBox.EditorTools
{
    public static class BBBBuild
    {
        public const string Exe = "Builds/Win/BoxBoxBox.exe";

        [MenuItem("BBB/3 - Windows Build Al")]
        public static void BuildWindows() => BuildWindows(false);

        [MenuItem("BBB/4 - Steam Test (Spacewar 480)")]
        public static void BuildSteamTest() => BuildWindows(true);

        static void BuildWindows(bool steam)
        {
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { SceneBuilder.ScenePath },
                locationPathName = Exe,
                target = BuildTarget.StandaloneWindows64,
                options = steam ? BuildOptions.Development : BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result == BuildResult.Succeeded)
            {
                var id = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Exe), "steam_appid.txt");
                if (steam && !System.IO.File.Exists(id)) System.IO.File.WriteAllText(id, "480");
                if (!steam && System.IO.File.Exists(id) && System.IO.File.ReadAllText(id).Trim() == "480")
                    System.IO.File.Delete(id);
            }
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
