#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Places a non-destructive oasis and sparse vegetation on the existing Mars mesh.</summary>
public static class FarAwayHomeMarsOasisBuilder
{
    const string TerrainRoot = "FAH Mars Planetary Surroundings";
    const string RootName = "FAH Mars Oasis and Vegetation";
    const string Folder = "Assets/FarAwayHomeGenerated";
    const float LakeRadius = 13f;
    static System.Random random;

    [MenuItem("Tools/Far Away Home/World/Add Mars Lake Fish Trees and Rocks")]
    static void Build()
    {
        GameObject mars = GameObject.Find(TerrainRoot);
        MeshCollider ground = mars != null ? mars.GetComponentInChildren<MeshCollider>() : null;
        if (ground == null || ground.sharedMesh == null)
        {
            EditorUtility.DisplayDialog("Mars oasis", "Build Mars Surrounding Terrain first. Its MeshCollider is required.", "OK");
            return;
        }
        GameObject old = GameObject.Find(RootName);
        if (old != null)
        {
            Selection.activeGameObject = old;
            EditorUtility.DisplayDialog("Mars oasis", "The oasis already exists. Select its root to move or edit it. Delete that root manually if you want to regenerate it.", "OK");
            return;
        }
        random = new System.Random(47021);
        EnsureFolder();
        Material water = Mat("FAH Oasis Water", new Color(.10f,.48f,.57f));
        Material darkRock = Mat("FAH Basalt Rocks", new Color(.29f,.20f,.18f));
        Material redRock = Mat("FAH Sandstone Rocks", new Color(.55f,.28f,.19f));
        Material bark = Mat("FAH Alien Tree Bark", new Color(.32f,.27f,.26f));
        Material leaf = Mat("FAH Alien Vegetation", new Color(.27f,.42f,.30f));
        Material paleLeaf = Mat("FAH Dry Alien Foliage", new Color(.48f,.48f,.29f));
        Material fishMat = Mat("FAH Oasis Fish", new Color(.68f,.72f,.47f));

        // Search for a relatively flat site outside the central playable footprint.
        Vector3 origin = mars.transform.position;
        Vector3 lakeCenter = Vector3.zero;
        float lowestVariation = float.MaxValue;
        bool found = false;
        for (int attempt = 0; attempt < 48; attempt++)
        {
            float angle = (float)(random.NextDouble() * Mathf.PI * 2f);
            float radius = 255f + (float)random.NextDouble() * 85f;
            float x = origin.x + Mathf.Cos(angle) * radius;
            float z = origin.z + Mathf.Sin(angle) * radius;
            float y;
            if (!GroundY(ground, x, z, out y)) continue;
            float min = y, max = y;
            bool valid = true;
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                float sy;
                if (!GroundY(ground, x + Mathf.Cos(a) * 15f, z + Mathf.Sin(a) * 15f, out sy))
                { valid = false; break; }
                min = Mathf.Min(min, sy);
                max = Mathf.Max(max, sy);
            }
            if (!valid) continue;
            float variation = max - min;
            if (variation < lowestVariation)
            {
                lowestVariation = variation;
                lakeCenter = new Vector3(x, max + .12f, z);
                found = true;
            }
        }
        if (!found)
        {
            EditorUtility.DisplayDialog("Mars oasis", "Could not sample the Mars terrain. Check the MeshCollider and its transform.", "OK");
            return;
        }

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create Mars oasis");
        root.transform.position = lakeCenter;
        Transform pool = Group(root.transform, "Oasis lake and fish");
        Transform rocks = Group(root.transform, "Rocks and boulders");
        Transform plants = Group(root.transform, "Trees and vegetation");

