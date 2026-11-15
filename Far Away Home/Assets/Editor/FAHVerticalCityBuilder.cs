#if UNITY_EDITOR
using FarAwayHome.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Creates an independent, editable three-level sci-fi infrastructure prototype.</summary>
public sealed class FAHVerticalCityBuilder : EditorWindow
{
    const string RootName = "FAH_VerticalCity_Infrastructure";
    float lowerHeight = 0f;
    float middleHeight = 10f;
    float upperHeight = 20f;
    float districtLength = 120f;
    float roadWidth = 9f;
    float bridgeWidth = 3.5f;
    bool addLifts = true;
    bool addSupports = true;
    Transform anchor;

    [MenuItem("Tools/Far Away Home/World/Vertical City/Create Three-Level District")]
    static void Open() => GetWindow<FAHVerticalCityBuilder>("Vertical City");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Creates a standalone three-level district with driveable ramps, " +
            "upper roads, pedestrian skybridges and optional E-key lift pads. " +
            "Does not modify existing buildings, terrain, roads, characters or vehicles. " +
            "Preview location and collision clearance before saving.",MessageType.Info);
        anchor = (Transform)EditorGUILayout.ObjectField("District anchor (optional)",anchor,typeof(Transform),true);
        lowerHeight = EditorGUILayout.FloatField("Street height offset",lowerHeight);
        middleHeight = EditorGUILayout.Slider("Middle level height",middleHeight,6f,18f);
        upperHeight = EditorGUILayout.Slider("Skyway height",upperHeight,19f,38f);
        districtLength = EditorGUILayout.Slider("District length",districtLength,90f,220f);
        roadWidth = EditorGUILayout.Slider("Road width",roadWidth,6f,14f);
        bridgeWidth = EditorGUILayout.Slider("Skybridge width",bridgeWidth,2.5f,6f);
        addLifts = EditorGUILayout.Toggle("Interactive lift pads",addLifts);
        addSupports = EditorGUILayout.Toggle("Support columns",addSupports);
        if(GUILayout.Button("Create / Replace Vertical District")) Build();
        if(GUILayout.Button("Remove Generated District")) Remove();
    }

    static GameObject FindRoot()
    {
        foreach(var root in SceneManager.GetActiveScene().GetRootGameObjects())
            if(root.name == RootName) return root;
        return null;
    }

    void Remove()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var old = FindRoot();
        if(!old) return;
        if(!EditorUtility.DisplayDialog("Remove generated district?",
            "Only the "+RootName+" scene group will be removed.","Remove","Cancel")) return;
        var scene = old.scene;
        Undo.DestroyObjectImmediate(old);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    static Material MakeMaterial(string name, Color color, bool emission)
    {
        const string folder="Assets/FAHVerticalCityMaterials";
        if(!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets","FAHVerticalCityMaterials");
        string path=folder+"/"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat) return mat;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) shader=Shader.Find("Standard");
        if(!shader) return null;
        mat=new Material(shader) { name=name };
        if(mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",color);
        if(mat.HasProperty("_Color")) mat.SetColor("_Color",color);
        if(emission && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor",color*2f);
        }
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    static GameObject Block(Transform parent,string name,Vector3 center,Vector3 scale,Material mat)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go,"Create vertical city structure");
        go.name=name;
        go.transform.SetParent(parent,false);
        go.transform.localPosition=center;
        go.transform.localScale=scale;
        var renderer=go.GetComponent<MeshRenderer>();
        if(renderer && mat) renderer.sharedMaterial=mat;
        return go;
    }

    static GameObject Span(Transform parent,string name,Vector3 start,Vector3 end,
        float width,float thickness,Material mat)
    {
        var midpoint=(start+end)*.5f;
        var vector=end-start;
        var go=Block(parent,name,midpoint,new Vector3(width,thickness,vector.magnitude),mat);
        go.transform.localRotation=Quaternion.LookRotation(vector.normalized,Vector3.up);
        return go;
    }

    static void Railing(Transform parent,string name,Vector3 start,Vector3 end,
        float halfWidth,Material material)
    {
        Vector3 direction=(end-start).normalized;
        Vector3 side=Vector3.Cross(Vector3.up,direction).normalized;
        for(int s=-1;s<=1;s+=2)
        {
            Vector3 offset=side*halfWidth*s;
            Span(parent,name+" Edge "+s,start+offset+Vector3.up*.8f,
                end+offset+Vector3.up*.8f,.1f,.12f,material);
            for(int i=0;i<=8;i++)
            {
                Vector3 pos=Vector3.Lerp(start,end,i/8f)+offset;
                Block(parent,name+" Post "+s+"-"+i,pos+Vector3.up*.4f,
                    new Vector3(.12f,.8f,.12f),material);
            }
        }
    }

    static Transform LiftPad(Transform parent,string name,Vector3 position,Material material)
    {
        var pad=Block(parent,name,position,new Vector3(2.6f,.24f,2.6f),material);
        var trigger=pad.GetComponent<BoxCollider>();
        trigger.isTrigger=true;
        trigger.size=new Vector3(1f,8f,1f);
        trigger.center=new Vector3(0f,3.5f,0f);
        return pad.transform;
    }

    void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        if(upperHeight <= middleHeight+5f)
        {
            EditorUtility.DisplayDialog("Height conflict","Skyway must be at least 5m above middle level.","OK");
            return;
        }
        if(anchor && anchor.gameObject.scene != SceneManager.GetActiveScene())
        {
            EditorUtility.DisplayDialog("Invalid anchor","Select a Transform from the active scene.","OK");
            return;
        }
        if(!EditorUtility.DisplayDialog("Build vertical district?",
            "Creates a three-level infrastructure prototype with roads, ramps, skybridges, " +
            "and lift pads. Existing world objects are not modified. Inspect for overlaps before saving.",
            "Build","Cancel")) return;

        var old=FindRoot();
        if(old) Undo.DestroyObjectImmediate(old);
        var root=new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root,"Create vertical district");
        root.transform.position=anchor ? anchor.position : Vector3.zero;
        // No inherited rotation/scale: predictable geometry and physics.
        float L=districtLength;
        float m=middleHeight+lowerHeight;
        float h=upperHeight+lowerHeight;
        float ground=lowerHeight;
        var asphalt=MakeMaterial("Vertical_Road_Asphalt",new Color(.11f,.17f,.23f),false);
        var metal=MakeMaterial("Vertical_Bridge_Metal",new Color(.24f,.36f,.44f),false);
        var neon=MakeMaterial("Vertical_Cyan_Trim",new Color(.04f,.9f,1f),true);
        var amber=MakeMaterial("Vertical_Amber_Trim",new Color(1f,.45f,.1f),true);

        // Each level is offset in X, making the long ramps gentle enough to drive.
        // Drive from the street toward +Z, ascend middle ramp, continue toward upper ramp.
        var streetStart=new Vector3(-30f,ground,0f);
        var streetEnd=new Vector3(-30f,ground,L*.3f);
        var midStart=new Vector3(0f,m,L*.58f);
        var midEnd=new Vector3(0f,m,L*1.05f);
        var highStart=new Vector3(30f,h,L*1.3f);
        var highEnd=new Vector3(30f,h,L*1.7f);

        Span(root.transform,"Level 1 - Street",streetStart,streetEnd,roadWidth,.45f,asphalt);
        Span(root.transform,"Driveable Ramp - Street to Middle",streetEnd,midStart,roadWidth,.45f,asphalt);
        Span(root.transform,"Level 2 - Elevated Road",midStart,midEnd,roadWidth,.45f,asphalt);
        Span(root.transform,"Driveable Ramp - Middle to Skyway",midEnd,highStart,roadWidth,.45f,asphalt);
        Span(root.transform,"Level 3 - Skyway Road",highStart,highEnd,roadWidth,.45f,asphalt);

        // Side strips: visual guidance for drivers, no blocking rails on the car ramps.
        var starts=new[]{streetStart,streetEnd,midStart,midEnd,highStart};
        var ends=new[]{streetEnd,midStart,midEnd,highStart,highEnd};
        for(int i=0;i<starts.Length;i++)
        {
            Vector3 side=Vector3.Cross(Vector3.up,(ends[i]-starts[i]).normalized).normalized;
            for(int s=-1;s<=1;s+=2)
            {
                var offset=side*s*(roadWidth*.5f-.4f)+Vector3.up*.28f;
                Span(root.transform,"Cyan Road Edge "+i+"-"+s,
                    starts[i]+offset,ends[i]+offset,.12f,.055f,neon);
            }
        }

        // Parallel pedestrian platforms and two elevated cross bridges.
        var walkMidA=new Vector3(-19f,m,L*.65f);
        var walkMidB=new Vector3(19f,m,L*.65f);
        var walkHighA=new Vector3(11f,h,L*1.5f);
        var walkHighB=new Vector3(49f,h,L*1.5f);
        Span(root.transform,"Level 2 - Pedestrian Skybridge",walkMidA,walkMidB,bridgeWidth,.35f,metal);
        Span(root.transform,"Level 3 - Pedestrian Skybridge",walkHighA,walkHighB,bridgeWidth,.35f,metal);
        Railing(root.transform,"Middle Bridge Rail",walkMidA,walkMidB,bridgeWidth*.5f,neon);
        Railing(root.transform,"Skyway Bridge Rail",walkHighA,walkHighB,bridgeWidth*.5f,neon);

        // Compact transfer platforms near bridges, separate from vehicle lanes.
        var padStreet=new Vector3(-19f,ground,L*.65f);
        var padMiddle=new Vector3(-19f,m,L*.65f);
        var padUpper=new Vector3(11f,h,L*1.5f);
        Block(root.transform,"Ground Lift Landing",padStreet,new Vector3(5f,.35f,5f),metal);
        Block(root.transform,"Middle Lift Landing",padMiddle,new Vector3(5f,.35f,5f),metal);
        Block(root.transform,"Upper Lift Landing",padUpper,new Vector3(5f,.35f,5f),metal);

        if(addSupports)
        {
            Vector3[] supportLocations={midStart,midEnd,highStart,highEnd,walkMidA,walkMidB,walkHighA,walkHighB,padMiddle,padUpper};
            foreach(var pos in supportLocations)
            {
                float height=pos.y-ground;
                if(height<1f) continue;
                Block(root.transform,"Structural Support",
                    new Vector3(pos.x,ground+height*.5f,pos.z),
                    new Vector3(1.3f,height,1.3f),metal);
            }
        }
        if(addLifts)
        {
            var a=LiftPad(root.transform,"Ground Lift Pad",padStreet+Vector3.up*.3f,amber);
            var b=LiftPad(root.transform,"Middle Lift Pad",padMiddle+Vector3.up*.3f,neon);
            var c=LiftPad(root.transform,"Upper Lift Pad",padUpper+Vector3.up*.3f,neon);
            // Each pad points to the next level; upper pad returns to street.
            var liftA=Undo.AddComponent<FAHVerticalCityLift>(a.gameObject);
            var liftB=Undo.AddComponent<FAHVerticalCityLift>(b.gameObject);
            var liftC=Undo.AddComponent<FAHVerticalCityLift>(c.gameObject);
            liftA.Destination=b;
            liftB.Destination=c;
            liftC.Destination=a;
        }
        Selection.activeGameObject=root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[FAH Vertical City] Created three-level district. Inspect ramps, " +
            "bridge clearance, lift placement and PHOENIX GT handling before saving the scene.",root);
    }
}
#endif
