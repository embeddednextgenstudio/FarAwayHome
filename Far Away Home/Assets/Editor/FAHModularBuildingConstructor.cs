#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Non-destructive, grid-based room builder. Does not cut existing meshes.</summary>
public sealed class FAHModularBuildingConstructor : EditorWindow
{
    enum Mode { ExistingBuilding, NewBuilding }
    enum Module { Room, Door, Window, Wall, Floor, Ceiling, Light, EmptyFurnitureAnchor, EmptyNPCHomeAnchor }
    enum Side { North, South, East, West }
    const string GroupName = "FAH_Modular_Construction";
    const string MaterialFolder = "Assets/FAHModularBuildingMaterials";
    Mode mode;
    Module module = Module.Room;
    Side side = Side.South;
    Transform building;
    Transform anchor;
    string buildingName = "New Sci-Fi Home";
    string roomName = "Bedroom";
    Vector3 roomSize = new Vector3(8f,3.6f,8f);
    Vector3 localOffset = Vector3.zero;
    float grid = .5f;
    float doorWidth = 2.4f;
    float doorHeight = 2.9f;
    float windowWidth = 2.3f;
    float windowHeight = 1.4f;
    float windowSill = 1.25f;
    AudioClip openClip;
    AudioClip closeClip;
    bool includeCeiling = true;
    bool addDoor = true;
    bool addWindow = true;
    bool includeCollider = true;
    Color lightColor = new Color(.2f,.8f,1f);
    float lightIntensity = 2f;

