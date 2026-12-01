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
        void Update()
        {
            if(!Active)return;
            elapsed+=Time.deltaTime;
            float t=Mathf.Clamp01(elapsed/duration);
            transform.position=Vector3.Lerp(start,end,t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*.22f);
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
