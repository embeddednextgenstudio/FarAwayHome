using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal sealed class NightmareSnakeBuild : IPreprocessBuildWithReport
{
    const string Source = "Assets/snake/source/Snake.glb";
    const string Target = "Assets/Resources/NightmareSnake.prefab";
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        if (!source) throw new BuildFailedException("Nightmare snake GLB failed to import: " + Source);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        if (!instance) throw new BuildFailedException("Could not instantiate nightmare snake.");
        try
        {
            if (!PrefabUtility.SaveAsPrefabAsset(instance, Target))
                throw new BuildFailedException("Could not package nightmare snake prefab.");
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(instance); }
    }
}
