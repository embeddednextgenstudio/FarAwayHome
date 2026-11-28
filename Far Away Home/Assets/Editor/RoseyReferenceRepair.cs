using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class RoseyReferenceRepair
{
    [MenuItem("Far Away Home/Repair Rosey References")]
    static void Repair()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var paths = AssetDatabase.FindAssets("Rosey t:Prefab")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileNameWithoutExtension(p).Equals("Rosey", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (paths.Length != 1) { Debug.LogError("Expected one Rosey prefab: " + string.Join(", ", paths)); return; }
        var path = paths[0];
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var assets = AssetDatabase.FindAssets("Rosey").Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p)).Where(a => a).ToArray();
            string Key(string s) => new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            int repaired = 0;
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string key = Key(renderer.name);
                if (!renderer.sharedMesh)
                {
                    var meshes = assets.OfType<Mesh>().Where(m => Key(m.name) == key || Key(m.name) == "rosey" + key).Distinct().ToArray();
                    if (meshes.Length == 1 && meshes[0].bindposes.Length == renderer.bones.Length && renderer.bones.All(b => b))
                    { renderer.sharedMesh = meshes[0]; repaired++; }
                    else Debug.LogWarning("Rosey mesh unresolved: " + renderer.name + " candidates=" + meshes.Length);
                }
                var slots = renderer.sharedMaterials;
                if (slots.Length == 1 && !slots[0])
                {
                    var materials = assets.OfType<Material>().Where(m => Key(m.name) == key || Key(m.name) == key + "default" || Key(m.name) == "rosey" + key + "default").Distinct().ToArray();
                    if (materials.Length == 1) { slots[0] = materials[0]; renderer.sharedMaterials = slots; repaired++; }
                    else Debug.LogWarning("Rosey material unresolved: " + renderer.name + " candidates=" + materials.Length);
                }
            }
            if (repaired > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("Rosey references repaired: " + repaired + ". Inspect clothing and hair before using in cutscene.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
