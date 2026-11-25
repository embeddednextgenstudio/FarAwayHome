using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    internal static class PrivateResidence
    {
        static CompanionResidenceRooms[] homes;
        static float refresh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { homes = null; refresh = 0f; }

        static CompanionResidenceRooms[] Homes
        {
            get
            {
                if (homes == null || Time.unscaledTime >= refresh)
                {
                    homes = Object.FindObjectsByType<CompanionResidenceRooms>();
                    refresh = Time.unscaledTime + 1f;
                }
                return homes;
            }
        }

        internal static bool Contains(Vector3 position)
        {
            foreach (var home in Homes)
                if (home && home.isActiveAndEnabled && home.Interior &&
                    BoundsOf(home.Interior).Contains(home.Interior.transform.InverseTransformPoint(position)))
                    return true;
            return false;
        }

        internal static bool Crosses(Vector3 start, Vector3 end)
        {
            foreach (var home in Homes)
            {
                if (!home || !home.isActiveAndEnabled || !home.Interior) continue;
                var volume = home.Interior;
                var from = volume.transform.InverseTransformPoint(start);
                var step = volume.transform.InverseTransformPoint(end) - from;
                float length = step.magnitude;
                if (length < .001f) continue;
                if (BoundsOf(volume).IntersectRay(new Ray(from, step / length), out float enter) && enter <= length)
                    return true;
            }
            return false;
        }

        internal static bool Crosses(NavMeshPath path)
        {
            var corners = path.corners;
            for (int i = 1; i < corners.Length; i++)
                if (Crosses(corners[i - 1], corners[i])) return true;
            return corners.Length > 0 && Contains(corners[corners.Length - 1]);
        }

        internal static bool MoveOutside(Transform actor, NavMeshAgent agent)
        {
            foreach (var home in Homes)
            {
                if (!home || !home.isActiveAndEnabled || !home.Interior) continue;
                var volume = home.Interior;
                var box = BoundsOf(volume);
                var local = volume.transform.InverseTransformPoint(actor.position);
                if (!box.Contains(local)) continue;
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI * .25f;
                    float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
                    float extent = Mathf.Min(box.extents.x / Mathf.Max(.0001f, Mathf.Abs(x)),
                        box.extents.z / Mathf.Max(.0001f, Mathf.Abs(z))) + 1.35f;
                    var hint = volume.transform.TransformPoint(new Vector3(box.center.x + x * extent,
                        box.min.y + .4f, box.center.z + z * extent));
                    if (!CityStreet.OpenPoint(hint, out var exit)) continue;
                    if (agent && agent.enabled && agent.isOnNavMesh)
                    {
                        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                        if (NavMesh.SamplePosition(exit, out var nav, 1f, filter) &&
                            !Contains(nav.position) && agent.Warp(nav.position))
                            agent.ResetPath();
                        else
                        {
                            agent.enabled = false;
                            actor.position = exit;
                        }
                    }
                    else actor.position = exit;
                    return true;
                }
            }
            return false;
        }

        static Bounds BoundsOf(BoxCollider volume) => new Bounds(volume.center, volume.size + new Vector3(.36f, .05f, .36f));
    }
}
