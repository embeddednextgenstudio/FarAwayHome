#if UNITY_EDITOR
using System.IO;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Non-destructive Mars atmosphere and soft cloud installer.</summary>
public static class FarAwayHomeMarsAtmosphereInstaller
{
    const string RootName = "FAH Mars Atmosphere and Clouds";
    const string TerrainName = "FAH Mars Planetary Surroundings";
    const string Folder = "Assets/FarAwayHomeGenerated";
    const string TexturePath = Folder + "/MarsSoftCloudAlpha.png";
    const string MaterialPath = Folder + "/MarsSoftCloud.mat";

    [MenuItem("Tools/Far Away Home/World/Add Mars Atmosphere and Clouds")]
    static void Install()
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing != null)
        {
            Selection.activeGameObject = existing;
            EditorUtility.DisplayDialog("Mars atmosphere",
                "Atmosphere already exists. Select the root to adjust fog, clouds and wind. No duplicates created.", "OK");
            return;
        }
        GameObject terrain = GameObject.Find(TerrainName);
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("Mars atmosphere",
                "Build the Mars Surrounding Terrain first, then run this tool.", "OK");
            return;
        }
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","FarAwayHomeGenerated");
        Material cloudMaterial = GetCloudMaterial();
        if (cloudMaterial == null)
        {
            EditorUtility.DisplayDialog("Mars atmosphere",
                "Cloud shader could not be loaded. Wait for Unity to import Assets/Shaders/MarsSoftCloud.shader and try again.", "OK");
            return;
        }
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root,"Add Mars atmosphere");
        root.transform.position = terrain.transform.position;
        MarsAtmosphereController controller = root.AddComponent<MarsAtmosphereController>();
        Transform clouds = new GameObject("Drifting high clouds").transform;
        clouds.SetParent(root.transform,false);
        controller.CloudsRoot = clouds;

        System.Random rng = new System.Random(53109);
        // A handful of thin cloud cards, high above the level and away from geometry.
        // Each card has a diffuse alpha texture, not a solid white rectangle.
        for (int i=0;i<18;i++)
        {
            GameObject card = GameObject.CreatePrimitive(PrimitiveType.Quad);
            card.name = "Thin Martian cloud " + (i+1);
            card.transform.SetParent(clouds,false);
            card.transform.localPosition = new Vector3(
                Range(rng,-500f,500f), Range(rng,125f,230f), Range(rng,-500f,500f));
            // Quad's front faces down toward the ground; shader also renders both sides.
            card.transform.localRotation = Quaternion.Euler(90f,Range(rng,0f,360f),0f);
            card.transform.localScale = new Vector3(Range(rng,120f,290f),Range(rng,38f,85f),1f);
            card.GetComponent<MeshRenderer>().sharedMaterial = cloudMaterial;
            Object.DestroyImmediate(card.GetComponent<Collider>());
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Mars atmosphere",
            "Added 18 wispy high clouds and an optional runtime distance haze. " +
            "The existing starfield, terrain and scene lighting were preserved. " +
            "Adjust Fog Density, Fog Color and Wind Speed on the atmosphere component; save the scene.", "OK");
    }

    static float Range(System.Random rng,float a,float b)
    { return a+(float)rng.NextDouble()*(b-a); }

    static Material GetCloudMaterial()
    {
        Shader shader = Shader.Find("FarAwayHome/MarsSoftCloud");
        if (shader == null) return null;
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null) return material;
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (texture == null)
        {
            const int size=128;
            Texture2D generated = new Texture2D(size,size,TextureFormat.RGBA32,false);
            generated.wrapMode=TextureWrapMode.Clamp;
            Color[] pixels = new Color[size*size];
            for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                {
                    float u=x/(float)(size-1), v=y/(float)(size-1);
                    float dx=(u-.5f)*2f, dy=(v-.5f)*2f;
                    float edge=Mathf.Clamp01(1f-dx*dx-dy*dy);
                    edge=edge*edge;
                    float noise=Mathf.PerlinNoise(u*5.5f+11.2f,v*5.5f+7.4f);
                    float detail=Mathf.PerlinNoise(u*16.3f+3.1f,v*16.3f+13.7f);
                    float alpha=edge*Mathf.Clamp01((noise*.75f+detail*.25f-.23f)*1.6f);
                    pixels[y*size+x]=new Color(1f,1f,1f,alpha);
                }
            generated.SetPixels(pixels);
            generated.Apply();
            File.WriteAllBytes(TexturePath,generated.EncodeToPNG());
            Object.DestroyImmediate(generated);
            AssetDatabase.ImportAsset(TexturePath);
            texture=AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        }
        material = new Material(shader) { name="FAH Mars Soft Clouds" };
        material.SetTexture("_MainTex",texture);
        material.SetColor("_Tint",new Color(.83f,.73f,.69f,.34f));
        AssetDatabase.CreateAsset(material,MaterialPath);
        return material;
    }
}
#endif
