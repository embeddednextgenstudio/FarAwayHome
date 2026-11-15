#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>One-click standalone, furnished, playable modular buildings.</summary>
public sealed class FAHReadyMadeSciFiBuildings : EditorWindow
{
    enum Preset { PlayerHome, ApartmentBlock, StreetShop }
    Preset preset = Preset.PlayerHome;
    Transform placement;
    AudioClip doorOpen, doorClose;
    bool addInteriorLights = true;
    bool addFurniture = true;
    const string Folder = "Assets/FAHReadyMadeBuildingMaterials";

    [MenuItem("Tools/Far Away Home/World/Buildings/Create Ready-Made Sci-Fi Building")]
    static void Open() => GetWindow<FAHReadyMadeSciFiBuildings>("Ready-Made Buildings");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Create a COMPLETE standalone building with real entrances and windows, rooms, automatic doors, and furnishings. Does not alter existing buildings, NPCs, roads or your bed.",MessageType.Info);
        preset=(Preset)EditorGUILayout.EnumPopup("Building preset",preset);
        placement=(Transform)EditorGUILayout.ObjectField("Placement anchor (optional)",placement,typeof(Transform),true);
        doorOpen=(AudioClip)EditorGUILayout.ObjectField("Door opening sound (optional)",doorOpen,typeof(AudioClip),false);
        doorClose=(AudioClip)EditorGUILayout.ObjectField("Door closing sound (optional)",doorClose,typeof(AudioClip),false);
        addInteriorLights=EditorGUILayout.Toggle("Interior lights",addInteriorLights);
        addFurniture=EditorGUILayout.Toggle("Built-in furniture",addFurniture);
        if(GUILayout.Button("Create Complete Building")) Create();
        EditorGUILayout.HelpBox("Builds near the anchor or selected scene object. Place on clear terrain in Edit Mode. Use Undo if the placement is unsuitable. No scene auto-save.",MessageType.None);
    }

    static Material Mat(string name,Color color,bool glow=false)
    {
        if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","FAHReadyMadeBuildingMaterials");
        string path=Folder+"/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m) return m;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!shader) shader=Shader.Find("Standard");
        if(!shader) return null;
        m=new Material(shader) { name=name };
        if(m.HasProperty("_BaseColor")) m.SetColor("_BaseColor",color);
        if(m.HasProperty("_Color")) m.SetColor("_Color",color);
        if(m.HasProperty("_Metallic")) m.SetFloat("_Metallic",.55f);
        if(m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness",.55f);
        if(glow && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor",color*2.4f);
        }
        AssetDatabase.CreateAsset(m,path);
        return m;
    }

    static Transform Group(Transform parent,string name,Vector3 pos)
    {
        var o=new GameObject(name);
        Undo.RegisterCreatedObjectUndo(o,"Create ready-made building");
        o.transform.SetParent(parent,false);
        o.transform.localPosition=pos;
        return o.transform;
    }

    static void Box(Transform parent,string name,Vector3 pos,Vector3 scale,Material mat,bool solid=true)
    {
        if(scale.x<=.001f || scale.y<=.001f || scale.z<=.001f) return;
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(o,"Create building part");
        o.name=name;
        o.transform.SetParent(parent,false);
        o.transform.localPosition=pos;
        o.transform.localScale=scale;
        var renderer=o.GetComponent<Renderer>();
        if(renderer && mat) renderer.sharedMaterial=mat;
        if(!solid) Undo.DestroyObjectImmediate(o.GetComponent<Collider>());
    }

    static void OpeningWall(Transform parent,string name,float width,float height,float z,
        float holeWidth,float holeBottom,float holeHeight,Material wall,float holeCenter=0f)
    {
        var g=Group(parent,name,Vector3.zero);
        holeCenter=Mathf.Clamp(holeCenter,-width*.5f+holeWidth*.5f+.25f,width*.5f-holeWidth*.5f-.25f);
        float leftWidth=(width-holeWidth)*.5f+holeCenter;
        float rightWidth=(width-holeWidth)*.5f-holeCenter;
        Box(g,"Left Solid Wall",new Vector3(-width*.5f+leftWidth*.5f,height*.5f,z),
            new Vector3(leftWidth,height,.22f),wall);
        Box(g,"Right Solid Wall",new Vector3(width*.5f-rightWidth*.5f,height*.5f,z),
            new Vector3(rightWidth,height,.22f),wall);
        if(holeBottom>.01f)
            Box(g,"Under Opening",new Vector3(holeCenter,holeBottom*.5f,z),
                new Vector3(holeWidth,holeBottom,.22f),wall);
        float upper=height-holeBottom-holeHeight;
        if(upper>.01f)
            Box(g,"Over Opening",new Vector3(holeCenter,holeBottom+holeHeight+upper*.5f,z),
                new Vector3(holeWidth,upper,.22f),wall);
    }

    static void Window(Transform parent,Vector3 pos,float width,float height,Material glass,Material neon)
    {
        var g=Group(parent,"Recessed Sci-Fi Window",pos);
        Box(g,"Glass",new Vector3(0,height*.5f,0),new Vector3(width,height,.05f),glass,false);
        Box(g,"Top Cyan Trim",new Vector3(0,height,0),new Vector3(width+.12f,.08f,.18f),neon,false);
        Box(g,"Bottom Cyan Trim",Vector3.zero,new Vector3(width+.12f,.08f,.18f),neon,false);
        for(int s=-1;s<=1;s+=2)
            Box(g,"Side Metal Trim",new Vector3(s*width*.5f,height*.5f,0),
                new Vector3(.1f,height,.18f),neon,false);
    }

    static void Door(Transform parent,Vector3 pos,float width,float height,
        Material panel,Material neon,AudioClip open,AudioClip close)
    {
        var g=Group(parent,"Automatic Sci-Fi Door",pos);
        Box(g,"Door Header",new Vector3(0,height+.07f,0),
            new Vector3(width+.24f,.16f,.35f),neon,false);
        Box(g,"Left Jamb",new Vector3(-width*.5f,height*.5f,0),
            new Vector3(.14f,height,.34f),neon);
        Box(g,"Right Jamb",new Vector3(width*.5f,height*.5f,0),
            new Vector3(.14f,height,.34f),neon);
        var left=Group(g,"Left Moving Panel",new Vector3(-width*.25f,height*.5f,0));
        var right=Group(g,"Right Moving Panel",new Vector3(width*.25f,height*.5f,0));
        Box(left,"Left Armor",Vector3.zero,new Vector3(width*.5f-.06f,height-.14f,.15f),panel);
        Box(right,"Right Armor",Vector3.zero,new Vector3(width*.5f-.06f,height-.14f,.15f),panel);
        Box(left,"Left Neon Seam",new Vector3(width*.25f-.08f,0,-.1f),
            new Vector3(.06f,height-.3f,.05f),neon,false);
        Box(right,"Right Neon Seam",new Vector3(-width*.25f+.08f,0,-.1f),
            new Vector3(.06f,height-.3f,.05f),neon,false);
        var source=Undo.AddComponent<AudioSource>(g.gameObject);
        source.playOnAwake=false;
        source.spatialBlend=1f;
        var behavior=Undo.AddComponent<FAHModularSlidingDoor>(g.gameObject);
        behavior.leftPanel=left;
        behavior.rightPanel=right;
        behavior.slideDistance=width*.5f;
        behavior.openClip=open;
        behavior.closeClip=close;
        behavior.triggerDistance=4f;
    }

    static void LightAt(Transform parent,Vector3 pos,Color color,float intensity)
    {
        var g=Group(parent,"Interior Light",pos);
        var light=Undo.AddComponent<Light>(g.gameObject);
        light.type=LightType.Point;
        light.color=color;
        light.intensity=intensity;
        light.range=7f;
        light.shadows=LightShadows.None;
    }

    static void Furnish(Transform root,Material furniture,Material fabric,Material neon,Preset type)
    {
        // Left: private bedroom. Right: lounge or retail area.
        var bedroom=Group(root,"Bedroom Furniture",new Vector3(-3.1f,0,1.8f));
        Box(bedroom,"Bed Frame",new Vector3(0,.35f,0),new Vector3(2.1f,.5f,3.1f),furniture);
        Box(bedroom,"Mattress",new Vector3(0,.65f,0),new Vector3(1.9f,.18f,2.85f),fabric);
        Box(bedroom,"Pillow",new Vector3(0,.78f,1.05f),new Vector3(1.3f,.15f,.5f),fabric);
        Box(bedroom,"Bedside Cabinet",new Vector3(1.6f,.55f,.8f),new Vector3(.65f,1.1f,.7f),furniture);
        Box(bedroom,"Bedside Glow",new Vector3(1.6f,1.15f,.8f),new Vector3(.48f,.08f,.48f),neon,false);
        var lounge=Group(root,type==Preset.StreetShop?"Shop Interior":"Living Area",new Vector3(3.1f,0,1.5f));
        if(type==Preset.StreetShop)
        {
            Box(lounge,"Shop Counter",new Vector3(0,.65f,0),new Vector3(3f,1.3f,.85f),furniture);
            Box(lounge,"Counter Light",new Vector3(0,1.35f,-.44f),new Vector3(2.8f,.08f,.08f),neon,false);
            for(int i=0;i<3;i++)
                Box(lounge,"Display Shelf "+i,new Vector3(2f,.65f+i*.8f,1.7f),
                    new Vector3(.75f,.12f,2.2f),furniture);
        }
        else
        {
            Box(lounge,"Sofa",new Vector3(0,.55f,1.2f),new Vector3(2.9f,1.1f,1.1f),fabric);
            Box(lounge,"Coffee Table",new Vector3(0,.42f,-.4f),new Vector3(1.7f,.35f,.9f),furniture);
            Box(lounge,"Wall Screen",new Vector3(0,1.75f,-2.8f),new Vector3(2.8f,1.5f,.12f),neon,false);
        }
        Group(root,"NPC Home Anchor (assign NPC manually)",new Vector3(-2.7f,0,2.3f));
        Group(root,"Furniture Placement Anchor",new Vector3(2.7f,0,2.3f));
    }

    void Create()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Edit Mode required","Exit Play Mode first.","OK");
            return;
        }
        if(!AssetDatabase.LoadAssetAtPath<MonoScript>(
            "Assets/FPS/Scripts/Gameplay/FAHModularSlidingDoor.cs"))
        {
            EditorUtility.DisplayDialog("Door script missing",
                "Merge Building Constructor V1 first (PR #179), which supplies FAHModularSlidingDoor.","OK");
            return;
        }
        Vector3 pos=placement ? placement.position :
            Selection.activeTransform ? Selection.activeTransform.position : Vector3.zero;
        Quaternion rot=placement ? placement.rotation : Quaternion.identity;
        string name=preset==Preset.PlayerHome?"FAH_ReadyMade_PlayerHome":
            preset==Preset.ApartmentBlock?"FAH_ReadyMade_ApartmentBlock":"FAH_ReadyMade_StreetShop";
        var root=Group(null,name,Vector3.zero);
        root.position=pos;
        root.rotation=rot;
        var wall=Mat("Titanium Wall",new Color(.09f,.13f,.2f));
        var dark=Mat("Graphite Floor",new Color(.045f,.065f,.09f));
        var panel=Mat("Sliding Door Armor",new Color(.13f,.19f,.26f));
        var glass=Mat("Tinted Window Glass",new Color(.12f,.35f,.5f));
        var cyan=Mat("Electric Cyan",new Color(.03f,.85f,1f),true);
        var amber=Mat("Amber Accent",new Color(1f,.38f,.08f),true);
        var fabric=Mat("Furniture Upholstery",new Color(.2f,.24f,.38f));
        int floors=preset==Preset.ApartmentBlock?3:1;
        for(int level=0;level<floors;level++)
        {
            var floorRoot=Group(root,"Level "+(level+1),new Vector3(0,level*4f,0));
            float w=14f,d=12f,h=3.7f;
            Box(floorRoot,"Walkable Floor",new Vector3(0,-.15f,0),
                new Vector3(w,.3f,d),dark);
            Box(floorRoot,"Solid Roof",new Vector3(0,h+.12f,0),
                new Vector3(w+.3f,.25f,d+.3f),wall);
            // Front door is a REAL gap in the structural wall.
            // The street entrance leads directly into the RIGHT-hand living/shop area.
            // Offset the structural opening and door together, away from the bedroom partition.
            const float entranceX = 3.5f;
            OpeningWall(floorRoot,"Front Wall With Entrance",w,h,-d*.5f,2.8f,0f,3.1f,wall,entranceX);
            Door(floorRoot,new Vector3(entranceX,0,-d*.5f),2.8f,3.1f,panel,cyan,doorOpen,doorClose);
            OpeningWall(floorRoot,"Rear Wall With Window",w,h,d*.5f,3.2f,1.15f,1.65f,wall);
            Window(floorRoot,new Vector3(0,1.15f,d*.5f),3.2f,1.65f,glass,cyan);
            Box(floorRoot,"West Wall",new Vector3(-w*.5f,h*.5f,0),
                new Vector3(.25f,h,d),wall);
            Box(floorRoot,"East Wall",new Vector3(w*.5f,h*.5f,0),
                new Vector3(.25f,h,d),wall);
            // The bedroom is on the LEFT; the lounge/shop is on the RIGHT.
            // Interior doorway is farther toward the REAR, not directly in line with the street entrance.
            const float bedroomDoorZ = 2f;
            OpeningWall(floorRoot,"Bedroom Partition",d,h,0f,2.5f,0f,2.9f,wall,-bedroomDoorZ);
            // The partition is rotated so it divides left/right halves.
            var partition=floorRoot.Find("Bedroom Partition");
            if(partition)
            {
                partition.localRotation=Quaternion.Euler(0,90f,0);
                // OpeningWall generates world-local Z offsets; rotation maps them to X.
            }
            var interiorDoor=Group(floorRoot,"Bedroom Door Orientation",new Vector3(0,0,bedroomDoorZ));
            interiorDoor.localRotation=Quaternion.Euler(0,90f,0);
            Door(interiorDoor,Vector3.zero,2.5f,2.9f,panel,cyan,doorOpen,doorClose);
            if(addFurniture) Furnish(floorRoot,wall,fabric,amber,preset);
            if(addInteriorLights)
            {
                LightAt(floorRoot,new Vector3(-3f,3.2f,0),new Color(.5f,.8f,1f),2.5f);
                LightAt(floorRoot,new Vector3(3f,3.2f,0),new Color(1f,.65f,.4f),2.2f);
            }
            for(int x=-1;x<=1;x++)
            {
                Box(floorRoot,"Front Facade Accent "+x,
                    new Vector3(x*4.1f,h-.25f,-d*.5f-.18f),
                    new Vector3(2.5f,.08f,.12f),x==0?amber:cyan,false);
            }
        }
        if(floors>1)
        {
            // External decks and visual access ramps. Inspect and adjust ramp landings in Scene view.
            for(int level=1;level<floors;level++)
            {
                float y=level*4f;
                Box(root,"Upper Floor Access Deck "+level,new Vector3(0,y-.13f,-7.3f),
                    new Vector3(15f,.25f,2.5f),dark);
                var ramp=Group(root,"Access Ramp "+level,new Vector3(-8f,y-2f,-8.6f));
                ramp.localRotation=Quaternion.Euler(0,0,-25f);
                Box(ramp,"Solid Ramp",Vector3.zero,new Vector3(9f,.28f,2.2f),dark);
            }
        }
        Box(root,"Roof Neon Crest",new Vector3(0,floors*4f-.05f,-5.8f),
            new Vector3(8f,.12f,.16f),cyan,false);
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeTransform=root;
        AssetDatabase.SaveAssets();
        Debug.Log("[FAH] Created ready-made "+preset+" with functional entrances, windows, interior rooms, furnishings and lights. Scene not saved.",root);
    }
}
#endif
