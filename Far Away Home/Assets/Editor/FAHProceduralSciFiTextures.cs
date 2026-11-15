#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Generates original seamless-ish sci-fi PBR texture sets locally in Unity.</summary>
public sealed class FAHProceduralSciFiTextures : EditorWindow
{
    enum Style { TitaniumPanels, IndustrialFloor, RoadAsphalt, TowerFacade }
    const string Root = "Assets/FAHProceduralSciFiTextures";
    int resolution = 512;
    int seed = 42;
    bool applyToSelection;
    Style previewStyle;

    [MenuItem("Tools/Far Away Home/World/Visuals/Generate Sci-Fi PBR Textures")]
    static void Open() => GetWindow<FAHProceduralSciFiTextures>("Sci-Fi Textures");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Generate ORIGINAL texture files and URP materials directly inside your project. No external downloads. Four complete sets: base color, normal, metallic/smoothness, and ambient occlusion.",MessageType.Info);
        resolution=EditorGUILayout.IntPopup("Resolution",resolution,new[]{"256","512","1024"},new[]{256,512,1024});
        seed=EditorGUILayout.IntField("Pattern seed",seed);
        if(GUILayout.Button("Generate All 4 PBR Texture Sets")) GenerateAll();
        EditorGUILayout.Space();
        previewStyle=(Style)EditorGUILayout.EnumPopup("Single texture style",previewStyle);
        applyToSelection=EditorGUILayout.Toggle("Apply to selected mesh(es)",applyToSelection);
        if(GUILayout.Button("Generate Selected Texture Set")) Generate((int)previewStyle,applyToSelection);
        EditorGUILayout.HelpBox("Textures are written as PNG files and materials as .mat assets. Re-generating overwrites generated texture files; save custom edits elsewhere. Apply only to selected architecture; Undo supports material assignment. Textures are stylized procedural art, not photogrammetry.",MessageType.None);
    }

    static string[] Names={"TitaniumPanels","IndustrialFloor","RoadAsphalt","TowerFacade"};
    static Color[] Base={
        new Color(.34f,.43f,.51f),new Color(.17f,.23f,.29f),
        new Color(.14f,.16f,.19f),new Color(.19f,.27f,.36f)
    };
    static float Frac(float v)=>v-Mathf.Floor(v);
    static float Hash(int x,int y,int s)
    {
        unchecked
        {
            uint n=(uint)(x*374761393+y*668265263+s*1442695041);
            n=(n^(n>>13))*1274126177u;
            return (n^(n>>16))/4294967295f;
        }
    }
    static float Noise(int x,int y,int s)
    {
        return Hash(x,y,s)*.5f+Hash(x/4,y/4,s+71)*.3f+
            Hash(x/16,y/16,s+191)*.2f;
    }
    static float Clamp01(float v)=>Mathf.Clamp01(v);
    static float Edge(int v,int interval,int width)
    {
        int a=v%interval;
        return a<width || a>=interval-width?1f:0f;
    }

    static void Pixel(int style,int x,int y,int size,int s,out Color color,out float height,
        out float metal,out float smooth,out float ao)
    {
        int cell=size/8;
        int px=x%cell, py=y%cell;
        float noise=Noise(x,y,s);
        float seam=0f,detail=0f,glow=0f;
        metal=.65f;smooth=.5f;ao=.88f;
        if(style==0)
        {
            int row=y/cell;
            int shifted=(x+(row%2)*cell/2)%cell;
            seam=Mathf.Max(Edge(shifted,cell,2),Edge(y,cell,2));
            detail=Edge(shifted,cell,5)*.25f+Edge(y,cell,5)*.22f;
            int screwX=shifted<cell/2?7:cell-7;
            int screwY=py<cell/2?7:cell-7;
            if(Mathf.Abs(shifted-screwX)<2 && Mathf.Abs(py-screwY)<2) detail=-.3f;
            glow=(row%4==0 && py>cell-8 && py<cell-5)? .65f:0f;
            metal=.86f;smooth=.64f;ao=.85f-seam*.55f;
        }
        else if(style==1)
        {
            seam=Mathf.Max(Edge(x,cell,2),Edge(y,cell,2));
            detail=(x%10<2 && y%10<2)?-.24f:0f;
            glow=(x%cell==cell/2 && py>5 && py<cell-5)? .5f:0f;
            metal=.72f;smooth=.43f;ao=.84f-seam*.5f;
        }
        else if(style==2)
        {
            seam=Edge(x,size/2,2)*.5f;
            detail=(x%19==0 && y%23<8)?-.14f:0f;
            // Dashed lane marking, repeated every texture tile.
            glow=(Mathf.Abs(x-size/2)<3 && (y%(size/4))<size/7)? .75f:0f;
            metal=.08f;smooth=.24f;ao=.9f-seam*.2f;
        }
        else
        {
            int col=x/cell,row=y/cell;
            seam=Mathf.Max(Edge(x,cell,3),Edge(y,cell,3));
            bool lit=Hash(col,row,s+202)>.43f;
            bool glassArea=px>7 && px<cell-7 && py>8 && py<cell-8;
            glow=glassArea && lit ? .5f+.4f*Hash(col,row,s+203):0f;
            detail=glassArea?.14f:0f;
            metal=glassArea?.12f:.76f;
            smooth=glassArea?.78f:.55f;
            ao=.83f-seam*.48f;
        }
        height=Clamp01(.48f+(noise-.5f)*.2f+detail-seam*.32f);
        float brightness=Clamp01(.8f+noise*.35f-seam*.7f+detail*.3f);
        color=Base[style]*brightness;
        if(style==2 && glow>0) color=Color.Lerp(color,new Color(.88f,.75f,.35f),glow);
        else if(style==3 && glow>0) color=Color.Lerp(color,new Color(.08f,.64f,1f),glow);
        else if(glow>0) color=Color.Lerp(color,new Color(.03f,.65f,.95f),glow*.5f);
        ao=Clamp01(ao);
    }

    static void SavePNG(string path,Color32[] pixels,int size)
    {
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,false,false);
        tex.SetPixels32(pixels);
        tex.Apply(false);
        File.WriteAllBytes(path,tex.EncodeToPNG());
        DestroyImmediate(tex);
    }

    static void Configure(string path,bool normal,bool srgb)
    {
        var imp=AssetImporter.GetAtPath(path) as TextureImporter;
        if(!imp) return;
        imp.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        imp.sRGBTexture=srgb;
        imp.wrapMode=TextureWrapMode.Repeat;
        imp.filterMode=FilterMode.Trilinear;
        imp.mipmapEnabled=true;
        imp.textureCompression=TextureImporterCompression.Compressed;
        imp.SaveAndReimport();
    }

    void GenerateAll()
    {
        for(int i=0;i<Names.Length;i++) Generate(i,false);
        Debug.Log("[FAH Textures] All four original PBR sets created under "+Root);
    }

    void Generate(int style,bool apply)
    {
        if(!Shader.Find("Universal Render Pipeline/Lit"))
        {
            EditorUtility.DisplayDialog("URP required","Universal Render Pipeline/Lit shader not found. No textures generated.","OK");
            return;
        }
        if(!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets","FAHProceduralSciFiTextures");
        int size=resolution, count=size*size;
        var colors=new Color32[count];
        var heights=new float[count];
        var metallic=new Color32[count];
        var aoPixels=new Color32[count];
        var normals=new Color32[count];
        var metalValues=new float[count];
        var smoothValues=new float[count];
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
        {
            int i=y*size+x;
            Pixel(style,x,y,size,seed,out Color c,out float h,out float m,out float sm,out float occ);
            colors[i]=c;
            heights[i]=h;
            metalValues[i]=m;
            smoothValues[i]=sm;
            byte o=(byte)Mathf.RoundToInt(occ*255);
            aoPixels[i]=new Color32(255,o,255,255); // URP occlusion uses G
        }
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
        {
            int i=y*size+x;
            float dx=heights[y*size+(x+1)%size]-heights[y*size+(x+size-1)%size];
            float dy=heights[((y+1)%size)*size+x]-heights[((y+size-1)%size)*size+x];
            Vector3 n=new Vector3(-dx*3f,-dy*3f,1f).normalized;
            // Standard tangent-space normal RGB; Unity importer handles normal map conversion.
            normals[i]=new Color32((byte)((n.x*.5f+.5f)*255),
                (byte)((n.y*.5f+.5f)*255),(byte)((n.z*.5f+.5f)*255),255);
            metallic[i]=new Color32((byte)(metalValues[i]*255),0,0,
                (byte)(smoothValues[i]*255)); // URP metallic R, smoothness A
        }
        string prefix=Root+"/FAH_"+Names[style];
        string[] paths={prefix+"_BaseColor.png",prefix+"_Normal.png",
            prefix+"_MetallicSmoothness.png",prefix+"_Occlusion.png"};
        SavePNG(paths[0],colors,size);
        SavePNG(paths[1],normals,size);
        SavePNG(paths[2],metallic,size);
        SavePNG(paths[3],aoPixels,size);
        AssetDatabase.Refresh();
        Configure(paths[0],false,true);
        Configure(paths[1],true,false);
        Configure(paths[2],false,false);
        Configure(paths[3],false,false);
        string matPath=prefix+"_PBR.mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if(!mat)
        {
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="FAH_"+Names[style]+"_PBR"};
            AssetDatabase.CreateAsset(mat,matPath);
        }
        Undo.RecordObject(mat,"Update procedural sci-fi material");
        mat.SetColor("_BaseColor",Color.white);
        mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(paths[0]));
        mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(paths[1]));
        mat.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(paths[2]));
        mat.SetTexture("_OcclusionMap",AssetDatabase.LoadAssetAtPath<Texture2D>(paths[3]));
        mat.SetFloat("_Metallic",1f);
        mat.SetFloat("_Smoothness",1f);
        mat.SetFloat("_BumpScale",.7f);
        mat.SetFloat("_OcclusionStrength",1f);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        if(apply && Selection.activeTransform)
        {
            int updated=0;
            foreach(var r in Selection.activeTransform.GetComponentsInChildren<MeshRenderer>(true))
            {
                Undo.RecordObject(r,"Apply procedural sci-fi PBR");
                var slots=r.sharedMaterials;
                for(int j=0;j<slots.Length;j++) slots[j]=mat;
                r.sharedMaterials=slots;
                updated++;
            }
            if(updated>0) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                Selection.activeTransform.gameObject.scene);
        }
        Selection.activeObject=mat;
        Debug.Log("[FAH Textures] Generated "+Names[style]+": 4 PNG maps + URP Lit material at "+matPath);
    }
}
#endif
