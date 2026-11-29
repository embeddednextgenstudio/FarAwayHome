using UnityEngine;
namespace FarAwayHome.Gameplay
{
    public sealed partial class MeridianTrafficCar : MonoBehaviour
    {
        public Vector3[] Route;
        public float Speed=6;
        public bool PoliceCar;
        Rigidbody body;
        MeridianTrafficCar pursuedCar;
        bool ambientStolen, waitingForThief;
        internal bool ReadyForAmbientTheft => isActiveAndEnabled && !PoliceCar && !ambientStolen &&
            !controllingPlayer && !takeover && !abandoned && driver && occupant && occupant.activeInHierarchy &&
            (waitingForThief || Mathf.Abs(currentSpeed) < .45f) && seat && door;
        internal Vector3 DriverDoorPoint => transform.TransformPoint(doorSide);

        internal void Pursue(MeridianTrafficCar suspect) => pursuedCar = suspect;

        internal void WaitForAmbientThief() => waitingForThief = true;

        internal void CancelAmbientTheft() => waitingForThief = false;

        internal bool BoardAmbientThief(Transform thief)
        {
            if (!ReadyForAmbientTheft || !thief) return false;
            if (parkedDriverOutside) driver.Depart(transform.position);
            else
            {
                Vector3 exit = transform.TransformPoint(doorSide - Vector3.right * .55f + Vector3.forward * 1.3f);
                if (!CityStreet.Ground(exit, 1f, out var ground)) return false;
                driver.Disembark(ground, true, transform.position);
            }
            waitingForThief = false;
            if (passenger)
            {
                var leaving = passenger.GetComponent<TrafficDriver>();
                if (!leaving) leaving = passenger.AddComponent<TrafficDriver>();
                leaving.Disembark(transform.TransformPoint(Vector3.right * 2f), true, transform.position);
            }
            passenger = null;
            driver = null;
            occupant = thief.gameObject;
            driverAnimator = null;
            thief.SetParent(seat, false);
            thief.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            ambientStolen = true;
            parkedDriverOutside = false;
            parkUntil = 0f;
            doorAngle = 0f;
            return true;
        }

        internal void ReleaseAmbientThief()
        {
            if (!ambientStolen) return;
            if (occupant) occupant.transform.SetParent(null, true);
            occupant = null;
            driverAnimator = null;
            ambientStolen = false;
            nextPark = Time.time + 26f;
        }
        int target;
        readonly Transform[] wheels = new Transform[4];
        readonly float[] wheelRadius = new float[4];
        static readonly string[] Corners = { "FL", "FR", "RL", "RR" };
        Vector3 lastWheelPosition;
        float roadClearance = .53f;

        void BindWheels()
        {
            var renderers = GetComponentsInChildren<MeshRenderer>(true);
            float lowestTyre = float.PositiveInfinity;
            for (int i = 0; i < Corners.Length; i++)
            {
                string prefix = "Sport " + Corners[i];
                var tyre = System.Array.Find(renderers, r => r.name == prefix + " Tyre");
                var rim = System.Array.Find(renderers, r => r.name == prefix + " Rim");
                if (!tyre || !rim) continue;
                var pivot = new GameObject(prefix + " Rolling Hub").transform;
                pivot.SetParent(transform, false);
                pivot.SetPositionAndRotation(tyre.bounds.center, transform.rotation);
                tyre.transform.SetParent(pivot, true);
                rim.transform.SetParent(pivot, true);
                lowestTyre = Mathf.Min(lowestTyre, tyre.bounds.min.y - transform.position.y);
                wheels[i] = pivot;
                wheelRadius[i] = Mathf.Max(.1f, tyre.bounds.extents.y);
            }
            if (!float.IsPositiveInfinity(lowestTyre)) roadClearance = Mathf.Max(.04f, .025f - lowestTyre);
        }

        bool TryRoadHeight(Vector3 point, out float height)
        {
            height = point.y;
            int count = Physics.RaycastNonAlloc(point + Vector3.up * .9f, Vector3.down, hits,
                2.55f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var floor = hits[i];
                if (floor.rigidbody || floor.normal.y < .65f || floor.distance >= closest) continue;
                closest = floor.distance;
                height = floor.point.y + roadClearance;
            }
            return !float.IsPositiveInfinity(closest);
        }

