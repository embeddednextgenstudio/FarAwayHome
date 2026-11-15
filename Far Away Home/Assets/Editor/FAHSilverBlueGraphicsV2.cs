#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Opt-in silver-blue sci-fi architectural detailing for selected box-shaped wall meshes.</summary>
public sealed class FAHSilverBlueGraphicsV2 : EditorWindow
{
    const string Folder="Assets/FAHSilverBlueGraphicsV2";
    Transform target;
    bool includeChildren=true;
    bool faceTowardSceneCamera=true;
    bool cyanAccents=true;
    bool addPanelDetails=true;
    int maxWalls=100;
    float panelDepth=.035f;

    [MenuItem("Tools/Far Away Home/World/Visuals/Silver-Blue Graphics V2")]
    static void Open()=>GetWindow<FAHSilverBlueGraphicsV2>("Silver-Blue V2");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Adds bright titanium-blue plating, dark seams, recessed-looking vents and cyan light strips to SELECTED box walls. Creates removable visual-only children; existing mesh, colliders, scripts and gameplay are untouched. Test on ONE wall first.",MessageType.Info);
        target=(Transform)EditorGUILayout.ObjectField("Selected wall / building",target,typeof(Transform),true);
        if(GUILayout.Button("Use Selected Scene Object")) target=Selection.activeTransform;
        includeChildren=EditorGUILayout.Toggle("Include child walls",includeChildren);
        faceTowardSceneCamera=EditorGUILayout.Toggle("Face Scene Camera",faceTowardSceneCamera);
        addPanelDetails=EditorGUILayout.Toggle("Armor panel details",addPanelDetails);
        cyanAccents=EditorGUILayout.Toggle("Cyan illuminated trim",cyanAccents);
        maxWalls=EditorGUILayout.IntSlider("Maximum walls",maxWalls,1,300);
        panelDepth=EditorGUILayout.Slider("Detail thickness",panelDepth,.01f,.12f);
        if(GUILayout.Button("Create Silver-Blue Materials")) CreateMaterials();
        if(GUILayout.Button("Apply Sci-Fi Wall Upgrade")) Upgrade();
        if(GUILayout.Button("Remove Generated Details From Target")) Remove();
        EditorGUILayout.HelpBox("Only transforms with a MeshFilter using Unity's built-in Cube mesh are upgraded. Wall geometry is not replaced. Generated objects are visual-only and have no colliders. Material assignments use Undo. Existing neon nightclub visuals are not touched unless explicitly selected.",MessageType.None);
    }

    static Material Make(string name,Color color,float metallic,float smooth,bool emission=false)
    {
        if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","FAHSilverBlueGraphicsV2");
        string path=Folder+"/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m) return m;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) return null;
        m=new Material(shader){name=name};
        m.SetColor("_BaseColor",color);
        m.SetFloat("_Metallic",metallic);
        m.SetFloat("_Smoothness",smooth);
        if(emission)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor",color*2.5f);
        }
        AssetDatabase.CreateAsset(m,path);
        return m;
    }

    static Material[] CreateMaterials()
    {
        if(!Shader.Find("Universal Render Pipeline/Lit"))
        {
            EditorUtility.DisplayDialog("URP required","Universal Render Pipeline/Lit is not available.","OK");
            return null;
        }
        var mats=new[]{
            Make("FAH_V2_SilverTitanium",new Color(.52f,.67f,.79f),.62f,.59f),
            Make("FAH_V2_BlueSteel",new Color(.24f,.38f,.54f),.72f,.56f),
            Make("FAH_V2_RecessedGraphite",new Color(.045f,.085f,.14f),.55f,.35f),
            Make("FAH_V2_CyanEmission",new Color(.04f,.8f,1f),.08f,.55f,true)
        };
        AssetDatabase.SaveAssets();
        return mats;
    }

    static void VisualBox(Transform parent,string name,Vector3 pos,Vector3 size,Material mat)
    {
        if(size.x<.01f||size.y<.01f||size.z<.01f) return;
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(o,"Add sci-fi facade detail");
        o.name=name;
        o.transform.SetParent(parent,false);
        o.transform.localPosition=pos;
        o.transform.localScale=size;
        var c=o.GetComponent<Collider>();
        if(c) Undo.DestroyObjectImmediate(c);
        o.GetComponent<MeshRenderer>().sharedMaterial=mat;
    }

    static bool IsCube(MeshFilter filter)
    {
        if(!filter||!filter.sharedMesh) return false;
        var m=filter.sharedMesh;
        // Built-in Unity cube: 24 vertices, 12 triangles, local bounds ~1.
        return m.vertexCount==24 && m.triangles.Length==36 &&
            Mathf.Abs(m.bounds.size.x-1f)<.02f &&
            Mathf.Abs(m.bounds.size.y-1f)<.02f &&
            Mathf.Abs(m.bounds.size.z-1f)<.02f;
    }

    static void AddFacade(MeshRenderer r,Material[] mats,bool panels,bool cyan,float depth,bool towardCamera)
    {
        var t=r.transform;
        Vector3 s=t.localScale;
        if(Mathf.Max(Mathf.Abs(s.x),Mathf.Abs(s.z))<1.5f||Mathf.Abs(s.y)<1.5f) return;
        // Decorative geometry is created in mesh-local coordinates, so it follows rotation.
        // Apply to the front (-Z) face of the cube, using its original local 1x1 bounds.
        var previous=t.Find("FAH_V2_VisualFacade");
        if(previous) Undo.DestroyObjectImmediate(previous.gameObject);
        var root=new GameObject("FAH_V2_VisualFacade");
        Undo.RegisterCreatedObjectUndo(root,"Add sci-fi facade");
        root.transform.SetParent(t,false);
        bool alongX=Mathf.Abs(s.x)>=Mathf.Abs(s.z);
        Vector3 cameraLocal=Vector3.zero;
        var view=SceneView.lastActiveSceneView;
        if(towardCamera && view && view.camera)
            cameraLocal=t.InverseTransformPoint(view.camera.transform.position);
        bool positive=alongX?cameraLocal.z>0:cameraLocal.x>0;
        root.transform.localPosition=alongX?
            new Vector3(0,0,positive?.5f:-.5f):
            new Vector3(positive?.5f:-.5f,0,0);
        root.transform.localRotation=Quaternion.Euler(0,
            alongX?(positive?180f:0f):(positive?-90f:90f),0);
        // Child transforms inherit the cube's scaling: convert desired world-sized offsets to local units.
        float w=alongX?Mathf.Abs(s.x):Mathf.Abs(s.z),h=Mathf.Abs(s.y),d=alongX?Mathf.Abs(s.z):Mathf.Abs(s.x);
        float unitX=1f/w,unitY=1f/h,unitZ=1f/d;
        float front=-Mathf.Max(.015f,depth)*unitZ;
        int cols=Mathf.Clamp(Mathf.RoundToInt(w/2.5f),1,12);
        int rows=Mathf.Clamp(Mathf.RoundToInt(h/2.1f),1,16);
        if(panels)
        {
            for(int row=0;row<rows;row++)
            for(int col=0;col<cols;col++)
            {
                float x=-.5f+(col+.5f)/cols;
                float y=-.5f+(row+.5f)/rows;
                float cw=1f/cols-.055f*unitX;
                float ch=1f/rows-.065f*unitY;
                if(cw<=0||ch<=0) continue;
                var material=(row+col)%5==0?mats[1]:mats[0];
                VisualBox(root.transform,"Titanium Armor Plate",new Vector3(x,y,front),
                    new Vector3(cw,ch,depth*unitZ),material);
                if((row*7+col*3)%9==0)
                    VisualBox(root.transform,"Recessed Service Vent",
                        new Vector3(x,y,front-depth*unitZ),
                        new Vector3(cw*.36f,ch*.18f,.012f*unitZ),mats[2]);
            }
        }
        if(cyan)
        {
            for(int row=0;row<rows;row++)
            {
                if(row%3!=1) continue;
                float y=-.5f+(row+.08f)/rows;
                VisualBox(root.transform,"Cyan Architectural Light Strip",
                    new Vector3(0,y,front-depth*unitZ),
                    new Vector3(.93f,.055f*unitY,.012f*unitZ),mats[3]);
            }
            VisualBox(root.transform,"Cyan Vertical Edge",
                new Vector3(-.48f,0,front-depth*unitZ),
                new Vector3(.045f*unitX,.93f,.012f*unitZ),mats[3]);
        }
    }

    void Upgrade()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        if(!target||!target.gameObject.scene.IsValid())
        {
            EditorUtility.DisplayDialog("Select a scene object","Choose a wall or building root in your scene.","OK");
            return;
        }
        var mats=CreateMaterials();
        if(mats==null) return;
        var renderers=includeChildren?target.GetComponentsInChildren<MeshRenderer>(true):
            target.GetComponents<MeshRenderer>();
        int done=0;
        foreach(var r in renderers)
        {
            if(done>=maxWalls) break;
            if(!r) continue;
            // Skip our generated children on repeated runs.
            if(r.transform.name=="FAH_V2_VisualFacade"||r.transform.parent &&
                r.transform.parent.name=="FAH_V2_VisualFacade") continue;
            var filter=r.GetComponent<MeshFilter>();
            if(!IsCube(filter)) continue;
            if(Mathf.Max(Mathf.Abs(r.transform.localScale.x),Mathf.Abs(r.transform.localScale.z))<1.5f||Mathf.Abs(r.transform.localScale.y)<1.5f) continue;
            // Existing wall material remains unchanged; all new facade objects are removable.
            AddFacade(r,mats,addPanelDetails,cyanAccents,panelDepth,faceTowardSceneCamera);
            done++;
        }
        if(done>0) EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
        Debug.Log("[FAH V2] Added silver-blue facade details to "+done+" cube walls. Scene not saved.",target);
        EditorUtility.DisplayDialog("Silver-Blue V2",done>0?"Upgraded "+done+" wall(s). Inspect Scene view.":"No compatible cube walls found. Select a wall at least 1.5 units wide and tall.","OK");
    }

    void Remove()
    {
        if(!target||!target.gameObject.scene.IsValid()) return;
        int count=0;
        foreach(var t in target.GetComponentsInChildren<Transform>(true))
        {
            if(t&&t.name=="FAH_V2_VisualFacade")
            {
                Undo.DestroyObjectImmediate(t.gameObject);
                count++;
            }
        }
        if(count>0) EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
        Debug.Log("[FAH V2] Removed "+count+" generated facade groups.",target);
    }
}
#endif
