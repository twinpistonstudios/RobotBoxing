using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace IronKnuckle.Editor
{
    /// <summary>Windows desktop build (also used to record the trailer: run the exe with -ikTrailer &lt;folder&gt;).</summary>
    public static class DesktopBuildTool
    {
        public static readonly string ExePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Windows", "IronKnuckle.exe"));

        [MenuItem("Tools/Iron Knuckle/Build Windows Player")]
        public static void BuildWindowsMenu() => BuildWindows();

        public static void BuildWindowsBatch()
        {
            EditorApplication.Exit(BuildWindows() ? 0 : 1);
        }

        public static bool BuildWindows()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ExePath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[]
                {
                    "Assets/Scenes/MainMenu.unity",
                    "Assets/Scenes/Garage.unity",
                    "Assets/Scenes/Arena.unity",
                    "Assets/Scenes/Arena_Barn.unity",
                    "Assets/Scenes/Arena_Pit.unity"
                },
                locationPathName = ExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log($"[DesktopBuildTool] Windows build {(ok ? "SUCCEEDED" : "FAILED")} -> {ExePath}");
            return ok;
        }
    }
}
