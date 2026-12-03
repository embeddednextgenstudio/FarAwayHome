#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One-time corrective pass: match the V3 lake to a gently sculpted terrain depression,
/// replace the pink lit water with a controlled unlit teal material, and fit the shore to ground.
/// </summary>
public static class FarAwayHomeMarsLakeV4
{
    const string OasisName = "FAH Mars Oasis and Vegetation";
    const string TerrainName = "FAH Mars Planetary Surroundings";
    const string V3Name = "FAH Mars Lake V3";
    const string V4Name = "FAH Mars Lake V4 - Corrected";
    const string Folder = "Assets/FarAwayHomeGenerated";
    const int Segments = 96;

    [MenuItem("Tools/Far Away Home/World/Fix Mars Lake V4 - Terrain and Water")]
    static void Build()
    {
        GameObject oasis = GameObject.Find(OasisName);
        GameObject terrainRoot = GameObject.Find(TerrainName);
        Transform pool = oasis != null ? oasis.transform.Find("Oasis lake and fish") : null;
        Transform v3 = pool != null ? pool.Find(V3Name) : null;
        MeshFilter terrain = terrainRoot != null ? terrainRoot.GetComponentInChildren<MeshFilter>() : null;
        MeshCollider collider = terrainRoot != null ? terrainRoot.GetComponentInChildren<MeshCollider>() : null;
        if (pool == null || v3 == null || terrain == null || collider == null || terrain.sharedMesh == null)
        {
            EditorUtility.DisplayDialog("Mars Lake V4",
                "Generate the Mars terrain, oasis, and V3 lake first. No changes made.", "OK");
            return;
        }
        if (pool.Find(V4Name) != null)
        {
            Selection.activeGameObject = pool.Find(V4Name).gameObject;
            EditorUtility.DisplayDialog("Mars Lake V4","Already installed. No changes made.","OK");
            return;
        }
        Transform oldWater = v3.Find("Irregular blue-green water");
        if (oldWater == null)
        {
            EditorUtility.DisplayDialog("Mars Lake V4","V3 water mesh not found.","OK");
            return;
        }
        Vector3 center = oldWater.position;
        // Avoid guessing the old terrain's elevation: the existing water defines the lake level.
        float waterY = center.y;
        float bedY = waterY - 1.9f;
        float outerRadius = 23f;
        Mesh sculpted = RefineGrid(terrain.sharedMesh);
        sculpted.name = "Mars Terrain - Lake V4 Basin";
        Vector3[] verts = sculpted.vertices;
        int affected = 0;
        int nearby = 0;
        for (int i=0;i<verts.Length;i++)
        {
            Vector3 world = terrain.transform.TransformPoint(verts[i]);
            float dx=world.x-center.x, dz=world.z-center.z;
            float angle=Mathf.Atan2(dz,dx);
            float distance=Mathf.Sqrt(dx*dx+dz*dz);
            float lakeRadius=Radius(angle);
            if (distance >= outerRadius) continue;
            nearby++;
            float blend = 1f - Mathf.SmoothStep(lakeRadius*.76f,outerRadius,distance);
            float desired = Mathf.Min(world.y,bedY);
            float y = Mathf.Lerp(world.y,desired,blend);
            if (y >= world.y - .001f) continue;
            world.y=y;
            verts[i]=terrain.transform.InverseTransformPoint(world);
            affected++;
        }
        if (nearby < 8)
        {
            Object.DestroyImmediate(sculpted);
            EditorUtility.DisplayDialog("Mars Lake V4",
                "The lake center is outside the Mars terrain mesh or its footprint is too small. Check terrain and lake alignment. No changes made.", "OK");
            return;
        }
        sculpted.vertices=verts;
        sculpted.RecalculateNormals();
        sculpted.RecalculateBounds();
        if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","FarAwayHomeGenerated");
        string originalPath=AssetDatabase.GetAssetPath(terrain.sharedMesh);
        string meshPath=AssetDatabase.GenerateUniqueAssetPath(Folder+"/MarsLakeV4Terrain.asset");
        AssetDatabase.CreateAsset(sculpted,meshPath);
        Undo.RecordObject(terrain,"Sculpt Mars lake V4");
        Undo.RecordObject(collider,"Update Mars lake V4 collider");
        terrain.sharedMesh=sculpted;
        collider.sharedMesh=null;
        collider.sharedMesh=sculpted;

        GameObject root=new GameObject(V4Name);
        Undo.RegisterCreatedObjectUndo(root,"Create Mars lake V4");
        root.transform.SetParent(pool,false);
        root.transform.position=center;
        root.transform.rotation=Quaternion.identity;

        Material water=Unlit("FAH V4 Deep Teal Water",new Color(.025f,.23f,.28f,1f));
        Material shore=Unlit("FAH V4 Shore Sediment",new Color(.31f,.16f,.12f,1f));
        Mesh waterMesh=Disk();
        MeshObject(root.transform,"Water - controlled teal",waterMesh,water);
        // Terrain-fitted shoreline, unlike the flat V3 rim.
        Mesh shoreMesh=FittedShore(collider,center,waterY);
        MeshObject(root.transform,"Terrain fitted shore",shoreMesh,shore);

        // Retain fish. Their orbit centre is in the pool's local coordinates.
        foreach (MarsOasisFish fish in pool.GetComponentsInChildren<MarsOasisFish>(true))
        {
            Undo.RecordObject(fish,"Align fish with lake V4");
            fish.WaterHeight=pool.InverseTransformPoint(new Vector3(center.x,waterY-.25f,center.z)).y;
            EditorUtility.SetDirty(fish);
        }
        Undo.RecordObject(v3.gameObject,"Hide V3 lake");
        v3.gameObject.SetActive(false);
        // Old circular water is already hidden by V3. Leave it untouched.
        FarAwayHomeMarsLakeV4Marker marker=Undo.AddComponent<FarAwayHomeMarsLakeV4Marker>(root);
        marker.PreviousTerrainAsset=originalPath;
        marker.GeneratedTerrainAsset=meshPath;
        EditorSceneManager.MarkSceneDirty(oasis.scene);
        Selection.activeGameObject=root;
        EditorUtility.DisplayDialog("Mars Lake V4",
            "Refined the Mars terrain grid and lowered "+affected+" vertices near the lake ("+nearby+" sampled). " +
            "Updated collider, water color and ground-fitted shoreline. " +
            "V3 is hidden, not deleted. Check the lake from ground level and save the scene. " +
            "Terrain resolution is still limited; this is not a full water simulation.", "OK");
    }

