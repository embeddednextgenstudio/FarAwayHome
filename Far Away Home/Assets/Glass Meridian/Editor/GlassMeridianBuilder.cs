using System.Collections.Generic;
using System.Linq;
using FarAwayHome.Gameplay;
using FarAwayHome.World;
using TMPro;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Use = FarAwayHome.World.CinderExchangeInteraction.Use;

internal static partial class GlassMeridianBuilder
{
    const string Folder="Assets/Glass Meridian";
    internal const string ScenePath=Folder+"/Glass Meridian.unity";
    static readonly int[] Streets={-108,-72,0,72,108};
    static readonly string[] Names={
        "Jade Exchange","Tern Hotel","Blackglass Works","Ashline Depot",
        "Lumen Canteen","Longwave Clinic","Silica Arcade","Porcelain House",
        "Salt Market","Glass Meridian Transit","Aster Systems","Kiln Offices",
        "Fathom Records","Vesper Lodge","Morrow Cooperative","Horizon Logistics"
    };
    static Material asphalt,walk,wall,steel,glass,ivory,amber,cyan,pink,black,rust;
    static AudioClip radio;

    [MenuItem("Tools/Far Away Home/World/Open or Build Glass Meridian")]
    static void OpenOrBuild()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
        {
            if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            return;
        }
        var origin=SceneManager.GetActiveScene();
        if(origin.isDirty){Debug.LogError("Save the open scene before generating Glass Meridian.");return;}
        var sourceCar=GameObject.Find("FAH PHOENIX GT - Playable");
        var sourceBike=GameObject.Find("FAH XR-7 Tandem Hoverbike");
        var target=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        SceneManager.SetActiveScene(target);
        CreateMaterials();
        BuildLighting();
        var city=Group(null,"GLASS MERIDIAN",Vector3.zero);
        Box(city,"Foundations",new Vector3(0,-1.02f,0),new Vector3(260,2,260),black);
        var network=Group(city,"Ground circulation",Vector3.zero);
        Roads(network);
        Bridge(city);
        Tunnel(city);
        var buildings=Group(city,"Four districts",Vector3.zero);
        for(int iz=0;iz<4;iz++)for(int ix=0;ix<4;ix++)
        {
            float x=(Streets[ix]+Streets[ix+1])*.5f;
            float z=(Streets[iz]+Streets[iz+1])*.5f;
            float width=ix==0||ix==3?22:33+(ix+iz)%3*4;
            float depth=iz==0||iz==3?22:iz==2?20:34+(ix+1)%3*3;
            if(iz==2)z=23;
            var accent=ix<2?(iz<2?amber:cyan):(iz<2?pink:cyan);
            Building(buildings,Names[iz*4+ix],new Vector3(x,.16f,z),width,depth,8+(ix*7+iz*11)%10,accent,ix+iz,Streets[iz]);
        }
        var system=Group(null,"Scene gameplay",Vector3.zero);
        system.gameObject.AddComponent<GameFlowManager>().FreeRoam=true;
        EnsureManagers(system.gameObject);
        var interact=system.gameObject.AddComponent<CinderExchangeInteraction>();
        interact.DistrictInput=true;interact.DistrictRange=190;
        system.gameObject.AddComponent<MeridianWayfinding>();
        var player=PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FPS/Prefabs/Player.prefab"),target) as GameObject;
        player.name="Player";
        player.transform.SetPositionAndRotation(new Vector3(-9,.2f,-64),Quaternion.Euler(0,90,0));
        player.GetComponent<PlayerWeaponsManager>().StartingWeapons.Clear();
        foreach(var volume in player.GetComponentsInChildren<UnityEngine.Rendering.Volume>(true))volume.enabled=false;
        foreach(var cam in player.GetComponentsInChildren<Camera>(true))
        {
            var add=cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if(add)add.renderPostProcessing=false;
        }
        Vehicle(sourceCar,target,new Vector3(-12,.85f,-58),Quaternion.identity);
        Vehicle(sourceBike,target,new Vector3(-12,.72f,-49),Quaternion.identity);
        MotorPool(city);
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(target,ScenePath)){Debug.LogError("Could not save Glass Meridian.");return;}
        EditorSceneManager.CloseScene(origin,true);
        Selection.activeGameObject=city.gameObject;
    }

    [MenuItem("Tools/Far Away Home/World/Apply Glass Meridian Road and Spawn Update")]
    static void UpdateScene()
    {
        var scene=SceneManager.GetActiveScene();
        if(scene.path!=ScenePath||EditorApplication.isPlaying)return;
        var city=GameObject.Find("GLASS MERIDIAN").transform;
        var old=city.Find("Halcyon Viaduct");
        if(old)Undo.DestroyObjectImmediate(old.gameObject);
        CreateMaterials();
        Bridge(city);
        Undo.RegisterCreatedObjectUndo(city.Find("Halcyon Viaduct").gameObject,"Replace bridge grading");
        EnsureManagers(GameObject.Find("Scene gameplay"));
        Place("FAH PHOENIX GT - Playable",new Vector3(-12,.85f,-58));
        Place("FAH XR-7 Tandem Hoverbike",new Vector3(-12,.72f,-49));
        MotorPool(city);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        void Place(string name,Vector3 position)
        {
            var vehicle=GameObject.Find(name);
            if(!vehicle)return;
            Undo.RecordObject(vehicle.transform,"Reposition vehicle");
            vehicle.transform.position=position;
        }
    }

    static void EnsureManagers(GameObject root)
    {
        if(!root.TryGetComponent<ActorsManager>(out _))root.AddComponent<ActorsManager>();
        if(!root.TryGetComponent<AudioManager>(out var audio))audio=root.AddComponent<AudioManager>();
        audio.AudioMixers=new[]{AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>("Assets/FPS/Audio/MainAudioMixer.mixer")};
    }

    static void MotorPool(Transform city)
    {
        if(city.Find("Transit motor pool"))return;
        var p=Group(city,"Transit motor pool",new Vector3(-12,0,-54));
        Undo.RegisterCreatedObjectUndo(p.gameObject,"Create transit motor pool");
        SolidRoad(p,"Parking apron",new Vector3(0,-.10f,0),new Vector3(6.7f,.28f,24f));
        foreach(float z in new[]{-11,-3,5,11})
            Box(p,"Bay separator",new Vector3(0,.053f,z),new Vector3(5.5f,.012f,.1f),ivory,false);
        Sign(p,"PUBLIC PARKING",new Vector3(-2.9f,2,11.2f),Quaternion.Euler(0,90,0),255,cyan);
        foreach(float z in new[]{-10f,10f})
        {
            Box(p,"Curb side planter",new Vector3(-4.2f,.51f,z),new Vector3(1.3f,1.02f,2.8f),steel);
            Box(p,"Planter light",new Vector3(-3.53f,.71f,z),new Vector3(.03f,.07f,2.2f),amber,false);
        }
    }

    static void Vehicle(GameObject source,Scene scene,Vector3 p,Quaternion q)
    {
        if(!source)return;
        var copy=Object.Instantiate(source);
        SceneManager.MoveGameObjectToScene(copy,scene);
        copy.name=source.name;copy.transform.SetPositionAndRotation(p,q);
        if(copy.TryGetComponent<Rigidbody>(out var rb)){rb.position=p;rb.rotation=q;}
    }

    static void Roads(Transform p)
    {
        for(int i=0;i<Streets.Length;i++)
        {
            int a=Streets[i];
            for(int j=0;j<Streets.Length;j++)
            {
                int b=Streets[j];
                SolidRoad(p,"Intersection",new Vector3(a,-.101f,b),new Vector3(12,.28f,12));
                if(i<Streets.Length-1)
                {
                    float len=Streets[i+1]-a-12, center=(Streets[i+1]+a)*.5f;
                    RoadSegment(p,new Vector3(center,0,b),len,false);
                    RoadSegment(p,new Vector3(b,0,center),len,true);
                }
                if((i+j)%2==0)
                {
                    Crossing(p,new Vector3(a,0,b-4.7f),false);
                    Crossing(p,new Vector3(a+4.7f,0,b),true);
                }
                if(i>0&&i<4&&j>0&&j<4)
                {
                    Signal(p,new Vector3(a-7,0,b-7),0,false);
                    Signal(p,new Vector3(a+7,0,b-7),90,true);
                }
            }
        }
        foreach(int a in Streets)
        for(int j=0;j<4;j++)
        {
            float center=(Streets[j+1]+Streets[j])*.5f;
            Streetlamp(p,new Vector3(a+7,.15f,center),Quaternion.identity);
            Streetlamp(p,new Vector3(center,.15f,a-7),Quaternion.Euler(0,90,0));
        }
    }

    static void RoadSegment(Transform root,Vector3 center,float length,bool north)
    {
        var p=Group(root,"Street segment",center);
        if(north)p.localRotation=Quaternion.Euler(0,90,0);
        SolidRoad(p,"Carriageway",new Vector3(0,-.10f,0),new Vector3(length,.28f,12));
        for(float x=-length*.5f+2;x<length*.5f-1;x+=4.5f)
            Box(p,"Center dash",new Vector3(x,.048f,0),new Vector3(2,.016f,.11f),amber,false);
        foreach(int side in new[]{-1,1})
        {
            bool bridgeLanding=north&&Mathf.Abs(center.x)>100&&center.z==36;
            if(north && center.z==144 && (center.x==108 && side>0 || center.x==252 && side<0))
            {
                Box(p,"Sidewalk south",new Vector3(17,.08f,side*7.25f),new Vector3(26,.19f,2.48f),walk);
                Box(p,"Sidewalk north",new Vector3(-21,.08f,side*7.25f),new Vector3(18,.19f,2.48f),walk);
            }
            else if(!bridgeLanding)
                Box(p,"Sidewalk",new Vector3(0,.08f,side*7.25f),new Vector3(length, .19f,2.48f),walk);
            else
                foreach(float segmentCenter in new[]{-22f,19f})
                    Box(p,"Sidewalk",new Vector3(segmentCenter,.08f,side*7.25f),new Vector3(14,.19f,2.48f),walk);
            Box(p,"Lane edge",new Vector3(0,.046f,side*5.65f),new Vector3(length,.012f,.1f),ivory,false);
        }
    }

    static void Crossing(Transform p,Vector3 position,bool north)
    {
        var root=Group(p,"Crossing",position);
        if(north)root.rotation=Quaternion.Euler(0,90,0);
        for(int i=-5;i<=5;i++)
            Box(root,"Crosswalk marking",new Vector3(i,.045f,0),new Vector3(.56f,.013f,1.85f),ivory,false);
    }

    static void Signal(Transform p,Vector3 pos,float yaw,bool side)
    {
        var root=Group(p,"Traffic signal",pos);
        root.localRotation=Quaternion.Euler(0,yaw,0);
        Box(root,"Signal pole",new Vector3(0,1.6f,0),new Vector3(.15f,3.2f,.15f),steel);
        Box(root,"Signal housing",new Vector3(0,3,0),new Vector3(.28f,.82f,.22f),black);
        var c=root.gameObject.AddComponent<CinderExchangeTraffic>();c.SideStreet=side;c.Lamps=new GameObject[3];
        for(int i=0;i<3;i++){c.Lamps[i]=Box(root,"Signal lens",new Vector3(0,3.25f-i*.23f,-.13f),new Vector3(.17f,.15f,.05f),i==0?pink:i==1?amber:cyan,false);c.Lamps[i].SetActive(i==(side?0:2));}
    }

    static void Streetlamp(Transform p,Vector3 at,Quaternion rotation)
    {
        var root=Group(p,"Street lamp",at);
        root.rotation=rotation;
        Box(root,"Mast",new Vector3(0,2.35f,0),new Vector3(.13f,4.7f,.13f),steel);
        Box(root,"Fixture",new Vector3(0,4.68f,.5f),new Vector3(.14f,.12f,1.08f),steel,false);
        Box(root,"Lens",new Vector3(0,4.6f,.68f),new Vector3(.12f,.045f,.54f),amber,false);
        if(Mathf.Abs(at.x)<80&&Mathf.Abs(at.z)<70&&((int)at.z%2==0))
            Point(root,new Vector3(0,4.42f,.7f),new Color(1,.73f,.49f),8,2f);
    }

    static void Bridge(Transform city,string name="Halcyon Viaduct",float xCenter=0,float z=45,int half=104)
    {
        var root=Group(city,name,new Vector3(xCenter,0,z));
        var vertices=new List<Vector3>();var triangles=new List<int>();var uv=new List<Vector2>();
        float Elevation(float x)
        {
            float t=Mathf.Clamp01((half-Mathf.Abs(x))/31f);
            float eased = t<.125f ? 4*t*t/.875f : t>.875f ? 1-4*(1-t)*(1-t)/.875f : (t-.0625f)/.875f;
            return .046f+6.15f*eased;
        }
        for(int x=-half;x<=half;x+=2)
        {
            float y=Elevation(x);int i=vertices.Count;
            vertices.Add(new Vector3(x,y,5.4f));vertices.Add(new Vector3(x,y,-5.4f));
            uv.Add(new Vector2(0,x*.15f));uv.Add(new Vector2(1,x*.15f));
            if(x<half)triangles.AddRange(new[]{i,i+2,i+3,i,i+3,i+1});
            if(x==half)continue;
            float y2=Elevation(x+2),angle=Mathf.Atan2(y2-y,2)*Mathf.Rad2Deg;
            for(int side=-1;side<=1;side+=2)
            {
                DeckPart("Side girder",new Vector3(x+1,(y+y2)*.5f-.30f,side*5.40f),new Vector3(2.03f,.60f,.36f),steel,false,angle);
                if(Mathf.Abs(x)<half-5)DeckPart("Barrier",new Vector3(x+1,(y+y2)*.5f+.44f,side*5.32f),new Vector3(2.03f,.85f,.19f),steel,true,angle);
                DeckPart("Marker light",new Vector3(x+1,(y+y2)*.5f+.20f,side*5.20f),new Vector3(2.01f,.06f,.035f),cyan,false,angle);
            }
            if((x+half)%6==0)DeckPart("Lane dash",new Vector3(x+1,(y+y2)*.5f+.022f,0),new Vector3(1.6f,.016f,.13f),amber,false,angle);
        }
        void DeckPart(string n,Vector3 pos,Vector3 scale,Material m,bool solid,float angle)
        {var b=Box(root,n,pos,scale,m,solid);b.transform.localRotation=Quaternion.Euler(0,0,angle);}
        var mesh=new Mesh{name="Continuous Halcyon road"};
        mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.SetUVs(0,uv);mesh.RecalculateNormals();mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(Folder+"/"+name+".asset"));
        var deck=Group(root,"Shared bridge driving surface",Vector3.zero).gameObject;
        deck.AddComponent<MeshFilter>().sharedMesh=mesh;deck.AddComponent<MeshRenderer>().sharedMaterial=asphalt;
        deck.AddComponent<MeshCollider>().sharedMesh=mesh;deck.AddComponent<CinderRoadSurface>();
        foreach(float x in new[]{-half+10f,-half*.56f,-half*.36f,-half*.14f,half*.14f,half*.36f,half*.56f,half-10f})
        {
            float y=Elevation(x);
            foreach(int side in new[]{-1,1})
                Box(root,"Bridge support",new Vector3(x,y*.47f,side*3.8f),new Vector3(1.25f,y*.94f,1.18f),steel);
            Box(root,"Cap beam",new Vector3(x,y-.29f,0),new Vector3(1.7f,.45f,8.9f),steel);
        }
        Sign(root,name.ToUpperInvariant(),new Vector3(-half+4,2.1f,-7.4f),Quaternion.Euler(0,90,0),225,cyan);
        Sign(root,name.ToUpperInvariant(),new Vector3(half-4,2.1f,7.4f),Quaternion.Euler(0,270,0),225,cyan);
    }

    static void Tunnel(Transform city)
    {
        var p=Group(city,"Kiln Service Tunnel",new Vector3(-37,0,-72));
        Box(p,"Active utility deck",new Vector3(0,5.6f,0),new Vector3(28,1,17),steel);
        foreach(int sign in new[]{-1,1})
        {
            Box(p,"Tunnel wall",new Vector3(0,2.6f,sign*8.2f),new Vector3(28,5.4f,.48f),wall);
            Box(p,"Utility tray",new Vector3(0,4.55f,sign*7.87f),new Vector3(27.5f,.23f,.24f),steel,false);
            Box(p,"Side light guide",new Vector3(0,1,sign*7.95f),new Vector3(27,.07f,.035f),cyan,false);
            for(float x=-12;x<=13;x+=4)
                Box(p,"Wall rib",new Vector3(x,2.55f,sign*7.96f),new Vector3(.27f,5.1f,.20f),steel,false);
            var q=Quaternion.Euler(0,sign>0?270:90,0);
            Sign(p,"KILN SERVICE TUNNEL",new Vector3(sign*14.16f,5.6f,0),q,310,amber);
        }
        for(float x=-10;x<=10;x+=5)
        {
            Box(p,"Overhead light",new Vector3(x,5.03f,0),new Vector3(.18f,.1f,10),amber,false);
            Point(p,new Vector3(x,4.75f,0),new Color(1f,.71f,.44f),8,2.3f);
        }
        for(int i=-2;i<=2;i++)
            Box(p,"Vent housing",new Vector3(i*4.7f,6.45f,0),new Vector3(3.1f,1,5.4f),steel);
    }

    static void Building(Transform city,string name,Vector3 at,float width,float depth,int skyline,Material accent,int variant,float streetZ)
    {
        var b=Group(city,name,at);var halfW=width*.5f;var halfD=depth*.5f;
        float frontZ=at.z-halfD;
        float pathLength=frontZ-streetZ-7.4f;
        if(pathLength>.05f)
            Box(b,"Entrance walk",new Vector3(0,-.08f,-halfD-pathLength*.5f),new Vector3(3,.16f,pathLength+.18f),walk);
        for(int floor=0;floor<2;floor++)
        {
            float level=floor*3.65f;
            var f=Group(b,"Playable floor "+(floor+1),Vector3.up*level);
            Box(f,"Floor slab",new Vector3(0,-.12f,0),new Vector3(width,.24f,depth),walk);
            var facade=variant%3==0?rust:wall;
            foreach(int side in new[]{-1,1})
            {
                Box(f,"Side wall",new Vector3(side*(halfW-.13f),1.8f,0),new Vector3(.26f,3.6f,depth),wall);
                float length=halfW-1.25f;
                Box(f,"Street facade",new Vector3(side*(1.25f+length*.5f),1.8f,-halfD+.13f),
                    new Vector3(length,3.6f,.26f),facade);
            }
            Box(f,"Rear wall",new Vector3(0,1.8f,halfD-.13f),new Vector3(width,3.6f,.26f),wall);
            if(floor==0)Door(f,new Vector3(0,0,-halfD+.13f),accent);
            else Box(f,"Window center",new Vector3(0,1.2f,-halfD+.13f),new Vector3(2.5f,2.4f,.26f),glass);
            Box(f,"Entry header",new Vector3(0,2.99f,-halfD+.13f),new Vector3(2.5f,1.22f,.26f),wall);
            float partitionX=halfW-6.1f;
            var partition=Group(f,"Utility suite wall",new Vector3(partitionX,0,1.7f));
            partition.rotation=Quaternion.Euler(0,90,0);
            float roomSpan=halfD-1.7f;
            Box(partition,"Partition north",new Vector3(-(roomSpan+1.25f)*.5f,1.73f,0),new Vector3(roomSpan-1.25f,3.46f,.19f),wall);
            Box(partition,"Partition south",new Vector3(2.45f,1.73f,0),new Vector3(2.4f,3.46f,.19f),wall);
            Box(partition,"Header",new Vector3(0,2.98f,0),new Vector3(2.5f,1.05f,.19f),wall);
            Box(f,"Utility corridor divider",new Vector3(halfW-3.07f,1.72f,-2.02f),new Vector3(6.1f,3.44f,.19f),wall);
            Door(partition,Vector3.zero,accent);
            Fixture(f,"TV",Use.Television,new Vector3(-2,1.4f,-halfD+2),new Vector3(1.72f,.87f,.2f),accent);
            Fixture(f,"Radio",Use.Radio,new Vector3(3,.99f,-halfD+3),new Vector3(.6f,.37f,.31f),accent);
            if(floor==0)
            {
                Fixture(f,"Shower",Use.Shower,new Vector3(halfW-2.1f,.57f,halfD-2.4f),new Vector3(.94f,1.14f,.94f),cyan);
                Fixture(f,"Toilet",Use.Toilet,new Vector3(halfW-2.55f,.34f,2.4f),new Vector3(.61f,.68f,.75f),ivory);
            }
            else
                Fixture(f,"Bed",Use.Bed,new Vector3(halfW-2.1f,.29f,4.5f),new Vector3(1.7f,.58f,2.45f),accent);
            Box(f,"Bench",new Vector3(-halfW+2,.42f,-3+variant%3),new Vector3(1.05f,.84f,4.3f),steel);
            Box(f,"Furnishing",new Vector3(-halfW+3.4f,.52f,4.1f),new Vector3(2.35f,1.04f,2.75f),variant%2==0?rust:steel);
            var lift=Fixture(f,floor==0?"Lift to mezzanine":"Lift to street",Use.Lift,new Vector3(-3,1.19f,1.5f),new Vector3(.55f,.74f,.2f),accent);
            lift.Destination=Group(b,"Lift landing "+floor,new Vector3(-3,(1-floor)*3.65f+.05f,-.5f));
            Sign(f,floor==0?"02   MEZZANINE":"01   STREET",new Vector3(-3,1.83f,1.36f),Quaternion.identity,185,ivory);
            Box(f,"Ceiling track",new Vector3(0,3.33f,-2),new Vector3(Mathf.Min(14,width*.67f),.11f,.19f),accent,false);
            Point(f,new Vector3(0,3.04f,-2),new Color(.58f,.77f,1),12,3);
        }
        float towerW=width*(variant%2==0?.83f:.67f);
        float towerD=depth*(variant%3==0?.80f:.69f);
        float towerH=skyline*2.75f;
        Box(b,"Service podium roof",new Vector3(0,7.45f,0),new Vector3(width+.5f,.42f,depth+.5f),steel);
        Box(b,"Tower core",new Vector3(0,7.65f+towerH*.5f,1.6f),new Vector3(towerW,towerH,towerD),variant%2==0?glass:steel);
        Box(b,"Crown cap",new Vector3(0,7.73f+towerH,1.6f),new Vector3(towerW+.95f,.58f,towerD+.6f),steel);
        for(int level=0;level<skyline;level++)
        {
            float y=8.57f+level*2.75f;
            Box(b,"Facade belt",new Vector3(0,y-.55f,1.6f-towerD*.5f-.08f),new Vector3(towerW,.17f,.19f),steel,false);
            for(int col=0;col<7;col++)
            {
                float x=(col-3)*towerW/7.4f;
                if((variant+col*7+level*3)%7<4)
                    Box(b,"Occupied window",new Vector3(x,y,1.6f-towerD*.5f-.13f),new Vector3(towerW/11,.62f,.10f),
                        (col+level)%3==0?amber:accent,false);
                if((variant+col*3+level*7)%5<3)
                    Box(b,"Side window",new Vector3(towerW*.5f+.11f,y,1.6f+x*towerD/towerW),new Vector3(.08f,.59f,towerD/11),accent,false);
            }
        }
        foreach(int side in new[]{-1,1})
            Box(b,"Tower structural frame",new Vector3(side*towerW*.46f,7.65f+towerH*.5f,1.6f-towerD*.5f-.17f),
                new Vector3(.27f,towerH,.42f),steel,false);
        Box(b,"Street canopy",new Vector3(0,3.18f,-halfD-.68f),new Vector3(width*.72f,.25f,1.6f),steel);
        Box(b,"Canopy light",new Vector3(0,3.05f,-halfD-1.21f),new Vector3(width*.71f,.055f,.11f),accent,false);
        Box(b,"Sign face",new Vector3(0,4.16f,-halfD-.14f),new Vector3(width*.78f,1.27f,.20f),black,false);
        Sign(b,name.ToUpperInvariant(),new Vector3(0,4.18f,-halfD-.25f),Quaternion.identity,Mathf.Min(480,width*18),accent);
        if(variant%3==0)
        {
            Box(b,"Billboard",new Vector3(0,7.99f,-halfD+.40f),new Vector3(width*.75f,1.67f,.25f),black,false);
            Sign(b,variant%2==0?"MAKE EVERY DROP COUNT":"REPAIR   REUSE   RELAY",new Vector3(0,8,-halfD+.26f),Quaternion.identity,420,amber);
        }
    }

    static void Door(Transform root,Vector3 at,Material accent)
    {
        var p=Group(root,"Passenger door",at);
        var action=p.gameObject.AddComponent<CinderExchangeInteraction>();action.Kind=Use.Door;
        action.Panel=Box(p,"Door panel",new Vector3(0,1.18f,0),new Vector3(2.39f,2.36f,.13f),steel);
        Box(p,"Door touchpad",new Vector3(1.42f,1.20f,0),new Vector3(.25f,.40f,.46f),accent);
    }

    static CinderExchangeInteraction Fixture(Transform f,string name,Use kind,Vector3 at,Vector3 size,Material accent)
    {
        var p=Group(f,name,at);
        var action=p.gameObject.AddComponent<CinderExchangeInteraction>();action.Kind=kind;
        Box(p,"Housing",Vector3.zero,size,kind==Use.Toilet?ivory:kind==Use.Bed?accent:black);
        if(kind==Use.Television||kind==Use.Radio)
        {
            action.ActiveVisual=Box(p,"Display",new Vector3(0,0,-size.z*.5f-.009f),new Vector3(size.x*.87f,size.y*.72f,.016f),accent,false);
            action.ActiveVisual.SetActive(false);
            if(kind==Use.Radio&&radio)
            {
                var speaker=p.gameObject.AddComponent<AudioSource>();speaker.clip=radio;speaker.loop=true;
                speaker.playOnAwake=false;speaker.spatialBlend=1;speaker.maxDistance=7;speaker.volume=.22f;action.Speaker=speaker;
            }
        }
        if(kind==Use.Shower)
        {
            var sprayer=Group(p,"Flow",Vector3.zero);action.ActiveVisual=sprayer.gameObject;
            for(int i=0;i<7;i++)Box(sprayer,"Water",new Vector3((i-3)*.10f,.79f,.16f),new Vector3(.018f,1.6f,.018f),cyan,false);
            action.ActiveVisual.SetActive(false);
        }
        return action;
    }

    static void BuildLighting()
    {
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.33f,.42f,.55f);
        RenderSettings.ambientEquatorColor=new Color(.23f,.23f,.29f);
        RenderSettings.ambientGroundColor=new Color(.11f,.095f,.12f);
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Exponential;
        RenderSettings.fogColor=new Color(.105f,.158f,.20f);RenderSettings.fogDensity=.0041f;
        var sun=Group(null,"Blue-hour key light",Vector3.zero).gameObject.AddComponent<Light>();
        sun.type=LightType.Directional;sun.color=new Color(.62f,.77f,1);sun.intensity=.72f;
        sun.transform.rotation=Quaternion.Euler(37,-25,0);sun.shadows=LightShadows.Soft;
        var sky=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Blue hour sky.mat");
        if(!sky&&Shader.Find("Skybox/Procedural") is Shader shader)
        {
            sky=new Material(shader);sky.SetColor("_SkyTint",new Color(.19f,.26f,.37f));
            sky.SetColor("_GroundColor",new Color(.14f,.19f,.23f));sky.SetFloat("_Exposure",.47f);
            AssetDatabase.CreateAsset(sky,Folder+"/Blue hour sky.mat");
        }
        RenderSettings.skybox=sky;RenderSettings.sun=sun;
    }

    static void CreateMaterials()
    {
        asphalt=Surface("Wet asphalt",new Color(.105f,.14f,.17f),.68f);
        wall=Surface("Mineral panel",new Color(.32f,.33f,.35f),.30f);
        walk=Surface("Ceramic pavement",new Color(.28f,.31f,.33f),.35f);
        steel=Surface("Blue steel",new Color(.14f,.20f,.25f),.47f);
        glass=Surface("Ion glass",new Color(.10f,.23f,.29f),.80f);
        ivory=Surface("Ivory marking",new Color(.84f,.86f,.77f),.34f);
        black=Surface("Graphite",new Color(.079f,.10f,.13f),.24f);
        rust=Surface("Firebrick cladding",new Color(.36f,.16f,.12f),.38f);
        amber=Surface("Sodium",new Color(1,.48f,.12f),.41f,1.1f);
        cyan=Surface("Verdigris",new Color(.15f,.90f,.81f),.41f,.90f);
        pink=Surface("Orchid",new Color(.98f,.21f,.46f),.40f,.90f);
        radio=AssetDatabase.LoadAssetAtPath<AudioClip>(
            "Assets/Far Away Home Soundtracks/Music/03_Neon_District/03_Neon_District_Full.wav");
    }

    static Material Surface(string name,Color c,float smooth,float em=0)
    {
        string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m)return m;
        m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",smooth);
        if(em>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*em);}
        AssetDatabase.CreateAsset(m,path);return m;
    }

    static void Sign(Transform root,string words,Vector3 at,Quaternion rot,float size,Material color)
    {
        var t=Group(root,words,at);t.localRotation=rot;
        // A depth-tested font prevents words showing through façades and from the back.
        var text=t.gameObject.AddComponent<TextMeshPro>();
        text.text=words;text.fontSize=size*.014f;text.alignment=TextAlignmentOptions.Center;
        text.color=color.GetColor("_BaseColor");text.textWrappingMode=TextWrappingModes.NoWrap;
        text.rectTransform.sizeDelta=new Vector2(70,3);
    }

    static Transform Group(Transform p,string n,Vector3 pos)
    {
        var t=new GameObject(n).transform;if(p)t.SetParent(p,false);t.localPosition=pos;return t;
    }

    static GameObject Box(Transform p,string n,Vector3 at,Vector3 size,Material m,bool solid=true)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;g.transform.SetParent(p,false);
        g.transform.localPosition=at;g.transform.localScale=size;g.GetComponent<MeshRenderer>().sharedMaterial=m;
        if(!solid)Object.DestroyImmediate(g.GetComponent<BoxCollider>());g.isStatic=n!="Door panel";return g;
    }

    static void SolidRoad(Transform p,string n,Vector3 at,Vector3 size)=>
        Box(p,n,at,size,asphalt).AddComponent<CinderRoadSurface>();

    static void Point(Transform p,Vector3 at,Color color,float range,float intensity)
    {
        var l=Group(p,"Local light",at).gameObject.AddComponent<Light>();
        l.type=LightType.Point;l.color=color;l.range=range;l.intensity=intensity;l.shadows=LightShadows.None;
    }
}
