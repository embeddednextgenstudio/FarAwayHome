#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Opt-in detailed sci-fi facades. Does not change existing walls, doors, or colliders.</summary>
public sealed class FAHGraphicsV3FacadeWindow : EditorWindow
{
    const string AssetsFolder = "Assets/FAHGraphicsV3";
    const string GeneratedName = "FAH_V3_DetailedFacade";
    Transform target;
    bool includeChildren;
    bool faceSceneCamera = true;
    bool protectOpenings = true;
    bool lights = true;
    int maxWalls = 12;
    int textureSize = 512;
    float panelSize = 2.6f;

    [MenuItem("Tools/Far Away Home/World/Visuals/Graphics V3 Detailed Facades")]
    static void Open() { GetWindow<FAHGraphicsV3FacadeWindow>("Graphics V3"); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Reference-inspired silver-blue armor, beveled panel corners, service vents, fasteners, cyan recessed channels, and ORIGINAL generated PBR maps. Test one exterior cube wall first. Existing geometry and gameplay are preserved.", MessageType.Info);
        target = (Transform)EditorGUILayout.ObjectField("Wall / building root",target,typeof(Transform),true);
        if(GUILayout.Button("Use Selected Scene Object")) target=Selection.activeTransform;
        includeChildren=EditorGUILayout.Toggle("Include child cube walls",includeChildren);
        faceSceneCamera=EditorGUILayout.Toggle("Face Scene View Camera",faceSceneCamera);
        protectOpenings=EditorGUILayout.Toggle("Protect named doors / windows",protectOpenings);
        lights=EditorGUILayout.Toggle("Add subtle cyan point lights",lights);
        maxWalls=EditorGUILayout.IntSlider("Maximum walls",maxWalls,1,60);
        panelSize=EditorGUILayout.Slider("Armor plate width (metres)",panelSize,1.6f,4.5f);
        textureSize=EditorGUILayout.IntPopup("PBR texture resolution",textureSize,new[]{"256","512","1024"},new[]{256,512,1024});
        if(GUILayout.Button("1. Generate Original V3 PBR Materials")) MakeMaterials();
        if(GUILayout.Button("2. Build Detailed Facade On Target")) Build();
        if(GUILayout.Button("Remove V3 Facades From Target")) Remove();
        EditorGUILayout.HelpBox("Door/window protection is name-and-bounds based, not a guarantee for unnamed openings. Inspect the result before saving. Generated details have no colliders. Existing V2 facades may visually overlap: remove V2 details first on the test wall.",MessageType.Warning);
    }

