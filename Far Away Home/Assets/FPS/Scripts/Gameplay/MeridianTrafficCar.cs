using UnityEngine;
namespace FarAwayHome.Gameplay
{
    public sealed partial class MeridianTrafficCar : MonoBehaviour
    {
        public Vector3[] Route;
        public float Speed=6;
        public bool PoliceCar;
        internal bool ExpresswayVehicle;
        internal bool ExpresswayOwned;
        Rigidbody body;
        MeridianTrafficCar pursuedCar;
        bool ambientStolen, waitingForThief;
        internal bool ReadyForAmbientTheft => isActiveAndEnabled && !PoliceCar && !ambientStolen &&
            !controllingPlayer && !takeover && !abandoned && driver && occupant && occupant.activeInHierarchy &&
            (waitingForThief || Mathf.Abs(currentSpeed) < .45f) && seat && door;
        internal Vector3 DriverDoorPoint => transform.TransformPoint(doorSide);

        internal void Pursue(MeridianTrafficCar suspect) => pursuedCar = suspect;
        internal bool StoppedForPolice => Mathf.Abs(currentSpeed)<1.5f;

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
            return TryRoadSurface(point,out height,out _);
        }

        bool TryRoadSurface(Vector3 point,out float height,out Vector3 normal)
        {
            height = point.y;
            normal = Vector3.up;
            int count = Physics.RaycastNonAlloc(point + Vector3.up * .9f, Vector3.down, hits,
                2.55f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var floor = hits[i];
                if (floor.rigidbody || floor.normal.y < .65f || floor.distance >= closest) continue;
                closest = floor.distance;
                normal = floor.normal;
                height = floor.point.y + roadClearance;
            }
            return !float.IsPositiveInfinity(closest);
        }

        // The expressway prefab is already normalized to the tyre baseline.
        // Measure the grade across both axles so a crest doesn't leave stale pitch.
        bool FitRoad(ref Vector3 at,ref Quaternion rotation)
        {
            if (!TryRoadSurface(at,out float y,out var normal)) return false;
            if (ExpresswayVehicle)
            {
                var heading = Vector3.ProjectOnPlane(rotation*Vector3.forward,Vector3.up).normalized;
                if (heading.sqrMagnitude < .5f) return false;
                if (TryRoadHeight(at+heading*1.20f,out float front) &&
                    TryRoadHeight(at-heading*1.49f,out float rear) &&
                    Mathf.Abs(front-y)<.85f && Mathf.Abs(rear-y)<1f)
                {
                    var right = Vector3.Cross(normal,heading).normalized;
                    normal = Vector3.Cross(heading*2.69f+Vector3.up*(front-rear),right).normalized;
                    y = Mathf.Max(y-.04f,Mathf.Lerp(rear,front,1.49f/2.69f));
                }
                // Add pitch without changing yaw. Reprojecting horizontal forward onto
                // a banked plane every tick gradually steers even with neutral input.
                var pitched=heading-Vector3.up*(Vector3.Dot(heading,normal)/normal.y);
                rotation = Quaternion.LookRotation(pitched,normal);
            }
            at.y = y;
            return true;
        }

        internal void PlaceOnExpressway(Vector3 point,Quaternion heading)
        {
            airborne=false;
            currentSpeed=0f;
            roadClearance=.012f;
            transform.SetPositionAndRotation(point,heading);
            body.position=point;
            body.rotation=heading;
            SnapToRoad();
        }

        void SnapToRoad()
        {
            var at = body.position;
            var rotation=body.rotation;
            if (!FitRoad(ref at,ref rotation) || Mathf.Abs(at.y - body.position.y) > .75f) return;
            body.rotation=rotation;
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
            CarDoorTransfer.AddNavigationObstacle(transform);
        }
        void Start()
        {
            if (PoliceCar)
            {
                SnapToRoad();
                VehicleIntegrity.Attach(gameObject, 350f, DisableWreck, onRepair: RestoreAfterRepair);
                return;
            }
            int variant = Mathf.Abs(Mathf.RoundToInt(transform.position.x*1.73f + transform.position.z*3.17f))%6;
            if (!ExpresswayVehicle && (variant == 1 || variant == 4)) TryHoverBody();
            else if (!ExpresswayVehicle)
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
            VehicleIntegrity.Attach(gameObject, 270f, DisableWreck, onRepair: RestoreAfterRepair);
        }