        void SnapToRoad()
        {
            var at = body.position;
            if (!TryRoadHeight(at, out at.y) || Mathf.Abs(at.y - body.position.y) > .75f) return;
            body.position = at;
            lastWheelPosition = at;
        }

        void OnEnable() => lastWheelPosition = transform.position;

        void LateUpdate()
        {
            UpdateCabinPose();
            float travel = Vector3.Dot(transform.position - lastWheelPosition, transform.forward);
            lastWheelPosition = transform.position;
            if (Mathf.Abs(travel) > Mathf.Max(.75f, Speed * .25f)) return;
            for (int i = 0; i < wheels.Length; i++)
                if (wheels[i]) wheels[i].Rotate(Vector3.right, travel / wheelRadius[i] * Mathf.Rad2Deg);
        }
        float currentSpeed;
        float blockedSince, detourUntil;
        Vector3 detourPoint;
        readonly RaycastHit[] hits=new RaycastHit[20];
        static readonly float[] IntersectionLines = { -252, -180, -108, -72, 0, 72, 108, 180, 252 };
        void Awake()
        {
            body=GetComponent<Rigidbody>();
            body.isKinematic=true;body.useGravity=false;BindWheels();
            CacheCabin();
        }
        void Start()
        {
            if (PoliceCar) { SnapToRoad(); return; }
            int variant = Mathf.Abs(Mathf.RoundToInt(transform.position.x*1.73f + transform.position.z*3.17f))%6;
            if (variant == 1 || variant == 4) TryHoverBody();
            else
            {
                var color = variant==0 ? new Color(.20f,.37f,.62f) : variant==2 ?
                    new Color(.61f,.22f,.16f) : variant==3 ? new Color(.72f,.66f,.53f) : new Color(.19f,.43f,.35f);
                var paint = new MaterialPropertyBlock();
                foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (renderer.name != "Hood" && renderer.name != "Sport Car" &&
                        renderer.name != "Left Door" && renderer.name != "Right Door") continue;
                    renderer.GetPropertyBlock(paint);
                    paint.SetColor("_BaseColor",color);
                    renderer.SetPropertyBlock(paint);
                }
            }
            SnapToRoad();
        }

        void TryHoverBody()
        {
            var prefab=Resources.Load<GameObject>("WorldAdditions/free-cyberpunk-hovercar");
            if(!prefab)return;
            var sources=prefab.GetComponentsInChildren<MeshFilter>(true);
            var originals=GetComponentsInChildren<MeshRenderer>(true);
            var shell=new GameObject("Traffic hovercar chassis").transform;
            shell.SetParent(transform,false);
            var bounds=new Bounds();
            bool found=false;
            foreach(var source in sources)
            {
                if(!source.sharedMesh || !source.TryGetComponent<MeshRenderer>(out var rendering) || !rendering.enabled)continue;
                var piece=new GameObject(source.name).transform;
                piece.SetParent(shell,false);
                piece.localPosition=prefab.transform.InverseTransformPoint(source.transform.position);
                piece.localRotation=Quaternion.Inverse(prefab.transform.rotation)*source.transform.rotation;
                piece.localScale=source.transform.lossyScale;
                piece.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                var style=piece.gameObject.AddComponent<MeshRenderer>();
                style.sharedMaterials=rendering.sharedMaterials;
                if(found)bounds.Encapsulate(style.bounds);else{bounds=style.bounds;found=true;}
            }
            if(!found || Mathf.Max(bounds.size.x,bounds.size.z)<.01f){Destroy(shell.gameObject);return;}
            float scale=4.35f/Mathf.Max(bounds.size.x,bounds.size.z);
            Vector3 center=transform.InverseTransformPoint(bounds.center);
            shell.localRotation=Quaternion.Euler(0f,180f,0f);
            shell.localScale=Vector3.one*scale;
            shell.localPosition=Vector3.up*.16f-shell.localRotation*(center*scale);
            roadClearance = Mathf.Max(.08f, bounds.extents.y * scale + .08f);
            foreach(var original in originals)original.enabled=false;
            // Imported hover chassis is a single-seat vehicle, not the donor sports car.
            if(passengerSeat)passengerSeat.gameObject.SetActive(false);
            passengerSeat=null;
            if(seat){seat.position=transform.TransformPoint(new Vector3(0f,.45f,0f));seat.rotation=transform.rotation;}
            if(steeringWheel)steeringWheel=null;
        }