    static void EnsureFolder()
    {
        if(!AssetDatabase.IsValidFolder(AssetsFolder))
            AssetDatabase.CreateFolder("Assets","FAHGraphicsV3");
    }
    static float Hash(int x,int y)
    {
        unchecked
        {
            uint n=(uint)(x*374761393+y*668265263+1337);
            n=(n^(n>>13))*1274126177u;
            return (n^(n>>16))/4294967295f;
        }
    }
    static void WritePng(string path,Color32[] pixels,int size)
    {
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
        texture.SetPixels32(pixels);texture.Apply();
        File.WriteAllBytes(path,texture.EncodeToPNG());
        DestroyImmediate(texture);
    }
    static void Import(string path,bool normal,bool srgb)
    {
        var importer=AssetImporter.GetAtPath(path) as TextureImporter;
        if(!importer) return;
        importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        importer.sRGBTexture=srgb;
        importer.wrapMode=TextureWrapMode.Repeat;
        importer.mipmapEnabled=true;
        importer.filterMode=FilterMode.Trilinear;
        importer.SaveAndReimport();
    }
    Material[] MakeMaterials()
    {
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader)
        {
            EditorUtility.DisplayDialog("URP shader missing","Universal Render Pipeline/Lit was not found.","OK");
            return null;
        }
        EnsureFolder();
        int n=textureSize;
        var baseMap=new Color32[n*n];
        var normalMap=new Color32[n*n];
        var metalMap=new Color32[n*n];
        var aoMap=new Color32[n*n];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            int i=y*n+x;
            float grain=Hash(x,y);
            float brushed=Mathf.Sin((float)y/n*170f)*.026f;
            float value=Mathf.Clamp01(.75f+grain*.22f+brushed);
            baseMap[i]=new Color(.57f*value,.75f*value,.89f*value,1);
            float slope=(Hash((x+1)%n,y)-Hash((x+n-1)%n,y))*.035f;
            normalMap[i]=new Color(.5f+slope,.5f+brushed*.2f,1,1);
            metalMap[i]=new Color32(210,0,0,(byte)Mathf.RoundToInt((.58f+grain*.14f)*255));
            aoMap[i]=new Color32(255,240,255,255);
        }
        string[] paths={AssetsFolder+"/V3_Titanium_Base.png",AssetsFolder+"/V3_Titanium_Normal.png",
            AssetsFolder+"/V3_Titanium_MetalSmooth.png",AssetsFolder+"/V3_Titanium_AO.png"};
        WritePng(paths[0],baseMap,n);WritePng(paths[1],normalMap,n);
        WritePng(paths[2],metalMap,n);WritePng(paths[3],aoMap,n);
        AssetDatabase.Refresh();
        for(int i=0;i<paths.Length;i++) Import(paths[i],i==1,i==0);
        var armor=MaterialAsset("V3_BrushedSilverTitanium",shader,new Color(1,1,1),.8f,.65f,false);
        armor.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(paths[0]));
        armor.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(paths[1]));
        armor.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(paths[2]));
        armor.SetTexture("_OcclusionMap",AssetDatabase.LoadAssetAtPath<Texture2D>(paths[3]));
        armor.EnableKeyword("_NORMALMAP");
        armor.EnableKeyword("_METALLICSPECGLOSSMAP");
        armor.SetFloat("_BumpScale",.45f);
        var graphite=MaterialAsset("V3_RecessedGraphite",shader,new Color(.035f,.065f,.11f),.45f,.4f,false);
        var cyan=MaterialAsset("V3_CyanEmissive",shader,new Color(.025f,.8f,1f),.05f,.5f,true);
        var trim=MaterialAsset("V3_BlueSteelTrim",shader,new Color(.15f,.29f,.43f),.65f,.58f,false);
        EditorUtility.SetDirty(armor);
        AssetDatabase.SaveAssets();
        return new[]{armor,graphite,cyan,trim};
    }
    static Material MaterialAsset(string name,Shader shader,Color color,float metallic,float smooth,bool emission)
    {
        string path=AssetsFolder+"/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m)
        {
            m=new Material(shader){name=name};
            AssetDatabase.CreateAsset(m,path);
        }
        m.SetColor("_BaseColor",color);
        m.SetFloat("_Metallic",metallic);
        m.SetFloat("_Smoothness",smooth);
        if(emission)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor",color*3f);
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor",Color.black);
        }
        EditorUtility.SetDirty(m);
        return m;
    }
    static bool IsCubeWall(MeshRenderer renderer)
    {
        var f=renderer.GetComponent<MeshFilter>();
        if(!f||!f.sharedMesh) return false;
        var mesh=f.sharedMesh;
        var b=mesh.bounds.size;
        return mesh.vertexCount==24 && mesh.triangles.Length==36 &&
            Mathf.Abs(b.x-1f)<.02f && Mathf.Abs(b.y-1f)<.02f && Mathf.Abs(b.z-1f)<.02f &&
            Mathf.Abs(renderer.transform.lossyScale.y)>1.5f &&
            Mathf.Max(Mathf.Abs(renderer.transform.lossyScale.x),Mathf.Abs(renderer.transform.lossyScale.z))>2f;
    }
    static bool IsOpeningName(string name)
    {
        string s=name.ToLowerInvariant();
        return s.Contains("door")||s.Contains("window")||s.Contains("entrance")||
            s.Contains("portal")||s.Contains("opening")||s.Contains("glass");
    }
    static List<Bounds> FindOpenings(Transform wall)
    {
        var found=new List<Bounds>();
        var building=wall.parent?wall.parent:wall;
        foreach(var t in building.GetComponentsInChildren<Transform>(true))
        {
            if(t==wall || t.IsChildOf(wall) || !IsOpeningName(t.name)) continue;
            var r=t.GetComponent<Renderer>();
            if(r) { found.Add(r.bounds); continue; }
            var c=t.GetComponent<Collider>();
            if(c) found.Add(c.bounds);
        }
        return found;
    }
    static bool IntersectsOpening(Transform surface,Vector3 center,float width,float height,List<Bounds> openings)
    {
        if(openings==null||openings.Count==0) return false;
        Vector3 world=surface.TransformPoint(center);
        foreach(var b in openings)
        {
            // Project the opening's world AABB conservatively into facade coordinates.
            Vector3 p=surface.InverseTransformPoint(b.center);
            float radius=b.extents.magnitude;
            if(Mathf.Abs(p.z)>radius+1.5f) continue;
            if(Mathf.Abs(p.x-center.x)<width*.5f+radius+.15f &&
               Mathf.Abs(p.y-center.y)<height*.5f+radius+.15f) return true;
        }
        return false;
    }
    static GameObject Cube(Transform parent,string name,Vector3 position,Vector3 size,Material mat)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(obj,"Add V3 facade detail");
        obj.name=name;
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition=position;
        obj.transform.localScale=size;
        var collider=obj.GetComponent<Collider>();
        if(collider) Undo.DestroyObjectImmediate(collider);
        obj.GetComponent<MeshRenderer>().sharedMaterial=mat;
        return obj;
    }
    static void ChamferPlate(Transform parent,Vector3 center,float width,float height,Material mat)
    {
        float cut=Mathf.Min(.22f,width*.13f,height*.18f);
        // An eight-corner planar plate: clipped corners create a mechanical silhouette.
        var vertices=new[]{
            new Vector3(-width/2+cut,-height/2,0),new Vector3(width/2-cut,-height/2,0),
            new Vector3(width/2,-height/2+cut,0),new Vector3(width/2,height/2-cut,0),
            new Vector3(width/2-cut,height/2,0),new Vector3(-width/2+cut,height/2,0),
            new Vector3(-width/2,height/2-cut,0),new Vector3(-width/2,-height/2+cut,0)
        };
        var triangles=new int[18];
        for(int i=0;i<6;i++)
        {
            // Front faces point toward local -Z.
            triangles[i*3]=0;triangles[i*3+1]=i+2;triangles[i*3+2]=i+1;
        }
        var uvs=new Vector2[8];
        for(int i=0;i<8;i++) uvs[i]=new Vector2(vertices[i].x/2f+.5f,vertices[i].y/2f+.5f);
        var mesh=new Mesh{name="V3 Chamfer Plate Mesh",vertices=vertices,triangles=triangles,uv=uvs};
        mesh.RecalculateNormals();mesh.RecalculateBounds();
        var obj=new GameObject("Chamfered Titanium Armor");
        Undo.RegisterCreatedObjectUndo(obj,"Create V3 armor panel");
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition=center;
        var filter=Undo.AddComponent<MeshFilter>(obj);
        filter.sharedMesh=mesh;
        Undo.AddComponent<MeshRenderer>(obj).sharedMaterial=mat;
        // Mesh is owned by the generated scene object; not a shared project asset.
        mesh.hideFlags=HideFlags.DontSaveInEditor;
    }
    static void BuildWall(MeshRenderer renderer,Material[] mats,bool towardCamera,bool keepOpenings,bool addLights,float desiredPanelWidth)
    {
        var wall=renderer.transform;
        var scale=wall.localScale;
        bool alongX=Mathf.Abs(scale.x)>=Mathf.Abs(scale.z);
        float width=Mathf.Abs(alongX?scale.x:scale.z);
        float height=Mathf.Abs(scale.y);
        if(width<2f||height<1.5f) return;
        var existing=wall.Find(GeneratedName);
        if(existing) Undo.DestroyObjectImmediate(existing.gameObject);
        var root=new GameObject(GeneratedName);
        Undo.RegisterCreatedObjectUndo(root,"Create V3 facade");
        root.transform.SetParent(wall,false);
        var view=SceneView.lastActiveSceneView;
        Vector3 cameraLocal=Vector3.zero;
        if(towardCamera && view && view.camera)
            cameraLocal=wall.InverseTransformPoint(view.camera.transform.position);
        bool positive=alongX?cameraLocal.z>0:cameraLocal.x>0;
        root.transform.localPosition=alongX?new Vector3(0,0,positive?.5f:-.5f):
            new Vector3(positive?.5f:-.5f,0,0);
        root.transform.localRotation=Quaternion.Euler(0,alongX?(positive?180f:0f):(positive?-90f:90f),0);
        root.transform.localScale=new Vector3(1f/Mathf.Max(.001f,width),1f/Mathf.Max(.001f,height),
            1f/Mathf.Max(.001f,Mathf.Abs(alongX?scale.z:scale.x)));
        var openings=keepOpenings?FindOpenings(wall):new List<Bounds>();
        int columns=Mathf.Clamp(Mathf.CeilToInt(width/desiredPanelWidth),1,24);
        int rows=Mathf.Clamp(Mathf.CeilToInt(height/2.15f),1,18);
        float cellW=width/columns,cellH=height/rows;
        int count=0;
        for(int y=0;y<rows;y++)
        for(int x=0;x<columns;x++)
        {
            float px=-width*.5f+(x+.5f)*cellW;
            float py=-height*.5f+(y+.5f)*cellH;
            Vector3 center=new Vector3(px,py,-.055f);
            if(IntersectsOpening(root.transform,center,cellW,cellH,openings)) continue;
            float w=cellW-.10f,h=cellH-.12f;
            Cube(root.transform,"Graphite Panel Recess",new Vector3(px,py,-.018f),
                new Vector3(cellW-.025f,cellH-.025f,.025f),mats[1]);
            ChamferPlate(root.transform,center,w,h,mats[0]);
            if((x*7+y*3)%5==0)
            {
                Cube(root.transform,"Mechanical Service Vent",new Vector3(px,py,-.075f),
                    new Vector3(w*.48f,h*.25f,.012f),mats[1]);
                for(int i=0;i<4;i++)
                    Cube(root.transform,"Vent Slat",new Vector3(px,py-h*.09f+i*h*.06f,-.086f),
                        new Vector3(w*.42f,.018f,.01f),mats[3]);
            }
            if((x+2*y)%4==0)
                Cube(root.transform,"Cyan Embedded Channel",
                    new Vector3(px,py+h*.34f,-.081f),new Vector3(w*.72f,.045f,.014f),mats[2]);
            if((x+y)%3==0)
            {
                Cube(root.transform,"Titanium Service Spine",
                    new Vector3(px+w*.3f,py,-.086f),new Vector3(.06f,h*.52f,.018f),mats[3]);
            }
            for(int i=0;i<2;i++)
                Cube(root.transform,"Fastener",new Vector3(px+(i==0?-w*.43f:w*.43f),
                    py-h*.40f,-.083f),new Vector3(.035f,.035f,.012f),mats[1]);
            count++;
        }
        if(addLights && count>0)
        {
            int total=Mathf.Min(3,Mathf.Max(1,columns/4));
            for(int i=0;i<total;i++)
            {
                var obj=new GameObject("Cyan Facade Glow");
                Undo.RegisterCreatedObjectUndo(obj,"Create facade glow");
                obj.transform.SetParent(root.transform,false);
                obj.transform.localPosition=new Vector3(-width*.35f+i*width*.7f/Mathf.Max(1,total-1),
                    height*.18f,-.18f);
                var light=Undo.AddComponent<Light>(obj);
                light.type=LightType.Point;
                light.color=new Color(.1f,.75f,1f);
                light.range=3.5f;light.intensity=.65f;light.shadows=LightShadows.None;
            }
        }
        Debug.Log("[FAH V3] "+wall.name+": "+count+" detailed plates generated; "+openings.Count+" possible opening bounds inspected.",wall);
    }
    void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        if(!target||!target.gameObject.scene.IsValid())
        {
            EditorUtility.DisplayDialog("Select a wall","Choose a wall in the scene hierarchy first.","OK");
            return;
        }
        var mats=MakeMaterials();
        if(mats==null) return;
        var renderers=includeChildren?target.GetComponentsInChildren<MeshRenderer>(true):
            target.GetComponents<MeshRenderer>();
        int count=0;
        foreach(var renderer in renderers)
        {
            if(count>=maxWalls) break;
            if(!renderer||!IsCubeWall(renderer)) continue;
            if(renderer.transform.name.Contains("FAH_V3")) continue;
            // Never decorate a door or window mesh itself.
            if(IsOpeningName(renderer.name)) continue;
            BuildWall(renderer,mats,faceSceneCamera,protectOpenings,lights,panelSize);
            count++;
        }
        if(count>0) EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
        EditorUtility.DisplayDialog("Graphics V3",count>0?
            "Created detailed facades on "+count+" wall(s). Inspect doors and windows before saving.":
            "No compatible cube walls found. Select a Cube wall at least 2 metres wide and 1.5 metres tall.","OK");
    }
    void Remove()
    {
        if(!target||!target.gameObject.scene.IsValid()) return;
        var all=target.GetComponentsInChildren<Transform>(true);
        int removed=0;
        foreach(var t in all)
        {
            if(t&&t.name==GeneratedName)
            {
                Undo.DestroyObjectImmediate(t.gameObject);
                removed++;
            }
        }
        if(removed>0) EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
        Debug.Log("[FAH V3] Removed "+removed+" generated facade groups.",target);
    }
}
#endif
