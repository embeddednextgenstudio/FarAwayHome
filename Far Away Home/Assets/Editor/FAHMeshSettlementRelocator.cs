#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Conservative mesh-collider/terrain placement for existing settlement prototypes.</summary>
public static class FAHMeshSettlementRelocator
{
    const string RootName = "FAH WORLD EXPANSION - Prototype Settlements";

    [MenuItem("Tools/Far Away Home/World/Redistribute Settlements (Mesh Terrain)")]
    static void Redistribute()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode first.", "OK");
            return;
        }
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "Main_Scene")
        {
            EditorUtility.DisplayDialog("Open Main_Scene", "Open Main_Scene and make it active.", "OK");
            return;
        }
        GameObject root = null;
        foreach (var obj in scene.GetRootGameObjects())
            if (obj.name == RootName) { root = obj; break; }
        if (!root)
        {
            EditorUtility.DisplayDialog("Settlements missing", "Create the six prototype settlements first.", "OK");
            return;
        }
        var districts = new List<Transform>();
        foreach (Transform child in root.transform)
            if (child.name.Contains(" - ")) districts.Add(child);
        if (districts.Count == 0) return;

        // Physics raycasts only work on terrain meshes with colliders.
        // Exclude generated buildings from candidate ground scans by temporarily disabling
        // their colliders, then restore each collider's original state.
        var ownColliders = root.GetComponentsInChildren<Collider>(true);
        var states = new bool[ownColliders.Length];
        for (int i = 0; i < ownColliders.Length; i++)
        {
            states[i] = ownColliders[i].enabled;
            ownColliders[i].enabled = false;
        }
        try
        {
            var world = new Bounds();
            bool haveBounds = false;
            foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (!c || !c.enabled || !c.gameObject.activeInHierarchy ||
                    c.gameObject.scene != scene || c.isTrigger ||
                    c.transform.IsChildOf(root.transform)) continue;
                var b = c.bounds;
                if (b.size.sqrMagnitude < .01f) continue;
                if (!haveBounds) { world = b; haveBounds = true; }
                else world.Encapsulate(b);
            }
            if (!haveBounds)
            {
                EditorUtility.DisplayDialog("No collidable world surfaces",
                    "No enabled world colliders were found. Mesh-based terrain must have MeshCollider " +
                    "or other ground colliders before automatic placement is possible. No objects moved.", "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Redistribute on mesh terrain?",
                "Moves existing districts only. Samples walkable upward-facing collider surfaces " +
                "at least 250m from the original world-expansion center and keeps districts separated. " +
                "This cannot detect every building or path obstruction. Inspect all results. Continue?",
                "Move districts", "Cancel")) return;

            float[] radii = { 78f, 80f, 45f, 45f, 45f, 40f };
            var chosen = new List<Vector3>();
            var chosenRadii = new List<float>();
            int moved = 0;
            Undo.SetCurrentGroupName("Redistribute settlements on mesh terrain");
            int group = Undo.GetCurrentGroup();
            float top = world.max.y + 80f;
            // Clamp search span to avoid extremely expensive or meaningless scans
            // caused by outlier colliders.
            float extentX = Mathf.Min(world.extents.x, 2400f);
            float extentZ = Mathf.Min(world.extents.z, 2400f);
            Vector3 center = world.center;
            for (int i = 0; i < districts.Count; i++)
            {
                float radius = radii[Mathf.Min(i, radii.Length - 1)];
                Vector3 best = Vector3.zero;
                float bestScore = float.NegativeInfinity;
                bool found = false;
                // Deterministic staggered grid across world bounds.
                for (int gx = 1; gx <= 22; gx++)
                for (int gz = 1; gz <= 22; gz++)
                {
                    float x = center.x + (gx / 23f * 2f - 1f) * extentX;
                    float z = center.z + (gz / 23f * 2f - 1f) * extentZ;
                    float hubDistance = Vector2.Distance(new Vector2(x,z),
                        new Vector2(root.transform.position.x, root.transform.position.z));
                    if (hubDistance < radius + 250f) continue;
                    Vector3 point;
                    float roughness;
                    if (!SampleSite(x,z,radius,top,world.size.y+180f,scene,out point,out roughness))
                        continue;
                    float separation = float.PositiveInfinity;
                    bool overlaps = false;
                    for (int j = 0; j < chosen.Count; j++)
                    {
                        float d = Vector2.Distance(new Vector2(x,z),
                            new Vector2(chosen[j].x,chosen[j].z));
                        if (d < radius + chosenRadii[j] + 180f) { overlaps = true; break; }
                        separation = Mathf.Min(separation,d);
                    }
                    if (overlaps) continue;
                    float score = Mathf.Min(hubDistance,1800f) +
                        (chosen.Count > 0 ? Mathf.Min(separation,1000f) : 0f) -
                        roughness * 150f;
                    // Stable tie-breaker.
                    score += ((gx * 19 + gz * 7 + i) % 11) * .001f;
                    if (score > bestScore)
                    { bestScore = score; best = point; found = true; }
                }
                if (!found)
                {
                    Debug.LogWarning("No verified flat mesh-collider site found for " +
                        districts[i].name + "; left at original position.", districts[i]);
                    continue;
                }
                Undo.RecordObject(districts[i], "Move district to mesh ground");
                districts[i].position = best;
                chosen.Add(best);
                chosenRadii.Add(radius);
                moved++;
            }
            Undo.CollapseUndoOperations(group);
            if (moved > 0) EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            EditorUtility.DisplayDialog("Mesh placement results",
                "Moved " + moved + " of " + districts.Count + " districts. " +
                "Unplaced districts were preserved. Inspect every new location for existing " +
                "buildings, roads, cliffs and terrain intersection before saving. Ctrl+Z to undo. " +
                "If nothing moved, ensure the terrain meshes have colliders.", "OK");
        }
        finally
        {
            for (int i = 0; i < ownColliders.Length; i++)
                if (ownColliders[i]) ownColliders[i].enabled = states[i];
        }
    }

    static bool SampleSite(float x,float z,float radius,float top,float depth,
        Scene scene,out Vector3 center,out float roughness)
    {
        center = Vector3.zero;
        roughness = 0f;
        float min = float.PositiveInfinity, max = float.NegativeInfinity;
        float centerY = 0f;
        // Nine probes covering the district footprint. Require a gentle slope and
        // consistent heights, rather than accepting a cliff or rooftop.
        for (int ix=-1; ix<=1; ix++)
        for (int iz=-1; iz<=1; iz++)
        {
            float sx=x+ix*radius*.75f, sz=z+iz*radius*.75f;
            var hits = Physics.RaycastAll(new Ray(new Vector3(sx,top,sz),Vector3.down),
                depth,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float ground = float.NegativeInfinity;
            foreach (var hit in hits)
            {
                if (!hit.collider || hit.collider.gameObject.scene != scene ||
                    hit.normal.y < .93f) continue;
                // Choose the highest approximately horizontal surface.
                if (hit.point.y > ground) ground=hit.point.y;
            }
            if (float.IsNegativeInfinity(ground)) return false;
            if (ix==0 && iz==0) centerY=ground;
            min=Mathf.Min(min,ground);
            max=Mathf.Max(max,ground);
        }
        roughness=max-min;
        if (roughness>2.5f) return false;
        center=new Vector3(x,centerY,z);
        return true;
    }
}
#endif