    [MenuItem("Tools/Far Away Home/World/Buildings/Modular Building Constructor V1")]
    static void Open() => GetWindow<FAHModularBuildingConstructor>("Building Constructor");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Construct new rooms from separate wall segments with real door/window gaps, or attach non-destructive modules to an existing building. Existing imported meshes are NOT cut automatically. Select a suitable open doorway or wall location for existing structures.",MessageType.Info);
        mode=(Mode)EditorGUILayout.EnumPopup("Building mode",mode);
        if(mode==Mode.ExistingBuilding)
        {
            building=(Transform)EditorGUILayout.ObjectField("Existing building",building,typeof(Transform),true);
            if(GUILayout.Button("Use Selected Building") && Selection.activeTransform)
                building=Selection.activeTransform;
        }
        else buildingName=EditorGUILayout.TextField("New building name",buildingName);
        anchor=(Transform)EditorGUILayout.ObjectField("Placement anchor (optional)",anchor,typeof(Transform),true);
        module=(Module)EditorGUILayout.EnumPopup("Module",module);
        grid=EditorGUILayout.Slider("Snap grid (metres)",grid,.25f,2f);
        localOffset=EditorGUILayout.Vector3Field("Local offset",localOffset);
        if(module==Module.Room)
        {
            roomName=EditorGUILayout.TextField("Room name",roomName);
            roomSize=EditorGUILayout.Vector3Field("Room width / height / depth",roomSize);
            includeCeiling=EditorGUILayout.Toggle("Add ceiling",includeCeiling);
            addDoor=EditorGUILayout.Toggle("South-side doorway",addDoor);
            addWindow=EditorGUILayout.Toggle("North-side window",addWindow);
        }
        else if(module==Module.Door || module==Module.Window || module==Module.Wall)
        {
            side=(Side)EditorGUILayout.EnumPopup("Facing",side);
            if(module==Module.Door) doorWidth=EditorGUILayout.Slider("Door width",doorWidth,1.5f,4f);
            if(module==Module.Window)
            {
                windowWidth=EditorGUILayout.Slider("Window width",windowWidth,1f,4f);
                windowHeight=EditorGUILayout.Slider("Window height",windowHeight,.8f,2.5f);
                windowSill=EditorGUILayout.Slider("Window sill height",windowSill,.6f,2f);
            }
        }
        if(module==Module.Door || module==Module.Room)
        {
            openClip=(AudioClip)EditorGUILayout.ObjectField("Door opening sound",openClip,typeof(AudioClip),false);
            closeClip=(AudioClip)EditorGUILayout.ObjectField("Door closing sound",closeClip,typeof(AudioClip),false);
        }
        if(module==Module.Light)
        {
            lightColor=EditorGUILayout.ColorField("Light color",lightColor);
            lightIntensity=EditorGUILayout.Slider("Intensity",lightIntensity,.2f,8f);
        }
        includeCollider=EditorGUILayout.Toggle("Solid geometry colliders",includeCollider);
        EditorGUILayout.Space();
        if(GUILayout.Button("Add Module (Undo Supported)")) AddModule();
        EditorGUILayout.HelpBox("Each click adds one module. New building: creates a named root. Existing building: adds a separate construction group under the selected building. Nothing is automatically saved. Use standard Unity Transform tools to move modules, beds, props and NPCs.",MessageType.None);
    }

    static Material Mat(string name,Color color,bool emission=false)
    {
        if(!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets","FAHModularBuildingMaterials");
        string path=MaterialFolder+"/"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat) return mat;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) shader=Shader.Find("Standard");
        if(!shader) return null;
        mat=new Material(shader);
        mat.name=name;
        if(mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",color);
        if(mat.HasProperty("_Color")) mat.SetColor("_Color",color);
        if(mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic",.65f);
        if(mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness",.55f);
        if(emission && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor",color*2.5f);
        }
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    static GameObject NewGroup(Transform parent,string name,Vector3 position,Quaternion rotation)
    {
        var go=new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go,"Create modular building component");
        go.transform.SetParent(parent,true);
        go.transform.SetPositionAndRotation(position,rotation);
        return go;
    }

    GameObject Cube(Transform parent,string name,Vector3 pos,Vector3 scale,Material material,bool solid)
    {
        if(scale.x<=.005f || scale.y<=.005f || scale.z<=.005f) return null;
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go,"Create modular building mesh");
        go.name=name;
        go.transform.SetParent(parent,false);
        go.transform.localPosition=pos;
        go.transform.localScale=scale;
        var r=go.GetComponent<Renderer>();
        if(r && material) r.sharedMaterial=material;
        if(!solid) Undo.DestroyObjectImmediate(go.GetComponent<Collider>());
        return go;
    }

    static Vector3 Snap(Vector3 p,float step)
    {
        return new Vector3(Mathf.Round(p.x/step)*step,Mathf.Round(p.y/step)*step,
            Mathf.Round(p.z/step)*step);
    }

    Transform GetContainer()
    {
        if(mode==Mode.ExistingBuilding)
        {
            if(!building || !building.gameObject.scene.IsValid() ||
               building.gameObject.scene!=SceneManager.GetActiveScene())
            {
                EditorUtility.DisplayDialog("Choose an existing building","Select a building root in the active scene first.","OK");
                return null;
            }
            var group=building.Find(GroupName);
            if(group) return group;
            return NewGroup(building,GroupName,building.position,building.rotation).transform;
        }
        var root=GameObject.Find(buildingName);
        if(root && root.scene==SceneManager.GetActiveScene())
        {
            var group=root.transform.Find(GroupName);
            if(group) return group;
            return NewGroup(root.transform,GroupName,root.transform.position,root.transform.rotation).transform;
        }
        Vector3 origin=anchor ? anchor.position : Selection.activeTransform ? Selection.activeTransform.position : Vector3.zero;
        var newRoot=NewGroup(null,string.IsNullOrWhiteSpace(buildingName)?"New Sci-Fi Home":buildingName,origin,
            anchor ? anchor.rotation : Quaternion.identity);
        return NewGroup(newRoot.transform,GroupName,newRoot.transform.position,newRoot.transform.rotation).transform;
    }

    void AddModule()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var container=GetContainer();
        if(!container) return;
        Vector3 origin=anchor ? anchor.position : container.position;
        Quaternion rotation=anchor ? anchor.rotation : container.rotation;
        var p=origin+rotation*Snap(localOffset,grid);
        if(module==Module.Door || module==Module.Window || module==Module.Wall)
            rotation *= Quaternion.Euler(0f,(int)side*90f,0f);
        var group=NewGroup(container,module+" - "+(module==Module.Room?roomName:"Module"),p,rotation);
        var wall=Mat("Brushed_SciFi_Wall",new Color(.13f,.2f,.27f));
        var floor=Mat("Dark_SciFi_Floor",new Color(.045f,.075f,.105f));
        var trim=Mat("Cyan_Edge_Light",new Color(.02f,.8f,1f),true);
        var glass=Mat("Blue_Window_Glass",new Color(.12f,.4f,.58f));
        Vector3 size=new Vector3(Mathf.Max(3f,roomSize.x),Mathf.Max(2.8f,roomSize.y),
            Mathf.Max(3f,roomSize.z));
        if(module==Module.Room)
        {
            Cube(group.transform,"Walkable Floor",new Vector3(0,-.12f,0),
                new Vector3(size.x,.24f,size.z),floor,includeCollider);
            if(includeCeiling) Cube(group.transform,"Ceiling",new Vector3(0,size.y+.1f,0),
                new Vector3(size.x,.2f,size.z),wall,includeCollider);
            WallWithOpening(group.transform,size.x,size.y,-size.z*.5f,0f,
                addDoor ? doorWidth : 0f,addDoor ? doorHeight : 0f,0f,wall);
            WallWithOpening(group.transform,size.x,size.y,size.z*.5f,0f,
                addWindow ? windowWidth : 0f,addWindow ? windowHeight : 0f,
                addWindow ? windowSill : 0f,wall);
            Cube(group.transform,"West Wall",new Vector3(-size.x*.5f,size.y*.5f,0),
                new Vector3(.22f,size.y,size.z),wall,includeCollider);
            Cube(group.transform,"East Wall",new Vector3(size.x*.5f,size.y*.5f,0),
                new Vector3(.22f,size.y,size.z),wall,includeCollider);
            if(addDoor) Door(group.transform,new Vector3(0,0,-size.z*.5f-.15f),trim,wall);
            if(addWindow) Window(group.transform,new Vector3(0,windowSill,size.z*.5f),
                Mathf.Min(windowWidth,size.x-1f),windowHeight,trim,glass);
        }
        else if(module==Module.Door)
            Door(group.transform,Vector3.zero,trim,wall);
        else if(module==Module.Window)
            Window(group.transform,Vector3.zero,windowWidth,windowHeight,trim,glass);
        else if(module==Module.Wall)
            Cube(group.transform,"Wall Panel",new Vector3(0,size.y*.5f,0),
                new Vector3(size.x,size.y,.22f),wall,includeCollider);
        else if(module==Module.Floor || module==Module.Ceiling)
            Cube(group.transform,module.ToString(),new Vector3(0,module==Module.Ceiling?size.y:0,0),
                new Vector3(size.x,.2f,size.z),floor,includeCollider);
        else if(module==Module.Light)
        {
            Cube(group.transform,"Emissive Light Strip",Vector3.zero,new Vector3(2f,.12f,.2f),trim,false);
            var light=Undo.AddComponent<Light>(group);
            light.type=LightType.Point;
            light.color=lightColor;
            light.intensity=lightIntensity;
            light.range=7f;
            light.shadows=LightShadows.None;
        }
        else
        {
            group.name=module==Module.EmptyFurnitureAnchor?"Furniture Placement Anchor":"NPC Home / Routine Anchor";
        }
        EditorSceneManager.MarkSceneDirty(group.scene);
        Selection.activeGameObject=group;
        AssetDatabase.SaveAssets();
    }

    void WallWithOpening(Transform parent,float width,float height,float z,float x,
        float openingWidth,float openingHeight,float sill,Material material)
    {
        if(openingWidth<=0f)
        {
            Cube(parent,"Solid Wall",new Vector3(x,height*.5f,z),
                new Vector3(width,height,.22f),material,includeCollider);
            return;
        }
        openingWidth=Mathf.Min(openingWidth,width-.5f);
        openingHeight=Mathf.Min(openingHeight,height-sill-.2f);
        float sideWidth=(width-openingWidth)*.5f;
        Cube(parent,"Left Wall Segment",new Vector3(x-width*.5f+sideWidth*.5f,height*.5f,z),
            new Vector3(sideWidth,height,.22f),material,includeCollider);
        Cube(parent,"Right Wall Segment",new Vector3(x+width*.5f-sideWidth*.5f,height*.5f,z),
            new Vector3(sideWidth,height,.22f),material,includeCollider);
        if(sill>.01f) Cube(parent,"Under Window",new Vector3(x,sill*.5f,z),
            new Vector3(openingWidth,sill,.22f),material,includeCollider);
        float above=height-sill-openingHeight;
        if(above>.01f) Cube(parent,"Over Opening",new Vector3(x,sill+openingHeight+above*.5f,z),
            new Vector3(openingWidth,above,.22f),material,includeCollider);
    }

    void Door(Transform parent,Vector3 pos,Material trim,Material panel)
    {
        float w=Mathf.Max(1.5f,doorWidth),h=Mathf.Max(2f,doorHeight);
        var door=NewGroup(parent,"Automatic Sci-Fi Sliding Door",parent.TransformPoint(pos),
            parent.rotation);
        Cube(door.transform,"Left Frame",new Vector3(-w*.5f, h*.5f,0),
            new Vector3(.16f,h,.32f),trim,includeCollider);
        Cube(door.transform,"Right Frame",new Vector3(w*.5f,h*.5f,0),
            new Vector3(.16f,h,.32f),trim,includeCollider);
        Cube(door.transform,"Header",new Vector3(0,h,0),
            new Vector3(w+.2f,.17f,.32f),trim,includeCollider);
        float half=w*.5f;
        var left=NewGroup(door.transform,"Left Sliding Panel",
            door.transform.TransformPoint(new Vector3(-half*.5f,h*.5f,0)),door.transform.rotation);
        var right=NewGroup(door.transform,"Right Sliding Panel",
            door.transform.TransformPoint(new Vector3(half*.5f,h*.5f,0)),door.transform.rotation);
        Cube(left.transform,"Left Panel",Vector3.zero,new Vector3(half-.035f,h-.13f,.14f),panel,includeCollider);
        Cube(right.transform,"Right Panel",Vector3.zero,new Vector3(half-.035f,h-.13f,.14f),panel,includeCollider);
        Cube(left.transform,"Cyan Seam",new Vector3(half*.5f-.06f,0,-.1f),
            new Vector3(.07f,h-.25f,.04f),trim,false);
        Cube(right.transform,"Cyan Seam",new Vector3(-half*.5f+.06f,0,-.1f),
            new Vector3(.07f,h-.25f,.04f),trim,false);
        var audio=Undo.AddComponent<AudioSource>(door);
        audio.playOnAwake=false;
        audio.spatialBlend=1f;
        var controller=Undo.AddComponent<FAHModularSlidingDoor>(door);
        controller.leftPanel=left.transform;
        controller.rightPanel=right.transform;
        controller.slideDistance=half;
        controller.openClip=openClip;
        controller.closeClip=closeClip;
    }

    void Window(Transform parent,Vector3 pos,float width,float height,Material trim,Material glass)
    {
        var group=NewGroup(parent,"Sci-Fi Window",parent.TransformPoint(pos),
            parent.rotation);
        Cube(group.transform,"Glass",new Vector3(0,height*.5f,0),
            new Vector3(width,height,.045f),glass,false);
        Cube(group.transform,"Top Frame",new Vector3(0,height,0),
            new Vector3(width+.18f,.1f,.2f),trim,false);
        Cube(group.transform,"Bottom Frame",Vector3.zero,
            new Vector3(width+.18f,.1f,.2f),trim,false);
        for(int s=-1;s<=1;s+=2)
            Cube(group.transform,"Side Frame",new Vector3(s*width*.5f,height*.5f,0),
                new Vector3(.1f,height,.2f),trim,false);
    }
}
#endif
