#if UNITY_EDITOR
using System.Collections.Generic;
using FarAwayHome.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Opt-in, non-destructive scene visual pass for the existing vertical city.
/// Never edits original renderers, colliders, building meshes or gameplay objects.
/// </summary>
public sealed class FAHSciFiVisualUpgradeWindow : EditorWindow
{
    const string GroupName = "FAH_SciFi_VisualUpgrade";
    const string AssetFolder = "Assets/FAHSciFiVisualAssets";
    const string VerticalCity = "FAH_VerticalCity_Infrastructure";
    const string Roads = "FAH_Futuristic_RoadNetwork";

    Transform facadeBuildingA;
    Transform facadeBuildingB;
    bool roadDetails = true;
    bool facades = true;
    bool signs = true;
    bool accentLights = true;
    bool postProcessing = true;
    bool atmosphericHaze = true;
    int windowColumns = 7;
    int windowRows = 9;
    int detailDensity = 8;
    float bloomIntensity = .55f;
    float exposure = -.25f;
    float saturation = -12f;

    [MenuItem("Tools/Far Away Home/World/Visuals/Install Sci-Fi City Visual Upgrade")]
    static void Open() => GetWindow<FAHSciFiVisualUpgradeWindow>("Sci-Fi City Visuals");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Optional visual-only enhancements for your existing roads and vertical city. " +
            "Creates removable overlay geometry, facade details, signs, accent lighting and a URP post-processing volume. " +
            "Original colliders, materials, geometry, player and NPCs are NOT modified. " +
            "Assign building anchors to add windows; inspect their facing before saving.",MessageType.Info);
        facadeBuildingA = (Transform)EditorGUILayout.ObjectField("Building facade A (optional)",
            facadeBuildingA,typeof(Transform),true);
        facadeBuildingB = (Transform)EditorGUILayout.ObjectField("Building facade B (optional)",
            facadeBuildingB,typeof(Transform),true);
        roadDetails = EditorGUILayout.Toggle("Road panels and lane details",roadDetails);
        facades = EditorGUILayout.Toggle("Window and facade overlays",facades);
        signs = EditorGUILayout.Toggle("Sci-fi billboards and signs",signs);
        accentLights = EditorGUILayout.Toggle("Architectural accent lights",accentLights);
        postProcessing = EditorGUILayout.Toggle("URP cinematic post-processing",postProcessing);
        atmosphericHaze = EditorGUILayout.Toggle("Subtle atmospheric haze",atmosphericHaze);
        detailDensity = EditorGUILayout.IntSlider("Road panel density",detailDensity,4,16);
        windowColumns = EditorGUILayout.IntSlider("Window columns",windowColumns,3,14);
        windowRows = EditorGUILayout.IntSlider("Window rows",windowRows,3,18);
        bloomIntensity = EditorGUILayout.Slider("Bloom intensity",bloomIntensity,0f,1.5f);
        exposure = EditorGUILayout.Slider("Post exposure",exposure,-1f,1f);
        saturation = EditorGUILayout.Slider("Saturation",saturation,-35f,20f);
        if (GUILayout.Button("Install / Replace Visual Upgrade")) Build();
        if (GUILayout.Button("Remove Visual Upgrade")) Remove();
    }

    static Transform FindRoot(string name)
    {
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == name) return go.transform;
        return null;
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(AssetFolder))
            AssetDatabase.CreateFolder("Assets","FAHSciFiVisualAssets");
    }

    static Material GetMaterial(string name, Color color, bool glow, float metallic = 0f)
    {
        EnsureFolder();
        string path = AssetFolder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        if (!shader) { Debug.LogError("[FAH Visuals] Could not find a Lit shader."); return null; }
        var material = new Material(shader) { name = name };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",color);
        if (material.HasProperty("_Color")) material.SetColor("_Color",color);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic",metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness",.45f);
        if (glow && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor",color * 2.2f);
        }
        AssetDatabase.CreateAsset(material,path);
        return material;
    }

    static GameObject Box(Transform parent,string name,Vector3 pos,Quaternion rotation,
        Vector3 size,Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go,"Create sci-fi detail");
        go.name = name;
        go.transform.SetParent(parent,true);
        go.transform.position = pos;
        go.transform.rotation = rotation;
        go.transform.localScale = size;
        var collider = go.GetComponent<Collider>();
        if (collider) Undo.DestroyObjectImmediate(collider);
        var renderer = go.GetComponent<Renderer>();
        if (renderer && material) renderer.sharedMaterial = material;
        return go;
    }

    static void Beam(Transform parent,string name,Vector3 a,Vector3 b,float width,
        float depth,Material material)
    {
        Vector3 delta = b-a;
        if (delta.sqrMagnitude < .01f) return;
        Box(parent,name,(a+b)*.5f,Quaternion.LookRotation(delta.normalized,Vector3.up),
            new Vector3(width,depth,delta.magnitude),material);
    }

    static void RoadOverlays(Transform group,Transform city,Transform roads,
        Material panel,Material seam,Material amber,Material cyan,int density)
    {
        if (city)
        {
            foreach (Transform piece in city)
            {
                bool isRoad = piece.name.StartsWith("Level 1 - Street") ||
                    piece.name.StartsWith("Level 2 - Elevated Road") ||
                    piece.name.StartsWith("Level 3 - Skyway Road") ||
                    piece.name.StartsWith("Driveable Ramp");
                if (!isRoad) continue;
                var renderer = piece.GetComponent<Renderer>();
                if (!renderer) continue;
                float width = piece.localScale.x;
                float length = piece.localScale.z;
                float thickness = piece.localScale.y;
                Vector3 center = piece.position + piece.up * (thickness*.5f + .018f);
                Box(group,"Engineered Road Surface - "+piece.name,center,piece.rotation,
                    new Vector3(width-.18f,.022f,length-.16f),panel);
                for (int j=1;j<density;j++)
                {
                    float z = -length*.5f + length*j/density;
                    Vector3 p = center + piece.forward*z + piece.up*.02f;
                    Box(group,"Road Panel Seam",p,piece.rotation,
                        new Vector3(width-.35f,.016f,.055f),seam);
                }
                for (int side=-1;side<=1;side+=2)
                {
                    Vector3 p = center + piece.right * side*(width*.5f-.7f) + piece.up*.045f;
                    Box(group,"Amber Lane Guidance",p,piece.rotation,
                        new Vector3(.11f,.022f,length-.3f),amber);
                }
                // Short centerline segments to suggest futuristic modular lanes.
                for (int j=0;j<density;j+=2)
                {
                    float z = -length*.5f + length*(j+.5f)/density;
                    Box(group,"Cyan Center Dash",center+piece.forward*z+piece.up*.05f,
                        piece.rotation,new Vector3(.1f,.02f,length/density*.65f),cyan);
                }
            }
        }
        if (roads)
        {
            foreach (var road in roads.GetComponentsInChildren<FAHFuturisticRoad>(true))
            {
                if (!road.RoadMesh || !road.RoadMesh.sharedMesh) continue;
                // Existing spline roads retain their meshes and collision. Only small,
                // non-colliding marker props are placed near their waypoints.
                if (road.Waypoints == null) continue;
                foreach (var point in road.Waypoints)
                {
                    if (!point) continue;
                    Box(group,"Roadside Waypoint Beacon",point.position + Vector3.up*.75f,
                        Quaternion.identity,new Vector3(.18f,1.5f,.18f),cyan);
                }
            }
        }
    }

    static bool TryBounds(Transform anchor,out Bounds bounds)
    {
        bounds = new Bounds(anchor.position,Vector3.zero);
        var renderers = anchor.GetComponentsInChildren<Renderer>(true);
        bool found = false;
        foreach (var renderer in renderers)
        {
            if (!renderer || renderer is ParticleSystemRenderer || !renderer.gameObject.activeInHierarchy) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        return found;
    }

    static void Facade(Transform group,Transform anchor,Material frame,Material dark,
        Material cyan,Material warm,int columns,int rows)
    {
        if (!anchor || !TryBounds(anchor,out var bounds)) return;
        // Axis-aligned front-facing facade. Users can reposition/rotate generated group.
        // Limit to avoid decorating terrain or very large combined scene roots.
        if (bounds.size.x < 4f || bounds.size.y < 5f ||
            bounds.size.x > 140f || bounds.size.y > 180f) return;
        float width = bounds.size.x;
        float height = bounds.size.y;
        float z = bounds.min.z - .23f;
        var facadeRoot = new GameObject("Facade Overlay - "+anchor.name);
        Undo.RegisterCreatedObjectUndo(facadeRoot,"Create facade overlay");
        facadeRoot.transform.SetParent(group,false);
        float colSpacing = width/(columns+1f);
        float rowSpacing = height/(rows+1f);
        for (int x=1;x<=columns;x++)
        {
            float wx = bounds.min.x+x*colSpacing;
            Box(facadeRoot.transform,"Vertical Facade Rib",
                new Vector3(wx,bounds.center.y,z+.09f),Quaternion.identity,
                new Vector3(.12f,height,.22f),frame);
            for (int y=1;y<=rows;y++)
            {
                float wy=bounds.min.y+y*rowSpacing;
                float w=Mathf.Min(colSpacing*.66f,2.6f);
                float h=Mathf.Min(rowSpacing*.53f,1.9f);
                Box(facadeRoot.transform,"Recessed Window Frame",
                    new Vector3(wx,wy,z+.035f),Quaternion.identity,
                    new Vector3(w+.15f,h+.15f,.12f),frame);
                // Deterministic occupied/unoccupied window pattern.
                Material glass = ((x*13+y*7)%5==0) ? dark : ((x+y)%4==0 ? warm : cyan);
                Box(facadeRoot.transform,"Illuminated Window",
                    new Vector3(wx,wy,z-.045f),Quaternion.identity,
                    new Vector3(w,h,.065f),glass);
            }
        }
        for (int y=0;y<=rows;y++)
        {
            float wy=bounds.min.y+y*rowSpacing;
            Box(facadeRoot.transform,"Horizontal Facade Band",
                new Vector3(bounds.center.x,wy,z+.1f),Quaternion.identity,
                new Vector3(width,.1f,.24f),frame);
        }
        Box(facadeRoot.transform,"Vertical Neon Corner",
            new Vector3(bounds.min.x+.12f,bounds.center.y,z-.09f),
            Quaternion.identity,new Vector3(.12f,height,.1f),cyan);
    }

    static void Billboard(Transform group,string name,Vector3 center,
        Material dark,Material frame,Material glow)
    {
        var billboard = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(billboard,"Create sci-fi billboard");
        billboard.transform.SetParent(group,false);
        Box(billboard.transform,"Sign Backing",center,Quaternion.identity,
            new Vector3(9f,3.4f,.3f),dark);
        Box(billboard.transform,"Sign Luminous Display",center+Vector3.back*.2f,
            Quaternion.identity,new Vector3(8.2f,2.7f,.08f),glow);
        Box(billboard.transform,"Top Frame",center+Vector3.up*1.7f,Quaternion.identity,
            new Vector3(9.4f,.14f,.42f),frame);
        Box(billboard.transform,"Bottom Frame",center-Vector3.up*1.7f,Quaternion.identity,
            new Vector3(9.4f,.14f,.42f),frame);
        var textObj = new GameObject("Readable Billboard Text");
        Undo.RegisterCreatedObjectUndo(textObj,"Create billboard text");
        textObj.transform.SetParent(billboard.transform,false);
        textObj.transform.position = center + Vector3.back*.29f;
        textObj.transform.rotation = Quaternion.Euler(0f,180f,0f);
        var mesh = Undo.AddComponent<TextMesh>(textObj);
        mesh.text = name;
        mesh.fontSize = 55;
        mesh.characterSize = .095f;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.color = new Color(.03f,.12f,.18f);
    }

    static void AddLights(Transform group,Transform city)
    {
        if (!city) return;
        int count = 0;
        foreach (Transform t in city)
        {
            if (!t.name.StartsWith("Level ") || !t.name.Contains("Road")) continue;
            if (++count > 8) break;
            var go = new GameObject("Cool Architectural Fill Light");
            Undo.RegisterCreatedObjectUndo(go,"Add architectural light");
            go.transform.SetParent(group,false);
            go.transform.position = t.position + Vector3.up*4f;
            var light = Undo.AddComponent<Light>(go);
            light.type = LightType.Point;
            light.color = new Color(.25f,.72f,1f);
            light.intensity = 1.5f;
            light.range = 13f;
            light.shadows = LightShadows.None;
        }
    }

    static Material GetHazeMaterial()
    {
        EnsureFolder();
        string path = AssetFolder + "/FAH_Soft_Atmospheric_Haze.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (!shader) return null;
        var mat = new Material(shader) { name = "FAH Soft Atmospheric Haze" };
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor",new Color(.42f,.66f,.86f,.055f));
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface",1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend",0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite",0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType","Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    static void AddHaze(Transform parent,Vector3 center)
    {
        var material = GetHazeMaterial();
        if (!material)
        {
            Debug.LogWarning("[FAH Visuals] URP particle shader unavailable; skipping optional haze.");
            return;
        }
        var go = new GameObject("Optional Distant Atmospheric Haze");
        Undo.RegisterCreatedObjectUndo(go,"Add atmospheric haze");
        go.transform.SetParent(parent,false);
        go.transform.position = center + new Vector3(0f,10f,45f);
        var ps = Undo.AddComponent<ParticleSystem>(go);
        var main = ps.main;
        main.loop = true;
        main.duration = 12f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(16f,24f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.05f,.22f);
        main.startSize = new ParticleSystem.MinMaxCurve(12f,24f);
        main.startColor = new Color(.52f,.72f,1f,.035f);
        main.maxParticles = 90;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.rateOverTime = 2f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(95f,20f,85f);
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    static VolumeProfile GetProfile(float bloom,float exposureValue,float saturationValue)
    {
        EnsureFolder();
        // Create a dedicated asset for this scene pass. Never modify a project's existing profile.
        string path=AssetFolder+"/FAH_Cinematic_City_Profile.asset";
        var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (!profile)
        {
            profile=ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile,path);
        }
        if (!profile.TryGet(out Bloom bloomComponent)) bloomComponent=profile.Add<Bloom>(true);
        bloomComponent.active=true;
        bloomComponent.intensity.Override(bloom);
        bloomComponent.threshold.Override(1.1f);
        bloomComponent.scatter.Override(.7f);
        if (!profile.TryGet(out ColorAdjustments adjustments))
            adjustments=profile.Add<ColorAdjustments>(true);
        adjustments.active=true;
        adjustments.postExposure.Override(exposureValue);
        adjustments.saturation.Override(saturationValue);
        adjustments.contrast.Override(14f);
        adjustments.colorFilter.Override(new Color(.89f,.95f,1f));
        if (!profile.TryGet(out Vignette vignette)) vignette=profile.Add<Vignette>(true);
        vignette.active=true;
        vignette.intensity.Override(.18f);
        vignette.smoothness.Override(.42f);
        if (!profile.TryGet(out Tonemapping tone)) tone=profile.Add<Tonemapping>(true);
        tone.active=true;
        tone.mode.Override(TonemappingMode.ACES);
        EditorUtility.SetDirty(profile);
        return profile;
    }

    void Remove()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var root=FindRoot(GroupName);
        if (!root) return;
        if (!EditorUtility.DisplayDialog("Remove visual upgrade?",
            "Remove only the generated visual overlay group? Original world objects stay untouched.",
            "Remove","Cancel")) return;
        var scene=root.gameObject.scene;
        Undo.DestroyObjectImmediate(root.gameObject);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var city=FindRoot(VerticalCity);
        var roads=FindRoot(Roads);
        if (!city && !roads && !facadeBuildingA && !facadeBuildingB)
        {
            EditorUtility.DisplayDialog("No targets found",
                "Open the scene with FAH_VerticalCity_Infrastructure or FAH_Futuristic_RoadNetwork, " +
                "or assign a building facade target.","OK");
            return;
        }
        if ((facadeBuildingA && facadeBuildingA.gameObject.scene != SceneManager.GetActiveScene()) ||
            (facadeBuildingB && facadeBuildingB.gameObject.scene != SceneManager.GetActiveScene()))
        {
            EditorUtility.DisplayDialog("Wrong scene","Select facade anchors in the active scene.","OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Install sci-fi visual upgrade?",
            "This creates removable non-colliding detail meshes, signs, lights and a global URP volume. " +
            "It replaces only the previous FAH_SciFi_VisualUpgrade group. Existing gameplay stays intact.",
            "Install","Cancel")) return;
        var old=FindRoot(GroupName);
        if (old) Undo.DestroyObjectImmediate(old.gameObject);
        var root=new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(root,"Install sci-fi visual upgrade");
        var dark=GetMaterial("FAH_Dark_Metal",new Color(.055f,.09f,.14f),false,.7f);
        var roadPanel=GetMaterial("FAH_Engineered_Asphalt",new Color(.085f,.12f,.17f),false,.32f);
        var seam=GetMaterial("FAH_Panel_Seams",new Color(.02f,.035f,.055f),false,.6f);
        var cyan=GetMaterial("FAH_Cyan_Emission",new Color(.02f,.72f,1f),true);
        var amber=GetMaterial("FAH_Amber_Emission",new Color(1f,.38f,.08f),true);
        var windowDark=GetMaterial("FAH_Window_Unlit",new Color(.015f,.04f,.075f),false,.3f);
        var frame=GetMaterial("FAH_Building_Frame",new Color(.18f,.26f,.34f),false,.65f);
        if (roadDetails) RoadOverlays(root.transform,city,roads,roadPanel,seam,amber,cyan,detailDensity);
        if (facades)
        {
            if (facadeBuildingA) Facade(root.transform,facadeBuildingA,frame,windowDark,cyan,amber,windowColumns,windowRows);
            if (facadeBuildingB && facadeBuildingB!=facadeBuildingA)
                Facade(root.transform,facadeBuildingB,frame,windowDark,cyan,amber,windowColumns,windowRows);
        }
        if (signs)
        {
            Vector3 center=city ? city.position+new Vector3(-12f,15f,18f) :
                roads ? roads.position+new Vector3(0f,12f,15f) : facadeBuildingA.position+Vector3.up*10f;
            Billboard(root.transform,"PHOENIX GT",center,dark,frame,cyan);
            Billboard(root.transform,"FAR AWAY HOME",center+new Vector3(16f,8f,24f),dark,frame,amber);
        }
        if (accentLights) AddLights(root.transform,city);
        if (atmosphericHaze) AddHaze(root.transform,city ? city.position : roads ? roads.position : facadeBuildingA.position);
        if (postProcessing)
        {
            var go=new GameObject("URP Cinematic Post Processing");
            Undo.RegisterCreatedObjectUndo(go,"Add URP cinematic volume");
            go.transform.SetParent(root.transform,false);
            var volume=Undo.AddComponent<Volume>(go);
            volume.isGlobal=true;
            volume.priority=25f;
            volume.weight=1f;
            volume.sharedProfile=GetProfile(bloomIntensity,exposure,saturation);
        }
        Selection.activeGameObject=root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[FAH Visuals] Sci-fi city visual overlays installed. Enable HDR and camera post-processing " +
            "for bloom; check placement, frame rate and window orientation. Save the scene after review.",root);
    }
}
#endif
