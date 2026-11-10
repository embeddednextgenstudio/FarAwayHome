#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One-click, non-destructive repair for the floating Mars oasis water disk.
/// Makes a unique scene terrain mesh asset, carves a shallow basin, and aligns water/fish.
/// </summary>
public static class FarAwayHomeMarsLakeBasinFix
{
    const string TerrainName = "FAH Mars Planetary Surroundings";
    const string OasisName = "FAH Mars Oasis and Vegetation";
    const string Folder = "Assets/FarAwayHomeGenerated";
    const string WaterName = "Shallow water surface (decorative)";
    const float WaterRadius = 13f;
    const float ShoreRadius = 22f;
    const float Depth = 2.3f;

    [MenuItem("Tools/Far Away Home/World/Fix Floating Mars Lake - Carve Basin")]
    static void Fix()
    {
        GameObject terrainRoot = GameObject.Find(TerrainName);
        GameObject oasis = GameObject.Find(OasisName);
        if (terrainRoot == null || oasis == null)
        {
            EditorUtility.DisplayDialog("Mars lake fix", "Both the Mars terrain and generated oasis must exist in the open scene.", "OK");
            return;
        }
        MeshFilter filter = terrainRoot.GetComponentInChildren<MeshFilter>();
        MeshCollider collider = terrainRoot.GetComponentInChildren<MeshCollider>();
        Transform pool = oasis.transform.Find("Oasis lake and fish");
        Transform surface = pool != null ? pool.Find(WaterName) : null;
        if (filter == null || filter.sharedMesh == null || collider == null || surface == null)
        {
            EditorUtility.DisplayDialog("Mars lake fix", "Could not find terrain mesh/collider or oasis water surface. Nothing changed.", "OK");
            return;
        }
        if (oasis.GetComponent<FarAwayHomeMarsLakeBasinMarker>() != null)
        {
            EditorUtility.DisplayDialog("Mars lake fix", "The lake basin has already been generated for this oasis. No additional terrain changes were made.", "OK");
            return;
        }
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        Vector3 center = surface.position;
        Vector3[] vertices = filter.sharedMesh.vertices;
        if (vertices.Length == 0) return;

        // Sample the existing terrain beneath the water and shore to establish a stable rim.
        float minHeight = float.PositiveInfinity;
        float maxHeight = float.NegativeInfinity;
        int samples = 0;
        for (int i=0;i<24;i++)
        {
            float a=i*Mathf.PI*2f/24f;
            Vector3 p=center+new Vector3(Mathf.Cos(a)*WaterRadius,0f,Mathf.Sin(a)*WaterRadius);
            RaycastHit hit;
            float start=collider.bounds.max.y+25f;
            if (!collider.Raycast(new Ray(new Vector3(p.x,start,p.z),Vector3.down),
                out hit,start-collider.bounds.min.y+50f)) continue;
            minHeight=Mathf.Min(minHeight,hit.point.y);
            maxHeight=Mathf.Max(maxHeight,hit.point.y);
            samples++;
        }
        if (samples < 12)
        {
            EditorUtility.DisplayDialog("Mars lake fix", "The terrain mesh does not cover enough of the lake shoreline. Move the oasis onto the terrain before running this tool.", "OK");
            return;
        }
        // Water is just below the lowest original shoreline height.
        float waterY=minHeight-.25f;
        float bedY=waterY-Depth;
        string originalMeshPath=AssetDatabase.GetAssetPath(filter.sharedMesh);
        Mesh copy=Object.Instantiate(filter.sharedMesh);
        copy.name="Mars Terrain with Oasis Basin";
        Vector3[] v=copy.vertices;
        int changed=0;
        for (int i=0;i<v.Length;i++)
        {
            Vector3 world=filter.transform.TransformPoint(v[i]);
            float distance=Vector2.Distance(new Vector2(world.x,world.z),new Vector2(center.x,center.z));
            if (distance>=ShoreRadius) continue;
            // Lower the interior, blend smoothly to untouched terrain at 22m.
            float blend=1f-Mathf.SmoothStep(WaterRadius*.78f,ShoreRadius,distance);
            float target=Mathf.Min(world.y,bedY);
            float adjusted=Mathf.Lerp(world.y,target,blend);
            if (adjusted>=world.y-.001f) continue;
            world.y=adjusted;
            v[i]=filter.transform.InverseTransformPoint(world);
            changed++;
        }
        if (changed<8)
        {
            Object.DestroyImmediate(copy);
            EditorUtility.DisplayDialog("Mars lake fix", "Too few terrain vertices near the lake to create a stable basin. Nothing changed.", "OK");
            return;
        }
        copy.vertices=v;
        copy.RecalculateNormals();
        copy.RecalculateBounds();
        string path=AssetDatabase.GenerateUniqueAssetPath(Folder+"/MarsOasisBasinTerrain.asset");
        AssetDatabase.CreateAsset(copy,path);
        Undo.RecordObject(filter,"Install lake basin terrain");
        Undo.RecordObject(collider,"Install lake basin collider");
        filter.sharedMesh=copy;
        collider.sharedMesh=null;
        collider.sharedMesh=copy;
        EditorUtility.SetDirty(filter);
        EditorUtility.SetDirty(collider);

        Undo.RecordObject(surface,"Lower lake surface");
        Vector3 surfacePosition=surface.position;
        surfacePosition.y=waterY;
        surface.position=surfacePosition;
        // Fish positions are animated relative to their parent; adjust their swim height
        // so they remain slightly below the new water surface.
        foreach (FarAwayHome.Gameplay.MarsOasisFish fish in pool.GetComponentsInChildren<FarAwayHome.Gameplay.MarsOasisFish>(true))
        {
            Undo.RecordObject(fish,"Adjust fish swimming depth");
            fish.WaterHeight=surface.localPosition.y-.22f;
            EditorUtility.SetDirty(fish);
        }
        // Hide original shore stones: their elevations were sampled before excavation.
        Transform oldBank=oasis.transform.Find("Rocks and boulders");
        if(oldBank!=null && oldBank.gameObject.activeSelf)
        {
            Undo.RecordObject(oldBank.gameObject,"Hide old floating shoreline");
            oldBank.gameObject.SetActive(false);
        }
        var marker=Undo.AddComponent<FarAwayHomeMarsLakeBasinMarker>(oasis);
        marker.OriginalTerrainMeshPath=originalMeshPath;
        marker.BasinMeshPath=path;
        marker.WaterHeight=waterY;
        EditorUtility.SetDirty(marker);
        EditorSceneManager.MarkSceneDirty(oasis.scene);
        Selection.activeGameObject=oasis;
        EditorUtility.DisplayDialog("Mars lake basin",
            "Carved a shallow terrain basin ("+changed+" vertices) and lowered the lake surface. " +
            "The original terrain asset was preserved; a separate basin mesh asset was created. " +
            "Check the shoreline and fish in Scene/Game views and save the scene. " +
            "If V2 shore stones float, disable or reposition their group.", "OK");
    }
}

/// <summary>Records a completed basin conversion and prevents accidental double carving.</summary>
public sealed class FarAwayHomeMarsLakeBasinMarker : MonoBehaviour
{
    [HideInInspector] public string OriginalTerrainMeshPath;
    [HideInInspector] public string BasinMeshPath;
    [HideInInspector] public float WaterHeight;
}
#endif
