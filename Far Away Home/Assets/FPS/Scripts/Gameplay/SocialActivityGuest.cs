using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay.Social
{
    public sealed class SocialActivityGuest : MonoBehaviour
    {
        public string PlanId;
        SocialWorld world;
        NavMeshAgent agent;
        Vector3 destination,previousDestination;
        bool oldAgentEnabled, hadPath, running;
        float nextPath;
        readonly List<Behaviour> suspended=new();
        public void Meet(SocialWorld owner,string id,Vector3 target)
        {
            if(running){if(PlanId==id)destination=target;return;}
            world=owner;PlanId=id;destination=target;
            foreach(var behaviour in GetComponents<MonoBehaviour>())
            {
                if(behaviour==this||behaviour is SocialIdentity||!behaviour.enabled)continue;
                string n=behaviour.GetType().Name;
                if(n=="MainHubFemaleSoldierCompanion"||n=="CompanionBedSleep"||n=="FAHLivingWorldAgent"||n=="MarsUmaCivilian")
                {suspended.Add(behaviour);behaviour.enabled=false;}
            }
            agent=GetComponent<NavMeshAgent>();oldAgentEnabled=agent&&agent.enabled;
            if(agent&&agent.enabled&&agent.isOnNavMesh){hadPath=agent.hasPath;if(hadPath)previousDestination=agent.destination;}
            if(!agent){agent=gameObject.AddComponent<NavMeshAgent>();agent.radius=.28f;agent.height=1.8f;agent.enabled=false;}
            running=true;
        }
        void Update()
        {
            if(!world){End();return;}
            if(!running||Time.time<nextPath)return;nextPath=Time.time+1;
            if(!NavMesh.SamplePosition(destination,out var target,2,NavMesh.AllAreas))return;
            bool distant=world.Player&&(world.Player.transform.position-transform.position).sqrMagnitude>22500;
            if(distant){agent.enabled=false;transform.position=target.position;return;}
            if(!agent.enabled&&NavMesh.SamplePosition(transform.position,out var start,2,NavMesh.AllAreas)){transform.position=start.position;agent.enabled=true;}
            if(agent.enabled&&agent.isOnNavMesh){agent.isStopped=false;agent.SetDestination(target.position);}
        }
        public void CheckEnd()
        {
            if(running&&(!world||!world.Ledger.State.plans.Any(x=>x.id==PlanId&&x.status==PlanStatus.Accepted)))End();
        }
        void End()
        {
            if(!running)return;running=false;
            if(agent){if(agent.enabled&&agent.isOnNavMesh){agent.ResetPath();if(oldAgentEnabled&&hadPath)agent.SetDestination(previousDestination);}agent.enabled=oldAgentEnabled;}
            foreach(var b in suspended)if(b)b.enabled=true;suspended.Clear();
        }
        void OnDisable()=>End();
    }
}
