#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Creates four invisible solid walls along the outer Mars mesh boundary.</summary>
public static class FarAwayHomeMarsBoundaryInstaller
{
    const string TerrainName = "FAH Mars Planetary Surroundings";
    const string RootName = "FAH Mars Invisible Boundary";

    [MenuItem("Tools/Far Away Home/World/Add Invisible Mars Boundary and Audio Warning")]
    static void Install()
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing != null)
        {
            Selection.activeGameObject = existing;
            EditorUtility.DisplayDialog("Mars boundary",
                "Already installed. Select the existing boundary to adjust its warning and colliders. " +
                "Delete the root before regenerating after major terrain changes.","OK");
            return;
        }
        GameObject terrain = GameObject.Find(TerrainName);
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("Mars boundary",
                "Could not find FAH Mars Planetary Surroundings. Build the Mars terrain first.","OK");
            return;
        }

        // Use the largest horizontal mesh footprint, not child decorations or platforms.
        Renderer terrainRenderer = null;
        float largestArea = 0f;
        foreach (MeshRenderer renderer in terrain.GetComponentsInChildren<MeshRenderer>(true))
        {
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;
            Bounds b = renderer.bounds;
            float area = b.size.x * b.size.z;
            if (area > largestArea)
            {
                largestArea = area;
                terrainRenderer = renderer;
            }
        }
        if (terrainRenderer == null || largestArea < 100f)
        {
            EditorUtility.DisplayDialog("Mars boundary",
                "Could not identify a large Mars terrain mesh. No boundary created.","OK");
            return;
        }
        Bounds bounds = terrainRenderer.bounds;
        const float inset = 3f;
        const float thickness = 8f;
        float minX = bounds.min.x + inset, maxX = bounds.max.x - inset;
        float minZ = bounds.min.z + inset, maxZ = bounds.max.z - inset;
        if (maxX - minX < 30f || maxZ - minZ < 30f)
        {
            EditorUtility.DisplayDialog("Mars boundary","Terrain bounds are too small for a safe perimeter.","OK");
            return;
        }

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root,"Create Mars invisible boundary");
        root.transform.position = bounds.center;
        MarsDangerBoundary warning = root.AddComponent<MarsDangerBoundary>();
        warning.WorldMinXZ = new Vector2(minX,minZ);
        warning.WorldMaxXZ = new Vector2(maxX,maxZ);
        warning.WarningDistance = 35f;
        warning.ResetDistance = 55f;
        AudioSource audio = root.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.loop = false;
        audio.spatialBlend = 0f; // radio/helmet warning: audible regardless of direction
        warning.WarningSource = audio;

        float centerY = (bounds.min.y + bounds.max.y) * .5f;
        float height = Mathf.Max(500f,bounds.size.y + 350f);
        float midX = (minX+maxX)*.5f, midZ = (minZ+maxZ)*.5f;
        MakeWall(root.transform,"North invisible wall",
            new Vector3(midX,centerY,maxZ),new Vector3(maxX-minX+thickness*2f,height,thickness));
        MakeWall(root.transform,"South invisible wall",
            new Vector3(midX,centerY,minZ),new Vector3(maxX-minX+thickness*2f,height,thickness));
        MakeWall(root.transform,"East invisible wall",
            new Vector3(maxX,centerY,midZ),new Vector3(thickness,height,maxZ-minZ+thickness*2f));
        MakeWall(root.transform,"West invisible wall",
            new Vector3(minX,centerY,midZ),new Vector3(thickness,height,maxZ-minZ+thickness*2f));

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Mars boundary",
            "Created four invisible solid perimeter walls and a warning monitor. " +
            "Assign your recording to Warning Clip on Mars Danger Boundary. " +
            "The orange wire outline is only visible when selected in Scene view. Save the scene.","OK");
    }

    static void MakeWall(Transform parent,string name,Vector3 worldCenter,Vector3 worldSize)
    {
        GameObject wall = new GameObject(name);
        wall.transform.SetParent(parent,true);
        wall.transform.position = worldCenter;
        BoxCollider collider = wall.AddComponent<BoxCollider>();
        collider.size = worldSize;
        collider.isTrigger = false;
    }
}
#endif