        void FixedUpdate()
        {
            if (takeover || waitingForThief || Time.time < parkUntil) return;
            if (controllingPlayer) { DriveStolenCar(); return; }
            if (!simulateTraffic || abandoned || Route == null || Route.Length < 3 || !transform.parent) return;
            Vector3 destination = Time.time < detourUntil ? detourPoint : transform.parent.TransformPoint(Route[target]);
            var delta=destination-body.position;delta.y=0;
            if (delta.magnitude < 2f)
            {
                if (Time.time < detourUntil) { detourUntil = 0f; return; }
                if (target == 0) ParkForStop();
                target = (target + 1) % Route.Length;
                return;
            }
            var facing=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(delta),66*Time.fixedDeltaTime);
            var direction=facing*Vector3.forward;
            routeSteer = Mathf.Clamp(Vector3.SignedAngle(transform.forward, delta.normalized, Vector3.up) / 60f, -1f, 1f);
            bool chasing = pursuedCar && pursuedCar.ambientStolen;
            Vector3 pursuitDelta = chasing ? pursuedCar.transform.position - body.position : Vector3.zero;
            pursuitDelta.y = 0f;
            if (chasing && pursuitDelta.sqrMagnitude > 8f * 8f && pursuitDelta.sqrMagnitude < 40f * 40f &&
                !Physics.Linecast(body.position + Vector3.up,
                    pursuedCar.transform.position - pursuitDelta.normalized * 5f + Vector3.up,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                delta = pursuitDelta;
                facing = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(delta), 81f * Time.fixedDeltaTime);
                direction = facing * Vector3.forward;
            }
            float extraSpeed = chasing ? 5f : ambientStolen ? 3f : 0f;
            float allowed = Mathf.Clamp01(Vector3.Dot(direction, delta.normalized)) * (Speed + extraSpeed);
            bool laneBlocked = false, pedestrian = false;
            int count=Physics.SphereCastNonAlloc(body.position+Vector3.up*.7f,.90f,direction,hits,8,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var h=hits[i];
                if(h.transform.IsChildOf(transform)||h.normal.y>.65f)continue;
                laneBlocked = true;
                pedestrian |= h.collider.GetComponentInParent<CharacterController>() || h.collider.GetComponentInParent<UnityEngine.AI.NavMeshAgent>();
                allowed=0;
            }
            if (!laneBlocked || pedestrian) blockedSince = 0f;
            else if (blockedSince == 0f) blockedSince = Time.time;
            else if (Time.time - blockedSince > 6f && Time.time >= detourUntil) SeekClearSide();
            var local=transform.parent.InverseTransformPoint(body.position);
            if (!chasing && !ambientStolen)
            foreach(float line in IntersectionLines)
            {
                float ahead=Mathf.Abs(direction.x)>.7f?(line-local.x)*Mathf.Sign(direction.x):(line-local.z)*Mathf.Sign(direction.z);
                if(ahead<5.5f||ahead>12)continue;
                float phase=(Time.time+(Mathf.Abs(direction.z)>.7f?12:0))%24;
                if(phase>=8)allowed=0;
            }
            currentSpeed=Mathf.MoveTowards(currentSpeed,allowed,4*Time.fixedDeltaTime);
            var point=body.position+direction*currentSpeed*Time.fixedDeltaTime;
            if (!TryRoadHeight(point, out point.y) || Mathf.Abs(point.y - body.position.y) > .74f)
            {
                currentSpeed = 0f;
                return;
            }
            body.MoveRotation(facing);body.MovePosition(point);
        }

        void SeekClearSide()
        {
            blockedSince = Time.time;
            foreach (float side in new[] { -1f,1f })
            {
                Vector3 offset = transform.right * (side*3.7f) + transform.forward * 4.5f;
                if (!Physics.Raycast(body.position + offset + Vector3.up*.55f,Vector3.down,out var floor,2.2f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) || floor.rigidbody || floor.normal.y < .85f) continue;
                if (body.SweepTest(offset.normalized,out var hit,offset.magnitude+.55f,QueryTriggerInteraction.Ignore) && hit.normal.y < .70f) continue;
                detourPoint = floor.point + Vector3.up * roadClearance;
                detourUntil = Time.time + 6f;
                break;
            }
        }
    }
}
