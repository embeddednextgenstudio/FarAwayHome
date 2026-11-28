using System.Linq;
using System.IO;
using System.IO.Compression;
using System;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
internal static class FlightRecorderImport
{

    static FlightRecorderImport() { EditorApplication.delayCall += Prepare; }
    [MenuItem("Far Away Home/Prepare Flight Recorder")]
    static void Prepare()
    {
        PrepareModel("Assets/Flight recorder", "Assets/Resources/WorldAdditions/flight-recorder.prefab");
        PrepareModel("Assets/Scifi Computer", "Assets/Resources/WorldAdditions/scifi-computer.prefab");
        PrepareModel("Assets/Drop Pod/Drop down Pod", "Assets/Resources/WorldAdditions/drop-pod-closed.prefab");
        PrepareModel("Assets/Drop Pod/Opened Drop Pod", "Assets/Resources/WorldAdditions/drop-pod-open.prefab");
    }
    [MenuItem("Far Away Home/Prepare Drop Pods")]
    static void PreparePods()
    {
        PrepareModel("Assets/Drop Pod/Drop down Pod", "Assets/Resources/WorldAdditions/drop-pod-closed.prefab");
        PrepareModel("Assets/Drop Pod/Opened Drop Pod", "Assets/Resources/WorldAdditions/drop-pod-open.prefab");
    }
    [MenuItem("Far Away Home/Rebuild All Mission Props")]
    static void Rebuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Prepare();
    }

    static void ExtractArchives(string source)
    {
        foreach (var zip in Directory.GetFiles(source, "*.zip", SearchOption.AllDirectories))
        {
            string target = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(zip), Path.GetFileNameWithoutExtension(zip)));
            string prefix = target + Path.DirectorySeparatorChar;
            using (var archive = ZipFile.OpenRead(zip))
            {
                foreach (var entry in archive.Entries)
                {
                    string output = Path.GetFullPath(Path.Combine(target, entry.FullName));
                    if (!output.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Unsafe archive entry: " + entry.FullName);
                    if (string.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(output); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(output));
                    if (!File.Exists(output)) entry.ExtractToFile(output);
                }
            }
        }
    }

    static void PrepareModel(string Source, string Destination)
    {
        if (!AssetDatabase.IsValidFolder(Source)) { Debug.LogWarning("Flight recorder source folder missing: " + Source); return; }
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Destination)) return;
        try { ExtractArchives(Source); AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport); }
        catch (Exception ex) { Debug.LogError("Cannot extract mission assets from " + Source + ": " + ex); return; }
        var files = Directory.GetFiles(Source, "*", SearchOption.AllDirectories)
            .Select(p => p.Replace('\\', '/')).Where(p => !p.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)).ToArray();
        var paths = files.Where(p => new[] { ".glb", ".gltf", ".fbx", ".obj", ".blend", ".dae", ".prefab" }
            .Contains(Path.GetExtension(p).ToLowerInvariant()))
            .Where(p => AssetDatabase.LoadAssetAtPath<GameObject>(p) != null)
            .OrderBy(p => p).ToArray();
        if (paths.Length > 1)
        {
            var preferred = paths.Where(p => Path.GetExtension(p).Equals(".glb", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (preferred.Length == 1) paths = preferred;
        }
        if (paths.Length != 1)
        {
            Debug.LogError("Asset preparation failed for " + Source + ": found " + paths.Length +
                " usable GameObjects. Candidates: " + string.Join(", ", paths) +
                ". Source files: " + string.Join(", ", files));
            return;
        }
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]);
        if (!model) return;
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets","Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/WorldAdditions")) AssetDatabase.CreateFolder("Assets/Resources","WorldAdditions");
        var instance = PrefabUtility.IsPartOfPrefabAsset(model) ? (GameObject)PrefabUtility.InstantiatePrefab(model) : UnityEngine.Object.Instantiate(model);
        if (!instance) { Debug.LogError("Could not instantiate " + paths[0]); return; }
        try {
            var saved = PrefabUtility.SaveAsPrefabAsset(instance, Destination);
            if (saved) Debug.Log("Prepared " + Destination + " from " + paths[0]);
            else Debug.LogError("Prefab save failed: " + Destination);
        }
        finally { UnityEngine.Object.DestroyImmediate(instance); }
    }
}
