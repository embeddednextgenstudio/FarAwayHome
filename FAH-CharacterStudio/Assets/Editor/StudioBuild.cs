using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System.IO;
public static class StudioBuild
{
    [MenuItem("Studio/Create desktop scene")]
    public static void CreateScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        MakeScene();
    }
    static void MakeScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Character Studio").AddComponent<StudioApp>();
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Studio.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Studio.unity", true) };
    }
    [MenuItem("Studio/Build Windows desktop")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!File.Exists("Assets/Scenes/Studio.unity")) MakeScene();
        PlayerSettings.productName = "FAH Character Studio";
        PlayerSettings.companyName = "Embedded Next Gen Studio";
        Directory.CreateDirectory("Builds/Windows");
        var report = BuildPipeline.BuildPlayer(new[] {"Assets/Scenes/Studio.unity"}, "Builds/Windows/FAH Character Studio.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Studio build failed: " + report.summary.result);
    }
}
