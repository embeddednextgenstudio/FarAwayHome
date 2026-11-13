using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Optional, manual mesh-surface vegetation preview. Does not edit terrain or save scenes.</summary>
public sealed class FAHMeshNaturePatchWindow : EditorWindow
{
    const string PreviewName = "FAH_MiniNature_MeshPreview";
    MeshCollider ground;
    Transform center;
    GameObject treePrefab, bushPrefab, grassPrefab;
    int seed = 2026;
    float radius = 35f;
    int treeCount = 12, bushCount = 30, grassCount = 60;
    float maxSlope = 32f, clearRadius = 8f;
    readonly List<Vector3> treePositions = new List<Vector3>();

    [MenuItem("Tools/Far Away Home/Nature/Mesh Vegetation Test")]
    static void Open() { GetWindow<FAHMeshNaturePatchWindow>("Mesh Nature Test"); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Manual test only. Select the planet's Mesh Collider and a center Transform. Prefabs must be assigned from the imported Mini Nature Pack. Generated objects live in one removable root. Save your scene only after inspecting the result.", MessageType.Info);
        ground = (MeshCollider)EditorGUILayout.ObjectField("Planet Mesh Collider", ground, typeof(MeshCollider), true);
        center = (Transform)EditorGUILayout.ObjectField("Patch Center", center, typeof(Transform), true);
        treePrefab = (GameObject)EditorGUILayout.ObjectField("Tree Prefab", treePrefab, typeof(GameObject), false);
        bushPrefab = (GameObject)EditorGUILayout.ObjectField("Bush Prefab", bushPrefab, typeof(GameObject), false);
        grassPrefab = (GameObject)EditorGUILayout.ObjectField("Grass Prefab", grassPrefab, typeof(GameObject), false);
        seed = EditorGUILayout.IntField("Random Seed", seed);
        radius = EditorGUILayout.Slider("Patch Radius (m)", radius, 10f, 100f);
        treeCount = EditorGUILayout.IntSlider("Trees", treeCount, 0, 40);
        bushCount = EditorGUILayout.IntSlider("Bushes", bushCount, 0, 100);
        grassCount = EditorGUILayout.IntSlider("Grass Clumps", grassCount, 0, 200);
        maxSlope = EditorGUILayout.Slider("Maximum Slope (degrees)", maxSlope, 0f, 60f);
        clearRadius = EditorGUILayout.Slider("Clear Center Radius (m)", clearRadius, 0f, 25f);
        if (GUILayout.Button("Generate Small Preview")) Generate();
        if (GUILayout.Button("Remove Preview")) RemovePreview();
    }

    GameObject FindPreview()
    {
        if (!ground) return null;
        var scene = ground.gameObject.scene;
        if (!scene.IsValid()) return null;
        foreach (var obj in scene.GetRootGameObjects())
            if (obj.name == PreviewName) return obj;
        return null;
    }

    void RemovePreview()
    {
        var preview = FindPreview();
        if (preview) Undo.DestroyObjectImmediate(preview);
    }

    void Generate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Edit Mode Only", "Exit Play Mode before generating vegetation.", "OK");
            return;
        }
        if (!ground || !ground.sharedMesh || !center || (!treePrefab && !bushPrefab && !grassPrefab))
        {
            EditorUtility.DisplayDialog("Missing References", "Assign the planet Mesh Collider, center Transform, and at least one prefab.", "OK");
            return;
        }
        if (ground.gameObject.scene != center.gameObject.scene)
        {
            EditorUtility.DisplayDialog("Scene Mismatch", "Center and mesh must belong to the same scene.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Generate preview?", "Only the existing " + PreviewName + " root will be replaced. No scene will be saved automatically.", "Generate", "Cancel"))
            return;
        RemovePreview();
        var root = new GameObject(PreviewName);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, ground.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(root, "Create nature preview");
        var random = new System.Random(seed);
        treePositions.Clear();
        int a = Scatter(treePrefab, treeCount, root.transform, random, true);
        int b = Scatter(bushPrefab, bushCount, root.transform, random, false);
        int c = Scatter(grassPrefab, grassCount, root.transform, random, false);
        Selection.activeGameObject = root;
        Debug.Log("[FAH Nature] Preview placed " + a + " trees, " + b + " bushes, " + c + " grass clumps. Scene not saved.", root);
    }

    int Scatter(GameObject prefab, int desired, Transform parent, System.Random random, bool tree)
    {
        if (!prefab) return 0;
        int placed = 0;
        for (int attempt = 0; attempt < desired * 40 && placed < desired; attempt++)
        {
            double angle = random.NextDouble() * Math.PI * 2.0;
            float distance = Mathf.Sqrt((float)random.NextDouble()) * radius;
            if (distance < clearRadius) continue;
            float x = center.position.x + Mathf.Cos((float)angle) * distance;
            float z = center.position.z + Mathf.Sin((float)angle) * distance;
            // Cast only against the explicitly selected planet mesh, never other scene objects.
            var ray = new Ray(new Vector3(x, ground.bounds.max.y + 100f, z), Vector3.down);
            RaycastHit hit;
            if (!ground.Raycast(ray, out hit, ground.bounds.size.y + 200f)) continue;
            if (Vector3.Angle(hit.normal, Vector3.up) > maxSlope) continue;
            if (tree)
            {
                bool nearTree = false;
                foreach (var pos in treePositions)
                    if ((new Vector2(pos.x - x, pos.z - z)).sqrMagnitude < 25f) { nearTree = true; break; }
                if (nearTree) continue;
            }
            // Skip areas occupied by existing colliders such as structures and gameplay objects.
            bool blocked = false;
            foreach (var collider in Physics.OverlapSphere(hit.point + Vector3.up * .6f, tree ? 1.5f : .45f))
            {
                if (collider == ground || collider.transform.IsChildOf(parent)) continue;
                blocked = true;
                break;
            }
            if (blocked) continue;
            var instance = PrefabUtility.InstantiatePrefab(prefab, ground.gameObject.scene) as GameObject;
            if (!instance) continue;
            Undo.RegisterCreatedObjectUndo(instance, "Place nature prefab");
            instance.transform.SetParent(parent, true);
            instance.transform.position = hit.point;
            instance.transform.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            instance.transform.localScale = prefab.transform.localScale * Mathf.Lerp(.85f, 1.15f, (float)random.NextDouble());
            if (tree) treePositions.Add(hit.point);
            placed++;
        }
        return placed;
    }
}
