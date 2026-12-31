using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace FarAwayHome.Editor
{
    public static class FarAwayHomeWindowsBuild
    {
        const BuildTarget Target = BuildTarget.StandaloneWindows64;
        const string ProfilePath = "Assets/Settings/Build Profiles/Windows.asset";
        const string Executable = "Far Away Home.exe";
        const string BootstrapScene = "Assets/FPS/Scenes/IntroMenu.unity";

        [Serializable]
        sealed class BuildRecord
        {
            public string unityVersion;
            public string target;
            public string profile;
            public string result;
            public string output;
            public string[] scenes;
            public string buildGuid;
            public long bytes;
            public double seconds;
            public int errors;
            public int warnings;
            public string[] diagnostics;
        }

        [MenuItem("Far Away Home/Build/Clean Windows x64")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new BuildFailedException("Finish Play Mode or script compilation before building.");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, Target))
                throw new BuildFailedException("Install Windows Build Support for the project's Unity version.");
            if (EditorUserBuildSettings.activeBuildTarget != Target)
                throw new BuildFailedException("Select Windows x64 as the active platform or pass -buildTarget Win64.");

            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            if (!profile || !profile.overrideGlobalScenes)
                throw new BuildFailedException("The Windows build profile must define its own scene list: " + ProfilePath);
            var scenes = profile.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0 || scenes[0] != BootstrapScene)
                throw new BuildFailedException("IntroMenu must be the first enabled scene in the build scene list.");
            foreach (var required in new[] { "Assets/Main_Scene.unity", "Assets/Earth.unity",
                "Assets/ShipInterior.unity", "Assets/OrbitalPrison/OrbitalPrison.unity",
                "Assets/Arcade_Level.unity", "Assets/Arcade_Mini_Game.unity", "Assets/Space_Shooter_Arcade_Game.unity" })
                if (!scenes.Contains(required))
                    throw new BuildFailedException("Missing reachable Windows scene: " + required);
            foreach (var scene in scenes)
                if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(scene))
                    throw new BuildFailedException("The build scene is missing: " + scene);

            var project = Directory.GetParent(Application.dataPath).FullName;
            var arguments = Environment.GetCommandLineArgs();
            int outputIndex = Array.IndexOf(arguments, "-fahOutput");
            if (outputIndex >= 0 && (outputIndex + 1 >= arguments.Length || arguments[outputIndex + 1].StartsWith("-")))
                throw new BuildFailedException("-fahOutput requires an output directory.");
            string output = outputIndex >= 0 ? arguments[outputIndex + 1]
                : Path.Combine("Builds", "Windows-x64-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
            output = Path.GetFullPath(output, project);
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
                throw new BuildFailedException("Use a fresh output directory. Existing files are in " + output);

            Directory.CreateDirectory(output);
            string executable = Path.Combine(output, Executable);
            var record = new BuildRecord
            {
                unityVersion = Application.unityVersion,
                target = Target.ToString(),
                profile = ProfilePath,
                output = executable,
                scenes = scenes,
                result = "Started"
            };
            try
            {
                var report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions
                {
                    buildProfile = profile,
                    locationPathName = executable,
                    options = BuildOptions.CleanBuildCache | BuildOptions.StrictMode
                });
                var summary = report.summary;
                record.result = summary.result.ToString();
                record.buildGuid = summary.guid.ToString();
                record.bytes = (long)summary.totalSize;
                record.seconds = summary.totalTime.TotalSeconds;
                record.errors = summary.totalErrors;
                record.warnings = summary.totalWarnings;
                record.diagnostics = report.steps.SelectMany(step => step.messages)
                    .Where(message => message.type == LogType.Error || message.type == LogType.Exception)
                    .Select(message => message.content).Distinct().ToArray();

                if (summary.result != BuildResult.Succeeded || !File.Exists(executable))
                    throw new BuildFailedException($"Windows build {summary.result}. See the build report in {output}.");

                Debug.Log($"Far Away Home Windows build succeeded: {executable}");
            }
            catch (Exception error)
            {
                if (record.result is "Started" or "Succeeded") record.result = "Failed";
                if (record.diagnostics == null || record.diagnostics.Length == 0)
                    record.diagnostics = new[] { error.Message };
                throw;
            }
            finally
            {
                File.WriteAllText(Path.Combine(output, "build-report.json"), JsonUtility.ToJson(record, true));
            }
        }
    }
}
