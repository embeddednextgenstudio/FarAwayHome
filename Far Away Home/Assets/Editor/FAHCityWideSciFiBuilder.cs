#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Scene-aware editor workflow: detect plausible building roots, decorate them incrementally,
/// and place optional skyscrapers only on verified ground with a free collision footprint.
/// </summary>
public sealed class FAHCityWideSciFiBuilder : EditorWindow
{
    const string TowersRootName = "FAH_Procedural_Skyscraper_District";
    const string MaterialFolder = "Assets/FAHArchitectureV2Materials";
    static readonly string[] BuildingWords =
    {
        "building", "habitat", "apartment", "skyscraper", "tower",
        "residential", "residence", "office", "hotel", "commercial",
        "dorm", "housing", "block", "arcology"
    };
    static readonly string[] ExcludedWords =
    {
        "road", "bridge", "ramp", "vehicle", "phoenix", "npc", "asuna",
        "player", "camera", "terrain", "light", "window", "facade",
        "visualupgrade", "architecturev2", "skyscraper_district",
        "laser", "beam", "particle", "waypoint", "floor", "roof"
    };
    readonly List<Transform> found = new List<Transform>();
    readonly List<Placement> preview = new List<Placement>();
    Transform centerAnchor;
    int maxExisting = 20;
    int towerCount = 5;
    int facadeColumns = 5;
    int facadeFloors = 8;
    float districtRadius = 115f;
    float clearance = 8f;
    bool decorateExisting = true;
    bool addSkyscrapers = true;
    bool neonStreetSigns = true;

    struct Placement
    {
        public Vector3 center;
        public Vector3 dimensions;
        public int index;
    }

    [MenuItem("Tools/Far Away Home/World/Visuals/City-Wide Sci-Fi Builder")]
    static void Open() => GetWindow<FAHCityWideSciFiBuilder>("City-Wide Sci-Fi");

