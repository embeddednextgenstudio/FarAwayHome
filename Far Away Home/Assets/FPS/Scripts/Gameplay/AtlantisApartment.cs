using System.Collections.Generic;
using TMPro;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(50)]
    internal sealed class AtlantisApartment : MonoBehaviour
    {
        internal const string MapName = "Atlantis Penthouse · Residential lift";
        const string ModelPath = "AtlantisApartment/PanoramicInterior";
        static readonly Vector3 SuiteOrigin = AtlantisCityRuntime.Center + new Vector3(-7f, 73f, -82f);
        static readonly Vector3 LiftArrival = new(1.78f, .1f, -5.45f);
        const float InteractionRange = 1.75f;
        readonly List<Material> coatings = new();
        readonly List<Guest> guests = new();
        readonly List<Bed> companionBeds = new();
        Transform suite, entrance, exit, locker;
        BoxCollider interior;
        PlayerCharacterController player;
        FreeRoamSession session;
        PlayerInputHandler input;
        bool visiting, storagePlaced;
        float cooldown;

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

        internal static AtlantisApartment Install(Transform city, PlayerCharacterController player)
        {
            var host = new GameObject("Atlantis Penthouse");
            host.transform.SetParent(city, false);
            host.transform.localScale = Vector3.one / city.lossyScale.x;
            var apartment = host.AddComponent<AtlantisApartment>();
            apartment.player = player;
            apartment.BuildLift(city.TransformPoint(new Vector3(-78f, 0f, -6.3f)));
            return apartment;
        }

        internal static bool ContainsSuitePosition(Vector3 position)
        {
            var point = position - SuiteOrigin;
            return point.x >= -7.7f && point.x <= 7.7f && point.z >= -7.35f && point.z <= .2f &&
                point.y >= -.16f && point.y <= 3.4f;
        }

        internal static bool IsVisiting(CompanionBedSleep ally) => ally && ally.HomeInterior &&
            ally.HomeInterior.GetComponentInParent<AtlantisApartment>() != null;

        void BuildLift(Vector3 position)
        {
            var lift = Point(transform, "Residential lift", Vector3.zero);
            lift.SetPositionAndRotation(position, Quaternion.identity);
            var dark = Paint("Lift graphite", new Color(.09f,.14f,.18f));
            var trim = Paint("Lift trim", new Color(.26f,.68f,.69f));
            Block(lift,"Lift enclosure",new Vector3(0,1.22f,0),new Vector3(2.28f,2.44f,.52f),dark);
            Block(lift,"Lift door",new Vector3(0,1.15f,.28f),new Vector3(1.68f,2.22f,.08f),trim,false);
            Label(lift,"ATLANTIS PENTHOUSE",new Vector3(0,2.68f,.33f),Quaternion.Euler(0,180,0));
            entrance = Point(lift,"Residential lift access",new Vector3(0,.08f,1.07f));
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
            var cook = Point(suite,"Penthouse kitchen",new Vector3(-1.8f,.1f,-5.49f)).gameObject.AddComponent<FreeRoamShop>();
            cook.Player = player;
            cook.Station = FreeRoamShop.Kind.Cook;
            locker = Point(suite,"Penthouse locker point",new Vector3(1.15f,.04f,-3.90f));
            exit = Point(suite,"Lift return",new Vector3(1.78f,.06f,-6.22f));
            Block(suite,"Apartment lift door",new Vector3(1.78f,1.12f,-6.91f),new Vector3(1.41f,2.24f,.06f),trim,false);
            Label(suite,"SHUTTLE PLAZA",new Vector3(1.78f,2.38f,-6.78f),Quaternion.Euler(0,180,0));
            LightAt(new Vector3(-3.30f,2.35f,-3f),new Color(1f,.78f,.57f),2.2f,8f);
            LightAt(new Vector3(5.68f,2.31f,-3.3f),new Color(1f,.86f,.67f),1.7f,6f);

            Block(suite,"Tower below residence",new Vector3(0,-56f,-3.56f),new Vector3(15.2f,111.55f,7.12f),trim,false);
            Block(suite,"Apartment fascia",new Vector3(0,-.47f,-3.56f),new Vector3(15.35f,.46f,7.24f),cream,false);
            for (int i = 1; i <= 10; i++)
                Block(suite,"Tower band",new Vector3(0,-i*7f,-3.56f),new Vector3(15.3f,.15f,7.22f),oak,false);
            return true;
        }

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
                Wait = Point(group,"Wait at bed foot",new Vector3(0,.04f,1.35f)),
                Sleep = Point(group,"Sleep anchor",new Vector3(0,.55f,0))
            };
        }

        void Update()
        {
            if (!player) player = FindAnyObjectByType<PlayerCharacterController>(FindObjectsInactive.Include);
            if (!player) return;
            if (!session) session = FindAnyObjectByType<FreeRoamSession>();
            if (!input) input = player.GetComponent<PlayerInputHandler>();
            if (!storagePlaced && locker && FieldTerminal.Instance)
                storagePlaced = FieldTerminal.Instance.TryPlaceHomeLocker(suite,locker.position,locker.rotation,"home:AtlantisPenthouse");

            bool inside = suite && ContainsSuitePosition(player.transform.position);
            if (inside && !visiting)
            {
                visiting = true;
                BringGuests(true);
            }
            else if (!inside && visiting)
            {
                visiting = false;
                ReturnGuests();
            }

            if (!CanUseLift() || Time.unscaledTime < cooldown || !(inside ? Near(exit) : Near(entrance))) return;
            if (Keyboard.current?.eKey.wasPressedThisFrame != true && Gamepad.current?.buttonWest.wasPressedThisFrame != true) return;
            if (inside)
            {
                session.TravelOnMars(entrance.position + Vector3.forward * .85f,Quaternion.identity);
                visiting = false;
                ReturnGuests();
            }
            else
            {
                if (!EnsureSuite()) { session.Notify("The Atlantis apartment could not load."); return; }
                BringGuests(false);
                visiting = true;
                session.TravelOnMars(suite.TransformPoint(LiftArrival),Quaternion.identity);
            }
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
            cooldown = Time.unscaledTime + .55f;
        }

        bool CanUseLift() => player && session && input && player.isActiveAndEnabled && !player.IsDead &&
            !player.PickupSeat && !FieldTerminal.CapturesInput && !PhotoMode.CapturesInput &&
            !MarsInvasion.CapturesInput && !DialogueCloseUp.IsActive && !CompanionBedSleep.IsRomanceActive &&
            !PlayerCompanionActivities.IsActive && !HomeFoodStation.CapturesInput &&
            input.CanProcessInput() && !input.ActivityCapturesInput;

        bool Near(Transform point) => point &&
            (player.transform.position-point.position).sqrMagnitude <= InteractionRange*InteractionRange;

        void BringGuests(bool restoring)
        {
            var candidates = new List<CompanionBedSleep>();
            foreach (var ally in CompanionBedSleep.ActiveResidents)
            {
                if (!ally || !ally.isActiveAndEnabled || ally.IsSeparated || ally.VehicleSeated ||
                    ally.UsesStaticModel || !ally.CanSpeakGameplay || ally.IsInHomeBed) continue;
                if (ally.TryGetComponent<Health>(out var health) && health.CurrentHealth <= 0) continue;
                if (restoring ? !ContainsSuitePosition(ally.transform.position) :
                    (ally.transform.position-player.transform.position).sqrMagnitude > 64f) continue;
                candidates.Add(ally);
            }
            candidates.Sort((first,second) => (first.transform.position-player.transform.position).sqrMagnitude
                .CompareTo((second.transform.position-player.transform.position).sqrMagnitude));
            for (int i = 0; i < candidates.Count && i < companionBeds.Count; i++)
            {
                var ally = candidates[i];
                var bed = companionBeds[i];
                var guest = new Guest
                {
                    Ally = ally, Interior = ally.HomeInterior, Mattress = ally.AssignedHomeMattress,
                    Wait = ally.HomeWaitAnchor, Sleep = ally.HomeSleepAnchor, Activity = ally.HomeActivityAnchor,
                    ReturnPosition = restoring ? entrance.position + new Vector3(i*1.03f-1.03f,0,2.25f) : ally.transform.position,
                    ReturnRotation = ally.transform.rotation, Agent = ally.GetComponent<NavMeshAgent>(),
                    Follower = ally.GetComponent<MainHubFemaleSoldierCompanion>()
                };
                ally.EndResidenceVisit();
                guest.AgentEnabled = guest.Agent && (restoring || guest.Agent.enabled);
                guest.FollowerEnabled = guest.Follower && (restoring || guest.Follower.enabled);
                if (guest.Agent) guest.Agent.enabled = false;
                if (guest.Follower) guest.Follower.enabled = false;
                ally.SetResidence(interior,bed.Wait,bed.Sleep,bed.Wait);
                ally.AssignedHomeMattress = bed.Mattress;
                ally.transform.SetPositionAndRotation(bed.Wait.position,bed.Wait.rotation);
                guests.Add(guest);
            }
        }

        void ReturnGuests()
        {
            foreach (var guest in guests)
            {
                var ally = guest.Ally;
                if (!ally || !IsVisiting(ally)) continue;
                ally.EndResidenceVisit();
                ally.SetResidence(guest.Interior,guest.Wait,guest.Sleep,guest.Activity);
                ally.AssignedHomeMattress = guest.Mattress;
                if (guest.Agent) guest.Agent.enabled = false;
                if (ContainsSuitePosition(ally.transform.position))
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

        void OnGUI()
        {
            if (!CanUseLift() || !(visiting ? Near(exit) : Near(entrance))) return;
            GUI.Box(new Rect((Screen.width-410)*.5f,Screen.height-146,410,34),
                visiting ? "E / X · Lift to Atlantis Shuttle Plaza" : "E / X · Lift to Atlantis Penthouse");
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

        static void Label(Transform parent,string text,Vector3 at,Quaternion facing)
        {
            var label = Point(parent,text,at).gameObject.AddComponent<TextMeshPro>();
            label.transform.localRotation = facing;
            label.text = text;
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(4f,.54f);
            label.fontSize = 2.05f;
            label.color = new Color(.7f,.94f,.91f);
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
            visiting = false;
            ReturnGuests();
        }

        void OnDestroy()
        {
            foreach (var material in coatings)
                if (material) Destroy(material);
        }
    }
}
