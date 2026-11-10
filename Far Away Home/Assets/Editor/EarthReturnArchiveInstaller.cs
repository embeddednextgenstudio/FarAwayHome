#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Non-destructive story terminal setup in the existing ship scene.</summary>
public static class EarthReturnArchiveInstaller
{
    [MenuItem("Tools/Far Away Home/Story/Install Earth Return Archive")]
    static void Install()
    {
        GameObject existing = GameObject.Find("FAH Earth Return Archive");
        if (existing != null)
        {
            Selection.activeGameObject = existing;
            EditorUtility.DisplayDialog("Earth Return Archive", "Archive already exists. Your changes were preserved.", "OK");
            return;
        }

        GameObject root = new GameObject("FAH Earth Return Archive");
        Undo.RegisterCreatedObjectUndo(root, "Install Earth Return Archive");
        Transform ship = GameObject.Find("FAH Giant Spaceship - Generated")?.transform;
        root.transform.position = (ship != null ? ship.position : Vector3.zero) + new Vector3(0f, 1.4f, 0f);

        GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pedestal.name = "Archive Console Pedestal";
        pedestal.transform.SetParent(root.transform, false);
        pedestal.transform.localPosition = new Vector3(0f, -.55f, 0f);
        pedestal.transform.localScale = new Vector3(1.8f, 1.1f, 1f);

        GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Cube);
        screen.name = "Earth Return Screen";
        screen.transform.SetParent(root.transform, false);
        screen.transform.localPosition = new Vector3(0f, .45f, .12f);
        screen.transform.localScale = new Vector3(1.5f, .85f, .15f);
        Renderer renderer = screen.GetComponent<Renderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader != null)
        {
            Material material = new Material(shader);
            material.color = new Color(.05f, .75f, .95f);
            const string folder = "Assets/FarAwayHomeGenerated";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
            const string path = folder + "/EarthReturnArchiveScreen.mat";
            Material saved = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (saved == null) { AssetDatabase.CreateAsset(material, path); saved = material; }
            else Object.DestroyImmediate(material);
            renderer.sharedMaterial = saved;
        }
        Undo.AddComponent<EarthReturnArchive>(root);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Earth Return Archive",
            "Created a story archive terminal. Move it to a reachable location on the ship and save the scene. After Homecoming is completed, press E / Xbox X near it to read the Earth-return research. This is a story teaser, not the final Earth scene.", "OK");
    }
}
#endif