    void OnEnable() { SceneView.duringSceneGui += DrawPreview; }
    void OnDisable() { SceneView.duringSceneGui -= DrawPreview; }

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Scan the active scene for individual building roots, then add V2 facades to all " +
            "eligible buildings without removing previously upgraded ones. Optional skyscrapers " +
            "are proposed on verified ground with a clear collision footprint. Preview first. " +
            "Nothing changes until you click Apply.",MessageType.Info);
        centerAnchor=(Transform)EditorGUILayout.ObjectField("District center (optional)",
            centerAnchor,typeof(Transform),true);
        decorateExisting=EditorGUILayout.Toggle("Upgrade existing buildings",decorateExisting);
        maxExisting=EditorGUILayout.IntSlider("Max buildings per pass",maxExisting,1,48);
        facadeColumns=EditorGUILayout.IntSlider("Facade columns",facadeColumns,3,10);
        facadeFloors=EditorGUILayout.IntSlider("Facade floors",facadeFloors,3,16);
        addSkyscrapers=EditorGUILayout.Toggle("Generate new skyscrapers",addSkyscrapers);
        neonStreetSigns=EditorGUILayout.Toggle("Neon storefront signs",neonStreetSigns);
        towerCount=EditorGUILayout.IntSlider("New skyscrapers",towerCount,0,12);
        districtRadius=EditorGUILayout.Slider("District radius",districtRadius,60f,280f);
        clearance=EditorGUILayout.Slider("Clearance from obstacles",clearance,3f,18f);
        if(GUILayout.Button("Scan Buildings and Preview Skyscrapers")) ScanAndPreview();
        EditorGUILayout.LabelField("Eligible buildings found: "+found.Count);
        EditorGUILayout.LabelField("Clear skyscraper sites: "+preview.Count+" / "+towerCount);
        if(found.Count>0)
        {
            using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                int show=Mathf.Min(10,found.Count);
                for(int i=0;i<show;i++)
                    EditorGUILayout.LabelField("• "+found[i].name);
                if(found.Count>show) EditorGUILayout.LabelField("… and "+(found.Count-show)+" more");
            }
        }
        if(GUILayout.Button("Apply City-Wide Upgrade")) Apply();
        if(GUILayout.Button("Remove Generated Skyscrapers (Keep Existing Facades)")) RemoveTowers();
        EditorGUILayout.HelpBox("V2 facades persist across subsequent passes. The old V1 facade overlays " +
            "should be disabled separately if they overlap. Generated skyscrapers are a removable scene group; " +
            "new buildings are deliberately kept away from known colliders.",MessageType.Info);
    }

    static bool HasAny(string name,string[] words)
    {
        foreach(string word in words)
            if(name.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0) return true;
        return false;
    }

    static bool InGeneratedHierarchy(Transform t)
    {
        while(t)
        {
            string n=t.name;
            if(n.StartsWith("FAH_SciFi_",StringComparison.OrdinalIgnoreCase) ||
               n.StartsWith("FAH_Procedural_Skyscraper",StringComparison.OrdinalIgnoreCase))
                return true;
            t=t.parent;
        }
        return false;
    }

    static bool TryBuildingBounds(Transform t,out Bounds b)
    {
        b=new Bounds(t.position,Vector3.zero);
        bool any=false;
        foreach(var r in t.GetComponentsInChildren<Renderer>(true))
        {
            if(!r || r is ParticleSystemRenderer || !r.gameObject.activeInHierarchy ||
               InGeneratedHierarchy(r.transform)) continue;
            if(!any) { b=r.bounds; any=true; }
            else b.Encapsulate(r.bounds);
        }
        return any && b.size.x>=3f && b.size.z>=3f && b.size.y>=5f &&
            b.size.x<=130f && b.size.z<=130f && b.size.y<=180f;
    }

    static bool Candidate(Transform t)
    {
        if(!t || t.name == "FAH_NeonDisco_Building" || !t.gameObject.activeInHierarchy || InGeneratedHierarchy(t) ||
           HasAny(t.name,ExcludedWords) || !HasAny(t.name,BuildingWords)) return false;
        if(!TryBuildingBounds(t,out _)) return false;
        // Prefer highest matching building root, not a nested named component.
        for(var p=t.parent;p;p=p.parent)
            if(HasAny(p.name,BuildingWords) && !HasAny(p.name,ExcludedWords) &&
               TryBuildingBounds(p,out _)) return false;
        return true;
    }

    static Transform FindRoot(string name)
    {
        foreach(var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if(go.name==name) return go.transform;
        return null;
    }

    void ScanAndPreview()
    {
        found.Clear();
        preview.Clear();
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene=SceneManager.GetActiveScene();
        foreach(var root in scene.GetRootGameObjects())
        {
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
            {
                if(Candidate(t)) found.Add(t);
            }
        }
        found.Sort((a,b)=>string.CompareOrdinal(a.name,b.name));
        if(found.Count>maxExisting) found.RemoveRange(maxExisting,found.Count-maxExisting);
        if(addSkyscrapers) ComputePlacements();
        SceneView.RepaintAll();
    }

    Vector3 Center()
    {
        if(centerAnchor && centerAnchor.gameObject.scene==SceneManager.GetActiveScene())
            return centerAnchor.position;
        var city=FindRoot("FAH_VerticalCity_Infrastructure");
        if(city) return city.position;
        if(found.Count>0)
        {
            Vector3 sum=Vector3.zero;
            foreach(var b in found) sum+=b.position;
            return sum/found.Count;
        }
        return Vector3.zero;
    }

    static bool GroundAt(Vector3 xz,out float groundY)
    {
        groundY=0f;
        // Terrain sampling is preferred; raycasts must explicitly identify ground.
        foreach(var terrain in Terrain.activeTerrains)
        {
            if(!terrain || terrain.gameObject.scene!=SceneManager.GetActiveScene()) continue;
            var p=terrain.transform.position;
            var size=terrain.terrainData.size;
            if(xz.x>=p.x && xz.x<=p.x+size.x && xz.z>=p.z && xz.z<=p.z+size.z)
            {
                groundY=terrain.SampleHeight(xz)+p.y;
                return true;
            }
        }
        var hits=Physics.RaycastAll(new Vector3(xz.x,2000f,xz.z),Vector3.down,4000f,
            ~0,QueryTriggerInteraction.Ignore);
        float best=float.NegativeInfinity;
        foreach(var hit in hits)
        {
            if(!hit.collider || hit.collider.gameObject.scene!=SceneManager.GetActiveScene()) continue;
            string n=hit.collider.name;
            if(!(n.IndexOf("ground",StringComparison.OrdinalIgnoreCase)>=0 ||
                 n.IndexOf("terrain",StringComparison.OrdinalIgnoreCase)>=0 ||
                 n.IndexOf("landscape",StringComparison.OrdinalIgnoreCase)>=0)) continue;
            if(hit.point.y>best) best=hit.point.y;
        }
        if(float.IsNegativeInfinity(best)) return false;
        groundY=best;
        return true;
    }

    bool SiteClear(Vector3 center,Vector3 dimensions)
    {
        // Reject tall structures, roads, ramps, characters and existing scenery.
        // Terrain/ground colliders are allowed only below the proposed footprint.
        var half=new Vector3(dimensions.x*.5f+clearance,dimensions.y*.5f,
            dimensions.z*.5f+clearance);
        var colliders=Physics.OverlapBox(center,half,Quaternion.identity,
            ~0,QueryTriggerInteraction.Ignore);
        foreach(var c in colliders)
        {
            if(!c || c.gameObject.scene!=SceneManager.GetActiveScene()) continue;
            string name=c.name;
            bool ground=name.IndexOf("terrain",StringComparison.OrdinalIgnoreCase)>=0 ||
                        name.IndexOf("ground",StringComparison.OrdinalIgnoreCase)>=0 ||
                        name.IndexOf("landscape",StringComparison.OrdinalIgnoreCase)>=0;
            if(ground && c.bounds.max.y<=center.y-dimensions.y*.5f+1.5f) continue;
            return false;
        }
        foreach(var p in preview)
        {
            float dx=Mathf.Abs(p.center.x-center.x);
            float dz=Mathf.Abs(p.center.z-center.z);
            if(dx<(p.dimensions.x+dimensions.x)*.5f+clearance*2f &&
               dz<(p.dimensions.z+dimensions.z)*.5f+clearance*2f) return false;
        }
        return true;
    }

    void ComputePlacements()
    {
        Physics.SyncTransforms();
        Vector3 origin=Center();
        int attempts=Mathf.Max(towerCount*12,36);
        for(int i=0;i<attempts && preview.Count<towerCount;i++)
        {
            float angle=(i*137.50776f)*Mathf.Deg2Rad;
            float radius=districtRadius*(.45f+.5f*((i%11)/10f));
            Vector3 sample=origin+new Vector3(Mathf.Cos(angle)*radius,0f,Mathf.Sin(angle)*radius);
            if(!GroundAt(sample,out float ground)) continue;
            int index=preview.Count;
            float width=13f+(i%3)*3f;
            float depth=14f+(i%4)*2f;
            float height=38f+(i%5)*12f;
            var dims=new Vector3(width,height,depth);
            var center=new Vector3(sample.x,ground+height*.5f,sample.z);
            if(SiteClear(center,dims))
                preview.Add(new Placement { center=center,dimensions=dims,index=index });
        }
    }

    void DrawPreview(SceneView scene)
    {
        if(preview.Count==0) return;
        Handles.color=new Color(.12f,.95f,1f,.85f);
        foreach(var p in preview)
        {
            Handles.DrawWireCube(p.center,p.dimensions);
            Handles.Label(p.center+Vector3.up*(p.dimensions.y*.5f+2f),
                "Proposed Sci-Fi Tower "+(p.index+1));
        }
    }

    static Material GetMaterial(string name,Color color,bool glow)
    {
        if(!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets","FAHArchitectureV2Materials");
        string path=MaterialFolder+"/"+name+".mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(material) return material;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) shader=Shader.Find("Standard");
        if(!shader) return null;
        material=new Material(shader) { name=name };
        if(material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",color);
        if(material.HasProperty("_Color")) material.SetColor("_Color",color);
        if(material.HasProperty("_Metallic")) material.SetFloat("_Metallic",.65f);
        if(material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness",.42f);
        if(glow && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor",color*2f);
        }
        AssetDatabase.CreateAsset(material,path);
        return material;
    }

    static GameObject Cube(Transform parent,string name,Vector3 pos,Vector3 scale,
        Material material,bool solid)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go,"Create sci-fi skyscraper");
        go.name=name;
        go.transform.SetParent(parent,true);
        go.transform.position=pos;
        go.transform.localScale=scale;
        if(!solid)
        {
            var collider=go.GetComponent<Collider>();
            if(collider) Undo.DestroyObjectImmediate(collider);
        }
        var renderer=go.GetComponent<Renderer>();
        if(renderer && material) renderer.sharedMaterial=material;
        return go;
    }

    static Transform CreateTower(Transform parent,Placement p,Material wall,Material trim,
        Material roof)
    {
        var root=new GameObject("Sci-Fi Skyscraper "+(p.index+1));
        Undo.RegisterCreatedObjectUndo(root,"Create skyscraper");
        root.transform.SetParent(parent,false);
        var b=p.dimensions;
        Cube(root.transform,"Tower Structural Core",p.center,b,wall,true);
        float top=p.center.y+b.y*.5f;
        Cube(root.transform,"Mechanical Rooftop",new Vector3(p.center.x,top+1.1f,p.center.z),
            new Vector3(b.x*.62f,2.2f,b.z*.65f),roof,true);
        Cube(root.transform,"Rooftop Cyan Beacon",new Vector3(p.center.x,top+2.3f,p.center.z),
            new Vector3(b.x*.55f,.16f,b.z*.58f),trim,false);
        for(int i=1;i<=3;i++)
        {
            float y=p.center.y-b.y*.5f+b.y*i/4f;
            Cube(root.transform,"Structural Belt "+i,new Vector3(p.center.x,y,p.center.z),
                new Vector3(b.x+.35f,.23f,b.z+.35f),roof,false);
        }
        return root.transform;
    }

    void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        if((!decorateExisting || found.Count==0) && (!addSkyscrapers || preview.Count==0) && (!neonStreetSigns || found.Count==0))
        {
            EditorUtility.DisplayDialog("Nothing to apply",
                "Click Scan Buildings and Preview Skyscrapers first. If no sites are found, " +
                "select a district anchor and check ground colliders.","OK");
            return;
        }
        if(!EditorUtility.DisplayDialog("Apply city-wide sci-fi upgrade?",
            "Upgrade "+(decorateExisting?found.Count:0)+" existing buildings and create "+
            (addSkyscrapers?preview.Count:0)+" skyscrapers? " +
            "Previously upgraded V2 facades will be retained. No original world objects will be moved. " +
            "Save the scene only after reviewing placement and performance.","Apply","Cancel")) return;
        var targets=new List<Transform>();
        if(decorateExisting)
            foreach(var t in found)
                if(t && Candidate(t)) targets.Add(t);
        if(addSkyscrapers && preview.Count>0)
        {
            var towerRoot=FindRoot(TowersRootName);
            if(!towerRoot)
            {
                var go=new GameObject(TowersRootName);
                Undo.RegisterCreatedObjectUndo(go,"Create skyscraper district");
                towerRoot=go.transform;
            }
            var wall=GetMaterial("V3_Tower_Dark_Alloy",new Color(.055f,.095f,.15f),false);
            var trim=GetMaterial("V3_Tower_Cyan_Trim",new Color(.05f,.8f,1f),true);
            var roof=GetMaterial("V3_Tower_Structural_Metal",new Color(.16f,.24f,.32f),false);
            foreach(var p in preview)
            {
                // Recheck collisions at apply time. Preview may be stale after scene edits.
                Physics.SyncTransforms();
                if(!SiteClearAgainstScene(p.center,p.dimensions)) continue;
                targets.Add(CreateTower(towerRoot,p,wall,trim,roof));
            }
        }
        if(targets.Count>0)
            FAHSciFiArchitectureV2Window.ApplyBatch(targets,facadeColumns,facadeFloors);
        if(neonStreetSigns) AddNeonStreetSigns(found);
        preview.Clear();
        SceneView.RepaintAll();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("[FAH City-Wide] Upgraded "+targets.Count+" buildings including new towers. " +
            "Existing V2 facade groups remain; check visuals and frame rate before saving.");
    }

    bool SiteClearAgainstScene(Vector3 center,Vector3 dims)
    {
        // Do not check against the pending preview list: that list contains the candidate itself.
        var colliders=Physics.OverlapBox(center,
            new Vector3(dims.x*.5f+clearance,dims.y*.5f,dims.z*.5f+clearance),
            Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
        foreach(var c in colliders)
        {
            if(!c || c.gameObject.scene!=SceneManager.GetActiveScene()) continue;
            string n=c.name.ToLowerInvariant();
            bool ground=n.Contains("terrain") || n.Contains("ground") || n.Contains("landscape");
            if(ground && c.bounds.max.y<=center.y-dims.y*.5f+1.5f) continue;
            return false;
        }
        return true;
    }

    static void AddNeonStreetSigns(List<Transform> buildings)
    {
        var parent=FindRoot("FAH_Neon_Street_Signs");
        if(!parent)
        {
            var go=new GameObject("FAH_Neon_Street_Signs");
            Undo.RegisterCreatedObjectUndo(go,"Create neon street signs");
            parent=go.transform;
        }
        var dark=GetMaterial("V3_Neon_Sign_Backplate",new Color(.018f,.027f,.052f),false);
        var cyan=GetMaterial("V3_Neon_Cyan",new Color(.03f,.85f,1f),true);
        var pink=GetMaterial("V3_Neon_Pink",new Color(1f,.07f,.5f),true);
        var green=GetMaterial("V3_Neon_Green",new Color(.3f,1f,.18f),true);
        string[] labels={"NOVA CAFE","OPEN 24H","STAR MARKET","NEON BAR","NIGHT CITY","TECH SHOP"};
        int index=0;
        foreach(var building in buildings)
        {
            if(!building || building.name == "FAH_NeonDisco_Building" || !TryBuildingBounds(building,out var b)) continue;
            // Idempotent per building: replace only its own sign, not unrelated signs.
            string key=GlobalObjectId.GetGlobalObjectIdSlow(building).ToString();
            unchecked
            {
                uint hash=2166136261;
                foreach(char ch in key) hash=(hash ^ ch)*16777619;
                key=hash.ToString("X8");
            }
            string name="Street Sign ["+key+"]";
            var old=parent.Find(name);
            if(old) Undo.DestroyObjectImmediate(old.gameObject);
            var root=new GameObject(name);
            Undo.RegisterCreatedObjectUndo(root,"Create neon storefront sign");
            root.transform.SetParent(parent,false);
            Vector3 pos=new Vector3(b.center.x,b.min.y+Mathf.Min(4f,b.size.y*.22f),b.min.z-.9f);
            float width=Mathf.Clamp(b.size.x*.65f,3.5f,9f);
            Cube(root.transform,"Dark Sign Panel",pos,new Vector3(width,1.5f,.15f),dark,false);
            var glow=index%3==0 ? cyan : index%3==1 ? pink : green;
            Cube(root.transform,"Top Neon Border",pos+Vector3.up*.77f+Vector3.back*.11f,
                new Vector3(width+.15f,.1f,.1f),glow,false);
            Cube(root.transform,"Bottom Neon Border",pos-Vector3.up*.77f+Vector3.back*.11f,
                new Vector3(width+.15f,.1f,.1f),glow,false);
            var textObj=new GameObject("Neon Lettering");
            Undo.RegisterCreatedObjectUndo(textObj,"Create neon lettering");
            textObj.transform.SetParent(root.transform,false);
            textObj.transform.position=pos+Vector3.back*.14f;
            textObj.transform.rotation=Quaternion.Euler(0f,180f,0f);
            var mesh=Undo.AddComponent<TextMesh>(textObj);
            mesh.text=labels[index%labels.Length];
            mesh.fontSize=64;
            mesh.characterSize=Mathf.Min(.085f,width/(labels[index%labels.Length].Length*3.6f));
            mesh.anchor=TextAnchor.MiddleCenter;
            mesh.alignment=TextAlignment.Center;
            mesh.color=index%3==0 ? Color.cyan : index%3==1 ? new Color(1f,.2f,.65f) : Color.green;
            index++;
        }
    }

    void RemoveTowers()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var root=FindRoot(TowersRootName);
        if(!root) return;
        if(!EditorUtility.DisplayDialog("Remove generated skyscrapers?",
            "Remove the generated skyscraper scene group? V2 facade overlays will remain " +
            "until separately removed or rebuilt.","Remove","Cancel")) return;
        Undo.DestroyObjectImmediate(root.gameObject);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        preview.Clear();
    }
}
#endif
