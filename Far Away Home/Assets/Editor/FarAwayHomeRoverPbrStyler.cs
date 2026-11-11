#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Import CGAxis FREE texture files yourself into Assets/CGAxisFree/Rover.
// This tool never downloads, redistributes, or assumes ownership of CGAxis files.
public static class FarAwayHomeRoverPbrStyler
{
    const string Source = "Assets/CGAxisFree/Rover";
    const string Output = "Assets/FarAwayHomeGenerated/RoverPBR";
    const string Root = "FAH Mars Exploration Rover";

    [MenuItem("Tools/Far Away Home/World/Style Rover With CGAxis Free PBR")]
    static void Apply()
    {
        GameObject rover = GameObject.Find(Root);
        if (rover == null)
        {
            EditorUtility.DisplayDialog("Rover PBR","No rover in the scene. Add the rover first.","OK");
            return;
        }
        EnsureFolder("Assets/FarAwayHomeGenerated");
        EnsureFolder(Output);
        Material armor = Build("FAH Rover - Armor",new Color(.83f,.86f,.83f),.64f,.52f,
            "modern-blocky","white space ship wall","metal armor plates","white spaceship wall");
        Material mechanical = Build("FAH Rover - Mechanics",new Color(.19f,.23f,.25f),.73f,.44f,
            "scratched metal","stained patterned metal");
        Material rubber = Build("FAH Rover - Tires",new Color(.105f,.11f,.12f),0f,.88f,
            "black patterned plastic","quilted black leather");
        Material interior = Build("FAH Rover - Interior",new Color(.16f,.19f,.22f),.08f,.78f,
            "quilted black fabric","space station foil");
        Material foil = Build("FAH Rover - Solar Foil",new Color(.16f,.24f,.32f),.35f,.3f,
            "space station foil","white space ship wall");
        Texture2D armorTexture=FindMap(new[]{"modern-blocky"},"albedo","color");
        int changed = 0;
        foreach (MeshRenderer renderer in rover.GetComponentsInChildren<MeshRenderer>(true))
        {
            string n=renderer.gameObject.name.ToLowerInvariant();
            if (n.Contains("window") || n.Contains("windshield") || n.Contains("glass") ||
                n.Contains("instrument") || n.Contains("headlight") || n.Contains("light lens") ||
                n.Contains("cyan") || n.Contains("display"))
                continue; // Preserve transparent glazing and glowing UI.
            Material target;
            if (n.StartsWith("wheel ")) target=rubber;
            else if (n.Contains("seat") || n.Contains("dashboard") || n.Contains("console") ||
                     n.Contains("steering")) target=interior;
            else if (n.Contains("solar") || n.Contains("power rib")) target=foil;
            else if (n.Contains("suspension") || n.Contains("cargo") ||
                     n.Contains("arm") || n.Contains("chassis")) target=mechanical;
            else target=armor;
            Undo.RecordObject(renderer,"Style Mars Rover");
            renderer.sharedMaterial=target;
            if (target == armor && armorTexture != null)
            {
                float repeat=Mathf.Clamp(Mathf.Max(renderer.bounds.size.x,renderer.bounds.size.z)/1.1f,1f,6f);
                MaterialPropertyBlock block=new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetVector("_BaseMap_ST",new Vector4(repeat,repeat,0f,0f));
                renderer.SetPropertyBlock(block);
            }
            EditorUtility.SetDirty(renderer);
            changed++;
        }
        EditorSceneManager.MarkSceneDirty(rover.scene);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Rover PBR",
            "Styled "+changed+" rover parts. Modern-blocky albedo: "+(armorTexture!=null?"FOUND":"NOT FOUND")+". CGAxis maps searched in "+Source+
            " were used when available; missing maps use URP Lit color/roughness fallbacks. "+
            "Windows and emissive displays were preserved. Save your scene.","OK");
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent=Path.GetDirectoryName(path).Replace('\\','/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
    }

    static Material Build(string name,Color tint,float metallic,float roughness,params string[] keywords)
    {
        string path=Output+"/"+name+".mat";
        Material mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat==null)
        {
            Shader shader=Shader.Find("Universal Render Pipeline/Lit");
            if (shader==null) shader=Shader.Find("Standard");
            mat=new Material(shader);
            AssetDatabase.CreateAsset(mat,path);
        }
        mat.SetColor(mat.HasProperty("_BaseColor")?"_BaseColor":"_Color",tint);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic",metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness",1f-roughness);
        Texture2D albedo=FindMap(keywords,"color","albedo","diffuse","basecolor");
        Texture2D normal=FindMap(keywords,"normal","nrm");
        Texture2D ao=FindMap(keywords,"ambientocclusion","occlusion","_ao","-ao");
        Texture2D metallicMap=FindMap(keywords,"metalness","metallic");
        if (albedo!=null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap",albedo);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex",albedo);
            // The albedo carries the original texture color; avoid over-tinting.
            mat.SetColor(mat.HasProperty("_BaseColor")?"_BaseColor":"_Color",Color.white);
        }
        if (normal!=null)
        {
            string assetPath=AssetDatabase.GetAssetPath(normal);
            TextureImporter importer=AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer!=null && importer.textureType!=TextureImporterType.NormalMap)
            {
                importer.textureType=TextureImporterType.NormalMap;
                importer.SaveAndReimport();
                normal=AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            }
            mat.SetTexture("_BumpMap",normal);
            mat.EnableKeyword("_NORMALMAP");
        }
        if (ao!=null && mat.HasProperty("_OcclusionMap"))
        {
            mat.SetTexture("_OcclusionMap",ao);
            mat.EnableKeyword("_OCCLUSIONMAP");
        }
        // Do not place a standalone metalness image in URP's packed
        // MetallicGlossMap: its alpha must contain smoothness, not raw metalness.
        if (metallicMap!=null)
            Debug.Log("Rover PBR: standalone metalness map detected for "+name+
                ". Using scalar metallic; pack smoothness into alpha for full metallic workflow.");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Texture2D FindMap(string[] keywords,params string[] suffixes)
    {
        if (!AssetDatabase.IsValidFolder(Source)) return null;
        string[] guids=AssetDatabase.FindAssets("t:Texture2D",new[]{Source});
        foreach (string keyword in keywords)
        {
            string normalizedKeyword=Normalize(keyword);
            foreach (string guid in guids)
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);
                string file=Normalize(Path.GetFileNameWithoutExtension(path));
                if (!file.Contains(normalizedKeyword)) continue;
                foreach (string suffix in suffixes)
                    if (file.Contains(Normalize(suffix)))
                        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
        }
        return null;
    }

    static string Normalize(string value)
    {
        return value.ToLowerInvariant().Replace(" ","").Replace("_","").Replace("-","");
    }
}
#endif
