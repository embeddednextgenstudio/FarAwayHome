#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Repositions existing prototype settlements on surveyed Unity Terrain surfaces.</summary>
public static class FAHSettlementPlacementTool
{
    const string RootName = "FAH WORLD EXPANSION - Prototype Settlements";

    [MenuItem("Tools/Far Away Home/World/Redistribute Existing Settlements Across Terrain")]
    public static void Redistribute()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before moving settlements.", "OK");
            return;
        }
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "Main_Scene")
        {
            EditorUtility.DisplayDialog("Main_Scene required", "Open Main_Scene first.", "OK");
            return;
        }
        GameObject root = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == RootName) { root = go; break; }
        if (!root)
        {
            EditorUtility.DisplayDialog("No settlements", "Create the six prototype settlements first.", "OK");
            return;
        }
        var terrains = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        var usable = new List<Terrain>();
        foreach (var terrain in terrains)
            if (terrain && terrain.gameObject.scene == scene && terrain.terrainData && terrain.gameObject.activeInHierarchy)
                usable.Add(terrain);
        if (usable.Count == 0)
        {
            EditorUtility.DisplayDialog("No Unity Terrain found",
                "No active Unity Terrain was found in Main_Scene. The level may use meshes instead. " +
                "No settlements were moved. Select each district under the World Expansion root " +
                "and place it manually on suitable flat ground.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Redistribute settlements?",
            "This moves the EXISTING six settlement roots (it does not regenerate buildings). " +
            "Placement searches Unity Terrain for relatively level ground and keeps locations apart. " +
            "It cannot guarantee roads, clearance from existing structures, or that all sites fit. " +
            "Use Undo to revert. Continue?", "Redistribute", "Cancel")) return;

        var districts = new List<Transform>();
        foreach (Transform child in root.transform) if (child.name.Contains(" - ")) districts.Add(child);
        if (districts.Count == 0) return;

        // Approximate occupied footprint of each prototype district, plus buffer.
        float[] footprints = { 78f, 80f, 45f, 45f, 45f, 40f };
        var chosen = new List<Vector3>();
        var radii = new List<float>();
        int moved = 0;
        Undo.SetCurrentGroupName("Redistribute FAH settlements");
        int undoGroup = Undo.GetCurrentGroup();
        for (int i = 0; i < districts.Count; i++)
        {
            Transform district = districts[i];
            float radius = i < footprints.Length ? footprints[i] : 45f;
            Vector3 best = district.position;
            float bestScore = float.NegativeInfinity;
            bool found = false;
            foreach (var terrain in usable)
            {
                var td = terrain.terrainData;
                Vector3 tp = terrain.transform.position;
                // Deterministic sample grid; keep whole district inside terrain bounds.
                for (int gx = 1; gx <= 11; gx++)
                for (int gz = 1; gz <= 11; gz++)
                {
                    float x = tp.x + td.size.x * gx / 12f;
                    float z = tp.z + td.size.z * gz / 12f;
                    if (x - radius < tp.x || x + radius > tp.x + td.size.x ||
                        z - radius < tp.z || z + radius > tp.z + td.size.z) continue;
                    Vector3 point = new Vector3(x, 0f, z);
                    float centerY = terrain.SampleHeight(point) + tp.y;
                    point.y = centerY;
                    float minY = centerY, maxY = centerY;
                    bool inside = true;
                    for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        float sx = x + dx * radius * .8f;
                        float sz = z + dz * radius * .8f;
                        if (sx < tp.x || sx > tp.x + td.size.x || sz < tp.z || sz > tp.z + td.size.z)
                        { inside = false; break; }
                        float y = terrain.SampleHeight(new Vector3(sx, 0, sz)) + tp.y;
                        minY = Mathf.Min(minY, y);
                        maxY = Mathf.Max(maxY, y);
                    }
                    if (!inside || maxY - minY > 3f) continue;
                    float minSeparation = float.PositiveInfinity;
                    bool overlaps = false;
                    for (int j = 0; j < chosen.Count; j++)
                    {
                        float distance = Vector2.Distance(new Vector2(x,z),
                            new Vector2(chosen[j].x,chosen[j].z));
                        if (distance < radius + radii[j] + 130f) { overlaps = true; break; }
                        minSeparation = Mathf.Min(minSeparation, distance);
                    }
                    if (overlaps) continue;
                    // Favor remote positions over the old central cluster.
                    Vector3 oldCenter = root.transform.position;
                    float distanceFromHub = Vector2.Distance(new Vector2(x,z),
                        new Vector2(oldCenter.x,oldCenter.z));
                    if (distanceFromHub < radius + 180f) continue;
                    float score = Mathf.Min(distanceFromHub, 1400f) +
                        (chosen.Count > 0 ? Mathf.Min(minSeparation, 900f) : 0f) -
                        (maxY - minY) * 80f;
                    // Break equal scores deterministically to avoid overlap.
                    score += (i % 2 == 0 ? x : z) * .0001f;
                    if (score > bestScore) { bestScore = score; best = point; found = true; }
                }
            }
            if (!found)
            {
                Debug.LogWarning("No sufficiently flat and separate terrain site found for " +
                    district.name + ". Kept existing position; move manually.", district);
                continue;
            }
            Undo.RecordObject(district, "Move settlement to surveyed terrain");
            district.position = best;
            chosen.Add(best);
            radii.Add(radius);
            moved++;
        }
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Terrain placement finished",
            "Moved " + moved + " of " + districts.Count + " settlements to sampled terrain sites. " +
            "The others were left unchanged. Inspect every site for buildings, roads, cliffs, and " +
            "foundation intersections before saving. Ctrl+Z undoes the relocation.", "OK");
    }
}
#endif
