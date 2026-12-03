using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal static class FAHTargetedProbeBuild
{
    const string Output = "Builds/Windows-x64-Targeted-Probe";
    const string Root = "Assets/FAHSceneProbe/";
    static readonly string[] Scenes = {
        "SceneProbeMenu", "ProbeR10_TransformsOnly", "ProbeR1_Population",
        "ProbeR2_LightingVolume", "ProbeR3_CompleteRover", "ProbeB_91_to_105",
        "ProbeD_107_to_118", "ProbeF_120_onward"
    };

    [InitializeOnLoadMethod]
    static void Queue() => EditorApplication.update += Run;

    static void Run()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer) return;
        EditorApplication.update -= Run;
        if (File.Exists(Path.Combine(Output, "run-started.txt"))) return;

        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, "run-started.txt"), DateTime.Now.ToString("O"));
        Debug.Log("FAH targeted diagnostics started");
        var executable = Path.GetFullPath(Path.Combine(Output, "Far Away Home.exe"));
        var report = BuildPipeline.BuildPlayer(Scenes.Select(name => Root + name + ".unity").ToArray(),
            executable, BuildTarget.StandaloneWindows64, BuildOptions.Development);
        Debug.Log("FAH targeted diagnostics result " + report.summary.result + " errors " + report.summary.totalErrors);
        if (report.summary.result != BuildResult.Succeeded) return;

        _ = System.Threading.Tasks.Task.Run(() => TestScenes(executable));
    }

    static void TestScenes(string executable)
    {
        foreach (var scene in Scenes.Skip(1))
        {
            var log = Path.GetFullPath(Path.Combine(Output, scene + ".log"));
            var launch = new System.Diagnostics.ProcessStartInfo(executable,
                "-batchmode -fahProbe " + scene + " -logFile \"" + log + "\"")
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(executable)
            };
            using (var player = System.Diagnostics.Process.Start(launch))
            {
                if (!player.WaitForExit(90000))
                {
                    player.Kill();
                    Debug.LogWarning("FAH probe timed out " + scene);
                    continue;
                }
                Debug.Log("FAH probe exited " + scene + " " + player.ExitCode);
            }
        }
        Debug.Log("FAH targeted diagnostics finished");
    }
}