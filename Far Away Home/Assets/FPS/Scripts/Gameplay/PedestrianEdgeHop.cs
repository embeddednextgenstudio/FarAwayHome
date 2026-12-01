using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    internal sealed class PedestrianEdgeHop : MonoBehaviour
    {
        public bool Active { get; private set; }
        Vector3 start, end, destination;
        NavMeshAgent agent;
        bool oldPosition, oldRotation, oldStopped;
        float elapsed, duration, nextAllowed;
        public bool Begin(Vector3 landing, NavMeshAgent navigation)
        {
            if(Active || Time.time<nextAllowed)return false;
            start=transform.position;end=landing;agent=navigation;
            elapsed=0;duration=Mathf.Clamp(Vector3.Distance(start,end)/2f,.28f,.48f);
            if(agent)
            {
                destination=agent.destination;
                oldPosition=agent.updatePosition;oldRotation=agent.updateRotation;oldStopped=agent.isStopped;
                agent.isStopped=true;agent.updatePosition=false;agent.updateRotation=false;
            }
            Active=true;return true;
        }
        internal static Vector3 Position(Vector3 start,Vector3 end,float t)
        {
            float travel=Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.18f)/.72f));
            float lift=Mathf.Max(0,end.y-start.y)+.22f;
            var point=Vector3.Lerp(start,end,travel);
            point.y=Mathf.Lerp(start.y,end.y,t)+Mathf.Sin(t*Mathf.PI)*lift;
            return point;
        }
        void Update()
        {
            if(!Active)return;
            elapsed+=Time.deltaTime;
            float t=Mathf.Clamp01(elapsed/duration);
            transform.position=Position(start,end,t);
            if(t>=1)Finish(true);
        }
        void Finish(bool landed)
        {
            if(!Active)return;
            Active=false;nextAllowed=Time.time+.65f;
            transform.position=landed?end:start;
            if(agent && agent.enabled)
            {
                if(!agent.Warp(transform.position)){transform.position=start;agent.Warp(start);}
                agent.updatePosition=oldPosition;agent.updateRotation=oldRotation;
                if(agent.isOnNavMesh){agent.isStopped=oldStopped;agent.SetDestination(destination);}
            }
            agent=null;
        }
        void OnDisable(){Finish(false);}
    }
}
