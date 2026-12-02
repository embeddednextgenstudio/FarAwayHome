#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FarAwayHome.Editor
{
    /// <summary>
    /// Creates a runtime-loadable copy of the imported, textured GLB for Maxime's nightmare.
    /// Rebuild after replacing the source model (Tools > Far Away Home > Rebuild Nightmare Snake).
    /// </summary>
    public static class NightmareSnakePrefabBuilder
    {
        const string ModelPath = "Assets/snake/source/Snake.glb";
        const string ResourcesFolder = "Assets/Resources";
        const string PrefabPath = ResourcesFolder + "/NightmareSnake.prefab";

        [MenuItem("Tools/Far Away Home/Rebuild Nightmare Snake")]
        public static void Rebuild()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (!model)
            {
                Debug.LogError("Nightmare snake source model is missing: " + ModelPath);
                return;
            }

            if (!Directory.Exists(ResourcesFolder))
                Directory.CreateDirectory(ResourcesFolder);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                instance.name = "NightmareSnake";
                // Keep the glTF importer's original renderer materials and textures.
                // Do not assign a replacement material to the imported renderers.
                PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Nightmare snake prefab updated: " + PrefabPath);
        }
    }

    // Ensure the prefab exists before Unity collects Resources assets for a player build.
    public sealed class NightmareSnakeBuildProcessor : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;
        public void OnPreprocessBuild(BuildReport report)
        {
            NightmareSnakePrefabBuilder.Rebuild();
        }
    }
}
#endif
