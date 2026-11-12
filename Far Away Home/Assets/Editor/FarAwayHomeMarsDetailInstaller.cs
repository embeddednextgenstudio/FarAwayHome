#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds low-poly, batched, collider-free Martian surface stones.
/// Keeps the existing terrain and central colony untouched.
/// </summary>
public static class FarAwayHomeMarsDetailInstaller
{
    const string TerrainRoot = "FAH Mars Planetary Surroundings";
    const string DetailRoot = "FAH Mars Environmental Details";
    const string Folder = "Assets/FarAwayHomeGenerated/MarsDetails";
    const int Grid = 10;
    const float CellSize = 130f;
    const int StonesPerCell = 85;

    [MenuItem("Tools/Far Away Home/World/Add Mars Environmental Details")]
    static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Mars details", "Exit Play Mode before generating scenery.", "OK");
            return;
        }
        GameObject terrainRoot = GameObject.Find(TerrainRoot);
        MeshCollider ground = terrainRoot != null ? terrainRoot.GetComponentInChildren<MeshCollider>(true) : null;
        if (ground == null || ground.sharedMesh == null)
        {
            EditorUtility.DisplayDialog("Mars details",
                "Cannot find the generated Mars mountain MeshCollider. Build Mars Surrounding Terrain first.", "OK");
            return;
        }
        Transform old = terrainRoot.transform.Find(DetailRoot);
        if (old != null)
        {
            Selection.activeGameObject = old.gameObject;
            EditorUtility.DisplayDialog("Mars details",
                "Environmental details already exist. Use Remove Mars Environmental Details first if you want to regenerate.", "OK");
            return;
        }
        EnsureFolder();
        InstallSurfaceNormals();
        Material[] materials = {
            Material("Mars Detail - Dark Basalt", new Color(.21f,.16f,.14f)),
            Material("Mars Detail - Rust Stone", new Color(.40f,.25f,.19f)),
            Material("Mars Detail - Dusty Sandstone", new Color(.54f,.38f,.29f))
        };
        GameObject root = new GameObject(DetailRoot);
        Undo.RegisterCreatedObjectUndo(root, "Add Mars environmental details");
        root.transform.SetParent(terrainRoot.transform, false);
        var renderers = new List<MeshRenderer>();
        var rng = new System.Random(291176);
        int stoneCount = 0;
        // One mesh per 130m cell, with three submeshes/materials.
        // Only the mountain-ring area receives detail: leave central gameplay clear.
        for (int z=0; z<Grid; z++)
        for (int x=0; x<Grid; x++)
        {
            var vertices = new List<Vector3>(StonesPerCell * 6);
            var triangles = new List<int>[] { new List<int>(), new List<int>(), new List<int>() };
            for (int i=0; i<StonesPerCell; i++)
            {
                float localX = (x - Grid*.5f) * CellSize + Range(rng, 0f, CellSize);
                float localZ = (z - Grid*.5f) * CellSize + Range(rng, 0f, CellSize);
                float distance = Mathf.Sqrt(localX*localX + localZ*localZ);
                if (distance < 215f || distance > 635f) continue;
                Vector3 world = terrainRoot.transform.TransformPoint(new Vector3(localX, 0, localZ));
                Ray ray = new Ray(new Vector3(world.x, ground.bounds.max.y + 50f, world.z), Vector3.down);
                RaycastHit hit;
                if (!ground.Raycast(ray, out hit, ground.bounds.size.y + 150f)) continue;
                // No stones on steep mountain faces, where they would appear suspended.
                if (hit.normal.y < .66f) continue;
                float radius = i % 9 == 0 ? Range(rng, .8f, 2.1f) : Range(rng, .09f, .46f);
                float height = radius * Range(rng, .25f, .85f);
                int material = rng.Next(3);
                Vector3 point = terrainRoot.transform.InverseTransformPoint(hit.point);
                AppendStone(vertices, triangles[material], point, radius, height, Range(rng, 0f, 6.28318f));
                stoneCount++;
            }
            if (vertices.Count == 0) continue;
            Mesh mesh = new Mesh { name = "Mars Detail Chunk " + x + "-" + z };
            mesh.indexFormat = IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.subMeshCount = 3;
            for (int m=0; m<3; m++) mesh.SetTriangles(triangles[m], m);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            string path = Folder + "/MarsDetailChunk_" + x + "_" + z + ".asset";
            // Removed assets from a previous generation are overwritten safely.
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
                AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            GameObject chunk = new GameObject(mesh.name);
            chunk.transform.SetParent(root.transform, false);
            MeshFilter filter = chunk.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = chunk.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderers.Add(renderer);
        }
        MarsDetailDistanceCulling culling = root.AddComponent<MarsDetailDistanceCulling>();
        culling.VisibleDistance = 240f;
        culling.Chunks = renderers.ToArray();
        EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Mars environmental details",
            "Generated " + stoneCount + " small rocks and gravel pieces in " + renderers.Count +
            " combined chunks. Distance culling is set to 240m. " +
            "No colliders were added. Save the scene and inspect from the rover.", "OK");
    }

    [MenuItem("Tools/Far Away Home/World/Remove Mars Environmental Details")]
    static void Remove()
    {
        GameObject terrain = GameObject.Find(TerrainRoot);
        Transform details = terrain != null ? terrain.transform.Find(DetailRoot) : null;
        if (details == null)
        {
            EditorUtility.DisplayDialog("Mars details", "No generated environmental detail root exists.", "OK");
            return;
        }
        Undo.DestroyObjectImmediate(details.gameObject);
        EditorSceneManager.MarkSceneDirty(terrain.scene);
        EditorUtility.DisplayDialog("Mars details",
            "Generated detail objects removed. Existing terrain and other scenery are unchanged. Save the scene.", "OK");
    }

    static void InstallSurfaceNormals()
    {
        const string normalPath = Folder + "/MarsGroundMicroNormal.png";
        const int size = 256;
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath) == null)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            for (int y=0; y<size; y++)
            for (int x=0; x<size; x++)
            {
                float u=x*.095f, v=y*.095f;
                float hL=Mathf.PerlinNoise(u-.095f,v);
                float hR=Mathf.PerlinNoise(u+.095f,v);
                float hD=Mathf.PerlinNoise(u,v-.095f);
                float hU=Mathf.PerlinNoise(u,v+.095f);
                Vector3 n=new Vector3((hL-hR)*2.5f,(hD-hU)*2.5f,1f).normalized;
                texture.SetPixel(x,y,new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1f));
            }
            texture.Apply(true);
            File.WriteAllBytes(normalPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(normalPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }
        }
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
        foreach (string path in new[] {
            "Assets/FarAwayHomeGenerated/MarsRealism/MarsNaturalTerrain.mat",
            "Assets/FarAwayHomeGenerated/MarsRealism/MarsNaturalFloor.mat"
        })
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null || !material.HasProperty("_BumpMap")) continue;
            // Only touch the materials created by the optional Mars realism pass.
            material.SetTexture("_BumpMap", normal);
            if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", .42f);
            material.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(material);
        }
    }

    static void AppendStone(List<Vector3> verts, List<int> triangles,
        Vector3 center, float radius, float height, float angle)
    {
        int start = verts.Count;
        float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
        Vector3 a = new Vector3(c,0,s)*radius;
        Vector3 b = new Vector3(-s,0,c)*radius*.8f;
        verts.Add(center + a);
        verts.Add(center - a);
        verts.Add(center + b);
        verts.Add(center - b);
        verts.Add(center + Vector3.up*height);
        verts.Add(center - Vector3.up*height*.18f);
        int[] faces = {
            0,4,2, 2,4,1, 1,4,3, 3,4,0,
            2,5,0, 1,5,2, 3,5,1, 0,5,3
        };
        for (int i=0; i<faces.Length; i++) triangles.Add(start+faces[i]);
    }

    static float Range(System.Random rng, float min, float max)
    {
        return min + (float)rng.NextDouble() * (max-min);
    }

    static Material Material(string name, Color color)
    {
        string path = Folder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) throw new System.InvalidOperationException("Missing Lit shader");
            mat = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        else mat.color = color;
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .13f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", .13f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/FarAwayHomeGenerated"))
            AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/FarAwayHomeGenerated", "MarsDetails");
    }
}
#endif
