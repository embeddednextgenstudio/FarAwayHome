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

        static readonly Collider[] clearanceHits=new Collider[24];
        static bool ClearBody(Transform actor,Vector3 foot)
        {
            int count=Physics.OverlapCapsuleNonAlloc(foot+Vector3.up*.29f,foot+Vector3.up*1.48f,.23f,clearanceHits,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count==clearanceHits.Length)return false;
            for(int i=0;i<count;i++)if(clearanceHits[i] && !clearanceHits[i].transform.IsChildOf(actor))return false;
            return true;
        }
        internal static bool StepLedge(Transform actor,Vector3 heading,float amount,out Vector3 next)
        {
            next=actor.position;
            var start=actor.position;
            heading=Vector3.ProjectOnPlane(heading,Vector3.up).normalized;
            if(heading.sqrMagnitude<.5f)return false;
            for(float reach=.28f;reach<=.81f;reach+=.13f)
            {
                if(!LocalGround(actor,start+heading*reach,.65f,.12f,out var landing))continue;
                float rise=landing.y-start.y;
                if(rise<.045f || rise>.65f || !ClearBody(actor,landing) || PrivateResidence.Crosses(start,landing))continue;
                var raised=start+Vector3.up*rise;
                if(!ClearBody(actor,raised))continue;
                // Sweep the raised body across the edge, including the landing.
                int count=Physics.CapsuleCastNonAlloc(raised+Vector3.up*.29f,raised+Vector3.up*1.48f,.23f,heading,obstacleHits,reach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                bool blocked=count==obstacleHits.Length;
                for(int k=0;k<count;k++)if(obstacleHits[k].collider&&!obstacleHits[k].transform.IsChildOf(actor))blocked=true;
                if(blocked)continue;
                next=landing;
                return true;
            }
            return false;
        }

        internal static bool AssistAgent(Transform actor,UnityEngine.AI.NavMeshAgent agent)
        {
            if(!agent || !agent.enabled || !agent.isOnNavMesh || agent.isStopped || agent.pathPending || !agent.hasPath)return false;
            var heading=agent.steeringTarget-actor.position;
            if(!StepLedge(actor,heading,.1f,out var landing))return false;
            var filter=new UnityEngine.AI.NavMeshQueryFilter{agentTypeID=agent.agentTypeID,areaMask=agent.areaMask};
            if(!UnityEngine.AI.NavMesh.SamplePosition(landing,out var hit,.25f,filter) || Mathf.Abs(hit.position.y-landing.y)>.15f || PrivateResidence.Crosses(actor.position,hit.position))return false;
            return BeginHop(actor,hit.position,agent);
        }

        internal static bool Hopping(Transform actor)
        {
            var hop=actor.GetComponent<PedestrianEdgeHop>();
            return hop && hop.Active;
        }
        static bool BeginHop(Transform actor,Vector3 landing,UnityEngine.AI.NavMeshAgent agent)
        {
            var start=actor.position;
            for(int i=1;i<=8;i++)
            {
                float t=i/8f;
                var point=Vector3.Lerp(start,landing,t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*.22f);
                if(!ClearBody(actor,point))return false;
            }
            var hop=actor.GetComponent<PedestrianEdgeHop>();
            if(!hop)hop=actor.gameObject.AddComponent<PedestrianEdgeHop>();
            return hop.Begin(landing,agent);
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
                    PrivateResidence.Crosses(actor.position,grounded))
                {
                    if(StepLedge(actor,heading,stride.magnitude,out var assisted))return BeginHop(actor,assisted,null);
                    continue;
                }
                float floor=Mathf.Max(actor.position.y,grounded.y);
                var origin=new Vector3(actor.position.x,floor+.63f,actor.position.z);
                int count=Physics.CapsuleCastNonAlloc(origin,origin+Vector3.up*.75f,.23f,heading,obstacleHits,
                    stride.magnitude+.08f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                bool blocked=false;
                for(int k=0;k<count;k++)
                    if(obstacleHits[k].collider && !obstacleHits[k].transform.IsChildOf(actor)){blocked=true;break;}
                if(blocked)
                {
                    if(!StepLedge(actor,heading,stride.magnitude,out grounded))continue;
                    return BeginHop(actor,grounded,null);
                }
                else if(attempt==0 && StepLedge(actor,heading,stride.magnitude,out var ledge))return BeginHop(actor,ledge,null);
                actor.SetPositionAndRotation(grounded,Quaternion.RotateTowards(actor.rotation,Quaternion.LookRotation(heading),220f*Time.deltaTime));
                return true;
            }
            return false;
        }
    }
}