        // Water disk sits at the highest sampled point so it won't be hidden by uneven terrain.
        // It is decorative, not a cut-out lake basin.
        Mesh disk = new Mesh { name = "Oasis water disk" };
        const int sides = 64;
        Vector3[] vertices = new Vector3[sides + 1];
        Vector2[] uv = new Vector2[vertices.Length];
        int[] tris = new int[sides * 3];
        vertices[0] = Vector3.zero;
        uv[0] = new Vector2(.5f,.5f);
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            vertices[i+1] = new Vector3(Mathf.Cos(a) * LakeRadius,0f,Mathf.Sin(a) * LakeRadius);
            uv[i+1] = new Vector2(.5f + Mathf.Cos(a)*.5f,.5f + Mathf.Sin(a)*.5f);
            int j = i*3;
            tris[j] = 0; tris[j+1] = (i+1)%sides+1; tris[j+2] = i+1;
        }
        disk.vertices = vertices; disk.uv = uv; disk.triangles = tris; disk.RecalculateNormals();
        GameObject surface = new GameObject("Shallow water surface (decorative)");
        surface.transform.SetParent(pool,false);
        surface.AddComponent<MeshFilter>().sharedMesh = disk;
        surface.AddComponent<MeshRenderer>().sharedMaterial = water;

        for (int i = 0; i < 22; i++)
        {
            float a = i * Mathf.PI * 2f / 22f;
            float r = LakeRadius + .5f + Range(-.4f, .9f);
            float x = Mathf.Cos(a)*r, z = Mathf.Sin(a)*r;
            GameObject stone = Primitive(rocks, "Rocky lake bank", PrimitiveType.Sphere, darkRock,
                new Vector3(x,Range(-.15f,.15f),z),
                new Vector3(Range(1.8f,3.8f),Range(.55f,1.15f),Range(1.4f,2.8f)));
            stone.transform.rotation = Quaternion.Euler(0f,Range(0f,360f),0f);
        }
        for (int i = 0; i < 9; i++)
        {
            GameObject fish = new GameObject("Swimming fish " + (i+1));
            fish.transform.SetParent(pool,false);
            MarsOasisFish swimmer = fish.AddComponent<MarsOasisFish>();
            swimmer.PoolCenter = Vector3.zero;
            swimmer.OrbitRadius = Range(2f,LakeRadius - 2.5f);
            swimmer.Phase = Range(0f,6.28f);
            swimmer.Speed = Range(.2f,.65f) * (i%2==0 ? 1f : -1f);
            swimmer.WaterHeight = -.18f;
            Primitive(fish.transform,"Body",PrimitiveType.Capsule,fishMat,
                Vector3.zero,new Vector3(.18f,.28f,.18f)).transform.localRotation =
                Quaternion.Euler(90f,0f,0f);
            Primitive(fish.transform,"Tail",PrimitiveType.Cube,fishMat,
                new Vector3(0f,0f,-.28f),new Vector3(.3f,.2f,.08f));
        }

        // Sparse details beyond the water, not on the central spaceship / combat platforms.
        for (int i = 0; i < 145; i++)
        {
            float angle = Range(0f,Mathf.PI*2f);
            float distance = Range(LakeRadius + 5f,155f);
            float x = Mathf.Cos(angle)*distance, z = Mathf.Sin(angle)*distance;
            Vector3 world = lakeCenter + new Vector3(x,0f,z);
            float y;
            if (!GroundY(ground,world.x,world.z,out y)) continue;
            Vector3 local = new Vector3(x,y-lakeCenter.y,z);
            float choice = Range(0f,1f);
            if (choice < .40f)
            {
                Primitive(rocks,"Mars boulder",PrimitiveType.Sphere,
                    choice < .2f ? darkRock : redRock,local,
                    new Vector3(Range(1.1f,4.5f),Range(.7f,2.1f),Range(1f,3.5f)));
            }
            else if (choice < .73f)
            {
                GameObject shrub = Primitive(plants,"Hardy shrub",PrimitiveType.Sphere,
                    choice < .58f ? leaf : paleLeaf,local + Vector3.up*.45f,
                    new Vector3(Range(.8f,2f),Range(.7f,1.4f),Range(.8f,2f)));
                shrub.transform.rotation = Quaternion.Euler(0f,Range(0f,360f),0f);
            }
            else
            {
                float height = Range(3.2f,7f);
                Transform tree = Group(plants,"Alien tree");
                tree.localPosition = local;
                Primitive(tree,"Trunk",PrimitiveType.Cylinder,bark,
                    new Vector3(0f,height*.34f,0f),new Vector3(.3f,height*.34f,.3f));
                Primitive(tree,"Canopy",PrimitiveType.Sphere,i%2==0 ? leaf : paleLeaf,
                    new Vector3(0f,height*.80f,0f),
                    new Vector3(Range(1.8f,3.4f),height*.42f,Range(1.8f,3.4f)));
            }
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Mars oasis",
            "Created a small lake, animated decorative fish, rocks, shrubs and alien trees. " +
            "The lake is placed outside the central gameplay area. It is a surface pool, not an excavated basin. " +
            "Inspect its placement, adjust the root if needed, and save the scene.", "OK");
    }

    static bool GroundY(MeshCollider terrain,float x,float z,out float y)
    {
        RaycastHit hit;
        float top = terrain.bounds.max.y + 20f;
        bool ok = terrain.Raycast(new Ray(new Vector3(x,top,z),Vector3.down),
            out hit,top-terrain.bounds.min.y+40f);
        y = ok ? hit.point.y : 0f;
        return ok;
    }
    static float Range(float min,float max) { return min+(float)random.NextDouble()*(max-min); }
    static Transform Group(Transform parent,string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent,false);
        return go.transform;
    }
    static GameObject Primitive(Transform parent,string name,PrimitiveType type,Material material,
        Vector3 position,Vector3 scale)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent,false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        Collider collider = go.GetComponent<Collider>();
        if (collider != null && (name.Contains("fish") || name=="Body" || name=="Tail" ||
            name.Contains("shrub") || name=="Canopy")) Object.DestroyImmediate(collider);
        return go;
    }
    static Material Mat(string name,Color color)
    {
        string path = Folder+"/"+name+".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        mat = new Material(shader) { name = name };
        mat.color = color;
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }
    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","FarAwayHomeGenerated");
    }
}
#endif
