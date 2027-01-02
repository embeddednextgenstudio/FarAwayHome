using System.Collections.Generic;
using TMPro;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed class AtlantisFamilyTower : MonoBehaviour
    {
        internal static readonly string[] FloorNames =
        {
            "Shuttle plaza","Family living room","Children’s rooms","Companion suites","Cinema","Private nightclub",
            "Library","Indoor garden","Research centre","Nursery","Kart circuit","Wardrobe","Restaurant and bar","Rooftop pool"
        };
        const float StoreyHeight=5.1f;
        static readonly string[] LiftLabels =
        {
            "Shuttle Plaza","Living Room","Children’s Rooms","Companion Suites","Cinema","Nightclub","Library",
            "Indoor Garden","Research Lab","Nursery","Kart Circuit","Wardrobe","Restaurant","Rooftop Pool"
        };
        static readonly List<AtlantisFamilyTower> towers = new();
        readonly Transform[] floors = new Transform[14];
        readonly LiftCab[] lifts = new LiftCab[14];
        readonly GameObject[] distantFronts = new GameObject[14];
        readonly List<Material> materials = new();
        readonly List<Transform> cots = new();
        readonly List<Transform> childRoomSpots = new();
        readonly Transform[] familyWings = new Transform[14];
        readonly BoxCollider[] familyVolumes = new BoxCollider[14];
        Transform livingChildren;
        internal const int ChildBedroomCapacity=12;
        readonly List<(Transform Wait,Transform Sleep,BoxCollider Mattress)> suites = new();
        BoxCollider suiteVolume;
        BoxCollider clubVolume;
        readonly Transform[] clubSpots = new Transform[3];
        AtlantisApartment apartment;
        PlayerCharacterController player;
        PlayerInputHandler input;
        FreeRoamSession session;
        Material graphite, oak, stone, linen, teal, warm, green, glass;
        Transform garden, library, lowerDirectory, dance;
        Transform aquarium;
        readonly Transform[] aquariumFish=new Transform[3];
        string message;
        float messageUntil;
        int visibleFloor;
        float liftReadyAt;
        LiftCab aimedCab;
        int aimedFloor=-1;
        string liftHint;
        Vector3 livingOrigin;
        string cityName;
        bool locationRegistered;

        internal Vector3 FloorOrigin(int level) => livingOrigin +
            Vector3.up*((level-1)*StoreyHeight);

        internal static bool TryHelixPassage(out Vector3 center)
        {
            foreach (var tower in towers)
            {
                if (!tower || tower.cityName != "Helix") continue;
                center = tower.livingOrigin + new Vector3(0,-32f,-12f);
                return true;
            }
            center = default;
            return false;
        }

        internal int LevelAt(Vector3 position) => FloorAt(position,livingOrigin);

        static int FloorAt(Vector3 position,Vector3 origin)
        {
            var local=position-origin;
            int level=Mathf.FloorToInt((local.y+2.45f)/StoreyHeight)+1;
            return level>=2 && level<=13 && Mathf.Abs(local.x)<15.35f && local.z> -24.15f && local.z<.22f ? level : 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTowers() => towers.Clear();

        static AtlantisFamilyTower At(Vector3 position)
        {
            foreach(var tower in towers)
                if(tower && tower.LevelAt(position)>1) return tower;
            return null;
        }

        internal static bool IsAtlantisUpperPosition(Vector3 position) =>
            FloorAt(position,AtlantisApartment.SuiteOrigin)>1;

        internal static bool Contains(Vector3 position) => At(position);
        internal static bool EnsureAt(Vector3 position)
        {
            var tower=At(position);
            return tower && tower.EnsurePosition(position);
        }

        internal static Transform NurseryParent(Vector3 position)
        {
            var tower=At(position);
            return tower && tower.LevelAt(position)==9 ? tower.floors[9] : null;
        }

        internal static bool PlaceInfant(Transform child,int index)
        {
            var tower=child.GetComponentInParent<AtlantisFamilyTower>();
            if (!tower || index<0 || index>=tower.cots.Count) return false;
            child.SetPositionAndRotation(tower.cots[index].position,tower.cots[index].rotation);
            return true;
        }

        internal static Transform ChildrenParent(Vector3 position)
        {
            var tower=At(position);
            return tower && tower.LevelAt(position)==2 ? tower.floors[2] : null;
        }

        internal static Transform LivingChildrenParent(Vector3 position)
        {
            foreach(var tower in towers)
                if(tower && tower.livingChildren && tower.HouseholdFloorAt(position)==1)
                    return tower.livingChildren;
            return null;
        }

        internal int HouseholdFloorAt(Vector3 position,bool requireActive=true)
        {
            int upper=LevelAt(position);
            if(upper>1) return upper;
            var living=floors[1];
            if(!living || (requireActive && !living.gameObject.activeInHierarchy)) return 0;
            if(!apartment.UsesExistingHome) return AtlantisApartment.ContainsSuitePosition(position) ? 1 : 0;
            var local=living.InverseTransformPoint(position);
            return local.x> -6.9f && local.x<20.9f && Mathf.Abs(local.z)<5.82f &&
                local.y>-.17f && local.y<3.48f ? 1 : 0;
        }

        internal static void PlaceLivingChild(Transform child,int index)
        {
            var spot=child.parent.GetChild(index);
            child.SetPositionAndRotation(spot.position,spot.rotation);
        }

        internal static void PlaceChild(Transform child,int index)
        {
            var tower=child.GetComponentInParent<AtlantisFamilyTower>();
            if(tower && index>=0 && index<tower.childRoomSpots.Count)
                child.SetPositionAndRotation(tower.childRoomSpots[index].position,tower.childRoomSpots[index].rotation);
        }

        internal bool TryGuestSuite(int level,int index,out BoxCollider volume,out Transform wait,
            out Transform sleep,out BoxCollider mattress)
        {
            volume = suiteVolume;
            wait=sleep=null;
            mattress=null;
            if(familyWings[level] && index<familyWings[level].childCount)
            {
                volume=familyVolumes[level];
                wait=familyWings[level].GetChild(index);
                return volume;
            }
            if(level==5 && index>=0 && index<clubSpots.Length)
            {
                volume=clubVolume;
                wait=clubSpots[index];
                return volume && wait;
            }
            if(level!=3 || index<0 || index>=suites.Count) return false;
            (wait,sleep,mattress)=suites[index];
            return true;
        }

        internal void Configure(AtlantisApartment home)
        {
            ConfigureForCity(home,AtlantisApartment.SuiteOrigin,"Atlantis");
        }

        internal void ConfigureExistingHome(AtlantisApartment home,Transform existing,string city)
        {
            // The furnished home stays at street level. The lift serves the new residential floors above it.
            ConfigureForCity(home,existing.position+new Vector3(0,99f,10f),city);
            floors[1]=existing;
            InstallHomeLift(existing);
            AddFamilyWing(existing,1,new Vector3(11.55f,0,4.72f),Vector3.right,
                new Vector3(14,1.72f,0),new Vector3(13.9f,3.44f,11.55f));
            AddLivingChildren(existing,new Vector3(9.10f,0,2.4f),Vector3.right);
            FurnishAquarium(existing,new Vector3(8f,0,4.5f),180f);
            locationRegistered=false;
        }

        sealed class LiftCab
        {
            internal Transform Root, Arrival, LeftDoor, RightDoor;
            internal Vector3 LeftClosed, RightClosed;
            internal readonly Collider[] Buttons=new Collider[14];
            internal readonly Renderer[] Faces=new Renderer[14];
            internal int Level;
            internal float Opening;
        }

        internal Transform InstallPlazaLift(Transform plaza)
        {
            AddLiftModel(plaza,"PlazaLift",new Vector3(0,0,-.76f),Vector3.one);
            BuildLiftCab(plaza,Vector3.zero,0);
            return Point(plaza,"Plaza elevator approach",new Vector3(0,.08f,3.28f));
        }

        void InstallHomeLift(Transform home)
        {
            var lift=Point(home,"Family tower elevator",new Vector3(9.6f,0,-5.56f));
            BuildLiftCab(lift,Vector3.zero,1);
            lowerDirectory=Point(lift,"Residential elevator landing",new Vector3(0,.08f,3.15f));
            lowerDirectory.localRotation=Quaternion.Euler(0,180,0);
            Box(home,"Living-room elevator wayfinding sign",new Vector3(6.83f,2.73f,0),
                new Vector3(.08f,.33f,2.56f),graphite,false);
            Sign(home,"COMMON ROOM  ·  ELEVATOR",new Vector3(6.78f,2.73f,0),90,2.15f);
        }

        void ConfigureForCity(AtlantisApartment home,Vector3 origin,string city)
        {
            towers.Add(this);
            livingOrigin=origin;
            cityName=city;
            apartment=home;
            player=FindAnyObjectByType<PlayerCharacterController>(FindObjectsInactive.Include);
            graphite=Paint("Graphite",new Color(.035f,.075f,.11f));
            oak=Paint("Walnut",new Color(.29f,.17f,.11f));
            stone=Paint("Warm ceramic",new Color(.59f,.54f,.47f));
            linen=Paint("Linen",new Color(.72f,.67f,.54f));
            teal=Paint("Atmosphere teal",new Color(.09f,.48f,.51f),.18f);
            warm=Paint("Amber fixtures",new Color(.80f,.38f,.15f),.18f);
            green=Paint("Irrigated vegetation",new Color(.15f,.38f,.21f));
            glass=Paint("Skyline glazing",new Color(.36f,.60f,.69f,.12f));
            glass.SetFloat("_Surface",1);glass.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);glass.SetFloat("_ZWrite",0);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.SetOverrideTag("RenderType","Transparent");glass.renderQueue=(int)RenderQueue.Transparent;
            BuildExterior();
        }

        void BuildExterior()
        {
            var exterior=Point(transform,"Family tower exterior",Vector3.zero);
            exterior.position=FloorOrigin(1);
            if(cityName=="Helix")
            {
                BuildHelixPassage(exterior);
            }
            else if(apartment.UsesExistingHome)
            {
                Box(exterior,"Raised podium",new Vector3(0,-44f,-12),new Vector3(24,87.4f,19),graphite,false);
                foreach(float side in new[]{-1f,1f})
                    Box(exterior,"Podium support",new Vector3(side*11.1f,-93.15f,-20f),
                        new Vector3(1.25f,11.5f,1.25f),graphite,false);
            }
            else
            {
                BuildAtlantisExterior(exterior);
                return;
            }
            // The imported facade spans the entire podium in one mesh, including the tunnel.
            var towerAsset=cityName=="Helix" ? null : Resources.Load<GameObject>("FamilyTowerExterior/ParametricFacade");
            if(towerAsset)
            {
                var facade=Instantiate(towerAsset,exterior,false);
                facade.name="Parametric facade · randum";
                foreach(var view in facade.GetComponentsInChildren<MeshRenderer>())
                    view.sharedMaterial=view.name switch
                    {
                        "Curved Glazing" => glass,
                        "Lower Ribbon" or "Middle Ribbon" or "Crown Ribbon" => teal,
                        "Terraces" => stone,
                        _ => graphite
                    };
            }
            Box(exterior,"Rear curtainwall",new Vector3(0,30.25f,-24.13f),new Vector3(30.35f,59.5f,.26f),graphite,false);
            for(int side=-1;side<=1;side+=2)
            {
                Box(exterior,"Vertical structural core",new Vector3(side*15.05f,30.7f,-23.7f),new Vector3(.36f,62f,.45f),stone,false);
                Box(exterior,"Façade light line",new Vector3(side*15.2f,30.7f,-.12f),new Vector3(.12f,62f,.24f),teal,false);
                if(cityName!="Helix")
                    Box(exterior,"Podium light line",new Vector3(side*10.6f,-42f,-2.35f),new Vector3(.16f,84f,.16f),teal,false);
                if(!towerAsset)
                    Box(exterior,"Side curtainwall",new Vector3(side*15.19f,30.25f,-12),new Vector3(.24f,59.5f,24.2f),graphite,false);
            }
            for(int i=2;i<=13;i++)
            {
                float y=(i-1)*StoreyHeight;
                Box(exterior,"Floor edge "+i,new Vector3(0,y-.37f,-12),new Vector3(30.25f,.34f,24.15f),stone,false);
                if(i<13)
                {
                    distantFronts[i]=Box(exterior,"Distant window glazing",new Vector3(0,y+1.28f,.10f),
                        new Vector3(30.1f,3.49f,.08f),graphite,false);
                    Box(exterior,"Curtainwall amber ribbon",new Vector3(0,y+2.94f,.15f),
                        new Vector3(29.98f,.07f,.07f),warm,false);
                    Box(exterior,"Glazed front lintel",new Vector3(0,y+3.8f,-.08f),new Vector3(30,.25f,.21f),graphite,false);
                    for(int col=-2;col<=2;col++)
                        Box(exterior,"Curtain wall frame",new Vector3(col*6f,y+1.77f,-.02f),new Vector3(.11f,3.55f,.16f),graphite,false);
                }
            }
        }

        void BuildHelixPassage(Transform exterior)
        {
            // The six-lane deck runs east-west through the podium, below the residential floors.
            var passage=Point(exterior,"Helix · expressway tunnel",new Vector3(0,-32f,-12f));
            const float length=34f, halfOpening=13.5f, wingWidth=8f;
            const float underside=-1.5f, ceiling=8.5f;
            foreach(int side in new[]{-1,1})
            {
                float wing=side*(halfOpening+wingWidth*.5f);
                Box(passage,"Residential wing",new Vector3(0,12f,wing),
                    new Vector3(length,152f,wingWidth),graphite);
                Box(passage,"Tunnel wall",new Vector3(0,3.5f,side*(halfOpening+.15f)),
                    new Vector3(length,10f,.30f),stone,false);
                for(int bay=-15;bay<=15;bay+=5)
                {
                    Box(passage,"Wall joint",new Vector3(bay,3.75f,side*(halfOpening-.06f)),
                        new Vector3(.14f,7.5f,.12f),graphite,false);
                    Box(passage,"Light panel",new Vector3(bay,5.25f,side*(halfOpening-.15f)),
                        new Vector3(2.4f,.12f,.1f),warm,false);
                }
                Box(passage,"Tunnel guide light",new Vector3(0,1.35f,side*(halfOpening-.04f)),
                    new Vector3(length,.14f,.08f),teal,false);
                Box(passage,"Service channel",new Vector3(0,6.65f,side*(halfOpening-.16f)),
                    new Vector3(length,.55f,.32f),graphite,false);
                for(int level=0;level<12;level++)
                {
                    float y=35f+level*StoreyHeight;
                    Box(passage,"Wing glazing",new Vector3(0,y,side*(halfOpening+wingWidth+.06f)),
                        new Vector3(length-.6f,3.2f,.12f),glass,false);
                    Box(passage,"Wing ribbon",new Vector3(0,y+1.6f,side*(halfOpening+wingWidth+.15f)),
                        new Vector3(length-.6f,.11f,.1f),teal,false);
                    Box(passage,"Wing terrace",new Vector3(0,y-1.7f,wing),
                        new Vector3(length+.5f,.35f,wingWidth+.65f),stone,false);
                }
                foreach(int end in new[]{-1,1})
                {
                    Box(passage,"Portal pier",new Vector3(end*length*.5f,3.5f,side*(halfOpening+.45f)),
                        new Vector3(.8f,10f,.9f),stone,false);
                    Box(passage,"Portal marker",new Vector3(end*(length*.5f+.42f),3.5f,side*(halfOpening+.45f)),
                        new Vector3(.06f,9f,.14f),warm,false);
                }
            }
            Box(passage,"Lower podium",new Vector3(0,(underside-56f)*.5f,0),
                new Vector3(length,56f+underside,halfOpening*2f),graphite);
            Box(passage,"Upper podium",new Vector3(0,(ceiling+32f)*.5f,0),
                new Vector3(length,32f-ceiling,halfOpening*2f),graphite);
            foreach(int end in new[]{-1,1})
            {
                float x=end*(length*.5f+.09f);
                for(int level=0;level<4;level++)
                {
                    float y=12f+level*5.1f;
                    Box(passage,"Portal glazing",new Vector3(x,y,0),
                        new Vector3(.16f,3.2f,26.8f),glass,false);
                    Box(passage,"Portal lintel",new Vector3(x,y-1.7f,0),
                        new Vector3(.45f,.34f,27.2f),stone,false);
                    Box(passage,"Portal light band",new Vector3(x+end*.25f,y-1.7f,0),
                        new Vector3(.07f,.11f,27.2f),teal,false);
                }
                for(int bay=-2;bay<=2;bay++)
                    Box(passage,"Portal mullion",new Vector3(x,20.25f,bay*5.35f),
                        new Vector3(.34f,23.5f,.22f),stone,false);
                Box(passage,"Tunnel entrance trim",new Vector3(x,8.85f,0),
                    new Vector3(.55f,.65f,27.7f),stone,false);
                Box(passage,"Tunnel entrance light",new Vector3(x+end*.29f,8.85f,0),
                    new Vector3(.06f,.19f,27.5f),warm,false);
            }
            for(int x=-16;x<=16;x+=4)
            {
                Box(passage,"Ceiling rib",new Vector3(x,ceiling-.16f,0),
                    new Vector3(.42f,.32f,halfOpening*2f),stone,false);
                foreach(int side in new[]{-1,1})
                    Box(passage,"Overhead light",new Vector3(x,ceiling-.35f,side*6f),
                        new Vector3(.26f,.06f,7f),teal,false);
            }
            foreach(int side in new[]{-1,1})
            {
                var lamp=Point(passage,"Tunnel illumination",new Vector3(side*8f,7.5f,0)).gameObject.AddComponent<Light>();
                lamp.type=LightType.Point;
                lamp.color=new Color(.83f,.91f,1f);
                lamp.range=17f;
                lamp.intensity=2.2f;
                lamp.shadows=LightShadows.None;
            }
        }

        void BuildAtlantisExterior(Transform exterior)
        {
            var shell = Paint("Atlantis midnight blue",new Color(.035f,.12f,.21f));
            var pearl = Paint("Atlantis porcelain",new Color(.78f,.84f,.87f));
            var light = Paint("Atlantis lagoon light",new Color(.08f,.83f,.88f),1.2f);
            var copper = Paint("Atlantis brushed copper",new Color(.68f,.32f,.11f));
            // The podium meets the existing low roof and extends into the block.
            Box(exterior,"Residential base",new Vector3(0,-35,-12),new Vector3(22,70,17),shell,false);
            Box(exterior,"Transfer deck",new Vector3(0,-.55f,-12),new Vector3(30.4f,1.1f,24.3f),pearl,false);
            Box(exterior,"Rear wall",new Vector3(0,30.5f,-24.12f),new Vector3(30.3f,61f,.25f),shell,false);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*15.1f;
                Box(exterior,"Side glazing",new Vector3(x,30.5f,-12),new Vector3(.25f,61f,24),shell,false);
                Box(exterior,"Podium spine",new Vector3(side*10,-35,-3.3f),new Vector3(1.3f,70,.7f),pearl,false);
                Box(exterior,"Spine lighting",new Vector3(side*10,-35,-2.91f),new Vector3(.22f,70,.08f),light,false);
                for(int fin=0;fin<6;fin++)
                {
                    float z=-2f-fin*4f;
                    float height=64f+fin*1.7f;
                    Box(exterior,"Porcelain fin",new Vector3(x+side*.42f,height*.5f,z),
                        new Vector3(1.15f,height,.48f),pearl,false);
                    Box(exterior,"Fin edge",new Vector3(x+side*1.03f,height*.5f,z),
                        new Vector3(.08f,height,.18f),fin%3==0?light:copper,false);
                }
                for(int level=0;level<6;level++)
                {
                    var brace=Box(exterior,"Diagonal support",new Vector3(side*5,-64+level*11f,-3.4f),
                        new Vector3(.85f,14.4f,.8f),copper,false);
                    brace.transform.localRotation=Quaternion.Euler(0,0,side*(level%2==0?44f:-44f));
                }
            }
            for(int level=2;level<=13;level++)
            {
                float y=(level-1)*StoreyHeight;
                Box(exterior,"Deck",new Vector3(0,y-.37f,-12),new Vector3(30.3f,.42f,24.25f),pearl,false);
                if(level==13) continue;
                distantFronts[level]=Box(exterior,"Window glazing",new Vector3(0,y+1.65f,.1f),
                    new Vector3(30.1f,4.4f,.1f),shell,false);
                Box(exterior,"Deck light",new Vector3(0,y-.36f,.15f),new Vector3(30.3f,.1f,.12f),light,false);
                for(int column=-4;column<=4;column++)
                    Box(exterior,"Window mullion",new Vector3(column*3.35f,y+1.9f,.19f),
                        new Vector3(.12f,4.3f,.15f),copper,false);
            }
            Box(exterior,"Roof lantern",new Vector3(0,64,-12),new Vector3(20,5,14),shell,false);
            Box(exterior,"Lantern band",new Vector3(0,66.4f,-12),new Vector3(20.3f,.35f,14.3f),light,false);
        }

        internal void FurnishLivingFloor(Transform suite)
        {
            floors[1]=suite;
            AddLivingChildren(suite,new Vector3(.35f,0,-1.70f),Vector3.right);
            BuildLiftCab(suite,new Vector3(2.62f,0,-6.83f),1);
            lifts[1].Root.localScale=new Vector3(.75f,.90f,.90f);
            var wash=Point(suite,"Floor 1 bathroom",new Vector3(-6.4f,0,-5.55f));
            Bathroom(wash,2.15f,2.62f);
            FurnishAquarium(suite,new Vector3(-6.45f,0,-2.10f),90f);
        }

        void AddLivingChildren(Transform home,Vector3 middle,Vector3 row)
        {
            livingChildren=Point(home,"Family living room children",Vector3.zero);
            for(int i=0;i<5;i++)
                Point(livingChildren,"Family activity spot "+(i+1),middle+row*((i-2)*.76f)+Vector3.up*.025f);
        }

        void AddFamilyWing(Transform floor,int level,Vector3 middle,Vector3 row,Vector3 center,Vector3 size)
        {
            var group=Point(floor,"Household companions",Vector3.zero);
            familyWings[level]=group;
            var volume=group.gameObject.AddComponent<BoxCollider>();
            volume.center=center;
            volume.size=size;
            volume.isTrigger=true;
            familyVolumes[level]=volume;
            for(int i=0;i<3;i++)
                Point(group,"Family companion spot "+(i+1),middle+row*((i-1)*1.12f)+Vector3.up*.05f);
        }

        void FurnishAquarium(Transform home,Vector3 position,float facing)
        {
            const string folder="FamilyTowerAquarium/";
            var prefab=Resources.Load<GameObject>(folder+"LivingRoomAquarium");
            if(!prefab || aquarium) return;
            aquarium=Point(home,"Living-room aquarium",position);
            aquarium.localRotation=Quaternion.Euler(0,facing,0);
            Box(aquarium,"Aquarium cabinet",new Vector3(0,.32f,0),new Vector3(1.59f,.64f,.96f),oak);
            var collider=aquarium.gameObject.AddComponent<BoxCollider>();
            collider.center=new Vector3(0,1.13f,0);
            collider.size=new Vector3(1.52f,.96f,.90f);
            var tank=Instantiate(prefab,aquarium,false);
            tank.transform.localPosition=Vector3.up*.64f;
            var sand=Paint("Aquarium sand",new Color(.72f,.63f,.46f));
            var coral=Paint("Aquarium coral",new Color(.73f,.22f,.38f));
            var violet=Paint("Aquarium blue fronds",new Color(.28f,.41f,.73f),.08f);
            var firstFish=Paint("Aquarium fish markings",Color.white,.06f);
            firstFish.mainTexture=Resources.Load<Texture2D>(folder+"fish1");
            var secondFish=Paint("Aquarium fish stripes",Color.white,.07f);
            secondFish.mainTexture=Resources.Load<Texture2D>(folder+"fish2");
            foreach(var mesh in tank.GetComponentsInChildren<MeshRenderer>())
            {
                var material=mesh.name switch
                {
                    "Aquarium glazing" => glass,
                    "Sand bed" => sand,
                    "Violet coral" or "Blue fronds" => violet,
                    "Rose coral" => coral,
                    "Aquatic plants" or "Aquatic shrub" => green,
                    "Lamp strip" => teal,
                    "Pebbles" or "Rock shelter" => stone,
                    "Fish 1" => firstFish,
                    "Fish 2" => secondFish,
                    "Fish 3" => warm,
                    _ => graphite
                };
                var slots=mesh.sharedMaterials;
                for(int i=0;i<slots.Length;i++) slots[i]=material;
                mesh.sharedMaterials=slots;
                if(mesh.name=="Aquarium glazing") mesh.shadowCastingMode=ShadowCastingMode.Off;
            }
            for(int i=0;i<aquariumFish.Length;i++) aquariumFish[i]=tank.transform.Find("Fish "+(i+1));
            SwimAquariumFish();
        }

        void SwimAquariumFish()
        {
            for(int i=0;i<aquariumFish.Length;i++)
            {
                var fish=aquariumFish[i];
                if(!fish) continue;
                float t=Time.time*(.28f+i*.045f)+i*2.12f;
                float x=Mathf.Cos(t),z=Mathf.Sin(t);
                fish.SetLocalPositionAndRotation(new Vector3(x*.49f,.36f+i*.16f+Mathf.Sin(t*2f)*.035f,z*.25f),
                    Quaternion.LookRotation(new Vector3(-z*.49f,0,x*.25f))*
                    Quaternion.Euler(0,Mathf.Sin(t*15f)*6f,0));
            }
        }

        internal bool EnsurePosition(Vector3 position)
        {
            int level=LevelAt(position);
            if(level<2 || !apartment.EnsureSuite()) return false;
            OpenFloor(level);
            return floors[level];
        }

        void OpenFloor(int level)
        {
            if(visibleFloor>=2 && visibleFloor!=level) CloseUpperFloor();
            visibleFloor=level;
            if(!floors[level]) BuildFloor(level);
            floors[level].gameObject.SetActive(true);
            if(distantFronts[level]) distantFronts[level].SetActive(false);
        }

        void CloseUpperFloor()
        {
            if(floors[visibleFloor]) floors[visibleFloor].gameObject.SetActive(false);
            if(distantFronts[visibleFloor]) distantFronts[visibleFloor].SetActive(true);
        }

        void BuildFloor(int level)
        {
            var floor=Point(transform,level.ToString("00")+" "+FloorNames[level],Vector3.zero);
            floor.position=FloorOrigin(level);
            floors[level]=floor;
            if(level==13) PoolDeck(floor);
            else
            {
                Box(floor,"Walkable floor",new Vector3(0,-.13f,-12),new Vector3(30,.26f,24),level==4||level==5 ? graphite : stone);
                Box(floor,"Ceiling",new Vector3(0,3.77f,-12),new Vector3(30,.22f,24),graphite);
                Box(floor,"Panoramic glass",new Vector3(0,1.85f,.02f),new Vector3(30,3.7f,.10f),glass);
                foreach(float side in new[]{-1f,1f})
                    Box(floor,"Side wall",new Vector3(side*14.95f,1.85f,-12),new Vector3(.16f,3.7f,24),graphite);
                for(int i=-2;i<=2;i++)
                    Box(floor,"Ceiling strip",new Vector3(i*5.8f,3.61f,-11.5f),new Vector3(.12f,.05f,17.3f),teal,false);
            }
            Box(floor,"Lift lobby wall",new Vector3(0,1.7f,-23.92f),new Vector3(30,3.4f,.16f),graphite);
            BuildLiftCab(floor,new Vector3(2.28f,0,-23.75f),level);
            Sign(floor,level.ToString("00")+"   "+FloorNames[level].ToUpperInvariant(),
                new Vector3(2.28f,3.08f,-21.30f),180,2.8f);
            Bathroom(Point(floor,"Bathroom",new Vector3(12.55f,0,-21.7f)),4.35f,4.15f);
            AddLight(floor,new Vector3(-5f,3.4f,-9.2f),level is 4 or 5 ? new Color(.38f,.45f,1f) : new Color(1f,.81f,.63f),13f);
            AddLight(floor,new Vector3(6f,3.45f,-13.5f),level==5 ? new Color(.88f,.35f,1f) : new Color(.64f,.86f,1f),14f);
            switch(level)
            {
                case 2: Bedrooms(floor,false);break;
                case 3: Bedrooms(floor,true);break;
                case 4: Cinema(floor);break;
                case 5: Lounge(floor,true);break;
                case 6: Library(floor);break;
                case 7: Garden(floor);break;
                case 8: Laboratory(floor);break;
                case 9: Nursery(floor);break;
                case 10: KartCircuit(floor);break;
                case 11: Wardrobe(floor);break;
                case 12: Lounge(floor,false);break;
            }
        }

        void BuildLiftCab(Transform parent,Vector3 position,int level,float scale=1f)
        {
            var portal=Point(parent,"Elevator entrance",position);
            portal.localScale=Vector3.one*scale;
            var cab=new LiftCab { Root=portal, Level=level };
            lifts[level]=cab;
            cab.Arrival=Point(portal,"Elevator arrival",new Vector3(0,.08f,1.53f));
            Box(portal,"Cab rear wall",new Vector3(0,1.30f,.075f),new Vector3(2.36f,2.6f,.15f),graphite);
            Box(portal,"Cab floor",new Vector3(0,-.04f,1.21f),new Vector3(2.36f,.085f,2.42f),stone);
            Box(portal,"Cab ceiling",new Vector3(0,2.62f,1.21f),new Vector3(2.36f,.14f,2.42f),graphite);
            Box(portal,"Cab ceiling light",new Vector3(0,2.54f,1.08f),new Vector3(1.6f,.04f,.88f),teal,false);
            var doorway=Point(portal,"Sliding elevator doors",new Vector3(0,0,2.33f));
            if(AddLiftModel(doorway,"LiftDoors",Vector3.zero,Vector3.one))
            {
                var model=doorway.Find("LiftDoors");
                cab.LeftDoor=model.Find("Left door");
                cab.RightDoor=model.Find("Right door");
            }
            cab.LeftDoor=cab.LeftDoor ? cab.LeftDoor : Box(doorway,"Left door",new Vector3(-.44f,1.18f,.025f),
                new Vector3(.87f,2.35f,.08f),stone,false).transform;
            cab.RightDoor=cab.RightDoor ? cab.RightDoor : Box(doorway,"Right door",new Vector3(.44f,1.18f,.025f),
                new Vector3(.87f,2.35f,.08f),stone,false).transform;
            cab.LeftClosed=cab.LeftDoor.localPosition;
            cab.RightClosed=cab.RightDoor.localPosition;
            foreach(float side in new[]{-1f,1f})
            {
                Box(portal,"Cab side wall",new Vector3(side*1.12f,1.28f,1.21f),new Vector3(.14f,2.56f,2.42f),graphite);
                Box(portal,"Elevator jamb",new Vector3(side*.99f,1.17f,2.37f),new Vector3(.15f,2.34f,.15f),graphite,false);
                Box(portal,"Elevator light strip",new Vector3(side*.94f,1.17f,2.462f),new Vector3(.04f,2.3f,.035f),teal,false);
            }
            Box(portal,"Elevator sign backing",new Vector3(0,2.55f,2.39f),new Vector3(2.36f,.28f,.16f),graphite,false);
            Sign(portal,"ELEVATOR",new Vector3(0,2.56f,2.48f),180,3.4f);
            Sign(portal,"FLOOR CONTROLS  ·  E / X",new Vector3(0,2.24f,.18f),180,2.45f);
            for(int floor=apartment.UsesExistingHome ? 1 : 0;floor<LiftLabels.Length;floor++)
            {
                float x=(floor<7 ? .52f : -.52f);
                float y=1.98f-(floor%7)*.235f;
                string label=floor.ToString("00")+"  "+LiftLabels[floor];
                var button=Box(portal,label,new Vector3(x,y,.19f),new Vector3(.99f,.205f,.072f),
                    floor==level ? teal : graphite);
                cab.Buttons[floor]=button.GetComponent<Collider>();
                cab.Faces[floor]=button.GetComponent<Renderer>();
                Sign(portal,label,new Vector3(x,y,.233f),180,1.46f);
            }
        }

        internal static bool AddLiftModel(Transform parent,string model,Vector3 position,Vector3 scale)
        {
            var prefab=Resources.Load<GameObject>("FamilyTowerElevator/"+model);
            if(!prefab) return false;
            var lift=Instantiate(prefab,parent,false);
            lift.name=model;
            lift.transform.localPosition=position;
            lift.transform.localScale=scale;
            return true;
        }

        void Bathroom(Transform room,float width,float depth)
        {
            float x=width*.5f,z=depth*.5f;
            Box(room,"Bathroom tile",new Vector3(0,.012f,0),new Vector3(width,.024f,depth),linen,false);
            Box(room,"Bathroom back wall",new Vector3(0,1.29f,-z),new Vector3(width,2.58f,.12f),stone);
            foreach(float side in new[]{-1f,1f})
                Box(room,"Bathroom side",new Vector3(side*x,1.29f,0),new Vector3(.10f,2.58f,depth),stone);
            Box(room,"Privacy return",new Vector3(-x+.29f,1.29f,z),new Vector3(.62f,2.58f,.10f),stone);
            Box(room,"Sink vanity",new Vector3(.37f,.42f,-z+.32f),new Vector3(.60f,.85f,.43f),teal);
            Box(room,"Basin",new Vector3(.37f,.89f,-z+.32f),new Vector3(.65f,.09f,.48f),linen,false);
            Box(room,"Mirror",new Vector3(.37f,1.49f,-z+.072f),new Vector3(.67f,.68f,.018f),glass,false);
            Box(room,"Toilet cistern",new Vector3(-.48f,.45f,-z+.22f),new Vector3(.41f,.9f,.30f),linen);
            Box(room,"Toilet seat",new Vector3(-.48f,.25f,-z+.57f),new Vector3(.39f,.50f,.54f),linen);
            if(width>3f)
            {
                Box(room,"Shower tray",new Vector3(-x+.36f,.075f,.2f),new Vector3(.66f,.15f,.86f),teal);
                Box(room,"Shower glass",new Vector3(-x+.74f,1.05f,.2f),new Vector3(.04f,1.8f,.86f),glass);
            }
            Sign(room,"BATHROOM",new Vector3(0,2.42f,z+.05f),180,1.85f);
        }

        void Bedrooms(Transform floor,bool adult)
        {
            if(adult)
            {
                suiteVolume=Point(floor,"Companion suites interior",Vector3.zero).gameObject.AddComponent<BoxCollider>();
                suiteVolume.center=new Vector3(0,1.75f,-12f);
                suiteVolume.size=new Vector3(29.7f,3.5f,23.7f);
                suiteVolume.isTrigger=true;
            }
            else AddFamilyWing(floor,2,new Vector3(-3.45f,0,-20.35f),Vector3.right,
                new Vector3(0,1.75f,-12),new Vector3(29.7f,3.5f,23.7f));
            for(int i=0;i<6;i++)
            {
                float x=-10.5f+i%3*10.5f;
                float z=i<3 ? -4.45f : -14.3f;
                var room=Point(floor,(adult?"Companion suite ":"Kids’ bedroom ")+(i+1),new Vector3(x,0,z));
                Box(room,"Rug",new Vector3(0,.015f,0),new Vector3(7.4f,.026f,6f),adult?teal:linen,false);
                Box(room,"Room divider",new Vector3(-4.2f,1.4f,0),new Vector3(.15f,2.8f,7.7f),graphite);
                Box(room,"Room headwall",new Vector3(0,1.4f,3.8f),new Vector3(8.45f,2.8f,.16f),graphite);
                var mattress=Bed(room,adult?"Family bed":"Child bed",new Vector3(-1.75f,0,1.45f),adult?2.3f:1.1f);
                if(!adult) Bed(room,"Child bed",new Vector3(.35f,0,1.45f),1.1f);
                Box(room,"Bench",new Vector3(1.5f,.32f,-1.75f),new Vector3(2.1f,.64f,.74f),oak);
                Box(room,"Desk",new Vector3(2.9f,.45f,1.4f),new Vector3(1.4f,.9f,.61f),oak);
                Sign(room,(adult?"SUITE ":"ROOM ")+(i+1).ToString("00"),new Vector3(0,2.1f,-3.35f),180,2.4f);
                if(adult)
                    suites.Add((Point(room,"Companion welcome",new Vector3(-1.75f,.05f,-.26f)),
                        Point(room,"Companion sleep",new Vector3(-1.75f,.62f,1.45f)),mattress));
                else
                {
                    childRoomSpots.Add(Point(room,"Child activity area",new Vector3(-1.5f,.05f,-1.6f)));
                    childRoomSpots.Add(Point(room,"Second child activity area",new Vector3(.04f,.05f,-1.6f)));
                }
            }
        }

        BoxCollider Bed(Transform room,string label,Vector3 at,float width)
        {
            Box(room,label,at+Vector3.up*.23f,new Vector3(width,.46f,2.2f),oak);
            var mattress=Box(room,"Mattress",at+Vector3.up*.53f,new Vector3(width-.04f,.18f,2.12f),linen)
                .GetComponent<BoxCollider>();
            Box(room,"Quilt",at+new Vector3(0,.63f,-.14f),new Vector3(width-.07f,.035f,1.67f),teal,false);
            Box(room,"Pillow",at+new Vector3(0,.65f,.79f),new Vector3(width*.63f,.14f,.36f),linen,false);
            return mattress;
        }

        void Cinema(Transform floor)
        {
            var screen=Box(floor,"Projection screen",new Vector3(0,2.03f,-19.35f),new Vector3(6.25f,3.51f,.155f),graphite);
            screen.transform.localRotation=Quaternion.Euler(0,180,0);
            for(int row=0;row<3;row++) for(int seat=-4;seat<=4;seat++)
                Chair(floor,new Vector3(seat*1.12f,0,-9.2f-row*2.0f),teal);
            var station=Point(floor,"Cinema controls",new Vector3(.55f,.1f,-7.3f));
            station.gameObject.SetActive(false);
            var venue=station.gameObject.AddComponent<LeisureVenue>();
            venue.Activity=LeisureVenue.Kind.Cinema;
            venue.Player=player;
            var avatar=player ? player.GetComponent<PlayerCompanionActivities>() : null;
            if(avatar) venue.Avatar=avatar.Avatar;
            venue.Focus=screen.transform;
            venue.CameraPoint=Point(floor,"Cinema camera",new Vector3(.4f,1.46f,-10.2f));
            venue.PlayerSeat=Seat(Point(floor,"Cinema player seat",new Vector3(.55f,.79f,-9.18f)));
            venue.AllySeat=Seat(Point(floor,"Cinema ally seat",new Vector3(-.55f,.79f,-9.18f)));
            station.gameObject.SetActive(true);
        }

        static VehicleSeatPose Seat(Transform point)
        {
            point.localRotation=Quaternion.Euler(0,180,0);
            return new VehicleSeatPose { Seat=point, LeftFoot=new Vector3(-.2f,-.52f,.33f),
                RightFoot=new Vector3(.2f,-.52f,.33f),LeftHand=new Vector3(-.25f,.12f,.26f),
                RightHand=new Vector3(.25f,.12f,.26f) };
        }

        void Lounge(Transform floor,bool club)
        {
            var clubAsset=club ? Resources.Load<GameObject>("FamilyTowerClub/NightClub") : null;
            var restaurant=club ? null : Resources.Load<GameObject>("FamilyTowerRestaurant/FloatingRestaurant");
            Box(floor,club?"Dance floor":"Dining floor",new Vector3(-3f,.018f,-10f),new Vector3(11f,.036f,10f),club?teal:oak,false);
            Box(floor,"Bar counter",new Vector3(7.4f,.60f,-8f),new Vector3(2.35f,1.22f,8.1f),oak);
            Box(floor,"Bar light",new Vector3(6.18f,1.13f,-8f),new Vector3(.06f,.07f,8.18f),warm,false);
            Sign(floor,club?"PRIVATE CLUB · ADULTS":"FAMILY DINING",new Vector3(7.45f,2.3f,-4f),0,3.4f);
            for(int i=0;!restaurant && i<6;i++)
            {
                float x=i<3? -10.8f:1.7f;
                float z=-3.7f-i%3*4.1f;
                if(!clubAsset || i>=3) Table(floor,new Vector3(x,0,z));
            }
            if(club)
            {
                Box(floor,"Performance stage",new Vector3(-3f,.22f,-3f),new Vector3(9,.44f,4),graphite);
                Box(floor,"Stage light",new Vector3(-3f,.39f,-5.01f),new Vector3(9,.08f,.08f),warm,false);
                if(clubAsset) FurnishImportedClub(floor,clubAsset);
                dance=Point(floor,"Dance with your companion",new Vector3(-3f,.08f,-10.2f));
                clubVolume=Point(floor,"Private dance venue",Vector3.zero).gameObject.AddComponent<BoxCollider>();
                clubVolume.center=new Vector3(0,1.7f,-12);
                clubVolume.size=new Vector3(29.7f,3.4f,23.7f);
                clubVolume.isTrigger=true;
                for(int i=0;i<clubSpots.Length;i++)
                    clubSpots[i]=Point(floor,"Companion dance lounge",new Vector3(-2.35f+i*1.18f,.05f,-21.8f));
            }
            else
            {
                if(restaurant) FurnishImportedRestaurant(floor,restaurant);
                Shop(floor,"Family kitchen",new Vector3(4.95f,.1f,-10.5f),FreeRoamShop.Kind.Cook);
                Shop(floor,"Order a meal",new Vector3(4.95f,.1f,-5.3f),FreeRoamShop.Kind.Food);
            }
        }

        void FurnishImportedRestaurant(Transform floor,GameObject prefab)
        {
            var restaurant=Instantiate(prefab,floor,false);
            restaurant.name="Floating Restaurant · VertaScan";
            var feature=Paint("Dining room aquarium",new Color(.06f,.34f,.39f),.33f);
            foreach(var mesh in restaurant.GetComponentsInChildren<MeshFilter>())
            {
                var renderer=mesh.GetComponent<MeshRenderer>();
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                {
                    slots[i]=slots[i]?.name switch
                    {
                        "leather" => teal,
                        "chairs" => graphite,
                        "table" => oak,
                        "aquarium" => feature,
                        "bar backwall" => warm,
                        _ => stone
                    };
                }
                renderer.sharedMaterials=slots;
                if(mesh.name is "Overhead ring" or "Bar display") continue;
                var bounds=mesh.sharedMesh.bounds;
                var collider=mesh.gameObject.AddComponent<BoxCollider>();
                collider.center=bounds.center;
                collider.size=bounds.size;
            }
        }

        void FurnishImportedClub(Transform floor,GameObject prefab)
        {
            var club=Instantiate(prefab,floor,false);
            club.name="Night Dance Club · 00amza";
            Box(floor,"DJ desk",new Vector3(-3f,.94f,-2.9f),new Vector3(1.8f,1f,.60f),graphite);
            Box(floor,"Mixer controls",new Vector3(-3f,1.46f,-2.9f),new Vector3(1.25f,.055f,.37f),teal,false);
            var upholstery=ClubMaterial("Interior",new Color(.73f,.53f,.74f));
            var hardware=ClubMaterial("DJSet",Color.white);
            var spotlight=ClubMaterial("Spotlight",new Color(.60f,.76f,1f));
            var glow=ClubMaterial("neon",new Color(.5f,.84f,1f));
            foreach(var mesh in club.GetComponentsInChildren<MeshFilter>())
            {
                var renderer=mesh.GetComponent<MeshRenderer>();
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                {
                    slots[i]=slots[i]?.name switch
                    {
                        "Interior" => upholstery,
                        "DJSet" => hardware,
                        "SpotLight" => spotlight,
                        "Disco" => glow,
                        _ => teal
                    };
                }
                renderer.sharedMaterials=slots;
                if(mesh.name.StartsWith("Stage spots") || mesh.name=="Disco globe") continue;
                var bounds=mesh.sharedMesh.bounds;
                var collider=mesh.gameObject.AddComponent<BoxCollider>();
                collider.center=bounds.center;
                collider.size=bounds.size;
            }
        }

        Material ClubMaterial(string texture,Color tint)
        {
            var material=Paint("Club "+texture,tint);
            material.mainTexture=Resources.Load<Texture2D>("FamilyTowerClub/"+texture);
            return material;
        }

        void Library(Transform floor)
        {
            for(int row=0;row<4;row++) for(int col=0;col<2;col++)
            {
                float x=col==0?-10f:9f;
                float z=-3f-row*4f;
                var shelf=Point(floor,"Bookcase",new Vector3(x,0,z));
                Box(shelf,"Cabinet",new Vector3(0,1.28f,0),new Vector3(3.1f,2.56f,.57f),oak);
                for(int level=0;level<3;level++) for(int book=0;book<9;book++)
                    Box(shelf,"Book spine",new Vector3(-1.36f+book*.30f,.38f+level*.74f,.30f),
                        new Vector3(.21f,.44f+book%3*.06f,.10f),book%3==0?teal:book%3==1?linen:warm,false);
            }
            Table(floor,new Vector3(0,0,-7f));
            Table(floor,new Vector3(0,0,-12.5f));
            library=Point(floor,"Library reading desk",new Vector3(-.8f,.05f,-10.4f));
        }

        void Garden(Transform floor)
        {
            for(int row=0;row<4;row++) for(int col=0;col<3;col++)
            {
                Vector3 point=new(-9f+col*9f,0,-3f-row*4f);
                Box(floor,"Raised grow bed",point+Vector3.up*.31f,new Vector3(4.6f,.62f,2.1f),oak);
                Box(floor,"Irrigated greens",point+Vector3.up*.64f,new Vector3(4.4f,.12f,1.9f),green,false);
                for(int i=0;i<5;i++)
                {
                    var plant=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    plant.transform.SetParent(floor,false);
                    plant.transform.localPosition=point+new Vector3(-1.7f+i*.84f,.83f,0);
                    plant.transform.localScale=new Vector3(.56f,.46f,.51f);
                    plant.GetComponent<Collider>().enabled=false;
                    plant.GetComponent<Renderer>().sharedMaterial=green;
                }
            }
            garden=Point(floor,"Garden harvest",new Vector3(-3.6f,.1f,-15.1f));
            Sign(floor,"DAILY HARVEST",new Vector3(-3.65f,1.55f,-16.1f),180,2.4f);
        }

        void Laboratory(Transform floor)
        {
            var lab=Resources.Load<GameObject>("FamilyTowerLab/ResearchLab");
            if(lab)
            {
                BuildImportedLab(floor,lab);
                return;
            }
            for(int i=0;i<4;i++)
            {
                var desk=Point(floor,"Research bench",new Vector3(-9f+i*6f,0,-8f));
                Box(desk,"Work surface",new Vector3(0,.53f,0),new Vector3(4f,1.04f,1.37f),graphite);
                var panel=Box(desk,"Local research console",new Vector3(0,1.28f,.05f),new Vector3(1.45f,.68f,.29f),teal);
                WorldHackPanel.RegisterDevice(panel,"atlantis-research-"+i,WorldHackTerminal.Device.Computer);
            }
            Box(floor,"Sample chamber",new Vector3(-5f,.87f,-15f),new Vector3(6f,1.74f,3.2f),stone);
            Box(floor,"Sample display",new Vector3(-5f,1.83f,-15f),new Vector3(5.6f,.7f,2.8f),glass);
        }

        void BuildImportedLab(Transform floor,GameObject model)
        {
            var lab=Instantiate(model,floor,false);
            lab.name="Sci-fi lab · Agata Wilczek";
            bool mainTerminal=false;
            foreach(var renderer in lab.GetComponentsInChildren<MeshRenderer>())
            {
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                    if(slots[i] && slots[i].name.StartsWith("LAB_GLASS",System.StringComparison.Ordinal))
                        slots[i]=glass;
                renderer.sharedMaterials=slots;
                if(!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                if(renderer.name is "Central Research Chamber" or "Instrument Cabinet" or "Specimen Tower" or
                    "Specimen Workbench" or "Forward Pipework" or "Main Research Console")
                {
                    var bounds=filter.sharedMesh.bounds;
                    var collision=renderer.gameObject.AddComponent<BoxCollider>();
                    collision.center=bounds.center;
                    collision.size=bounds.size;
                }
                if(renderer.name!="Main Research Console") continue;
                var anchor=Point(floor,"Main instrument access",Vector3.zero);
                anchor.position=renderer.bounds.center+new Vector3(.72f,0,.35f);
                WorldHackPanel.RegisterDevice(renderer.gameObject,"atlantis-research-0",WorldHackTerminal.Device.Computer,anchor);
                mainTerminal=true;
            }
            for(int i=mainTerminal?1:0;i<4;i++)
            {
                float x=i%2==0 ? -10.65f:10.65f;
                float z=-5.2f-(i/2)*13.2f;
                var desk=Point(floor,"Research data station",new Vector3(x,0,z));
                Box(desk,"Desk",new Vector3(0,.50f,0),new Vector3(1.8f,1f,.82f),graphite);
                var panel=Box(desk,"Research console",new Vector3(0,1.20f,0),new Vector3(1.25f,.47f,.19f),teal);
                WorldHackPanel.RegisterDevice(panel,"atlantis-research-"+i,WorldHackTerminal.Device.Computer);
            }
        }

        void Nursery(Transform floor)
        {
            AddFamilyWing(floor,9,new Vector3(-13.68f,0,-5.75f),Vector3.back,
                new Vector3(0,1.75f,-12),new Vector3(29.7f,3.5f,23.7f));
            var prefab=Resources.Load<GameObject>("FamilyNursery/NurseryCot");
            int index=0;
            for(int row=0;row<10;row++) for(int column=0;column<10;column++)
            {
                float x=-12f+column*(24f/9f);
                float z=-2.1f-row*1.76f;
                var cot=Point(floor,"Nursery cot "+(++index).ToString("000"),new Vector3(x,0,z));
                if(prefab)
                {
                    var model=Instantiate(prefab,cot,false);
                    foreach(var collider in model.GetComponentsInChildren<Collider>()) collider.enabled=false;
                }
                else Box(cot,"Cot",new Vector3(0,.27f,0),new Vector3(.85f,.54f,1.12f),linen,false);
                cots.Add(Point(cot,"Infant position",new Vector3(0,.48f,0)));
            }
            Sign(floor,"FAMILY NURSERY",new Vector3(-4.7f,1.65f,-20.3f),180,3f);
        }

        void Wardrobe(Transform floor)
        {
            for(int i=-2;i<=2;i++)
            {
                var bay=Point(floor,"Wardrobe display",new Vector3(i*4.6f,0,-5f));
                Box(bay,"Wardrobe rack",new Vector3(0,1.37f,0),new Vector3(3.7f,2.74f,.6f),oak);
                Box(bay,"Display trim",new Vector3(0,2.32f,.33f),new Vector3(3.6f,.08f,.14f),warm,false);
                for(int item=0;item<5;item++)
                    Box(bay,"Clothing display",new Vector3(-1.38f+item*.69f,1.52f,.39f),
                        new Vector3(.49f,.90f,.17f),item%3==0?teal:item%3==1?linen:graphite,false);
            }
            Box(floor,"Fitting counter",new Vector3(-3.25f,.55f,-13f),new Vector3(4.2f,1.1f,1.6f),oak);
            Shop(floor,"Wardrobe counter",new Vector3(-3.25f,.1f,-11.79f),FreeRoamShop.Kind.Clothes);
        }

        void KartCircuit(Transform floor)
        {
            if(BuildImportedKartCircuit(floor)) return;
            var oval=Point(floor,"Kart time trial",new Vector3(0,0,-10.5f));
            var kart=oval.gameObject.AddComponent<AtlantisTowerKart>();
            for(int i=0;i<40;i++)
            {
                float angle=i*Mathf.PI*2/40;
                foreach(float side in new[]{-1f,1f})
                {
                    var point=new Vector3(Mathf.Cos(angle)*(10.6f+side*1.6f),.23f,Mathf.Sin(angle)*(6.25f+side*1.6f));
                    var rail=Box(oval,"Track barrier",point,new Vector3(1.38f,.45f,.27f),i%2==0?teal:linen);
                    rail.transform.localRotation=Quaternion.LookRotation(new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)));
                }
            }
            Box(oval,"Start line",new Vector3(10.6f,.018f,0),new Vector3(2.9f,.031f,.36f),linen,false);
            kart.Configure(player,Point(oval,"Kart launch",new Vector3(10.6f,.1f,0)),graphite,teal);
            Sign(floor,"INDOOR KART CIRCUIT",new Vector3(10.6f,1.5f,-12f),180,2.5f);
        }

        bool BuildImportedKartCircuit(Transform floor)
        {
            const string folder="FamilyTowerKart/";
            var track=Resources.Load<GameObject>(folder+"MiniCatalunya");
            var route=Resources.Load<TextAsset>(folder+"RacingLine");
            if(!track || !route) return false;

            // The full-width course occupies an annex behind the tower. The race starts from this floor's kiosk.
            var annex=Point(floor,"Mini Catalunya karting annex",new Vector3(0,0,-72f));
            var circuit=Instantiate(track,annex,false);
            var surface=circuit.transform.Find("Asphalt");
            if(!surface)
            {
                Destroy(annex.gameObject);
                return false;
            }
            var asphalt=surface.gameObject.AddComponent<MeshCollider>();
            asphalt.sharedMesh=surface.GetComponent<MeshFilter>().sharedMesh;
            var race=annex.gameObject.AddComponent<AtlantisTowerKart>();
            if(!race.SetImportedCircuit(route,asphalt))
            {
                Destroy(annex.gameObject);
                return false;
            }
            var course=Paint("Mini Catalunya asphalt and infield",Color.white);
            course.mainTexture=Resources.Load<Texture2D>(folder+"mini_catalunya");
            var rails=Paint("Mini Catalunya barriers",Color.white);
            rails.mainTexture=Resources.Load<Texture2D>(folder+"barriers");
            var clock=Paint("Mini Catalunya timing board",Color.white);
            clock.mainTexture=Resources.Load<Texture2D>(folder+"Race_Timing_Board");
            var ceiling=Paint("Mini Catalunya ceiling",Color.white);
            ceiling.mainTexture=Resources.Load<Texture2D>(folder+"ceiling");
            foreach(var mesh in circuit.GetComponentsInChildren<MeshRenderer>())
            {
                var material=mesh.name switch
                {
                    "Asphalt" or "Infield" or "Curbs" => course,
                    "Barriers" => rails,
                    "Timing board" => clock,
                    "Arena roof" => ceiling,
                    _ => graphite
                };
                var slots=mesh.sharedMaterials;
                for(int i=0;i<slots.Length;i++) slots[i]=material;
                mesh.sharedMaterials=slots;
            }
            for(int i=-2;i<=2;i++)
                AddLight(annex,new Vector3(i*21f,5.6f,0),new Color(.8f,.85f,1f),26f);
            Box(floor,"Kart race kiosk",new Vector3(2.28f,.66f,-17.2f),new Vector3(1.55f,1.32f,.65f),graphite);
            Sign(floor,"MINI CATALUNYA  /  E · X",new Vector3(2.28f,1.69f,-17.55f),0,2.6f);
            var kartFrame=Paint("Kart metal",new Color(.35f,.37f,.4f));
            kartFrame.mainTexture=Resources.Load<Texture2D>(folder+"kart_metal");
            var kartTyres=Paint("Kart tyres",new Color(.48f,.50f,.52f));
            kartTyres.mainTexture=Resources.Load<Texture2D>(folder+"wheelDM");
            race.Configure(player,Point(floor,"Race entry",new Vector3(2.28f,.1f,-18.4f)),graphite,teal,
                Resources.Load<GameObject>(folder+"SprintKart"),kartFrame,kartTyres);
            return true;
        }

        void PoolDeck(Transform floor)
        {
            Box(floor,"Front pool deck",new Vector3(0,-.13f,-2),new Vector3(30,.26f,4),stone);
            Box(floor,"Rear pool deck",new Vector3(0,-.13f,-20),new Vector3(30,.26f,8),stone);
            Box(floor,"West pool deck",new Vector3(-12,-.13f,-10),new Vector3(6,.26f,12),stone);
            Box(floor,"East pool deck",new Vector3(10.5f,-.13f,-10),new Vector3(9,.26f,12),stone);
            var root=Point(floor,"Rooftop swimming pool",new Vector3(-1.5f,0,-10));
            var pool=root.gameObject.AddComponent<CommunalPool>();
            pool.WaterSize=new Vector2(15,12);
            pool.Surface=.11f;
            pool.MinimumY=-2.33f;
            pool.ViewDistance=33f;
            pool.ExitPoint=Point(floor,"Pool return deck",new Vector3(7,.07f,-8f));
            pool.InvitationPanel=Box(floor,"Companion swim invitation",new Vector3(9.1f,1.08f,-7.25f),
                new Vector3(.75f,.40f,.14f),teal).transform;
            Sign(floor,"INVITE TO SWIM",new Vector3(9.1f,1.54f,-7.39f),0,1.75f);
            Box(root,"Pool basin",new Vector3(0,-2.35f,0),new Vector3(15.1f,.28f,12.15f),teal);
            Box(root,"Water",new Vector3(0,.103f,0),new Vector3(14.94f,.011f,11.94f),glass,false);
            for(int i=0;i<7;i++)
                Box(root,"Pool steps",new Vector3(7.20f-i*.33f,-.125f-i*.29f,1.75f),
                    new Vector3(.36f,.25f,2f),stone);
            foreach(float side in new[]{-1f,1f})
            {
                Box(root,"Deep basin wall",new Vector3(side*7.57f,-1.12f,0),new Vector3(.12f,2.23f,12f),teal);
                Box(root,"Basin end wall",new Vector3(0,-1.12f,side*6.04f),new Vector3(15.14f,2.23f,.12f),teal);
                Box(floor,"Roof side barrier",new Vector3(side*14.99f,1.08f,-12),new Vector3(.09f,2.16f,24),glass);
            }
            Box(floor,"Roof observation barrier",new Vector3(0,1.08f,0),new Vector3(30,2.16f,.11f),glass);
            for(int i=0;i<4;i++) Chair(floor,new Vector3(-4f+i*2.65f,0,-2f),linen);
        }

        void Shop(Transform parent,string name,Vector3 point,FreeRoamShop.Kind kind)
        {
            var shop=Point(parent,name,point).gameObject.AddComponent<FreeRoamShop>();
            shop.Player=player;
            shop.Station=kind;
        }

        void Chair(Transform parent,Vector3 point,Material fabric)
        {
            Box(parent,"Seat",point+new Vector3(0,.29f,0),new Vector3(.64f,.58f,.66f),fabric);
            Box(parent,"Backrest",point+new Vector3(0,.69f,.28f),new Vector3(.65f,.54f,.12f),fabric);
        }

        void Table(Transform parent,Vector3 point)
        {
            Box(parent,"Table",point+Vector3.up*.43f,new Vector3(1.75f,.86f,1.1f),oak);
            Chair(parent,point+new Vector3(0,0,1.08f),teal);
            Chair(parent,point+new Vector3(0,0,-1.10f),teal);
        }

        void Update()
        {
            if(!player) player=FindAnyObjectByType<PlayerCharacterController>(FindObjectsInactive.Include);
            if(!player) return;
            if(aquarium && aquarium.gameObject.activeInHierarchy &&
               (player.transform.position-aquarium.position).sqrMagnitude<19f*19f) SwimAquariumFish();
            if(!input) input=player.GetComponent<PlayerInputHandler>();
            if(!session) session=FindAnyObjectByType<FreeRoamSession>();
            if(!locationRegistered && apartment.UsesExistingHome && lowerDirectory && FieldTerminal.Instance)
            {
                var terminal=FieldTerminal.Instance;
                var points=new List<FieldTerminal.Location>(terminal.Locations ?? System.Array.Empty<FieldTerminal.Location>());
                string label=cityName+" Family Tower · Residential lift";
                if(!points.Exists(item=>item.Name==label))
                {
                    points.Add(new FieldTerminal.Location { Name=label,Point=lowerDirectory });
                    terminal.Locations=points.ToArray();
                }
                locationRegistered=true;
            }
            int level=LevelAt(player.transform.position);
            if(level==0 && visibleFloor>=2 && floors[visibleFloor])
            { CloseUpperFloor();visibleFloor=0; }
            if(!player.isActiveAndEnabled || player.IsDead || FieldTerminal.CapturesInput || PhotoMode.CapturesInput ||
                !input || input.ActivityCapturesInput || AtlantisTowerKart.Active ||
                MarsInvasion.CapturesInput || DialogueCloseUp.IsActive || HomeFoodStation.CapturesInput)
            { AimLift(null,-1);liftHint=null;return; }
            var pad=Gamepad.current;var key=Keyboard.current;
            bool use=input.CanProcessInput() && (key?.eKey.wasPressedThisFrame==true ||
                (pad?.buttonWest.wasPressedThisFrame==true && !pad.leftShoulder.isPressed));
            if(UpdateLift(use) || !use) return;
            if(level==7 && Near(garden,2f))
                Notice(FreeRoamEconomy.Instance && FreeRoamEconomy.Instance.Harvest() ?
                    "Fruit and greens added to your inventory." : "The next harvest is ready tomorrow.");
            if(level==6 && Near(library,2f))
                Notice("ATLANTIS ARCHIVE · The first terraces were shielded by the ridge. The glass towers came later.");
            if(level==5 && Near(dance,2f))
            {
                foreach(var ally in CompanionBedSleep.ActiveResidents)
                    if(AtlantisApartment.IsVisiting(ally) && ally.DanceAtResidence(dance))
                    {Notice("J / D-pad Left · Dance together");return;}
                Notice("Bring a companion to the tower to dance together.");
            }
        }

        bool Near(Transform point,float range) => point &&
            (point.position-player.transform.position).sqrMagnitude<range*range;

        bool UpdateLift(bool use)
        {
            LiftCab inside=null;
            liftHint=null;
            foreach(var cab in lifts)
            {
                if(cab==null || !cab.Root.gameObject.activeInHierarchy) continue;
                var local=cab.Root.InverseTransformPoint(player.transform.position);
                bool near=Mathf.Abs(local.x)<1.42f && local.y>-.45f && local.y<2.15f && local.z>=-.10f && local.z<4.12f;
                float opening=Mathf.MoveTowards(cab.Opening,near ? 1f : 0f,Time.unscaledDeltaTime*4.5f);
                if(opening!=cab.Opening)
                {
                    cab.Opening=opening;
                    cab.LeftDoor.localPosition=cab.LeftClosed-Vector3.right*(.83f*opening);
                    cab.RightDoor.localPosition=cab.RightClosed+Vector3.right*(.83f*opening);
                    cab.LeftDoor.gameObject.SetActive(opening<.98f);
                    cab.RightDoor.gameObject.SetActive(opening<.98f);
                }
                if(!near) continue;
                liftHint="Walk into the elevator";
                if(Mathf.Abs(local.x)<1.03f && local.z>.28f && local.z<2.27f) inside=cab;
            }
            if(inside==null)
            {
                AimLift(null,-1);
                return false;
            }
            int button=LiftButtonAt(inside);
            AimLift(inside,button);
            liftHint=button<0 ? "Aim at a floor button · E / X to travel" :
                button==inside.Level ? LiftLabels[button]+" · Current floor" :
                "E / X · "+button.ToString("00")+"  "+LiftLabels[button];
            if(use && button>=0 && button!=inside.Level && Time.unscaledTime>=liftReadyAt) MoveTo(button);
            return true;
        }

        int LiftButtonAt(LiftCab cab)
        {
            var camera=player.PlayerCamera;
            if(!camera) return -1;
            var ray=new Ray(camera.transform.position,camera.transform.forward);
            if(!Physics.Raycast(ray,out var hit,6f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return -1;
            return System.Array.IndexOf(cab.Buttons,hit.collider);
        }

        void AimLift(LiftCab cab,int button)
        {
            if(aimedCab==cab && aimedFloor==button) return;
            if(aimedCab!=null && aimedFloor>=0 && aimedCab.Faces[aimedFloor])
                aimedCab.Faces[aimedFloor].sharedMaterial=aimedFloor==aimedCab.Level ? teal : graphite;
            aimedCab=cab;
            aimedFloor=button;
            if(cab!=null && button>=0) cab.Faces[button].sharedMaterial=warm;
        }

        void MoveTo(int level)
        {
            if(!session || (level>0 && !apartment.EnsureSuite())) return;
            if(level>=2) OpenFloor(level);
            var arrival=lifts[level]?.Arrival;
            if(!arrival) return;
            AimLift(null,-1);
            liftReadyAt=Time.unscaledTime+.55f;
            Physics.SyncTransforms();
            session.TravelOnMars(arrival.position,arrival.rotation);
            apartment.TransferGuests(level);
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        }

        void Notice(string text) { message=text;messageUntil=Time.unscaledTime+5f; }
        void OnGUI()
        {
            if(!player || !player.isActiveAndEnabled || FieldTerminal.CapturesInput || PhotoMode.CapturesInput ||
                AtlantisTowerKart.Active) return;
            int level=LevelAt(player.transform.position);
            string hint=liftHint ?? (Time.unscaledTime<messageUntil ? message :
                level==7 && Near(garden,2f) ? "E / X · Harvest greens and fruit" :
                level==5 && Near(dance,2f) ? "E / X · Invite your companion to dance" :
                level==6 && Near(library,2f) ? "E / X · Read the Atlantis archive" : null);
            if(hint!=null) GUI.Box(new Rect((Screen.width-530)*.5f,Screen.height-164,530,32),hint);
        }

        Material Paint(string name,Color color,float emission=0f)
        {
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,color=color};
            if(emission>0){material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",color*emission);}
            materials.Add(material);return material;
        }

        static Transform Point(Transform parent,string name,Vector3 at)
        {
            var child=new GameObject(name).transform;child.SetParent(parent,false);child.localPosition=at;return child;
        }

        static GameObject Box(Transform parent,string name,Vector3 at,Vector3 size,Material material,bool collider=true)
        {
            var box=GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name=name;box.transform.SetParent(parent,false);box.transform.localPosition=at;box.transform.localScale=size;
            box.GetComponent<Collider>().enabled=collider;
            var renderer=box.GetComponent<Renderer>();renderer.sharedMaterial=material;
            if(material.renderQueue>=(int)RenderQueue.Transparent) renderer.shadowCastingMode=ShadowCastingMode.Off;
            return box;
        }

        static void Sign(Transform parent,string text,Vector3 at,float yaw,float size)
        {
            var label=Point(parent,text,at).gameObject.AddComponent<TextMeshPro>();
            label.transform.localRotation=Quaternion.Euler(0,yaw,0);
            label.text=text;label.fontSize=size;label.alignment=TextAlignmentOptions.Center;
            float width = size == 1.46f ? .89f : size == 2.45f ? 1.92f : 2.15f;
            label.rectTransform.sizeDelta = new Vector2(width, size == 1.46f ? .16f : .22f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Truncate;
            label.enableAutoSizing = true;
            label.fontSizeMin = .45f;
            label.fontSizeMax = size;
            label.color=new Color(.75f,.93f,.92f);
        }

        static void AddLight(Transform parent,Vector3 point,Color color,float range)
        {
            var lamp=Point(parent,"Ceiling light",point).gameObject.AddComponent<Light>();
            lamp.type=LightType.Point;lamp.range=range;lamp.color=color;lamp.intensity=2f;
        }

        void OnDisable() => AimLift(null,-1);
        void OnDestroy()
        {
            towers.Remove(this);
            foreach(var material in materials)
                if(material) { if(Application.isPlaying) Destroy(material); else DestroyImmediate(material); }
        }
    }
}