        void TryHoverBody()
        {
            var craft = Resources.Load<GameObject>("WorldAdditions/helix-player-hovercraft");
            var prefab = craft ? craft.GetComponent<FAHHoverbike>() : null;
            if (!prefab) return;
            var originals = GetComponentsInChildren<MeshRenderer>(true);
            var shell = InvasionTransportAsset.BuildTandemShell(prefab, transform, "Traffic tandem chassis");
            var bounds = new Bounds();
            bool found = false;
            foreach (var style in shell.GetComponentsInChildren<MeshRenderer>())
            {
                if (found) bounds.Encapsulate(style.bounds);
                else { bounds = style.bounds; found = true; }
            }
            if(!found || Mathf.Max(bounds.size.x,bounds.size.z)<.01f){Destroy(shell.gameObject);return;}
            float scale=4.35f/Mathf.Max(bounds.size.x,bounds.size.z);
            Vector3 center=transform.InverseTransformPoint(bounds.center);
            shell.localScale=Vector3.one*scale;
            shell.localPosition=Vector3.up*.16f-shell.localRotation*(center*scale);
            roadClearance = Mathf.Max(.08f, bounds.extents.y * scale + .08f);
            foreach(var original in originals)original.enabled=false;
            SetTandemSeat(seat, prefab.DriverSeat.Seat);
            SetTandemSeat(passengerSeat, prefab.PassengerSeat.Seat);

            void SetTandemSeat(Transform destination, Transform source)
            {
                if (!destination || !source) return;
                Vector3 local = prefab.transform.InverseTransformPoint(source.position);
                destination.SetPositionAndRotation(shell.TransformPoint(local),
                    shell.rotation * Quaternion.Inverse(prefab.transform.rotation) * source.rotation);
            }
            if(steeringWheel)steeringWheel=null;
        }

        void FixedUpdate()
        {
            if (takeover || waitingForThief || Time.time < parkUntil) return;
            if (controllingPlayer) { DriveStolenCar(); return; }
            if (MarsInvasion.CityAirCombat || MarsInvasion.RemoteBattle) return;
            if (ExpresswayVehicle) return;
            if (!simulateTraffic || abandoned || Route == null || Route.Length < 3 || !transform.parent) return;
            if (!PoliceCar && !ambientStolen && MarsInvasion.RaidTrafficAt(body.position))
            {
                currentSpeed=Mathf.MoveTowards(currentSpeed,0f,Time.fixedDeltaTime*14f);
                if (currentSpeed<.1f)
                {
                    if (driver && occupant)
                    {
                        if (parkedDriverOutside) driver.Depart(transform.position);
                        else ReleaseCivilian(driver,seat,-1f);
                        driver=null;
                        occupant=null;
                    }
                    if (passenger)
                    {
                        var spare=passenger.GetComponent<TrafficDriver>();
                        if (!spare) spare=passenger.AddComponent<TrafficDriver>();
                        ReleaseCivilian(spare,passengerSeat,1f);
                        passenger=null;
                    }
                    abandoned=true;
                    return;
                }
                var motion=body.rotation*Vector3.forward*(currentSpeed*Time.fixedDeltaTime);
                if (!body.SweepTest(motion.normalized,out _,motion.magnitude+.15f,QueryTriggerInteraction.Ignore))
                    body.MovePosition(body.position+motion);
                else currentSpeed=0f;
                return;
            }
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
            bool chasing = pursuedCar && (pursuedCar.ambientStolen ||
                pursuedCar.controllingPlayer && CitySecurityPatrol.PursuingDriver(pursuedCar.transform.position));
            Vector3 pursuitDelta = chasing ? pursuedCar.transform.position - body.position : Vector3.zero;
            pursuitDelta.y = 0f;
            if(chasing && pursuedCar.controllingPlayer && pursuedCar.StoppedForPolice &&
                pursuitDelta.sqrMagnitude<11f*11f && driver)
            {
                currentSpeed=Mathf.MoveTowards(currentSpeed,0f,Time.fixedDeltaTime*13);
                if(StoppedForPolice)
                {
                    EvacuateOfficer();
                    CitySecurityPatrol.Warning("Police · Switch off the engine and step out");
                    pursuedCar=null;
                }
                return;
            }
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
                if (h.distance < 1.4f && currentSpeed > 8f && h.collider.GetComponentInParent<VehicleIntegrity>())
                {
                    GetComponent<VehicleIntegrity>()?.HitObstacle(currentSpeed, h.point);
                    currentSpeed = 0f;
                }
                laneBlocked = true;
                float gapSpeed = Mathf.Sqrt(16f * Mathf.Max(0f, h.distance - 2.8f));
                pedestrian |= h.collider.GetComponentInParent<CharacterController>() || h.collider.GetComponentInParent<UnityEngine.AI.NavMeshAgent>();
                bool person = h.collider.GetComponentInParent<CharacterController>() || h.collider.GetComponentInParent<UnityEngine.AI.NavMeshAgent>();
                allowed = person ? 0f : Mathf.Min(allowed, gapSpeed);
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
            currentSpeed=Mathf.MoveTowards(currentSpeed,allowed,(allowed<currentSpeed?12f:4f)*Time.fixedDeltaTime);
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
