using UnityEngine;
namespace FarAwayHome.Gameplay
{
    public sealed class MeridianTrafficCar : MonoBehaviour
    {
        public Vector3[] Route;
        public float Speed=6;
        public bool PoliceCar;
        Rigidbody body;
        int target;
        float currentSpeed;
        readonly RaycastHit[] hits=new RaycastHit[20];
        static readonly float[] IntersectionLines = { -252, -180, -108, -72, 0, 72, 108, 180, 252 };
        void Awake()
        {
            body=GetComponent<Rigidbody>();
            body.isKinematic=true;body.useGravity=false;
        }
        void FixedUpdate()
        {
            if(Route==null||Route.Length<3||!transform.parent)return;
            Vector3 destination=transform.parent.TransformPoint(Route[target]);
            var delta=destination-body.position;delta.y=0;
            if(delta.magnitude<2){target=(target+1)%Route.Length;return;}
            var facing=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(delta),66*Time.fixedDeltaTime);
            var direction=facing*Vector3.forward;
            float allowed = Mathf.Clamp01(Vector3.Dot(direction, delta.normalized)) * Speed;
            int count=Physics.SphereCastNonAlloc(body.position+Vector3.up*.7f,.90f,direction,hits,8,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var h=hits[i];
                if(h.transform.IsChildOf(transform)||h.normal.y>.65f)continue;
                allowed=0;break;
            }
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
    }
}
