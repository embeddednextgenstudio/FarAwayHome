#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Independent, reversible sci-fi facade upgrade. Only creates decorative, non-colliding
/// child meshes in its own scene root; does not modify source buildings.
/// </summary>
public sealed class FAHSciFiArchitectureV2Window : EditorWindow
{
    const string RootName = "FAH_SciFi_ArchitectureV2";
    const string MaterialsFolder = "Assets/FAHArchitectureV2Materials";
    readonly List<Transform> buildings = new List<Transform>();
    int columns = 8;
    int floors = 10;
    float facadeOffset = .16f;
    bool fourSides = true;
    bool balconies = true;
    bool mechanicalDetails = true;
    bool neon = true;
    int maxBuildings = 12;

    [MenuItem("Tools/Far Away Home/World/Visuals/Sci-Fi Architecture V2")]
    static void Open() => GetWindow<FAHSciFiArchitectureV2Window>("Architecture V2");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Select individual building roots in the Hierarchy, then click Add Selected Buildings. " +
            "Generates layered facades with recessed-looking window wells, illuminated glass, " +
            "metal ribs, optional balcony ledges and service panels. No colliders or source edits. " +
            "This is decorative geometry; original wall surfaces remain in place.",MessageType.Info);
        maxBuildings = EditorGUILayout.IntSlider("Maximum buildings",maxBuildings,1,24);
        columns = EditorGUILayout.IntSlider("Window columns",columns,3,14);
        floors = EditorGUILayout.IntSlider("Window floors",floors,3,20);
        facadeOffset = EditorGUILayout.Slider("Facade clearance",facadeOffset,.05f,.8f);
        fourSides = EditorGUILayout.Toggle("Detail all four sides",fourSides);
        balconies = EditorGUILayout.Toggle("Balcony and canopy ledges",balconies);
        mechanicalDetails = EditorGUILayout.Toggle("Vent and service panels",mechanicalDetails);
        neon = EditorGUILayout.Toggle("Vertical neon accents",neon);
        if(GUILayout.Button("Add Selected Buildings")) AddSelection();
        EditorGUILayout.LabelField("Selected buildings: " + buildings.Count);
        for(int i=buildings.Count-1;i>=0;i--)
        {
            EditorGUILayout.BeginHorizontal();
            buildings[i] = (Transform)EditorGUILayout.ObjectField(buildings[i],typeof(Transform),true);
            if(GUILayout.Button("X",GUILayout.Width(25))) buildings.RemoveAt(i);
            EditorGUILayout.EndHorizontal();
        }
        if(GUILayout.Button("Clear Selection")) buildings.Clear();
        EditorGUILayout.Space();
        if(GUILayout.Button("Add / Update Selected Architecture V2")) Build();
        if(GUILayout.Button("Remove Architecture V2")) Remove();
    }

    void AddSelection()
    {
        foreach(var t in Selection.transforms)
        {
            if(!t || buildings.Contains(t) || buildings.Count >= maxBuildings) continue;
            if(t.gameObject.scene == SceneManager.GetActiveScene()) buildings.Add(t);
        }
    }

    static Transform FindRoot()
    {
        foreach(var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if(go.name == RootName) return go.transform;
        return null;
    }

    static Material MaterialAsset(string name,Color color,bool emissive,float metallic,float smoothness)
    {
        if(!AssetDatabase.IsValidFolder(MaterialsFolder))
            AssetDatabase.CreateFolder("Assets","FAHArchitectureV2Materials");
        string path=MaterialsFolder+"/"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat) return mat;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) shader=Shader.Find("Standard");
        if(!shader) return null;
        mat=new Material(shader) { name=name };
        if(mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",color);
        if(mat.HasProperty("_Color")) mat.SetColor("_Color",color);
        if(mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic",metallic);
        if(mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness",smoothness);
        if(emissive && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor",color*1.8f);
        }
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    static GameObject Box(Transform parent,string name,Vector3 position,
        Quaternion rotation,Vector3 size,Material mat)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go,"Add Architecture V2 detail");
        go.name=name;
        go.transform.SetParent(parent,true);
        go.transform.SetPositionAndRotation(position,rotation);
        go.transform.localScale=size;
        var collider=go.GetComponent<Collider>();
        if(collider) Undo.DestroyObjectImmediate(collider);
        var renderer=go.GetComponent<Renderer>();
        if(renderer && mat) renderer.sharedMaterial=mat;
        return go;
    }

    static bool BoundsFor(Transform building,out Bounds bounds)
    {
        bounds=new Bounds(building.position,Vector3.zero);
        bool found=false;
        foreach(var renderer in building.GetComponentsInChildren<Renderer>(true))
        {
            if(!renderer || renderer is ParticleSystemRenderer || !renderer.gameObject.activeInHierarchy) continue;
            if(!found) { bounds=renderer.bounds; found=true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        return found;
    }

    void FacadeSide(Transform group,Bounds b,int side,Material metal,Material dark,
        Material glassBlue,Material glassWarm,Material glassSoft,Material cyan,Material amber)
    {
        // A world-axis-aligned facade plane, intentionally independent of the source mesh.
        // side 0 = front -Z, 1 = back +Z, 2 = left -X, 3 = right +X.
        bool xAxis = side < 2;
        float span = xAxis ? b.size.x : b.size.z;
        float depth = xAxis ? b.extents.z : b.extents.x;
        float sign = (side==0 || side==2) ? -1f : 1f;
        Vector3 normal = xAxis ? Vector3.forward*sign : Vector3.right*sign;
        Vector3 tangent = xAxis ? Vector3.right : Vector3.forward;
        Quaternion rotation = Quaternion.LookRotation(normal,Vector3.up);
        Vector3 origin = b.center + normal*(depth+facadeOffset);
        float height=b.size.y;
        float dx=span/(columns+1f);
        float dy=height/(floors+1f);
        float width=Mathf.Min(dx*.72f,3f);
        float winHeight=Mathf.Min(dy*.6f,2.4f);
        float wellDepth=.22f;
        var sideRoot=new GameObject(new[]{"South Facade","North Facade","West Facade","East Facade"}[side]);
        Undo.RegisterCreatedObjectUndo(sideRoot,"Add facade side");
        sideRoot.transform.SetParent(group,false);
        // Structural corner strips and floor bands create real relief/shadowing.
        for(int col=0;col<=columns+1;col++)
        {
            float offset=-span*.5f+col*dx;
            Vector3 p=origin+tangent*offset;
            Box(sideRoot.transform,"Vertical Structural Rib",p+normal*.16f,rotation,
                new Vector3(.13f,height,.28f),metal);
        }
        for(int row=0;row<=floors+1;row++)
        {
            float y=b.min.y+row*dy;
            Box(sideRoot.transform,"Reinforced Floor Band",
                new Vector3(origin.x,y,origin.z)+normal*.17f,rotation,
                new Vector3(span,.13f,.34f),metal);
        }
        for(int row=1;row<=floors;row++)
        {
            float y=b.min.y+row*dy;
            for(int col=1;col<=columns;col++)
            {
                float x=-span*.5f+col*dx;
                Vector3 p=new Vector3(origin.x,y,origin.z)+tangent*x;
                // Deep dark window well, framed with four independent strips.
                Box(sideRoot.transform,"Dark Recess",p+normal*.05f,rotation,
                    new Vector3(width+.17f,winHeight+.17f,.13f),dark);
                int seed=(col*37+row*19+side*11)%17;
                Material glass=seed<4 ? dark : seed<8 ? glassWarm : seed<12 ? glassSoft : glassBlue;
                Box(sideRoot.transform,"Window Glass - Set Back",p+normal*.13f,rotation,
                    new Vector3(width-.12f,winHeight-.12f,.025f),glass);
                Box(sideRoot.transform,"Window Top Lintel",p+Vector3.up*(winHeight*.5f)+normal*.26f,
                    rotation,new Vector3(width+.3f,.11f,.2f),metal);
                Box(sideRoot.transform,"Window Bottom Sill",p-Vector3.up*(winHeight*.5f)+normal*.27f,
                    rotation,new Vector3(width+.3f,.11f,.23f),metal);
                Box(sideRoot.transform,"Left Window Jamb",p-tangent*(width*.5f)+normal*.26f,
                    rotation,new Vector3(.1f,winHeight,.2f),metal);
                Box(sideRoot.transform,"Right Window Jamb",p+tangent*(width*.5f)+normal*.26f,
                    rotation,new Vector3(.1f,winHeight,.2f),metal);
                if(balconies && row%3==0 && col%3==1)
                {
                    Box(sideRoot.transform,"Maintenance Balcony Ledge",
                        p-Vector3.up*(winHeight*.5f+.15f)+normal*.6f,rotation,
                        new Vector3(width+.7f,.14f,1.1f),metal);
                    Box(sideRoot.transform,"Balcony Safety Edge",
                        p-Vector3.up*(winHeight*.5f-.3f)+normal*1.09f,rotation,
                        new Vector3(width+.7f,.7f,.08f),dark);
                }
                if(mechanicalDetails && seed==0)
                {
                    Box(sideRoot.transform,"Ventilation Unit",
                        p+normal*.4f,rotation,new Vector3(width*.68f,winHeight*.35f,.18f),metal);
                    for(int v=0;v<3;v++)
                        Box(sideRoot.transform,"Vent Slat",
                            p+Vector3.up*((v-1)*winHeight*.08f)+normal*.51f,rotation,
                            new Vector3(width*.6f,.035f,.04f),dark);
                }
            }
        }
        if(neon)
        {
            for(int edge=-1;edge<=1;edge+=2)
            {
                Vector3 p=origin+tangent*(span*.5f*edge)+normal*.32f;
                Box(sideRoot.transform,"Continuous Cyan Architectural Light",
                    p,rotation,new Vector3(.11f,height,.1f),cyan);
            }
            for(int row=2;row<=floors;row+=4)
            {
                float y=b.min.y+row*dy;
                Box(sideRoot.transform,"Amber Level Accent",
                    new Vector3(origin.x,y,origin.z)+normal*.37f,rotation,
                    new Vector3(span*.92f,.075f,.08f),amber);
            }
        }
    }

    static string StableBuildingKey(Transform building)
    {
        // GlobalObjectId is stable across editor sessions for saved scene objects.
        string id = GlobalObjectId.GetGlobalObjectIdSlow(building).ToString();
        unchecked
        {
            uint hash=2166136261;
            foreach(char ch in id) hash=(hash ^ ch)*16777619;
            return hash.ToString("X8");
        }
    }

    void Remove()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var root=FindRoot();
        if(!root) return;
        if(!EditorUtility.DisplayDialog("Remove Architecture V2?",
            "Only the generated FAH_SciFi_ArchitectureV2 scene group will be removed. " +
            "Existing buildings and V1 visual effects stay intact.","Remove","Cancel")) return;
        var scene=root.gameObject.scene;
        Undo.DestroyObjectImmediate(root.gameObject);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    public static void ApplyBatch(IList<Transform> targets, int columnsPerFacade = 6, int rowsPerFacade = 10)
    {
        var instance = CreateInstance<FAHSciFiArchitectureV2Window>();
        try
        {
            instance.columns = Mathf.Clamp(columnsPerFacade,3,14);
            instance.floors = Mathf.Clamp(rowsPerFacade,3,20);
            foreach(var target in targets)
                if(target && !instance.buildings.Contains(target)) instance.buildings.Add(target);
            instance.Build(false);
        }
        finally { DestroyImmediate(instance); }
    }

    void Build(bool confirm = true)
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var valid=new List<Transform>();
        foreach(var t in buildings)
            if(t && t.gameObject.scene==SceneManager.GetActiveScene() &&
                t.name!=RootName &&
                (FindRoot()==null || !t.IsChildOf(FindRoot()))) valid.Add(t);
        if(valid.Count==0)
        {
            EditorUtility.DisplayDialog("Select buildings",
                "Select individual buildings in the Hierarchy and click Add Selected Buildings first.","OK");
            return;
        }
        if(confirm && !EditorUtility.DisplayDialog("Generate Architecture V2?",
            "Creates decorative facade geometry for "+valid.Count+" building(s). " +
            "Only the selected buildings will be added or refreshed. Other upgraded buildings are preserved. " +
            "Check alignment and performance before saving.","Build","Cancel")) return;
        var existing=FindRoot();
        var root=existing ? existing.gameObject : new GameObject(RootName);
        if(!existing) Undo.RegisterCreatedObjectUndo(root,"Create Architecture V2");
        var metal=MaterialAsset("V2_Brushed_Titanium",new Color(.18f,.26f,.34f),false,.75f,.46f);
        var dark=MaterialAsset("V2_Recess_Shadow",new Color(.013f,.024f,.042f),false,.3f,.25f);
        var blue=MaterialAsset("V2_Cool_Apartment_Glass",new Color(.13f,.45f,.68f),true,.12f,.6f);
        var warm=MaterialAsset("V2_Warm_Interior_Glass",new Color(1f,.56f,.23f),true,.08f,.4f);
        var soft=MaterialAsset("V2_White_Interior_Glass",new Color(.68f,.78f,.86f),true,.1f,.55f);
        var cyan=MaterialAsset("V2_Cyan_Edge_Light",new Color(.02f,.75f,.95f),true,.2f,.55f);
        var amber=MaterialAsset("V2_Amber_Edge_Light",new Color(.95f,.42f,.1f),true,.2f,.55f);
        int made=0;
        foreach(var building in valid)
        {
            if(!BoundsFor(building,out var b) || b.size.x<3f || b.size.y<4f ||
                b.size.z<3f || b.size.x>130f || b.size.z>130f || b.size.y>180f)
            {
                Debug.LogWarning("[FAH Architecture V2] Skipping invalid/oversized building: "+building.name,building);
                continue;
            }
            string key = StableBuildingKey(building);
            string groupName = "V2 Facade - "+building.name+" ["+key+"]";
            Transform prior = root.transform.Find(groupName);
            if(!prior) prior = root.transform.Find("V2 Facade - "+building.name);
            if(prior) Undo.DestroyObjectImmediate(prior.gameObject);
            var group=new GameObject(groupName);
            Undo.RegisterCreatedObjectUndo(group,"Create V2 facade");
            group.transform.SetParent(root.transform,false);
            for(int side=0;side<(fourSides?4:1);side++)
                FacadeSide(group.transform,b,side,metal,dark,blue,warm,soft,cyan,amber);
            made++;
        }
        if(confirm) Selection.activeGameObject=root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[FAH Architecture V2] Added/updated "+made+" facade sets; other V2 facades preserved. " +
            "Disable the older V1 facade overlay children to avoid duplicate windows; " +
            "check alignment, appearance and frame rate before saving.",root);
    }
}
#endif
