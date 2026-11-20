using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    internal static class FAHDoorVisitors
    {
        static readonly Collider[] Hits = new Collider[48];
        static MainHubFemaleSoldierCompanion[] companions;
        static float nextRefresh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { companions = null; nextRefresh = 0; }

        internal static bool IsNearby(Vector3 doorway, float range)
        {
            // Some imported companions deliberately have no physical collider.
            // Share one infrequent discovery scan across every automatic door.
            if (companions == null || Time.time >= nextRefresh)
            {
                nextRefresh = Time.time + 2f;
                companions = Object.FindObjectsByType<MainHubFemaleSoldierCompanion>();
            }
            foreach (var companion in companions)
                if (companion && companion.isActiveAndEnabled &&
                    (companion.transform.position - doorway).sqrMagnitude < range * range)
                    return true;
            int count = Physics.OverlapSphereNonAlloc(doorway + Vector3.up, range, Hits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (!hit) continue;
                var agent = hit.GetComponentInParent<NavMeshAgent>();
                if (agent && agent.gameObject.activeInHierarchy) return true;
                var player = hit.GetComponentInParent<CharacterController>();
                if (player && player.enabled) return true;
            }
            return false;
        }
    }
}
