using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    // Stage one: coordinate existing movement modes without changing mission actors.
    internal sealed class PedestrianLocomotion : MonoBehaviour
    {
        NavMeshAgent agent;
        float nextProbe, nextAvoid;
        Vector3 avoidance;
        static readonly Collider[] nearby = new Collider[24];
        internal bool Anticipate(Vector3 destination)
        {
            if (Traversing) return true;
            if (Time.time < nextProbe) return false;
            nextProbe = Time.time + .35f;
            var heading = Vector3.ProjectOnPlane(destination-transform.position,Vector3.up).normalized;
            if (heading.sqrMagnitude < .5f) return false;
            if (!CityStreet.LocalGround(transform,transform.position+heading*.55f,.65f,.15f,out var floor) || floor.y-transform.position.y < .12f) return false;
            bool hopped=CityStreet.TryEdgeHop(transform,heading,agent && agent.isActiveAndEnabled && agent.isOnNavMesh ? agent : null);
            State=hopped?"Anticipated edge":"Edge clearance rejected";
            return hopped;
        }
        Vector3 Avoid(Vector3 destination)
        {
            if(Time.time>=nextAvoid)
            {
                nextAvoid=Time.time+.2f;
                avoidance=Vector3.zero;
                var forward=Vector3.ProjectOnPlane(destination-transform.position,Vector3.up).normalized;
                int count=Physics.OverlapSphereNonAlloc(transform.position+Vector3.up*.8f,1.15f,nearby,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<count;i++)
                {
                    var c=nearby[i];if(!c || c.transform.IsChildOf(transform))continue;
                    var other=c.GetComponentInParent<NavMeshAgent>();
                    var civilian=c.GetComponentInParent<MarsUmaCivilian>();
                    if(!other && !civilian && !c.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>())continue;
                    var delta=Vector3.ProjectOnPlane(c.bounds.center-transform.position,Vector3.up);
                    if(Vector3.Dot(delta,forward)<=0 || delta.sqrMagnitude<.001f)continue;
                    avoidance=Vector3.Cross(Vector3.up,forward)*.65f;break;
                }
            }
            return destination+avoidance;
        }
        internal string State { get; private set; } = "Idle";
        internal bool Traversing => CityStreet.Hopping(transform);
        internal void Bind(NavMeshAgent navigation) { agent = navigation; }
        internal bool Walk(Vector3 destination, float distance)
        {
            if (Traversing) return true;
            if(Anticipate(destination))return true;
            var heading=Vector3.ProjectOnPlane(destination-transform.position,Vector3.up);
            var localGoal=transform.position+Vector3.ClampMagnitude(heading,1.2f);
            bool moved = CityStreet.Step(transform, Avoid(localGoal), distance);
            State = moved ? "Street walking" : "Street blocked";
            return moved;
        }
        internal bool Assist()
        {
            if (Traversing) return true;
            if (Time.time < nextProbe) return false;
            nextProbe = Time.time + .45f;
            bool moved = CityStreet.AssistAgent(transform, agent);
            State = moved ? "Edge traversal" : "No safe edge landing";
            return moved;
        }
#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            var a = agent ? agent : GetComponent<NavMeshAgent>();
            string label = Traversing ? "Traversing" : State;
            if (a && a.enabled && a.isOnNavMesh)
            {
                label += "\n" + a.pathStatus + " | body/agent gap " +
                    Vector3.Distance(transform.position, a.nextPosition).ToString("F2") + " m";
                if (a.hasPath && !a.pathPending)
                {
                    Gizmos.color = Color.cyan;
                    Gizmos.DrawLine(transform.position, a.steeringTarget);
                    Gizmos.DrawWireSphere(a.destination, .25f);
                }
            }
            UnityEditor.Handles.Label(transform.position + Vector3.up * 2.2f, label);
        }
#endif
    }
}