    // The Mars terrain is a regular (193 x 193) grid. Refine to 385 x 385
    // with bilinear interpolation so small features have enough vertices.
    // Do not change arbitrary meshes: keep a safe fallback copy.
    static Mesh RefineGrid(Mesh source)
    {
        Vector3[] input = source.vertices;
        int side = Mathf.RoundToInt(Mathf.Sqrt(input.Length));
        if (side * side != input.Length || side < 3 || side > 513)
            return Object.Instantiate(source);
        int refinedSide = (side - 1) * 2 + 1;
        Vector3[] vertices = new Vector3[refinedSide * refinedSide];
        Vector2[] uv = new Vector2[vertices.Length];
        Vector2[] originalUV = source.uv;
        for (int z = 0; z < refinedSide; z++)
            for (int x = 0; x < refinedSide; x++)
            {
                float gx = x * .5f, gz = z * .5f;
                int x0 = Mathf.Min(Mathf.FloorToInt(gx), side - 2);
                int z0 = Mathf.Min(Mathf.FloorToInt(gz), side - 2);
                float fx = gx - x0, fz = gz - z0;
                int a = z0 * side + x0, b = a + 1, c = a + side, d = c + 1;
                vertices[z * refinedSide + x] = Vector3.Lerp(
                    Vector3.Lerp(input[a], input[b], fx),
                    Vector3.Lerp(input[c], input[d], fx), fz);
                if (originalUV.Length == input.Length)
                    uv[z * refinedSide + x] = Vector2.Lerp(
                        Vector2.Lerp(originalUV[a], originalUV[b], fx),
                        Vector2.Lerp(originalUV[c], originalUV[d], fx), fz);
            }
        int[] tris = new int[(refinedSide - 1) * (refinedSide - 1) * 6];
        int k = 0;
        for (int z = 0; z < refinedSide - 1; z++)
            for (int x = 0; x < refinedSide - 1; x++)
            {
                int a = z * refinedSide + x, b = a + 1, c = a + refinedSide, d = c + 1;
                tris[k++] = a; tris[k++] = c; tris[k++] = b;
                tris[k++] = b; tris[k++] = c; tris[k++] = d;
            }
        Mesh mesh = new Mesh { name = "Mars V4 Refined Terrain",
            indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static float Radius(float a)
    {
        return 11.5f+1.1f*Mathf.Sin(a*3f+.6f)+.65f*Mathf.Sin(a*5f+1.2f)+.35f*Mathf.Sin(a*9f+.2f);
    }
    static Mesh Disk()
    {
        Vector3[] v=new Vector3[Segments+1];
        Vector2[] uv=new Vector2[v.Length];
        int[] t=new int[Segments*3];
        uv[0]=new Vector2(.5f,.5f);
        for(int i=0;i<Segments;i++)
        {
            float a=i*Mathf.PI*2f/Segments;
            float r=Radius(a);
            v[i+1]=new Vector3(Mathf.Cos(a)*r,0f,Mathf.Sin(a)*r);
            uv[i+1]=new Vector2(.5f+v[i+1].x/30f,.5f+v[i+1].z/30f);
            t[i*3]=0; t[i*3+1]=(i+1)%Segments+1; t[i*3+2]=i+1;
        }
        Mesh m=new Mesh { name="Mars V4 Water" };
        m.vertices=v; m.uv=uv; m.triangles=t;
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }
    static Mesh FittedShore(MeshCollider collider,Vector3 center,float waterY)
    {
        const int bands=7;
        Vector3[] v=new Vector3[Segments*bands];
        Vector2[] uv=new Vector2[v.Length];
        int[] t=new int[Segments*(bands-1)*6];
        for(int j=0;j<bands;j++)
        {
            float f=j/(float)(bands-1);
            for(int i=0;i<Segments;i++)
            {
                float a=i*Mathf.PI*2f/Segments;
                float r=Radius(a)+.15f+f*6f;
                float x=center.x+Mathf.Cos(a)*r, z=center.z+Mathf.Sin(a)*r;
                RaycastHit hit;
                float start=collider.bounds.max.y+20f;
                float y=waterY-.12f;
                if(collider.Raycast(new Ray(new Vector3(x,start,z),Vector3.down),
                    out hit,start-collider.bounds.min.y+40f)) y=hit.point.y+.035f;
                int index=j*Segments+i;
                v[index]=new Vector3(x-center.x,y-center.y,z-center.z);
                uv[index]=new Vector2(i/(float)Segments,f);
            }
        }
        int k=0;
        for(int j=0;j<bands-1;j++)
            for(int i=0;i<Segments;i++)
            {
                int n=(i+1)%Segments;
                int a=j*Segments+i,b=j*Segments+n,c=(j+1)*Segments+i,d=(j+1)*Segments+n;
                t[k++]=a; t[k++]=b; t[k++]=c;
                t[k++]=c; t[k++]=b; t[k++]=d;
            }
        Mesh m=new Mesh { name="Mars V4 Terrain-Fitted Shore" };
        m.vertices=v; m.uv=uv; m.triangles=t;
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }
    static void MeshObject(Transform parent,string name,Mesh mesh,Material mat)
    {
        GameObject go=new GameObject(name);
        go.transform.SetParent(parent,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial=mat;
    }
    static Material Unlit(string name,Color tint)
    {
        string path=Folder+"/"+name+".mat";
        Material existing=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(existing!=null) return existing;
        Shader shader=Shader.Find("Universal Render Pipeline/Unlit");
        if(shader==null) shader=Shader.Find("Unlit/Color");
        Material mat=new Material(shader) { name=name };
        if(mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",tint);
        if(mat.HasProperty("_Color")) mat.SetColor("_Color",tint);
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }
}
public sealed class FarAwayHomeMarsLakeV4Marker : MonoBehaviour
{
    [HideInInspector] public string PreviousTerrainAsset;
    [HideInInspector] public string GeneratedTerrainAsset;
}
internal sealed class FarAwayHomeMarsLakeV4BuildCleanup : UnityEditor.Build.IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(UnityEngine.SceneManagement.Scene scene, UnityEditor.Build.Reporting.BuildReport report)
    {
        if (report == null) return;

        int removed = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var marker in root.GetComponentsInChildren<FarAwayHomeMarsLakeV4Marker>(true))
            {
                UnityEngine.Object.DestroyImmediate(marker);
                removed++;
            }
        }

        if (removed > 0) Debug.Log($"Removed {removed} editor-only Mars lake marker(s) from {scene.path} for the player build.");
    }
}

#endif
