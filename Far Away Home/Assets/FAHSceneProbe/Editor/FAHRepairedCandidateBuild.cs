using System.IO;
using UnityEditor;
using UnityEngine;

internal static class FAHRepairedCandidateBuild
{
    const string Output = "Builds/Windows-x64-Repaired-Candidate";
    const string Scene = "Assets/FAHSceneProbe/Repaired/Main_Scene.unity";

    [InitializeOnLoadMethod]
    static void Queue() => EditorApplication.update += Run;

    static void Run()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer) return;
        EditorApplication.update -= Run;
        if (!File.Exists(Scene) || File.Exists(Path.Combine(Output, "run-started.txt"))) return;

        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, "run-started.txt"), System.DateTime.Now.ToString("O"));
        string[] scenes = {
            "Assets/FPS/Scenes/IntroMenu.unity", "Assets/Arcade_Level.unity", Scene,
            "Assets/Arcade_Mini_Game.unity", "Assets/Space_Shooter_Arcade_Game.unity"
        };
        Debug.Log("FAH full repaired candidate scheduled build started");
        var report = BuildPipeline.BuildPlayer(scenes, Path.Combine(Output, "Far Away Home.exe"),
            BuildTarget.StandaloneWindows64, BuildOptions.Development);
        string outcome = report.summary.result + "; errors " + report.summary.totalErrors;
        File.WriteAllText(Path.Combine(Output, "build-result.txt"), outcome);
        Debug.Log("FAH full repaired candidate scheduled build result " + outcome);
    }
}