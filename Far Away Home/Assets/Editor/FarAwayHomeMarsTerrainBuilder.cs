#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds a large, non-destructive Mars-like surrounding terrain below the current level.
/// Original floor, gameplay, mission props and existing skybox are left untouched.
/// </summary>
public static class FarAwayHomeMarsTerrainBuilder
{
    const string RootName = "FAH Mars Planetary Surroundings";
    const string Folder = "Assets/FarAwayHomeGenerated";
    const string MeshPath = Folder + "/MarsSurroundingTerrain.asset";
    const string MaterialPath = Folder + "/MarsTerrain.mat";
    const string TexturePath = Folder + "/MarsTerrainAlbedo.png";
    const int Resolution = 192;
    const float Size = 1400f;
    const float InnerFlatRadius = 205f;

    [MenuItem("Tools/Far Away Home/World/Build Mars Surrounding Terrain")]
    static void Build()
    {
        if (GameObject.Find(RootName) != null)
        {
            Selection.activeGameObject = GameObject.Find(RootName);
            EditorUtility.DisplayDialog("Mars surroundings",
                "The terrain already exists. Your existing placement and edits have been preserved. Delete the generated root manually if you want to rebuild it.", "OK");
            return;
        }

        // Select your existing floor plane in the Hierarchy before running.
        // This keeps the new terrain centered on the level rather than world origin.
        Transform floor = Selection.activeTransform;
        if (floor == null || floor.GetComponent<Renderer>() == null)
        {
            GameObject named = GameObject.Find("Plane");
            if (named != null && named.GetComponent<Renderer>() != null) floor = named.transform;
        }
        if (floor == null || floor.GetComponent<Renderer>() == null)
        {
            EditorUtility.DisplayDialog("Mars surroundings",
                "Select the EXISTING ground Plane in the Hierarchy first, then run this command. No changes made.", "OK");
            return;
        }

        Renderer floorRenderer = floor.GetComponent<Renderer>();
        Bounds floorBounds = floorRenderer.bounds;
        Vector3 center = floorBounds.center;
        float floorHeight = floorBounds.min.y;
        float terrainBase = floorHeight - 12f;

        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");

        Mesh mesh = BuildMesh();
        AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath(MeshPath));
        Material material = GetOrCreateMaterial();

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create Mars planetary surroundings");
        root.transform.position = new Vector3(center.x, terrainBase, center.z);

        GameObject terrain = new GameObject("Mars Hills and Mountain Ring");
        terrain.transform.SetParent(root.transform, false);
        MeshFilter filter = terrain.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = terrain.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        MeshCollider collider = terrain.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;

        // Easy editor controls for moving the terrain or disabling its collider.
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Mars surroundings created",
            "Created a 1.4 km Mars-like terrain with rocky colour texture, rolling hills and distant mountain ranges. It sits 12m below the selected floor and has a broad low central area. Your original plane, buildings, robots, skybox and missions were not modified. Check the terrain in Scene view and adjust its root Y/position if needed. Save the scene.", "OK");
    }

    static Mesh BuildMesh()
    {
        int side = Resolution + 1;
        Vector3[] vertices = new Vector3[side * side];
        Vector2[] uv = new Vector2[vertices.Length];
        int[] triangles = new int[Resolution * Resolution * 6];

        for (int z = 0; z < side; z++)
        {
            for (int x = 0; x < side; x++)
            {
                float px = (x / (float)Resolution - .5f) * Size;
                float pz = (z / (float)Resolution - .5f) * Size;
                float distance = Mathf.Sqrt(px * px + pz * pz);
                // Low basin beneath existing playable floor; distant rugged rim.
                float rim = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((distance - InnerFlatRadius) / 360f));
                float large = Mathf.PerlinNoise(px * .0025f + 41f, pz * .0025f + 77f);
                float medium = Mathf.PerlinNoise(px * .010f + 17f, pz * .010f + 53f);
                float small = Mathf.PerlinNoise(px * .037f + 9f, pz * .037f + 31f);
                float ridge = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(px * .004f + 90f, pz * .004f + 15f) - 1f);
                ridge *= ridge;
                float basin = (medium - .5f) * 3f;
                float mountains = 35f + large * 85f + ridge * 125f + (medium - .5f) * 30f + (small - .5f) * 7f;
                float height = Mathf.Lerp(basin, mountains, rim);
                int i = z * side + x;
                vertices[i] = new Vector3(px, height, pz);
                uv[i] = new Vector2(x / (float)Resolution * 12f, z / (float)Resolution * 12f);
            }
        }
        int ti = 0;
        for (int z = 0; z < Resolution; z++)
            for (int x = 0; x < Resolution; x++)
            {
                int a = z * side + x, b = a + 1, c = a + side, d = c + 1;
                triangles[ti++] = a; triangles[ti++] = c; triangles[ti++] = b;
                triangles[ti++] = b; triangles[ti++] = c; triangles[ti++] = d;
            }

        Mesh mesh = new Mesh { name = "Mars Hills and Mountain Ring", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Material GetOrCreateMaterial()
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (existing != null) return existing;

        const int textureSize = 512;
        Texture2D texture = new Texture2D(textureSize, textureSize, TextureFormat.RGB24, true);
        Color sand = new Color(.58f, .23f, .12f);
        Color dust = new Color(.78f, .40f, .24f);
        Color stone = new Color(.33f, .18f, .15f);
        for (int y = 0; y < textureSize; y++)
            for (int x = 0; x < textureSize; x++)
            {
                float n = Mathf.PerlinNoise(x * .033f + 12f, y * .033f + 37f);
                float detail = Mathf.PerlinNoise(x * .16f + 51f, y * .16f + 91f);
                Color c = Color.Lerp(sand, dust, n);
                c = Color.Lerp(c, stone, Mathf.Clamp01((.32f - n) * 1.5f));
                c *= Mathf.Lerp(.84f, 1.12f, detail);
                texture.SetPixel(x, y, c);
            }
        texture.Apply(true);
        File.WriteAllBytes(TexturePath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(TexturePath);
        TextureImporter importer = AssetImporter.GetAtPath(TexturePath) as TextureImporter;
        if (importer != null)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader) { name = "Mars Rocky Ground" };
        Texture2D savedTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", savedTexture);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", savedTexture);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        material.color = Color.white;
        AssetDatabase.CreateAsset(material, MaterialPath);
        return material;
    }
}
#endif
