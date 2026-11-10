#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds editable stair flights from selected elevated platforms down to the generated Mars terrain.
/// Does not modify the source platforms or terrain.
/// </summary>
public static class FarAwayHomeMarsPlatformStairs
{
    const string TerrainName = "FAH Mars Planetary Surroundings";
    const string StairsName = "FAH Mars Platform Access Stairs";
    const string Folder = "Assets/FarAwayHomeGenerated";
    const float TreadDepth = 1.15f;
    const float PreferredRise = .24f;
    const float StairWidth = 3.2f;

    [MenuItem("Tools/Far Away Home/World/Add Stairs From Selected Platforms To Mars")]
    static void Build()
    {
        GameObject terrain = GameObject.Find(TerrainName);
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("Mars stairs", "Build the Mars surrounding terrain first (PR #64).", "OK");
            return;
        }
        MeshCollider mars = terrain.GetComponentInChildren<MeshCollider>();
        if (mars == null || mars.sharedMesh == null)
        {
            EditorUtility.DisplayDialog("Mars stairs", "Could not find the generated Mars terrain MeshCollider.", "OK");
            return;
        }
        Transform[] selected = Selection.transforms;
        if (selected == null || selected.Length == 0)
        {
            EditorUtility.DisplayDialog("Mars stairs", "Select one or more platform floor objects in the Hierarchy (Ctrl-click for multiple), then run this tool.", "OK");
            return;
        }
        GameObject root = GameObject.Find(StairsName);
        if (root == null)
        {
            root = new GameObject(StairsName);
            Undo.RegisterCreatedObjectUndo(root, "Create Mars access stairs");
        }
        Material metal = GetMaterial();
        int created = 0, skipped = 0;
        HashSet<int> used = new HashSet<int>();
        foreach (Transform platform in selected)
        {
            if (platform == null || !used.Add(platform.GetInstanceID()) ||
                platform.IsChildOf(root.transform) || platform.IsChildOf(terrain.transform) ||
                platform == root.transform || platform == terrain.transform)
            {
                skipped++;
                continue;
            }
            Renderer renderer = platform.GetComponent<Renderer>();
            if (renderer == null) { skipped++; continue; }
            Bounds bounds = renderer.bounds;
            // Require broad, approximately horizontal floor geometry.
            if (bounds.size.x < 4f || bounds.size.z < 4f || bounds.size.y > 3f)
            {
                Debug.LogWarning("[Mars Stairs] Select the platform's floor mesh, not an entire building: " + platform.name, platform);
                skipped++;
                continue;
            }

            string key = "Stairs - " + platform.GetInstanceID() + " - " + platform.name;
            // Don't duplicate stairs for the same selected scene object during this session.
            if (root.transform.Find(key) != null) { skipped++; continue; }

            Vector3 outward = bounds.center - terrain.transform.position;
            outward.y = 0f;
            if (outward.sqrMagnitude < .01f) outward = Vector3.forward;
            outward.Normalize();
            // Start on the platform's edge in the outward direction.
            float edgeDistance = Mathf.Min(
                bounds.extents.x / Mathf.Max(.05f, Mathf.Abs(outward.x)),
                bounds.extents.z / Mathf.Max(.05f, Mathf.Abs(outward.z)));
            Vector3 edge = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z) +
                           outward * Mathf.Max(0f, edgeDistance - .65f);

            // Search outward for an accessible landing on the generated Mars mesh.
            // Direct MeshCollider.Raycast avoids hitting the existing floating floor.
            float bestDistance = 0f;
            float landingY = 0f;
            bool found = false;
            for (float d = 10f; d <= 85f; d += 2f)
            {
                Vector3 point = edge + outward * d;
                Ray ray = new Ray(new Vector3(point.x, bounds.max.y + 250f, point.z), Vector3.down);
                RaycastHit hit;
                if (!mars.Raycast(ray, out hit, 650f)) continue;
                if (hit.point.y >= bounds.max.y - .25f) continue;
                float drop = bounds.max.y - hit.point.y;
                if (drop > 45f) continue;
                bestDistance = d;
                landingY = hit.point.y;
                found = true;
                break;
            }
            if (!found)
            {
                Debug.LogWarning("[Mars Stairs] No suitable Mars landing near platform: " + platform.name, platform);
                skipped++;
                continue;
            }

            float totalDrop = bounds.max.y - landingY;
            int count = Mathf.Max(2, Mathf.CeilToInt(totalDrop / PreferredRise));
            // Spread steps across the outward landing distance; cap to sensible tread depth.
            float stepDepth = Mathf.Max(.65f, Mathf.Min(TreadDepth, bestDistance / count));
            float flightLength = count * stepDepth;
            // Re-sample at the actual end of the stair flight.
            Vector3 end = edge + outward * flightLength;
            RaycastHit endHit;
            if (mars.Raycast(new Ray(new Vector3(end.x, bounds.max.y + 250f, end.z), Vector3.down), out endHit, 650f))
                landingY = endHit.point.y;
            totalDrop = bounds.max.y - landingY;
            if (totalDrop <= .3f) { skipped++; continue; }

            GameObject flight = new GameObject(key);
            Undo.RegisterCreatedObjectUndo(flight, "Create Mars stair flight");
            flight.transform.SetParent(root.transform, true);
            // Step tops form a descending staircase. The last step meets the Mars terrain.
            float rise = totalDrop / count;
            for (int i = 0; i < count; i++)
            {
                Vector3 center = edge + outward * ((i + .5f) * stepDepth);
                float topY = bounds.max.y - (i + 1) * rise;
                GameObject tread = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tread.name = "Step " + (i + 1).ToString("00");
                Undo.RegisterCreatedObjectUndo(tread, "Create Mars stair step");
                tread.transform.SetParent(flight.transform, true);
                tread.transform.position = new Vector3(center.x, topY - .11f, center.z);
                tread.transform.rotation = Quaternion.LookRotation(outward, Vector3.up);
                tread.transform.localScale = new Vector3(StairWidth, .22f, stepDepth + .03f);
                tread.GetComponent<Renderer>().sharedMaterial = metal;
            }
            created++;
        }
        if (created > 0) EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Mars platform stairs",
            "Created " + created + " stair flights; skipped " + skipped +
            ". Inspect every staircase in Scene view: some terrain heights or platform edges may require manual repositioning. The stairs have colliders, but you must update NavMesh for AI navigation. Save the scene.", "OK");
    }

    static Material GetMaterial()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        string path = Folder + "/MarsPlatformStairs.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        material = new Material(shader) { name = "Mars Platform Stair Metal" };
        material.color = new Color(.28f, .33f, .36f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
#endif
