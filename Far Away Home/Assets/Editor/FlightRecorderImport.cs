using System.Linq;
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
    static void PrepareModel(string Source, string Destination)
    {
        if (!AssetDatabase.IsValidFolder(Source)) { Debug.LogWarning("Flight recorder source folder missing: " + Source); return; }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Destination)) return;
        var paths = AssetDatabase.FindAssets("t:Model", new[]{Source}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p=>p).ToArray();
        if (paths.Length == 0) paths = AssetDatabase.FindAssets("t:Prefab",new[]{Source}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p=>p).ToArray();
        if (paths.Length != 1) { Debug.LogWarning("Flight recorder: expected one imported model or prefab; found " + paths.Length); return; }
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]);
        if (!model) return;
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets","Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/WorldAdditions")) AssetDatabase.CreateFolder("Assets/Resources","WorldAdditions");
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        try { PrefabUtility.SaveAsPrefabAsset(instance,Destination); }
        finally { Object.DestroyImmediate(instance); }
    }
}
