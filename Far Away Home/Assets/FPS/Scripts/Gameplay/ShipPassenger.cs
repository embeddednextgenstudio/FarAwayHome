using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    // A temporary watch assignment on the bridge. The companion retains its own inventory and actor.
    public sealed class ShipPassenger : MonoBehaviour
    {
        readonly MountedVehicleCrew seat = new MountedVehicleCrew();
        MainHubFemaleSoldierCompanion companion;
        NavMeshAgent agent;
        Transform station;
        bool companionWasEnabled;
        float nextRoute;

        public void TakeWatch(MainHubFemaleSoldierCompanion ally, Transform bridgeStation)
        {
            if (companion || !ally || !bridgeStation) return;
            companion=ally;
            station=bridgeStation;
            agent=ally.GetComponent<NavMeshAgent>();
            companionWasEnabled=ally.enabled;
            ally.enabled=false;
            nextRoute=0;
        }

        void Update()
        {
            if (!companion || !station) return;
            if (seat.Passenger) { seat.UpdateSeating(); return; }
            Vector3 destination=station.position-station.forward*.95f;
            float distance=Vector3.Distance(companion.transform.position,destination);
            if (distance<1.9f)
            {
                companion.enabled=companionWasEnabled;
                var pose=new VehicleSeatPose { Seat=station,LeftHand=new Vector3(-.25f,.18f,.39f),
                    RightHand=new Vector3(.25f,.18f,.39f),LeftFoot=new Vector3(-.18f,-.5f,.28f),
                    RightFoot=new Vector3(.18f,-.5f,.28f),Lean=4f };
                seat.Board(null,default,pose,companion.transform.position,2f,companion);
                if (!seat.Passenger) EndWatch();
                return;
            }
            if (!agent || !agent.enabled || !agent.isOnNavMesh) { EndWatch(); return; }
            if (Time.time<nextRoute) return;
            nextRoute=Time.time+1.5f;
            agent.isStopped=false;
            if (NavMesh.SamplePosition(destination,out var hit,1.8f,
                new NavMeshQueryFilter{agentTypeID=agent.agentTypeID,areaMask=agent.areaMask}))
                agent.SetDestination(hit.position);
            else EndWatch();
        }

        public void EndWatch()
        {
            if (!companion) return;
            if (seat.Passenger) seat.Exit(station,station.position-station.forward*1.35f);
            companion.enabled=companionWasEnabled;
            companion=null;
            station=null;
        }

        void OnDisable() => EndWatch();
    }
}
