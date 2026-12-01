using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal static class CityStreet
    {
        internal static readonly Vector3[] Centers =
        {
            new(21f,-11.73f,-96f), new(1040f,-5.83f,-55f)
        };

        internal static readonly Vector3[] ParkCenters =
        {
            new(85f,-12.58f,-88f), new(1312f,-5.32f,-47f)
        };

        internal static int District(Vector3 point) => point.x < 500f ? 0 : 1;

        internal static bool Ground(Vector3 requested, float rise, out Vector3 point)
        {
            point = default;
            if (!Physics.Raycast(requested+Vector3.up*rise,Vector3.down,out var hit,rise+1.45f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                hit.normal.y < .73f || Mathf.Abs(hit.point.y-requested.y)>1.45f ||
                hit.collider.attachedRigidbody) return false;
            point=hit.point+Vector3.up*.04f;
            return true;
        }

        internal static bool OpenPoint(Vector3 requested, out Vector3 point)
        {
            return Ground(requested,2.05f,out point) && !PrivateResidence.Contains(point) &&
                !Physics.CheckCapsule(point+Vector3.up*.51f,point+Vector3.up*1.43f,.25f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }

        static readonly RaycastHit[] groundHits=new RaycastHit[24];
        static readonly RaycastHit[] obstacleHits=new RaycastHit[16];
        internal static bool LocalGround(Transform actor, Vector3 requested, float rise, float drop, out Vector3 point)
        {
            point=requested;
            int count=Physics.RaycastNonAlloc(requested+Vector3.up*(rise+.08f),Vector3.down,groundHits,rise+drop+.08f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float best=float.NegativeInfinity;
            for(int i=0;i<count;i++)
            {
                var h=groundHits[i];
                if(!h.collider || h.transform.IsChildOf(actor) || h.collider.attachedRigidbody ||
                    h.normal.y<.73f || h.point.y>requested.y+rise || h.point.y<requested.y-drop)continue;
                if(h.transform.GetComponentInParent<Animator>() || h.transform.GetComponentInParent<UnityEngine.AI.NavMeshAgent>())continue;
                if(h.point.y<=best)continue;
                best=h.point.y;point=h.point+Vector3.up*.025f;
            }
            return best>float.NegativeInfinity;
        }

        internal static bool Step(Transform actor, Vector3 toward, float amount)
        {
            var offset=Vector3.ProjectOnPlane(toward-actor.position,Vector3.up);
            if(offset.sqrMagnitude<.01f)return true;
            if(amount<=0)return true;
            var direction=offset.normalized;
            for(int attempt=0;attempt<5;attempt++)
            {
                float angle=attempt==0?0:((attempt%2==1)?1:-1)*((attempt+1)/2)*30f;
                var heading=Quaternion.Euler(0,angle,0)*direction;
                var stride=heading*Mathf.Min(offset.magnitude,amount);
                if(!LocalGround(actor,actor.position+stride,.34f,.42f,out var grounded) ||
                    PrivateResidence.Crosses(actor.position,grounded))continue;
                float floor=Mathf.Max(actor.position.y,grounded.y);
                var origin=new Vector3(actor.position.x,floor+.63f,actor.position.z);
                int count=Physics.CapsuleCastNonAlloc(origin,origin+Vector3.up*.75f,.23f,heading,obstacleHits,
                    stride.magnitude+.08f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                bool blocked=false;
                for(int k=0;k<count;k++)
                    if(obstacleHits[k].collider && !obstacleHits[k].transform.IsChildOf(actor)){blocked=true;break;}
                if(blocked)continue;
                actor.SetPositionAndRotation(grounded,Quaternion.RotateTowards(actor.rotation,Quaternion.LookRotation(heading),220f*Time.deltaTime));
                return true;
            }
            return false;
        }
    }
}
