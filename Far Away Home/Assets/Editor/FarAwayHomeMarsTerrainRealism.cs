#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Reversible material/sky pass for the existing generated Mars world.</summary>
public static class FarAwayHomeMarsTerrainRealism
{
    const string Root = "FAH Mars Planetary Surroundings";
    const string Folder = "Assets/FarAwayHomeGenerated/MarsRealism";
    const string AlbedoPath = Folder + "/MarsNaturalAlbedo.png";
    const string TerrainMatPath = Folder + "/MarsNaturalTerrain.mat";
    const string FloorMatPath = Folder + "/MarsNaturalFloor.mat";
    const string SkyMatPath = Folder + "/MarsDustySky.mat";

    [MenuItem("Tools/Far Away Home/World/Apply Realistic Mars Terrain and Sky")]
    static void Apply()
    {
        GameObject root = GameObject.Find(Root);
        if (root == null)
        {
            EditorUtility.DisplayDialog("Mars realism",
                "Cannot find FAH Mars Planetary Surroundings. Build the Mars surroundings first.", "OK");
            return;
        }
        MeshRenderer terrain = root.GetComponentInChildren<MeshRenderer>(true);
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("Mars realism", "No terrain MeshRenderer was found.", "OK");
            return;
        }
        EnsureFolder();
        CreateTexture();
        Material terrainMaterial = GetMaterial(TerrainMatPath, new Color(.92f,.87f,.81f), .93f);
        Material floorMaterial = GetMaterial(FloorMatPath, new Color(.86f,.82f,.77f), .96f);
        Shader skyShader = Shader.Find("Skybox/Procedural");
        Material sky = null;
        if (skyShader != null)
        {
            sky = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            if (sky == null)
            {
                sky = new Material(skyShader) { name = "Mars Dusty Daylight Sky" };
                AssetDatabase.CreateAsset(sky, SkyMatPath);
            }
            sky.shader = skyShader;
            sky.SetColor("_SkyTint", new Color(.59f,.47f,.40f));
            sky.SetColor("_GroundColor", new Color(.35f,.24f,.19f));
            sky.SetFloat("_AtmosphereThickness", 1.15f);
            sky.SetFloat("_Exposure", .95f);
            EditorUtility.SetDirty(sky);
        }

        MarsRealismRestore restore = root.GetComponent<MarsRealismRestore>();
        if (restore == null) restore = Undo.AddComponent<MarsRealismRestore>(root);
        if (!restore.Captured)
        {
            restore.Captured = true;
            restore.TerrainRenderer = terrain;
            restore.PreviousTerrain = terrain.sharedMaterial;
            // The playable central floor is separate from the mountain ring.
            GameObject plane = GameObject.Find("Plane");
            if (plane != null && plane.transform != root.transform &&
                !plane.transform.IsChildOf(root.transform))
            {
                MeshRenderer floor = plane.GetComponent<MeshRenderer>();
                if (floor != null)
                {
                    restore.FloorRenderer = floor;
                    restore.PreviousFloor = floor.sharedMaterial;
                }
            }
            restore.PreviousSky = RenderSettings.skybox;
            EditorUtility.SetDirty(restore);
        }
        Undo.RecordObject(terrain, "Natural Mars terrain material");
        terrain.sharedMaterial = terrainMaterial;
        EditorUtility.SetDirty(terrain);
        if (restore.FloorRenderer != null)
        {
            Undo.RecordObject(restore.FloorRenderer, "Natural Mars floor material");
            restore.FloorRenderer.sharedMaterial = floorMaterial;
            EditorUtility.SetDirty(restore.FloorRenderer);
        }
        if (sky != null)
        {
            Undo.RecordObject(restore, "Natural Mars sky backup");
            RenderSettings.skybox = sky;
            DynamicGI.UpdateEnvironment();
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Mars realism",
            "Natural rust/ochre terrain and floor materials installed, with a dusty procedural sky if supported. " +
            "Existing geometry, colliders, NPCs, rover and weather scripts are untouched. " +
            "Save the scene, inspect daylight and nighttime, and use Restore Original Mars Terrain and Sky to revert.", "OK");
    }

    [MenuItem("Tools/Far Away Home/World/Restore Original Mars Terrain and Sky")]
    static void Restore()
    {
        GameObject root = GameObject.Find(Root);
        MarsRealismRestore state = root != null ? root.GetComponent<MarsRealismRestore>() : null;
        if (state == null || !state.Captured)
        {
            EditorUtility.DisplayDialog("Mars realism", "No previous terrain/sky material snapshot found.", "OK");
            return;
        }
        if (state.TerrainRenderer != null)
        {
            Undo.RecordObject(state.TerrainRenderer, "Restore Mars terrain");
            state.TerrainRenderer.sharedMaterial = state.PreviousTerrain;
        }
        if (state.FloorRenderer != null)
        {
            Undo.RecordObject(state.FloorRenderer, "Restore Mars floor");
            state.FloorRenderer.sharedMaterial = state.PreviousFloor;
        }
        RenderSettings.skybox = state.PreviousSky;
        DynamicGI.UpdateEnvironment();
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorUtility.DisplayDialog("Mars realism",
            "Original terrain, floor and sky materials restored. Save the scene.", "OK");
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/FarAwayHomeGenerated"))
            AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/FarAwayHomeGenerated", "MarsRealism");
    }

    static void CreateTexture()
    {
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath) != null) return;
        const int size = 512;
        Texture2D tex = new Texture2D(size,size,TextureFormat.RGB24,true,false);
        Color dark = new Color(.25f,.17f,.13f);
        Color rust = new Color(.49f,.29f,.20f);
        Color sand = new Color(.63f,.44f,.31f);
        for (int y=0;y<size;y++)
            for (int x=0;x<size;x++)
            {
                float large = Mathf.PerlinNoise(x*.015f+31f,y*.015f+79f);
                float mid = Mathf.PerlinNoise(x*.067f+113f,y*.067f+17f);
                float grain = Mathf.PerlinNoise(x*.31f+13f,y*.31f+53f);
                Color c = Color.Lerp(dark,rust,Mathf.SmoothStep(.1f,.9f,large));
                c = Color.Lerp(c,sand,Mathf.Clamp01((mid-.42f)*.8f));
                c *= Mathf.Lerp(.86f,1.08f,grain);
                tex.SetPixel(x,y,c);
            }
        tex.Apply(true);
        File.WriteAllBytes(AlbedoPath,tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(AlbedoPath,ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(AlbedoPath) as TextureImporter;
        if (importer != null)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }
    }

    static Material GetMaterial(string path, Color tint, float smoothnessInverse)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) throw new System.InvalidOperationException("No supported Lit shader found");
            material = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(material,path);
        }
        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap",albedo);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex",albedo);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",tint);
        else material.color = tint;
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic",0f);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness",1f-smoothnessInverse);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness",1f-smoothnessInverse);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface",0f);
        EditorUtility.SetDirty(material);
        return material;
    }
}

/// <summary>Serialized scene backup, retained when the editor menu is run again.</summary>
public sealed class MarsRealismRestore : MonoBehaviour
{
    public bool Captured;
    public MeshRenderer TerrainRenderer;
    public Material PreviousTerrain;
    public MeshRenderer FloorRenderer;
    public Material PreviousFloor;
    public Material PreviousSky;
}
#endif
