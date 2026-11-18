using FarAwayHome.Gameplay;
using FarAwayHome.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Use = FarAwayHome.World.CinderExchangeInteraction.Use;

public static class CinderExchangeBuilder
{
    const string RootName = "Cinder Exchange District";
    const string Folder = "Assets/Cinder Exchange";
    static Material road, curb, wall, trim, glass, rust, mint, amber, white, dark, red, green;
    static AudioClip radioClip;

    [MenuItem("Tools/Far Away Home/World/Build Cinder Exchange")]
    public static void Build()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Main_Scene.unity" || EditorApplication.isPlaying)
        {
            Debug.LogError("Open Main_Scene in Edit mode to build Cinder Exchange.");
            return;
        }
        foreach (var rootObject in scene.GetRootGameObjects())
            if (rootObject.name == RootName) { Selection.activeGameObject = rootObject; return; }

        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (!lit) { Debug.LogError("Missing URP Lit shader."); return; }
        road = Material(lit, "Carbon Asphalt", new Color(.095f,.10f,.115f), .16f);
        curb = Material(lit, "Pavement", new Color(.32f,.29f,.25f), .25f);
        wall = Material(lit, "Warm Cement", new Color(.36f,.31f,.26f), .29f);
        trim = Material(lit, "Oxide Steel", new Color(.16f,.19f,.20f), .56f);
        glass = Material(lit, "Tinted Panels", new Color(.12f,.25f,.29f), .83f);
        rust = Material(lit, "Enamel Terracotta", new Color(.46f,.18f,.08f), .39f);
        dark = Material(lit, "Carbon Black", new Color(.048f,.06f,.068f), .38f);
        mint = Material(lit, "Aqua Signal", new Color(.16f,.76f,.70f), .47f, .65f);
        amber = Material(lit, "Amber Signal", new Color(1f,.56f,.13f), .41f, .65f);
        red = Material(lit, "Red Signal", new Color(.96f,.14f,.08f), .35f, .8f);
        green = Material(lit, "Green Signal", new Color(.20f,.93f,.16f), .35f, .8f);
        white = Material(lit, "Ivory Paint", new Color(.78f,.76f,.65f), .23f);
        radioClip = AssetDatabase.LoadAssetAtPath<AudioClip>(
            "Assets/Far Away Home Soundtracks/Music/08_Orbital_Command/Safe_area_Loop.wav");

        var root = Group(null, RootName, new Vector3(146f,-11.94f,-69f));
        Undo.RegisterCreatedObjectUndo(root.gameObject,"Build Cinder Exchange");
        root.gameObject.AddComponent<CinderExchangeInteraction>().DistrictInput = true;
        BuildStreets(root);
        Building(root,"Aster Relay House","Shortwave / lodging",new Vector3(0,.11f,-11.5f),mint,false);
        Building(root,"Brineworks Clinic","Water recovery / rest",new Vector3(0,.11f,11.5f),amber,true);
        var board=Group(root,"Cinder Exchange street directory",new Vector3(-9,0,-16));
        board.localRotation=Quaternion.Euler(0,90,0);
        Box(board,"Directory",new Vector3(0,2.3f,0),new Vector3(4.4f,1.55f,.20f),dark);
        Box(board,"Directory edge",new Vector3(0,3.02f,-.12f),new Vector3(4.2f,.08f,.06f),amber,false);
        Sign(board,new Vector3(0,2.58f,-.12f),"CINDER EXCHANGE",.20f,new Color(1f,.72f,.4f));
        Sign(board,new Vector3(0,2.14f,-.12f),"ASTER RELAY  /  BRINEWORKS",.105f,Color.white);

