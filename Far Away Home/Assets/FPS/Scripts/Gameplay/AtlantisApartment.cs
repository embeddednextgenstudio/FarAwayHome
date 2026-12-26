using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(50)]
    internal sealed class AtlantisApartment : MonoBehaviour
    {
        internal const string MapName = "Atlantis Family Tower · Residential lift";
        const string ModelPath = "AtlantisApartment/PanoramicInterior";
        // Front edge of the low central block, in the authored city grid.
        internal static readonly Vector3 SuiteOrigin = AtlantisCityRuntime.Center +
            new Vector3(-10f * AtlantisCityRuntime.LayoutScale, 73f, 20f * AtlantisCityRuntime.LayoutScale);
        readonly List<Material> coatings = new();
        readonly List<Guest> guests = new();
        readonly List<Bed> companionBeds = new();
        static readonly Dictionary<CompanionBedSleep,Guest> visitors = new();
        Transform suite, entrance, locker;
        BoxCollider interior;
        PlayerCharacterController player;
        FreeRoamShop kitchen;
        AtlantisFamilyTower tower;
        bool storagePlaced;
        bool existingHome;
        float nextFamilyVisit;
        int guestLevel;

        sealed class Bed
        {
            internal Transform Wait, Sleep;
            internal BoxCollider Mattress;
        }

        sealed class Guest
        {
            internal CompanionBedSleep Ally;
            internal BoxCollider Interior, Mattress;
            internal Transform Wait, Sleep, Activity;
            internal Vector3 ReturnPosition;
            internal Quaternion ReturnRotation;
            internal NavMeshAgent Agent;
            internal MainHubFemaleSoldierCompanion Follower;
            internal bool AgentEnabled, FollowerEnabled;
        }

        internal Transform Entrance => entrance;
        internal bool UsesExistingHome => existingHome;

        internal static AtlantisApartment Install(Transform city, PlayerCharacterController player)
        {
            var host = new GameObject("Atlantis Penthouse");
            host.transform.SetParent(city, false);
            host.transform.localScale = Vector3.one / city.lossyScale.x;
            var apartment = host.AddComponent<AtlantisApartment>();
            apartment.player = player;
            apartment.tower = host.AddComponent<AtlantisFamilyTower>();
            apartment.tower.Configure(apartment);
            apartment.BuildLift(city.TransformPoint(new Vector3(-78f, 0f, -6.3f)));
            return apartment;
        }

        internal static void InstallExistingHomes(FreeRoamSession session)
        {
            var installed=new HashSet<string>();
            foreach(var computer in FindObjectsByType<HomeCompanionComputer>(FindObjectsInactive.Include))
            {
                if(!computer.ArrivalPoint || computer.gameObject.scene!=session.gameObject.scene) continue;
                for(Transform root=computer.transform;root;root=root.parent)
                {
                    string city=root.name switch
                    {
                        "FAH_ReadyMade_PlayerHome" => "Helix",
                        "Glass Meridian Player Home" => "Glass Meridian",
                        _ => null
                    };
                    if(city==null) continue;
                    if(!installed.Add(city)) break;
                    var host=new GameObject(city+" Family Tower");
                    host.transform.SetParent(session.transform,true);
                    var apartment=host.AddComponent<AtlantisApartment>();
                    apartment.existingHome=true;
                    apartment.player=session.Player;
                    apartment.suite=root;
                    apartment.entrance=computer.ArrivalPoint;
                    apartment.tower=host.AddComponent<AtlantisFamilyTower>();
                    apartment.tower.ConfigureExistingHome(apartment,root,city);
                    break;
                }
            }
        }

        internal static bool ContainsSuitePosition(Vector3 position)
        {
            var point = position - SuiteOrigin;
            return point.x >= -7.7f && point.x <= 7.7f && point.z >= -7.35f && point.z <= .2f &&
                point.y >= -.16f && point.y <= 3.4f;
        }

        internal static bool IsVisiting(CompanionBedSleep ally) => ally && visitors.ContainsKey(ally);

        internal static Vector3 RegularPosition(CompanionBedSleep ally) =>
            visitors.TryGetValue(ally,out var guest) ? guest.ReturnPosition : ally.transform.position;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetVisitors() => visitors.Clear();

        void BuildLift(Vector3 position)
        {
            var lift = Point(transform, "Residential lift", Vector3.zero);
            lift.SetPositionAndRotation(position, Quaternion.identity);
            entrance = tower.InstallPlazaLift(lift);
            entrance.localRotation=Quaternion.Euler(0,180,0);
        }

        internal bool EnsureSuite()
        {
            if (suite) return true;
            var asset = Resources.Load<GameObject>(ModelPath);
            if (!asset || !Shader.Find("Universal Render Pipeline/Lit")) return false;
            suite = Point(transform,"Panoramic apartment",Vector3.zero);
            suite.position = SuiteOrigin;
            var cream = Paint("Warm plaster", new Color(.72f,.63f,.53f));
            var oak = Paint("Smoked oak", new Color(.32f,.19f,.12f));
            var trim = Paint("Charcoal metal", new Color(.075f,.093f,.11f));
            var linen = Paint("Linen", new Color(.75f,.65f,.52f));
            var fabric = Paint("Terracotta upholstery", new Color(.52f,.24f,.16f));
            var bedding = Paint("Petrol blue quilt", new Color(.14f,.31f,.35f));
            var source = Instantiate(asset,suite,false);
            foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = renderer.name switch
                    {
                        "Panoramic Sofa" => fabric,
                        "Panoramic Cabinet" => i == 0 ? oak : trim,
                        _ => trim
                    };
                renderer.sharedMaterials = slots;
            }
            var bedroomFrame = source.transform.Find("Panoramic Bedroom Mullions");
            if (bedroomFrame) bedroomFrame.localPosition += Vector3.forward * .065f;

            Block(suite,"Oak floor",new Vector3(0,-.14f,-3.56f),new Vector3(15.2f,.28f,7.12f),oak);
            Block(suite,"Ceiling",new Vector3(0,2.8f,-3.56f),new Vector3(15.2f,.22f,7.12f),cream);
            Block(suite,"Rear wall",new Vector3(0,1.35f,-7.03f),new Vector3(15.2f,2.7f,.18f),cream);
            foreach (float side in new[] { -1f, 1f })
                Block(suite,"Side wall",new Vector3(side*7.51f,1.35f,-3.56f),new Vector3(.18f,2.7f,7.12f),cream);
            Block(suite,"Window header",new Vector3(0,2.67f,0),new Vector3(15.2f,.27f,.19f),trim);
            AddWindow();
            Block(suite,"Bedroom divider",new Vector3(3.02f,1.34f,-1.53f),new Vector3(.14f,2.68f,3.06f),cream);
            Block(suite,"Bedroom privacy wall",new Vector3(6.04f,1.34f,-3.25f),new Vector3(2.94f,2.68f,.14f),cream);
            Block(suite,"Sofa collision",new Vector3(-3.55f,.29f,-2.91f),new Vector3(3.3f,.58f,1.6f),null);
            Block(suite,"Coffee table collision",new Vector3(-3.84f,.09f,-1.27f),new Vector3(1.05f,.18f,1.05f),null);
            Block(suite,"Kitchen cabinet collision",new Vector3(-.9f,.30f,-6.23f),new Vector3(5.26f,.60f,.77f),null);
            Block(suite,"Kitchen worktop",new Vector3(-.90f,.70f,-6.23f),new Vector3(5.31f,.17f,.84f),cream);
            Block(suite,"Lounge rug",new Vector3(-3.55f,.012f,-2.15f),new Vector3(4.6f,.024f,3.12f),bedding,false);

            AddBed("Player bedroom",new Vector3(5.7f,0,-1.58f),1.8f,oak,linen,bedding);
            for (int i = 0; i < 3; i++)
                companionBeds.Add(AddBed("Companion berth "+(i+1),new Vector3(4.0f+i*1.42f,0,-5.62f),1.04f,oak,linen,bedding));

            var volume = Point(suite,"Private apartment interior",Vector3.zero);
            interior = volume.gameObject.AddComponent<BoxCollider>();
            interior.center = new Vector3(0,1.37f,-3.55f);
            interior.size = new Vector3(14.9f,2.77f,7.04f);
            interior.isTrigger = true;
            kitchen = Point(suite,"Penthouse kitchen",new Vector3(-1.8f,.1f,-5.49f)).gameObject.AddComponent<FreeRoamShop>();
            kitchen.Player = player;
            kitchen.Station = FreeRoamShop.Kind.Cook;
            locker = Point(suite,"Penthouse locker point",new Vector3(1.15f,.04f,-3.90f));
            LightAt(new Vector3(-3.30f,2.35f,-3f),new Color(1f,.78f,.57f),2.2f,8f);
            LightAt(new Vector3(5.68f,2.31f,-3.3f),new Color(1f,.86f,.67f),1.7f,6f);

            if (tower) tower.FurnishLivingFloor(suite);
            return true;
        }

        internal bool EnsureTowerFloor(Vector3 position) => tower && tower.EnsurePosition(position);

        void AddWindow()
        {
            var glass = Paint("Clear panoramic glass",new Color(.43f,.66f,.72f,.12f));
            glass.SetFloat("_Surface",1);
            glass.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite",0);
            glass.SetOverrideTag("RenderType","Transparent");
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.renderQueue = (int)RenderQueue.Transparent;
            var pane = Block(suite,"Panoramic window and safety barrier",new Vector3(0,1.29f,.018f),
                new Vector3(15.12f,2.58f,.035f),glass);
            pane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        Bed AddBed(string name, Vector3 point, float width, Material frame, Material linen, Material quilt)
        {
            var group = Point(suite,name,point);
            Block(group,"Bed frame",new Vector3(0,.19f,0),new Vector3(width,.38f,2.05f),frame);
            var mattress = Block(group,"Mattress",new Vector3(0,.45f,0),new Vector3(width-.04f,.20f,2f),linen)
                .GetComponent<BoxCollider>();
            Block(group,"Quilt",new Vector3(0,.552f,-.14f),new Vector3(width-.05f,.025f,1.61f),quilt,false);
            Block(group,"Pillow",new Vector3(0,.59f,.74f),new Vector3(width*.64f,.10f,.34f),linen,false);
            return new Bed
            {
                Mattress = mattress,
                Wait = Point(group,"Wait at bed foot",new Vector3(0,.04f,1.56f)),
                Sleep = Point(group,"Sleep anchor",new Vector3(0,.55f,0))
            };
        }

        void Update()
        {
            if (!player) player = FindAnyObjectByType<PlayerCharacterController>(FindObjectsInactive.Include);
            if (!player) return;
            int level=tower ? tower.HouseholdFloorAt(player.transform.position) : 0;
            if(level>0)
            {
                if(guestLevel!=level) TransferGuests(level);
                if(player.isActiveAndEnabled && !player.IsDead && !MarsInvasion.CapturesInput &&
                   !PhotoMode.IsActive && Time.unscaledTime>=nextFamilyVisit)
                {
                    nextFamilyVisit=Time.unscaledTime+2f;
                    BringGuests(level);
                }
            }
            else if(guestLevel>0) TransferGuests(0);

            if(existingHome) return;
            if (kitchen && !kitchen.Player) kitchen.Player = player;
            if (!storagePlaced && locker && FieldTerminal.Instance)
                storagePlaced = FieldTerminal.Instance.TryPlaceHomeLocker(suite,locker.position,locker.rotation,"home:AtlantisPenthouse");

        }

        void BringGuests(int level)
        {
            const int capacity=3;
            if(guests.Count>=capacity) return;
            var social=Social.SocialWorld.Instance;
            var candidates = new List<CompanionBedSleep>();
            foreach (var ally in CompanionBedSleep.ActiveResidents)
            {
                if (!ally || !ally.isActiveAndEnabled || !ally.HomeInterior || IsVisiting(ally) ||
                    ally.IsSeparated || ally.VehicleSeated || ally.UsesStaticModel || !ally.CanSpeakGameplay ||
                    ally.IsInHomeBed) continue;
                if (ally.TryGetComponent<Social.SocialIdentity>(out var identity) && !identity.Female) continue;
                if (ally.TryGetComponent<Health>(out var health) && health.CurrentHealth <= 0) continue;
                if (!ally.HasEstablishedRelationship && !(social && social.IsCoParent(ally))) continue;
                candidates.Add(ally);
            }
            candidates.Sort((first,second) =>
            {
                if(social)
                {
                    int parents=social.IsCoParent(second).CompareTo(social.IsCoParent(first));
                    if(parents!=0) return parents;
                }
                return (first.transform.position-player.transform.position).sqrMagnitude
                    .CompareTo((second.transform.position-player.transform.position).sqrMagnitude);
            });
            foreach(var ally in candidates)
            {
                if(guests.Count>=capacity) break;
                bool recovered=tower.LevelAt(ally.transform.position)>1 ||
                    (!existingHome && ContainsSuitePosition(ally.transform.position));
                var guest = new Guest
                {
                    Ally = ally, Interior = ally.HomeInterior, Mattress = ally.AssignedHomeMattress,
                    Wait = ally.HomeWaitAnchor, Sleep = ally.HomeSleepAnchor, Activity = ally.HomeActivityAnchor,
                    ReturnPosition = recovered && ally.HomeWaitAnchor ? ally.HomeWaitAnchor.position : ally.transform.position,
                    ReturnRotation = ally.transform.rotation, Agent = ally.GetComponent<NavMeshAgent>(),
                    Follower = ally.GetComponent<MainHubFemaleSoldierCompanion>()
                };
                ally.EndHomeVisit();
                guest.AgentEnabled = guest.Agent && (recovered || guest.Agent.enabled);
                guest.FollowerEnabled = guest.Follower && (recovered || guest.Follower.enabled);
                if (guest.Agent) guest.Agent.enabled = false;
                if (guest.Follower) guest.Follower.enabled = false;
                visitors.Add(ally,guest);
                guests.Add(guest);
                PlaceGuest(level,guests.Count-1);
            }
        }

        internal void TransferGuests(int level)
        {
            nextFamilyVisit=0f;
            guestLevel=level;
            if(level==0){ReturnGuests();return;}
            for(int i=0;i<guests.Count;i++) PlaceGuest(level,i);
        }

        void PlaceGuest(int level,int i)
        {
            var guest=guests[i];
            var ally=guest.Ally;
            if(!ally || !ally.isActiveAndEnabled || ally.IsSeparated || ally.VehicleSeated) return;
            ally.EndResidenceVisit();
            if(guest.Agent) guest.Agent.enabled=false;
            if(guest.Follower) guest.Follower.enabled=false;
            Transform wait;
            if(level==1 && !existingHome)
            {
                var bed=companionBeds[i];
                wait=bed.Wait;
                ally.SetResidence(interior,wait,bed.Sleep,wait);
                ally.AssignedHomeMattress=bed.Mattress;
            }
            else if(tower.TryGuestSuite(level,i,out var volume,out wait,out var sleep,out var mattress))
            {
                ally.SetResidence(volume,wait,sleep,wait);
                ally.AssignedHomeMattress=mattress;
            }
            else
            {
                ally.SetResidence(null,null,null,null);
                ally.AssignedHomeMattress=null;
                var point=tower.FloorOrigin(level)+new Vector3(-2.35f+i*1.18f,.05f,-21.8f);
                ally.transform.SetPositionAndRotation(point,Quaternion.identity);
                return;
            }
            ally.transform.SetPositionAndRotation(wait.position,wait.rotation);
        }

        void ReturnGuests()
        {
            foreach (var guest in guests)
            {
                var ally = guest.Ally;
                visitors.Remove(ally);
                if (!ally) continue;
                ally.EndHomeVisit();
                ally.SetResidence(guest.Interior,guest.Wait,guest.Sleep,guest.Activity);
                ally.AssignedHomeMattress = guest.Mattress;
                if (guest.Agent) guest.Agent.enabled = false;
                if (tower && tower.HouseholdFloorAt(ally.transform.position,false)>0)
                    ally.transform.SetPositionAndRotation(guest.ReturnPosition,guest.ReturnRotation);
                if (guest.Agent && guest.AgentEnabled &&
                    NavMesh.SamplePosition(ally.transform.position,out var hit,.75f,
                        new NavMeshQueryFilter { agentTypeID = guest.Agent.agentTypeID, areaMask = guest.Agent.areaMask }))
                {
                    ally.transform.position = hit.position;
                    guest.Agent.enabled = true;
                }
                if (guest.Follower) guest.Follower.enabled = guest.FollowerEnabled;
            }
            guests.Clear();
        }


        static Transform Point(Transform parent, string name, Vector3 at)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent,false);
            child.localPosition = at;
            return child;
        }

        static GameObject Block(Transform parent,string name,Vector3 at,Vector3 size,Material material,bool solid = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent,false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<Collider>().enabled = solid;
            var renderer = go.GetComponent<Renderer>();
            if (material) renderer.sharedMaterial = material;
            else renderer.enabled = false;
            return go;
        }

        Material Paint(string name,Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color };
            coatings.Add(material);
            return material;
        }

        void LightAt(Vector3 point,Color color,float intensity,float range)
        {
            var light = Point(suite,"Warm interior lighting",point).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
        }

        void OnDisable()
        {
            guestLevel = 0;
            ReturnGuests();
        }

        void OnDestroy()
        {
            foreach (var material in coatings)
            {
                if (!material) continue;
                if (Application.isPlaying) Destroy(material);
                else DestroyImmediate(material);
            }
        }
    }
}
