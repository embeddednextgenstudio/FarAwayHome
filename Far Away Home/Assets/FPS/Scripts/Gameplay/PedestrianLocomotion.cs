using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    // Stage one: coordinate existing movement modes without changing mission actors.
    internal sealed class PedestrianLocomotion : MonoBehaviour
    {
        NavMeshAgent agent;
        float nextProbe;
        internal string State { get; private set; } = "Idle";
        internal bool Traversing => CityStreet.Hopping(transform);
        internal void Bind(NavMeshAgent navigation) { agent = navigation; }
        internal bool Walk(Vector3 destination, float distance)
        {
            if (Traversing) return true;
            bool moved = CityStreet.Step(transform, destination, distance);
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
