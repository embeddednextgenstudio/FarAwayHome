using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Opt-in, non-destructive foliage preview. No automatic scene edits, no runtime hooks.
/// Requires manually assigned Mini Nature Pack prefabs (the pack may be local-only).
/// </summary>
public sealed class FarAwayHomeMiniNaturePreview : EditorWindow
{
    const string RootName = "FAH_MiniNature_Preview_ONLY";
    GameObject treePrefab;
    GameObject bushPrefab;
    GameObject grassPrefab;
    Terrain targetTerrain;
    Transform center;
    int seed = 1384;
    float radius = 120f;
    int trees = 90;
    int bushes = 230;
    int grasses = 400;
    float maxSlope = 32f;
    float clearCenterRadius = 22f;
    float treeSpacing = 5f;

    [MenuItem("Tools/Far Away Home/Nature/Preview Mini Nature Forest")]
    static void ShowWindow() { GetWindow<FarAwayHomeMiniNaturePreview>("Mini Nature Preview"); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Safe preview: only creates objects under " + RootName +
            ". No terrain painting, no scene auto-save, no changes to gameplay. Back up your scene first.", MessageType.Info);
        targetTerrain = (Terrain)EditorGUILayout.ObjectField("Existing Terrain", targetTerrain, typeof(Terrain), true);
        center = (Transform)EditorGUILayout.ObjectField("Forest Center", center, typeof(Transform), true);
        treePrefab = (GameObject)EditorGUILayout.ObjectField("Mini Nature Tree Prefab", treePrefab, typeof(GameObject), false);
        bushPrefab = (GameObject)EditorGUILayout.ObjectField("Mini Nature Bush Prefab", bushPrefab, typeof(GameObject), false);
        grassPrefab = (GameObject)EditorGUILayout.ObjectField("Mini Nature Grass Prefab", grassPrefab, typeof(GameObject), false);
        seed = EditorGUILayout.IntField("Seed", seed);
        radius = EditorGUILayout.Slider("Radius (meters)", radius, 20f, 350f);
        trees = EditorGUILayout.IntSlider("Trees", trees, 0, 250);
        bushes = EditorGUILayout.IntSlider("Bushes", bushes, 0, 500);
        grasses = EditorGUILayout.IntSlider("Grass Clumps", grasses, 0, 1000);
        maxSlope = EditorGUILayout.Slider("Maximum Slope", maxSlope, 0f, 60f);
        clearCenterRadius = EditorGUILayout.Slider("Clear Area Around Center", clearCenterRadius, 5f, 70f);
        treeSpacing = EditorGUILayout.Slider("Minimum Tree Spacing", treeSpacing, 2f, 15f);

        EditorGUILayout.Space();
        if (GUILayout.Button("Generate Preview (replaces preview only)")) Generate();
        if (GUILayout.Button("Remove Preview Only")) RemovePreview();
    }

    void Generate()
    {
        if (!targetTerrain || !center || (!treePrefab && !bushPrefab && !grassPrefab))
        {
            EditorUtility.DisplayDialog("Missing setup",
                "Assign the existing Terrain, a center Transform and at least one Mini Nature prefab.", "OK");
            return;
        }
        if (targetTerrain.gameObject.scene != center.gameObject.scene)
        {
            EditorUtility.DisplayDialog("Scene mismatch", "Terrain and center must be in the same scene.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Create foliage preview?",
            "This replaces only the previous " + RootName + " object. It will not save the scene.", "Generate", "Cancel"))
            return;

        RemovePreviewInternal(targetTerrain.gameObject.scene);
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create nature preview");
        SceneManager.MoveGameObjectToScene(root, targetTerrain.gameObject.scene);

        var random = new System.Random(seed);
        var placedTrees = new System.Collections.Generic.List<Vector2>();
        int treeCount = Scatter(treePrefab, trees, root.transform, random, placedTrees, true);
        int bushCount = Scatter(bushPrefab, bushes, root.transform, random, placedTrees, false);
        int grassCount = Scatter(grassPrefab, grasses, root.transform, random, placedTrees, false);
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);
        Debug.Log("[Mini Nature Preview] Created " + treeCount + " trees, " + bushCount +
            " bushes, " + grassCount + " grass clumps. Scene NOT saved.", root);
    }

    int Scatter(GameObject prefab, int count, Transform root, System.Random random,
        System.Collections.Generic.List<Vector2> treePositions, bool isTree)
    {
        if (!prefab || count <= 0) return 0;
        var data = targetTerrain.terrainData;
        var origin = targetTerrain.transform.position;
        var size = data.size;
        int placed = 0;
        for (int attempt = 0; attempt < count * 24 && placed < count; attempt++)
        {
            double angle = random.NextDouble() * Math.PI * 2;
            double distance = Math.Sqrt(random.NextDouble()) * radius;
            float x = center.position.x + (float)(Math.Cos(angle) * distance);
            float z = center.position.z + (float)(Math.Sin(angle) * distance);
            if (new Vector2(x - center.position.x, z - center.position.z).magnitude < clearCenterRadius)
                continue;
            float nx = (x - origin.x) / size.x;
            float nz = (z - origin.z) / size.z;
            if (nx < 0 || nx > 1 || nz < 0 || nz > 1) continue;
            if (data.GetSteepness(nx, nz) > maxSlope) continue;

            Vector2 point = new Vector2(x, z);
            if (isTree)
            {
                bool crowded = false;
                foreach (Vector2 existing in treePositions)
                    if ((existing - point).sqrMagnitude < treeSpacing * treeSpacing) { crowded = true; break; }
                if (crowded) continue;
            }

            // Don't put foliage through existing solid structures or actors.
            float y = targetTerrain.SampleHeight(new Vector3(x, 0, z)) + origin.y;
            var hits = Physics.OverlapSphere(new Vector3(x, y + .7f, z), isTree ? 1.4f : .35f);
            bool blocked = false;
            foreach (Collider hit in hits)
            {
                if (!hit || hit is TerrainCollider || hit.transform.IsChildOf(root)) continue;
                // Skip any existing object, including buildings, roads, and spawn props.
                blocked = true;
                break;
            }
            if (blocked) continue;

            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.gameObject.scene);
            if (!obj) continue;
            Undo.RegisterCreatedObjectUndo(obj, "Place Mini Nature foliage");
            obj.transform.SetParent(root, true);
            obj.transform.position = new Vector3(x, y, z);
            float scale = Mathf.Lerp(.8f, 1.2f, (float)random.NextDouble());
            obj.transform.localScale = prefab.transform.localScale * scale;
            obj.transform.rotation = Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0);
            if (isTree) treePositions.Add(point);
            placed++;
        }
        return placed;
    }

    void RemovePreview()
    {
        Scene scene = SceneManager.GetActiveScene();
        RemovePreviewInternal(scene);
    }

    static void RemovePreviewInternal(Scene scene)
    {
        foreach (GameObject obj in scene.GetRootGameObjects())
            if (obj.name == RootName) Undo.DestroyObjectImmediate(obj);
    }
}
