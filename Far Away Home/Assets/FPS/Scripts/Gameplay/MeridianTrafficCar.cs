using UnityEngine;
namespace FarAwayHome.Gameplay
{
    public sealed partial class MeridianTrafficCar : MonoBehaviour
    {
        public Vector3[] Route;
        public float Speed=6;
        public bool PoliceCar;
        Rigidbody body;
        int target;
        readonly Transform[] wheels = new Transform[4];
        readonly float[] wheelRadius = new float[4];
        static readonly string[] Corners = { "FL", "FR", "RL", "RR" };
        Vector3 lastWheelPosition;

        void BindWheels()
        {
            var renderers = GetComponentsInChildren<MeshRenderer>(true);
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
                wheels[i] = pivot;
                wheelRadius[i] = Mathf.Max(.1f, tyre.bounds.extents.y);
            }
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
        void FixedUpdate()
        {
            if (takeover || Time.time < parkUntil) return;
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
            float allowed = Mathf.Clamp01(Vector3.Dot(direction, delta.normalized)) * Speed;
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
            foreach(float line in IntersectionLines)
            {
                float ahead=Mathf.Abs(direction.x)>.7f?(line-local.x)*Mathf.Sign(direction.x):(line-local.z)*Mathf.Sign(direction.z);
                if(ahead<5.5f||ahead>12)continue;
                float phase=(Time.time+(Mathf.Abs(direction.z)>.7f?12:0))%24;
                if(phase>=8)allowed=0;
            }
            currentSpeed=Mathf.MoveTowards(currentSpeed,allowed,4*Time.fixedDeltaTime);
            var point=body.position+direction*currentSpeed*Time.fixedDeltaTime;
            int groundHits = Physics.RaycastNonAlloc(point + Vector3.up * 1.2f, Vector3.down, hits,
                3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float closestGround = float.PositiveInfinity;
            for (int i = 0; i < groundHits; i++)
            {
                var floor = hits[i];
                if (floor.transform.IsChildOf(transform) || floor.normal.y < .65f || floor.distance >= closestGround ||
                    floor.rigidbody) continue;
                closestGround = floor.distance;
                point.y = floor.point.y + .53f;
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
                detourPoint = floor.point + Vector3.up*.53f;
                detourUntil = Time.time + 6f;
                break;
            }
        }
    }
}
