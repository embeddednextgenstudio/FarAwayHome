using UnityEngine;
using Unity.FPS.Gameplay;

namespace FarAwayHome.SpaceTravel
{
    /// <summary>A physical city landing zone and disembark location.</summary>
    public sealed class FAHSpaceport : MonoBehaviour
    {
        public string DisplayName = "City Spaceport";
        public Transform LandingAnchor;
        public Transform PlayerArrival;
        public FAHSpaceTravelManager TravelManager;
        [Min(1f)] public float InteractionRange = 8f;
        public Transform InteractionPoint;

        Transform boardingRamp;
        Quaternion rampClosed, rampOpen;
        Collider landingSurface;
        float doorFraction;
        bool atTerminal;
        PlayerInputHandler input;

        void Start()
        {
            if (!LandingAnchor || !InteractionPoint || !TravelManager) return;
            input=TravelManager.Player?TravelManager.Player.GetComponent<PlayerInputHandler>():null;
            if(input) input.RegisterContextInteraction(this,InteractionPoint,"Vesper boarding terminal",InteractionRange,30,
                ()=>!TravelManager.Aboard && !TravelManager.IsBusy && TravelManager.State==FAHSpaceTravelManager.FlightState.Docked,
                ()=>{if(TravelManager.CurrentPort==this) TravelManager.Board(this); else TravelManager.RequestPickup(this);});
            bool meridian = TravelManager.SecondSpaceport == this;
            bool martian = meridian || TravelManager.FirstSpaceport == this;
            if (martian) DisplayName = meridian ? "Meridian Spaceport" : "Helix Spaceport";
            var legacyDeck = transform.Find("Landing Pad");
            var legacyStrip = transform.Find("Dock Light Strip");
            var deckRenderer = legacyDeck ? legacyDeck.GetComponent<Renderer>() : null;
            var trimRenderer = legacyStrip ? legacyStrip.GetComponent<Renderer>() : null;
            Material steel = deckRenderer ? deckRenderer.sharedMaterial : null;
            Material glow = trimRenderer ? trimRenderer.sharedMaterial : steel;

            var oldPlatform = martian ? GameObject.Find(meridian ? "Spaceport 2" : "Spaceport 1") : null;
            if (oldPlatform && (oldPlatform.transform.position-transform.position).sqrMagnitude < 4f)
                DisableSurface(oldPlatform.transform);
            foreach (Transform child in transform)
            {
                if (child.name == "Landing Pad" || child.name == "Dock Light Strip" ||
                    child.name == "Access Light Strip" || child.name == "Boarding Walkway" ||
                    child.name == "Terminal Frame") DisableSurface(child);
            }

            var deck = DockPart("Vesper landing deck",new Vector3(0,-.45f,0),new Vector3(40,.9f,34),steel);
            landingSurface = deck.GetComponent<Collider>();
            for (int side=-1;side<=1;side+=2)
            {
                for (int i=0;i<5;i++)
                    DockPart("Berth guidance light",new Vector3(side*9,.018f,i*4.5f-9),
                        new Vector3(.16f,.035f,2.4f),glow,false);
                DockPart("Berth threshold",new Vector3(0,.018f,side*12),new Vector3(12,.035f,.14f),glow,false);
                DockPart("Departure shelter column",new Vector3(-16,1.65f,-7+side*3),
                    new Vector3(.32f,3.3f,.32f),steel);
            }
            DockPart("Departure shelter roof",new Vector3(-15.2f,3.4f,-7),new Vector3(4.5f,.28f,7.5f),steel);
            DockPart("Boarding kiosk",new Vector3(-14,.6f,-6),new Vector3(1.1f,1.2f,.65f),steel);
            DockPart("Kiosk display",new Vector3(-14,1.38f,-6),new Vector3(.92f,.38f,.34f),glow,false);
            Vector3 lip = transform.TransformPoint(new Vector3(-19.8f,.12f,-8));
            Vector3 foot = lip - transform.right * 36;
            if (Physics.Raycast(foot+Vector3.up*12,Vector3.down,out var hit,85f,~0,QueryTriggerInteraction.Ignore))
            {
                foot.y=hit.point.y+.1f;
                Vector3 span = lip-foot;
                var ramp = Panel("Passenger approach", (foot+lip)*.5f, new Vector3(3.4f,.22f,span.magnitude),
                    Quaternion.LookRotation(span),steel);
                for (int i=0;i<5;i++)
                {
                    Vector3 light = Vector3.Lerp(foot,lip,(i+.5f)/5f)+transform.forward*1.52f+Vector3.up*.12f;
                    Panel("Approach light",light,new Vector3(.15f,.08f,.65f),ramp.rotation,glow);
                }
            }
            Transform sign = new GameObject("Departure board").transform;
            sign.SetParent(InteractionPoint,false);
            sign.localPosition = Vector3.up*2;
            sign.localRotation=Quaternion.Euler(0,180,0);
            var text = sign.gameObject.AddComponent<TextMesh>();
            text.text=DisplayName.ToUpperInvariant()+"  /  VESPER-9";
            text.anchor=TextAnchor.MiddleCenter;
            text.characterSize=.16f;
            text.fontSize=32;
            text.color=new Color(.42f,.93f,1);
            // Place cargo in the pad's service lane, clear of the terminal and landing envelope.
            var example = TravelManager.InteriorRoot ? TravelManager.InteriorRoot.Find("Cargo Bay/Supply Crate 1") : null;
            if (example)
                for(int i=0;i<3;i++)
                {
                    var crate=Instantiate(example, transform,false);
                    crate.localPosition=new Vector3(12.6f,1.1f,9f+i*2.9f);
                }
            var hinge = new GameObject("Boarding ramp hinge").transform;
            hinge.SetParent(transform,false);
            hinge.localPosition = new Vector3(-4f,1.45f,-3.3f);
            boardingRamp = hinge;
            rampClosed = Quaternion.Euler(0,0,-80);
            rampOpen = Quaternion.Euler(0,0,13);
            var plate=Panel("Vesper access ramp",hinge.position,new Vector3(6f,.15f,1.8f),transform.rotation,steel);
            plate.SetParent(hinge,true);
            plate.localPosition=Vector3.left*3;
            hinge.localRotation=rampClosed;
            TravelManager.RefreshDockingPose(this);
        }

