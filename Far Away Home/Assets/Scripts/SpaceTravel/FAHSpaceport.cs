using UnityEngine;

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
        Transform player;
        float doorFraction;
        bool atTerminal;

        void Start()
        {
            if (!LandingAnchor || !InteractionPoint || !TravelManager) return;
            player = TravelManager.Player;
            DisplayName = TravelManager.SecondSpaceport == this ? "Meridian Spaceport" : "Helix Spaceport";
            var pad = transform.Find("Landing Pad");
            if (!pad || !pad.TryGetComponent<Renderer>(out var deck)) return;
            Material steel = deck.sharedMaterial;
            var trim = transform.Find("Dock Light Strip")?.GetComponent<Renderer>();
            Material glow = trim ? trim.sharedMaterial : steel;
            Vector3 lip = transform.TransformPoint(new Vector3(-18f,.12f,-8));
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

        void OnGUI()
        {
            if (TravelManager == null || TravelManager.Aboard ||
                TravelManager.State != FAHSpaceTravelManager.FlightState.Docked) return;
            GameObject player = TravelManager.Player ? TravelManager.Player.gameObject : null;
            if (player == null) return;
            Vector3 target = InteractionPoint != null ? InteractionPoint.position : transform.position;
            if (Vector3.Distance(player.transform.position, target) > InteractionRange) return;
            GUI.Box(new Rect(20, Screen.height - 108, 420, 84), DisplayName);
            GUI.Label(new Rect(32, Screen.height - 78, 395, 35), TravelManager.CurrentPort == this ? "E / X to board your spaceship" : "E / X to request Vesper pickup");
        }

        void Update()
        {
            if (!TravelManager || !player || !InteractionPoint) return;
            atTerminal = (player.position - InteractionPoint.position).sqrMagnitude <= InteractionRange * InteractionRange;
            bool docked = TravelManager.CurrentPort == this && TravelManager.State == FAHSpaceTravelManager.FlightState.Docked;
            if (boardingRamp)
            {
                doorFraction=Mathf.MoveTowards(doorFraction,docked && (atTerminal || TravelManager.Aboard) ? 1f : 0f,Time.deltaTime*1.8f);
                boardingRamp.localRotation=Quaternion.Slerp(rampClosed,rampOpen,doorFraction);
            }
            if (!atTerminal || TravelManager.Aboard || !FAHSpaceTravelManager.InteractPressed) return;
            if (docked) TravelManager.Board(this);
            else TravelManager.RequestPickup(this);
        }
    }
}
