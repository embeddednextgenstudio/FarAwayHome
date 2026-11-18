using System.Collections.Generic;
using System.Linq;
using FarAwayHome.Gameplay;
using FarAwayHome.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

internal static class CompanionResidenceBuilder
{
    const string Folder="Assets/Glass Meridian/World Integration";
    static Material wall,steel,floor,linen,accent;
    [MenuItem("Tools/Far Away Home/World/Build Ten Bedroom Player Homes")]
    static void Build()
    {
        if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!="Assets/Main_Scene.unity")return;
        Material Load(string name)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Glass Meridian/"+name+".mat");
        wall=Load("Mineral panel");steel=Load("Blue steel");floor=Load("Ceramic pavement");
        linen=Load("Ivory marking");accent=Load("Verdigris");
        foreach(var name in new[]{"FAH_ReadyMade_PlayerHome","Glass Meridian Player Home"})
        {
            var home=GameObject.Find(name);
            if(!home||home.GetComponent<CompanionResidenceRooms>())continue;
            Install(home);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    static void Install(GameObject home)
    {
        var template=Object.FindObjectsByType<CompanionBedSleep>(FindObjectsInactive.Include)
            .First(c=>c.name=="MainHub_FemaleSoldier_Companion");
        var originalFurniture=home.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Bedroom Furniture");
        var roomSystem=Undo.AddComponent<CompanionResidenceRooms>(home);
        roomSystem.SecondCity=home.name=="Glass Meridian Player Home";
        var interior=home.GetComponentsInChildren<BoxCollider>(true).First(c=>c.name=="Companion Home Interior");
        Undo.RecordObject(interior,"Expand home activity volume");
        interior.center=interior.transform.InverseTransformPoint(home.transform.TransformPoint(new Vector3(7,3.65f,7.5f)));
        interior.size=new Vector3(30,7.9f,29.3f);interior.isTrigger=true;
        roomSystem.Interior=interior;
        var rear=home.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Rear Wall With Window");
        var sill=rear.Find("Under Opening");
        if(sill){Undo.RecordObject(sill.gameObject,"Open private-room entrance");sill.gameObject.SetActive(false);}
        var oldPartition=home.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Bedroom Partition");
        foreach(var part in oldPartition.GetComponentsInChildren<BoxCollider>())
        {
            var point=home.transform.InverseTransformPoint(part.bounds.center);
            if(part.name=="Left Solid Wall"&&point.z>3.4f)
            {
                Undo.RecordObject(part.gameObject,"Open rear corridor");
                part.gameObject.SetActive(false);
            }
        }
        var wing=Group(home.transform,"Ten private bedrooms",Vector3.zero);
        Undo.RegisterCreatedObjectUndo(wing.gameObject,"Build ten bedroom residence");
        roomSystem.Bedrooms=new CompanionResidenceRooms.Room[10];
        for(int level=0;level<2;level++)
        {
            float y=level*3.75f;
            var deck=Group(wing,"Residential floor "+(level+1),new Vector3(0,y,0));
            Box(deck,"Walkable floor",new Vector3(0,-.12f,14),new Vector3(15.3f,.24f,16),floor);
            Box(deck,"Ceiling",new Vector3(0,3.62f,14),new Vector3(15.3f,.23f,16),steel);
            foreach(int side in new[]{-1,1})
                Box(deck,"Outer bedroom wall",new Vector3(side*7.55f,1.73f,14),new Vector3(.20f,3.46f,16),wall);
            Box(deck,"Back wall",new Vector3(0,1.73f,21.9f),new Vector3(15.3f,3.46f,.20f),wall);
            for(int row=0;row<3;row++)
            for(int side=-1;side<=1;side+=2)
            {
                float z=8.2f+row*4.4f;
                int cell=row*2+(side>0?1:0);
                if(cell==5)
                {
                    Box(deck,"Linen storage",new Vector3(side*4.7f,1.1f,z),new Vector3(3.3f,2.2f,1),steel);
                    continue;
                }
                int index=level*5+cell;
                var room=Group(deck,"Bedroom "+(index+1).ToString("00"),new Vector3(side*4.65f,0,z));
                foreach(int end in new[]{-1,1})
                    Box(room,"Bedroom partition",new Vector3(0,1.73f,end*2.2f),new Vector3(5.8f,3.46f,.17f),wall);
                var doorway=Group(deck,"Bedroom door "+(index+1),new Vector3(side*1.75f,0,z));
                doorway.localRotation=Quaternion.Euler(0,90,0);
                Door(doorway);
                Box(deck,"Door wall A",new Vector3(side*1.75f,1.73f,z-1.68f),new Vector3(.17f,3.46f,1.04f),wall);
                Box(deck,"Door wall B",new Vector3(side*1.75f,1.73f,z+1.68f),new Vector3(.17f,3.46f,1.04f),wall);
                var furniture=Object.Instantiate(originalFurniture.gameObject,room,false);
                furniture.name="Bedroom Furniture";
                furniture.transform.localPosition=Vector3.zero;furniture.transform.localRotation=Quaternion.identity;
                var mattress=furniture.transform.Find("Mattress").GetComponent<BoxCollider>();
                var sleep=Group(room,"Private sleep anchor",new Vector3(0,.80f,.48f));sleep.localRotation=Quaternion.Euler(0,270,0);
                var activity=Group(deck,"Private activity "+index,new Vector3(side*2.65f,.05f,z-.05f));
                var wait=Group(deck,"Private waiting "+index,new Vector3(side*2.65f,.05f,z-1.25f));
                var label=Label(deck,new Vector3(side*1.61f,2.55f,z),"ROOM "+(index+1).ToString("00"),side<0?90:270,.95f);
                Box(room,"Personal wardrobe",new Vector3(side*1.6f,1.05f,-1.80f),new Vector3(1.1f,2.1f,.56f),steel);
                roomSystem.Bedrooms[index]=new CompanionResidenceRooms.Room
                {Sleep=sleep,Activity=activity,Wait=wait,Mattress=mattress,Nameplate=label};
                Light(room,new Vector3(0,2.9f,0),6,.85f);
            }
            Box(deck,"Corridor light strip",new Vector3(0,3.42f,13.5f),new Vector3(.13f,.05f,13),accent,false);
        }
        roomSystem.LowerLift=Group(wing,"Lower residential lift arrival",new Vector3(0,.06f,20.25f));
        roomSystem.UpperLift=Group(wing,"Upper residential lift arrival",new Vector3(0,3.81f,20.25f));
        Lift(wing,new Vector3(0,1.18f,21.75f),roomSystem.UpperLift,"UPPER BEDROOMS");
        Lift(wing,new Vector3(0,4.93f,21.75f),roomSystem.LowerLift,"GROUND FLOOR");

        var eastWall=home.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="East Wall");
        if(eastWall){Undo.RecordObject(eastWall.gameObject,"Open common room doorway");eastWall.gameObject.SetActive(false);}
        foreach(int end in new[]{-1,1})
            Box(wing,"Original home east wall",new Vector3(7,1.85f,end*3.7f),new Vector3(.24f,3.7f,4.6f),wall);
        Box(wing,"Common room doorway header",new Vector3(7,3.1f,0),new Vector3(.24f,1.2f,2.8f),wall);
        SharedRooms(home.transform,roomSystem);

        var sources=new List<NavMeshBuildSource>();
        foreach(var c in home.GetComponentsInChildren<Collider>())
        {
            if(c.isTrigger||c.name=="Door panel")continue;
            if(c.transform.parent&&c.transform.parent.name=="Automatic doorway")continue;
            if(c is BoxCollider b)sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,
                transform=b.transform.localToWorldMatrix*Matrix4x4.Translate(b.center),size=b.size});
        }
        var settings=NavMesh.GetSettingsByID(0);settings.overrideVoxelSize=true;settings.voxelSize=.13f;settings.minRegionArea=.25f;
        var bounds=new Bounds(home.transform.TransformPoint(new Vector3(7,3.4f,7.5f)),new Vector3(32,9,31));
        var data=NavMeshBuilder.BuildNavMeshData(settings,sources,bounds,Vector3.zero,Quaternion.identity);
        if(data){AssetDatabase.CreateAsset(data,AssetDatabase.GenerateUniqueAssetPath(Folder+"/"+home.name+" residence navigation.asset"));roomSystem.Navigation=data;}
    }

    static void SharedRooms(Transform home,CompanionResidenceRooms residence)
    {
        var shared=Group(home,"Large shared rooms",Vector3.zero);
        Undo.RegisterCreatedObjectUndo(shared.gameObject,"Create large living and dining rooms");
        for(int level=0;level<2;level++)
        {
            float y=level*3.75f;
            var room=Group(shared,level==0?"Shared living room":"Shared dining room",new Vector3(14,y,0));
            Box(room,"Common floor",new Vector3(0,-.12f,0),new Vector3(14,.24f,12),floor);
            Box(room,"Ceiling",new Vector3(0,3.62f,0),new Vector3(14,.23f,12),steel);
            foreach(int sign in new[]{-1,1})
                Box(room,"Outer wall",new Vector3(0,1.73f,sign*5.9f),new Vector3(14,3.46f,.2f),wall);
            Box(room,"Outer side wall",new Vector3(6.9f,1.73f,0),new Vector3(.2f,3.46f,12),wall);
            if(level==1)Box(room,"Upper west wall",new Vector3(-6.9f,1.73f,0),new Vector3(.2f,3.46f,12),wall);
            if(level==0)
            {
                foreach(int z in new[]{-3,3})
                    Box(room,"Sofa",new Vector3(1,.42f,z),new Vector3(5.2f,.84f,1.05f),steel);
                Box(room,"Shared table",new Vector3(1,.32f,0),new Vector3(3.3f,.64f,1.6f),wall);
                Box(room,"Media wall",new Vector3(6.65f,1.55f,0),new Vector3(.13f,1.7f,3.6f),accent,false);
            }
            else
            {
                Box(room,"Dining tabletop",new Vector3(0,.80f,0),new Vector3(7.8f,.18f,1.7f),wall);
                foreach(int x in new[]{-3,3})Box(room,"Table support",new Vector3(x,.37f,0),new Vector3(.22f,.74f,1.15f),steel);
                for(int i=0;i<5;i++)foreach(int side in new[]{-1,1})
                    Box(room,"Dining chair",new Vector3(-3+i*1.5f,.26f,side*1.75f),new Vector3(.62f,.52f,.62f),steel);
            }
            Light(room,new Vector3(-2,3.1f,0),11,2);
            Light(room,new Vector3(4,3.1f,0),9,1.2f);
            Label(room,new Vector3(0,2.9f,-5.77f),level==0?"LIVING ROOM":"DINING ROOM",180,1.4f);
        }
        var bottom=Group(shared,"Common lift lower",new Vector3(9,.06f,-4));
        var top=Group(shared,"Common lift upper",new Vector3(9,3.81f,-4));
        Lift(shared,new Vector3(7.3f,1.18f,-4),top,"DINING ROOM");
        Lift(shared,new Vector3(7.3f,4.93f,-4),bottom,"LIVING ROOM");
        residence.CommonSpots=new Transform[20];
        for(int i=0;i<20;i++)
        {
            bool dining=i>=10;
            float z=(i%10)<5?(dining?-2.65f:-4.4f):(dining?2.65f:4.4f);
            residence.CommonSpots[i]=Group(shared,"Social spot "+i,new Vector3(10.2f+(i%5)*1.35f,(dining?3.75f:0)+.06f,z));
        }
    }

    static void Door(Transform parent)
    {
        var root=Group(parent,"Automatic doorway",Vector3.zero);
        var door=root.gameObject.AddComponent<FAHModularSlidingDoor>();door.slideDistance=1.05f;
        door.leftPanel=Box(root,"Door panel",new Vector3(-.57f,1.19f,0),new Vector3(1.13f,2.38f,.13f),steel).transform;
        door.rightPanel=Box(root,"Door panel",new Vector3(.57f,1.19f,0),new Vector3(1.13f,2.38f,.13f),steel).transform;
        Box(root,"Door header",new Vector3(0,2.96f,0),new Vector3(2.35f,1.2f,.17f),wall);
        var sensor=Group(root,"Door proximity",new Vector3(0,1,0)).gameObject;
        var trigger=sensor.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.size=new Vector3(2.4f,2,3.2f);
        var auto=sensor.AddComponent<ResidenceAutomaticDoor>();auto.Door=door;
    }
    static void Lift(Transform p,Vector3 at,Transform destination,string label)
    {
        var o=Box(p,"Lift call panel",at,new Vector3(.7f,.78f,.15f),accent);
        var use=o.AddComponent<CinderExchangeInteraction>();use.Kind=CinderExchangeInteraction.Use.Lift;use.Destination=destination;
        Label(p,at+Vector3.up*.64f+Vector3.back*.10f,label,0,.75f);
    }
    static TextMeshPro Label(Transform parent,Vector3 at,string text,float yaw,float size)
    {
        var o=Group(parent,text,at);o.localRotation=Quaternion.Euler(0,yaw,0);
        var label=o.gameObject.AddComponent<TextMeshPro>();label.text=text;label.fontSize=size;
        label.alignment=TextAlignmentOptions.Center;label.textWrappingMode=TextWrappingModes.NoWrap;label.color=new Color(.67f,.92f,.89f);
        return label;
    }
    static void Light(Transform p,Vector3 at,float range,float power)
    {
        var l=Group(p,"Residential light",at).gameObject.AddComponent<Light>();l.type=LightType.Point;
        l.range=range;l.intensity=power;l.shadows=LightShadows.None;l.color=new Color(.85f,.88f,1);
    }
    static Transform Group(Transform p,string name,Vector3 at)
    {
        var t=new GameObject(name).transform;t.SetParent(p,false);t.localPosition=at;return t;
    }
    static GameObject Box(Transform p,string name,Vector3 at,Vector3 size,Material m,bool collider=true)
    {
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=name;o.transform.SetParent(p,false);
        o.transform.localPosition=at;o.transform.localScale=size;o.GetComponent<MeshRenderer>().sharedMaterial=m;
        if(!collider)Object.DestroyImmediate(o.GetComponent<Collider>());return o;
    }
}