        internal Vector3 TouchdownPoint
        {
            get
            {
                if (!landingSurface) return LandingAnchor.position;
                return landingSurface.transform.TransformPoint(Vector3.up * .5f);
            }
        }

        internal Vector3 BoardingArrival
        {
            get
            {
                var reference = PlayerArrival ? PlayerArrival : InteractionPoint;
                if (!reference) return transform.position;
                if (!landingSurface || !InteractionPoint) return reference.position;
                Vector3 local = transform.InverseTransformPoint(reference.position);
                if (Mathf.Abs(local.x) > 18f || Mathf.Abs(local.z) > 15f ||
                    Mathf.Abs(reference.position.y - TouchdownPoint.y) > 1.6f)
                    local = new Vector3(-13.2f, .05f, -4f);
                local.y = .07f;
                return transform.TransformPoint(local);
            }
        }

        static void DisableSurface(Transform target)
        {
            foreach (var collider in target.GetComponents<Collider>()) collider.enabled=false;
            foreach (var renderer in target.GetComponents<Renderer>()) renderer.enabled=false;
        }

        Transform DockPart(string label, Vector3 local, Vector3 size, Material material, bool solid=true)
        {
            var part=Panel(label,transform.TransformPoint(local),size,transform.rotation,material);
            if (!solid) part.GetComponent<Collider>().enabled=false;
            return part;
        }

        Transform Panel(string label, Vector3 pos, Vector3 scale, Quaternion rotation, Material material)
        {
            var panel=GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name=label;
            panel.transform.SetParent(transform);
            panel.transform.SetPositionAndRotation(pos,rotation);
            panel.transform.localScale=scale;
            panel.GetComponent<Renderer>().sharedMaterial=material;
            return panel.transform;
        }

        void Reset()
        {
            LandingAnchor = transform.Find("Ship Landing Anchor");
            PlayerArrival = transform.Find("Player Arrival");
            InteractionPoint = transform.Find("Boarding Terminal");
        }

        static bool OnPlatform(Collider platform, Vector3 feet)
        {
            if (!platform || !platform.enabled || !platform.gameObject.activeInHierarchy) return false;
            var bounds = platform.bounds;
            return feet.y >= bounds.max.y - .8f && feet.y <= bounds.max.y + 3f &&
                (platform.ClosestPoint(new Vector3(feet.x, bounds.center.y, feet.z)) -
                 new Vector3(feet.x, bounds.center.y, feet.z)).sqrMagnitude <= .25f;
        }

        bool CanReach(Transform player) => player && InteractionPoint &&
            ((player.position - InteractionPoint.position).sqrMagnitude <= InteractionRange * InteractionRange ||
             OnPlatform(landingSurface,player.position));

        void OnGUI()
        {
            if (!TravelManager || TravelManager.Aboard || FarAwayHome.Gameplay.FieldTerminal.CapturesInput ||
                !input || !input.OwnsContextInteraction(this)) return;
            string interact=input.BindingName(UnifiedControl.Interact,input.UsesGamepad);
            string prompt = TravelManager.IsBusy ? "Vesper en route  |  Stand by for docking" :
                TravelManager.CurrentPort == this ? interact+" · Board Vesper" :
                interact+" · Call Vesper";
            GUI.Box(new Rect(20, Screen.height - 110, 475, 62), DisplayName + "\n" + prompt);
        }

        void Update()
        {
            if (!TravelManager) return;
            atTerminal = CanReach(TravelManager.Player);
            bool docked = TravelManager.CurrentPort == this && TravelManager.State == FAHSpaceTravelManager.FlightState.Docked;
            if (boardingRamp)
            {
                doorFraction=Mathf.MoveTowards(doorFraction,docked && (atTerminal || TravelManager.Aboard) ? 1f : 0f,Time.deltaTime*1.8f);
                boardingRamp.localRotation=Quaternion.Slerp(rampClosed,rampOpen,doorFraction);
            }
        }
    }
}