        Selection.activeGameObject=root.gameObject;
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Cinder Exchange built. Two street entries, two buildings, four playable floors.");
    }

    [MenuItem("Tools/Far Away Home/World/Update Cinder Exchange Streets")]
    public static void UpdateStreets()
    {
        var scene = SceneManager.GetActiveScene();
        var district = GameObject.Find(RootName);
        if (scene.path != "Assets/Main_Scene.unity" || !district || EditorApplication.isPlaying)
        {
            Debug.LogError("Open Main_Scene in Edit mode with Cinder Exchange installed.");
            return;
        }

        LoadStreetMaterials();
        if (!CinderRelayAvenue.FindTerrain())
        {
            Debug.LogError("Cannot locate the Mars terrain collider.");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Update Cinder Exchange streets");
        var oldStreets = district.transform.Find("Street Network");
        if (oldStreets) Undo.DestroyObjectImmediate(oldStreets.gameObject);
        var streets = BuildStreets(district.transform);
        Undo.RegisterCreatedObjectUndo(streets.gameObject, "Build Relay Avenue");
        CinderSinterBypass.OpenJunctions(district.transform);
        AssetDatabase.SaveAssets();
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = streets.gameObject;
    }

    static void LoadStreetMaterials()
    {
        road = Read("Carbon Asphalt"); curb = Read("Pavement"); trim = Read("Oxide Steel");
        dark = Read("Carbon Black"); mint = Read("Aqua Signal"); amber = Read("Amber Signal");
        red = Read("Red Signal"); green = Read("Green Signal"); white = Read("Ivory Paint");
        Material Read(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/Materials/{name}.mat");
    }

    static Transform BuildStreets(Transform root)
    {
        var streets = Group(root,"Street Network",Vector3.zero);
        CinderRelayAvenue.Build(streets, road, curb, amber, white);
        Street(streets,new Vector3(-3,0,-23),46,false).name = "Switchyard Lane";
        foreach (int x in new[]{-21,15})
        {
            Street(streets,new Vector3(x,0,0),36,true).name =
                x < 0 ? "Aster Street" : "Brine Street";
            float outside = x + Mathf.Sign(x) * 6;
            float inside = x - Mathf.Sign(x) * 6;
            Box(streets,"Outer sidewalk",new Vector3(outside,-.04f,0),new Vector3(2f,.28f,36),curb);
            // Break the west inner curb around the existing elevated-road column.
            if (x < 0)
            {
                Box(streets,"Aster sidewalk south",new Vector3(inside,-.04f,-13),new Vector3(2f,.28f,10),curb);
                Box(streets,"Aster sidewalk north",new Vector3(inside,-.04f,6.5f),new Vector3(2f,.28f,23),curb);
            }
            else
            {
                Box(streets,"Brine sidewalk south",new Vector3(inside,-.04f,-10),new Vector3(2f,.28f,16),curb);
                Box(streets,"Brine sidewalk north",new Vector3(inside,-.04f,10),new Vector3(2f,.28f,16),curb);
            }
            for(int z=-13;z<=13;z+=13)
                Lamp(streets,new Vector3(outside,0,z));
            Signal(streets,new Vector3(x+6,0,28.9f),90,false);
            Signal(streets,new Vector3(x-6,0,17),180,true);
            var sign = Group(streets,"Junction directions",new Vector3(x+6.4f,0,16.5f));
            Box(sign,"Pole",new Vector3(0,1.3f,0),new Vector3(.1f,2.6f,.1f),trim);
            Box(sign,"Backing",new Vector3(0,2.6f,0),new Vector3(2.3f,.43f,.1f),dark,false);
            Sign(sign,new Vector3(0,2.6f,-.06f),x<0?"ASTER STREET":"BRINE STREET",.105f,Color.white);
        }

        foreach (int z in new[]{-23,23})
        {
            for(int i=-4;i<=4;i++)
                Box(streets,"Pedestrian crossing",new Vector3(-7,.012f,z+i*1.05f),
                    new Vector3(2.2f,.02f,.55f),white,false);
            Box(streets,"Frontage sidewalk",new Vector3(-3,-.04f,z-Mathf.Sign(z)*6),
                new Vector3(24,.28f,2),curb);
        }
        Box(streets,"Relay Walk",new Vector3(-7,-.145f,0),new Vector3(2.6f,.49f,36),curb);
        foreach (float z in new[]{-11.5f,11.5f})
            Box(streets,"Route from Aster Street to entrance",new Vector3(-11,-.148f,z),new Vector3(8,.49f,2.2f),curb);
        Box(streets,"Clinic forecourt",new Vector3(-3.7f,-.15f,0),new Vector3(4.2f,.48f,4.6f),curb);
        Box(streets,"Parking and loading court",new Vector3(3.2f,-.16f,0),new Vector3(9.6f,.45f,6.8f),road);
        Box(streets,"Driveway to Brine Street",new Vector3(9.35f,-.18f,0),new Vector3(2.7f,.43f,3.8f),road);
        for(int x=-1;x<=6;x+=3)
            Box(streets,"Parking stripe",new Vector3(x,.076f,0),new Vector3(.08f,.02f,5.7f),white,false);
        foreach (float z in new[]{-10.5f,10.5f})
        {
            Box(streets,"Protected bike path",new Vector3(7.6f,-.16f,z),new Vector3(1.45f,.47f,13),trim);
            for(int i=-4;i<=4;i+=2)
                Box(streets,"Cycle route marking",new Vector3(7.6f,.083f,z+i),new Vector3(.10f,.02f,.9f),mint,false);
        }
        for(int i=0;i<3;i++)
        {
            var rack=Group(streets,"Bike rack",new Vector3(-5+i*.65f,.1f,1.45f));
            Box(rack,"Upright",new Vector3(0,.34f,-.35f),new Vector3(.09f,.68f,.09f),trim);
            Box(rack,"Upright",new Vector3(0,.34f,.35f),new Vector3(.09f,.68f,.09f),trim);
            Box(rack,"Rack rail",new Vector3(0,.68f,0),new Vector3(.09f,.09f,.78f),trim);
        }
        return streets;
    }

    static Transform Street(Transform p,Vector3 center,float length,bool northSouth)
    {
        var group=Group(p,"Two-way carriageway",center);
        if(northSouth) group.localRotation=Quaternion.Euler(0,90,0);
        Box(group,"Road surface",new Vector3(0,-.31f,0),new Vector3(length,.62f,10),road);
        for(float x=-length/2+3;x<length/2-2;x+=4)
            Box(group,"Center dash",new Vector3(x,.006f,0),new Vector3(1.6f,.012f,.10f),amber,false);
        foreach(int side in new[]{-1,1})
            Box(group,"Edge line",new Vector3(0,.006f,side*4.84f),new Vector3(length,.012f,.08f),white,false);
        return group;
    }

    static void Signal(Transform p,Vector3 at,float yaw,bool side)
    {
        var signal=Group(p,"Timed traffic signal",at);
        signal.localRotation=Quaternion.Euler(0,yaw,0);
        Box(signal,"Signal post",new Vector3(0,1.5f,0),new Vector3(.15f,3,.15f),trim);
        Box(signal,"Signal housing",new Vector3(0,2.9f,0),new Vector3(.31f,.85f,.25f),dark);
        var controller=signal.gameObject.AddComponent<CinderExchangeTraffic>();
        controller.SideStreet=side;
        controller.Lamps=new GameObject[3];
        var colors=new[]{red,amber,green};
        for(int i=0;i<3;i++)
        {
            controller.Lamps[i]=Box(signal,"Signal lens",new Vector3(0,3.15f-i*.25f,-.14f),
                new Vector3(.18f,.18f,.07f),colors[i],false);
            controller.Lamps[i].SetActive(i==(side?0:2));
        }
    }

    static void Lamp(Transform p, Vector3 at)
    {
        var lamp=Group(p,"Streetlight",at);
        Box(lamp,"Pole",new Vector3(0,2.25f,0),new Vector3(.12f,4.5f,.12f),trim);
        Box(lamp,"Luminaire",new Vector3(0,4.46f,0),new Vector3(.7f,.1f,.33f),amber,false);
        var light=Group(lamp,"Lamp light",new Vector3(0,4.36f,0)).gameObject.AddComponent<Light>();
        light.type=LightType.Point; light.range=8; light.intensity=2; light.shadows=LightShadows.None;
        light.color=new Color(1f,.77f,.49f);
    }

    static void Building(Transform p,string name,string subtitle,Vector3 at,Material accent,bool clinic)
    {
        var b=Group(p,name,at);
        b.localRotation=Quaternion.Euler(0,90,0);
        const float width=10, depth=12, level=3.4f;
        for(int f=0;f<2;f++)
        {
            var room=Group(b,$"Floor {f+1}",new Vector3(0,f*level,0));
            Box(room,"Slab",new Vector3(0,-.12f,0),new Vector3(width,.24f,depth),f==0?curb:trim);
            Box(room,"Rear wall",new Vector3(0,1.68f,5.9f),new Vector3(width,3.36f,.2f),wall);
            foreach (int side in new[]{-1,1})
            {
                Box(room,"Side wall",new Vector3(side*4.9f,1.68f,0),new Vector3(.2f,3.36f,depth),wall);
                Box(room,"Street facade",new Vector3(side*3.1f,1.68f,-5.9f),new Vector3(3.8f,3.36f,.2f),f==0?rust:glass);
            }
            if(f==0) Door(room,new Vector3(0,0,-5.9f),accent);
            else Box(room,"Facade center",new Vector3(0,1.68f,-5.9f),new Vector3(2.4f,3.36f,.2f),glass);
            Box(room,"Door header",new Vector3(0,2.88f,-5.9f),new Vector3(2.4f,.96f,.24f),wall);
            Box(room,"Interior partition",new Vector3(-3.1f,1.58f,1.5f),new Vector3(3.8f,3.16f,.18f),wall);
            Box(room,"Interior partition",new Vector3(3.1f,1.58f,1.5f),new Vector3(3.8f,3.16f,.18f),wall);
            Box(room,"Interior header",new Vector3(0,2.83f,1.5f),new Vector3(2.4f,.66f,.18f),wall);
            Door(room,new Vector3(0,0,1.5f),accent);
            Box(room,"Interior light strip",new Vector3(0,3.16f,-2f),new Vector3(4.4f,.06f,.20f),accent,false);
            var light=Group(room,"Interior fill",new Vector3(0,2.85f,-1)).gameObject.AddComponent<Light>();
            light.type=LightType.Point;light.range=10;light.intensity=2.3f;light.shadows=LightShadows.None;
            if(f==0)
            {
                Fixture(room,"District radio",Use.Radio,new Vector3(clinic?3.25f:-3.25f,1,-2.8f),new Vector3(.68f,.34f,.31f),trim,accent);
                Fixture(room,"Citycast TV",Use.Television,new Vector3(clinic?-3.6f:3.6f,1.4f,-4.9f),new Vector3(1.55f,.86f,.17f),dark,accent);
                Fixture(room,"Toilet",Use.Toilet,new Vector3(3.65f,.33f,4.5f),new Vector3(.58f,.66f,.72f),white,accent);
                Fixture(room,"Shower",Use.Shower,new Vector3(-3.75f,.56f,4.4f),new Vector3(.88f,1.12f,.88f),glass,accent);
            }
            else
            {
                Fixture(room,"Rest bed",Use.Bed,new Vector3(clinic?2.55f:-2.55f,.26f,3.75f),new Vector3(1.5f,.52f,2.45f),accent,white);
                Box(room,"Bed pillow",new Vector3(clinic?2.55f:-2.55f,.55f,4.61f), new Vector3(.95f,.13f,.43f),white,false);
                Fixture(room,"District radio",Use.Radio,new Vector3(3.25f,1,-2.8f),new Vector3(.68f,.34f,.31f),trim,accent);
            }
            float targetY = f==0 ? level : 0f;
            var entry=Group(b,"Lift landing "+(f==0?"upper":"ground"),new Vector3(2.6f,targetY+.04f,-.8f));
            var button=Fixture(room,"Lift call panel",Use.Lift,new Vector3(3.62f,1.1f,.85f),new Vector3(.6f,.75f,.14f),trim,accent);
            button.Destination=entry;
            Sign(room,new Vector3(3.62f,1.76f,.77f),f==0?"LIFT 02":"LIFT 01",.12f,Color.white);
        }
        var billboard=Group(b,"Rooftop billboard",new Vector3(0,8.02f,-4.8f));
        Box(billboard,"Weatherproof housing",Vector3.zero,new Vector3(7.9f,1.66f,.25f),dark);
        Box(billboard,"Signal line",new Vector3(0,-.62f,-.15f),new Vector3(7.4f,.08f,.04f),accent,false);
        Sign(billboard,new Vector3(0,.28f,-.15f),clinic?"RECLAIM EVERY DROP":"SIGNAL THROUGH THE STORM",.195f,Color.white);
        Sign(billboard,new Vector3(0,-.22f,-.15f),clinic?"BRINEWORKS  /  CINDER WATER CO-OP":"ASTER FM  /  COLONY SHORTWAVE",.12f,Color.white);
        for (int i=-3;i<=3;i+=6) Box(billboard,"Roof mount",new Vector3(i,-1.2f,0),new Vector3(.19f,2.4f,.22f),trim);
        Box(b,"Roof",new Vector3(0,6.86f,0),new Vector3(10.35f,.35f,12.35f),trim);
        Box(b,"Front canopy",new Vector3(0,3.18f,-6.55f),new Vector3(8,.22f,1.48f),trim);
        Box(b,"Canopy lighting",new Vector3(0,3.08f,-7.24f),new Vector3(7.8f,.075f,.07f),accent,false);
        Sign(b,new Vector3(0,3.9f,-6.04f),name.ToUpperInvariant(),.21f,Color.white);
        Sign(b,new Vector3(0,3.55f,-6.04f),subtitle.ToUpperInvariant(),.12f,Color.white);
        for(int i=-4;i<=4;i+=2)
        {
            Box(b,"Front pilaster",new Vector3(i,5,-6.04f),new Vector3(.14f,2.1f,.16f),trim,false);
            Box(b,"Upper mullion",new Vector3(i,5.7f,-6.14f),new Vector3(1.2f,.08f,.08f),accent,false);
        }
    }

    static void Door(Transform parent,Vector3 at,Material accent)
    {
        var d=Group(parent,"Sliding door",at);
        var use=d.gameObject.AddComponent<CinderExchangeInteraction>();
        use.Kind=Use.Door;
        use.Panel=Box(d,"Door panel",new Vector3(0,1.18f,0),new Vector3(2.38f,2.36f,.13f),trim);
        Box(d,"Manual door control",new Vector3(1.36f,1.12f,0),new Vector3(.22f,.41f,.45f),accent);
    }

    static CinderExchangeInteraction Fixture(Transform parent,string name,Use kind,Vector3 at,Vector3 size,Material material,Material accent)
    {
        var f=Group(parent,name,at);
        var use=f.gameObject.AddComponent<CinderExchangeInteraction>();
        use.Kind=kind;
        Box(f,"Housing",Vector3.zero,size,material);
        if(kind==Use.Radio || kind==Use.Television || kind==Use.Shower)
        {
            var display=Group(f,"Active feedback",Vector3.zero);
            use.ActiveVisual=display.gameObject;
            if(kind==Use.Shower)
            {
                for(int i=0;i<8;i++)
                    Box(display,"Shower stream",new Vector3((i%4-1.5f)*.13f,.88f,(i/4-.5f)*.19f),
                        new Vector3(.018f,1.6f,.018f),accent,false);
            }
            else
            {
                Box(display,"Screen",new Vector3(0,.02f,-size.z*.5f-.022f),new Vector3(size.x*.88f,size.y*.8f,.025f),accent,false);
                Sign(display,new Vector3(0,.02f,-size.z*.5f-.039f),kind==Use.Television?"MARS CITYCAST":"ASTER FM",
                    kind==Use.Television?.12f:.071f,Color.black);
            }
            display.gameObject.SetActive(false);
        }
        if(kind==Use.Radio && radioClip)
        {
            use.Speaker=f.gameObject.AddComponent<AudioSource>();
            use.Speaker.clip=radioClip; use.Speaker.playOnAwake=false;use.Speaker.loop=true;
            use.Speaker.spatialBlend=1;use.Speaker.maxDistance=7;use.Speaker.volume=.24f;
        }
        return use;
    }

    static void Sign(Transform p,Vector3 at,string words,float size,Color color)
    {
        var label=Group(p,words,at).gameObject.AddComponent<TextMesh>();
        label.text=words;label.characterSize=size;label.fontSize=80;
        label.anchor=TextAnchor.MiddleCenter;label.alignment=TextAlignment.Center;label.color=color;
    }

    static Transform Group(Transform parent,string name,Vector3 local)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition=local;
        return t;
    }

    static GameObject Box(Transform parent,string name,Vector3 at,Vector3 size,Material material,bool solid=true)
    {
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);
        o.name=name; o.transform.SetParent(parent,false);
        o.transform.localPosition=at;o.transform.localScale=size;
        o.GetComponent<MeshRenderer>().sharedMaterial=material;
        if(!solid) Object.DestroyImmediate(o.GetComponent<BoxCollider>());
        if (name == "Road surface" || name == "Parking and loading court" || name == "Driveway to Brine Street")
            o.AddComponent<CinderRoadSurface>();
        o.isStatic=solid && name!="Door panel";
        return o;
    }

    static Material Material(Shader shader,string name,Color color,float smooth,float emission=0)
    {
        const string destination=Folder+"/Materials";
        if(!AssetDatabase.IsValidFolder(destination)) AssetDatabase.CreateFolder(Folder,"Materials");
        string path=destination+"/"+name+".mat";
        var asset=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(asset) return asset;
        asset=new Material(shader);
        asset.SetColor("_BaseColor",color);asset.SetFloat("_Smoothness",smooth);
        if(emission>0){asset.EnableKeyword("_EMISSION");asset.SetColor("_EmissionColor",color*emission);}
        AssetDatabase.CreateAsset(asset,path);
        return asset;
    }
}
