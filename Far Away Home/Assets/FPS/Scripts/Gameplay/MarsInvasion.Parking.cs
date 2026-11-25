using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        Transform landingBoardingMarker;
        readonly Vector3[] alternatePads = new Vector3[2];

        void PlaceInterceptorPads()
        {
            Transform[] fighters = { leadJet, mayJet, enemyJet };
            var heading = Quaternion.Euler(0f, RunwayYaw, 0f);
            for (int i = 0; i < fighters.Length; i++)
            {
                var craft = fighters[i];
                craft.SetPositionAndRotation(pads[i], heading);
                var parts = craft.GetComponentsInChildren<Renderer>();
                if (parts.Length == 0) continue;
                var bounds = parts[0].bounds;
                foreach (var part in parts) bounds.Encapsulate(part.bounds);
                fighterClearance[i] = Mathf.Max(0f, craft.position.y - bounds.min.y) + .09f;
                float extent = Mathf.Clamp(Mathf.Min(bounds.extents.x, bounds.extents.z) + .45f, 2.4f, 5.5f);
                var preferred = pursuitLength >= 40f ? Ground(pursuitEnd + pursuitDirection * (7f + i * 15f)) : pads[i];
                if (TryFindFighterBay(preferred, extent, i, out var bay)) pads[i] = bay;
                else if (TryFindFighterBay(pads[i], extent, i, out bay)) pads[i] = bay;
            }
            alternateLandingAvailable =
                TryFindFighterBay(pads[0] + new Vector3(-22, 0, -17), 3f, fighters.Length, out alternatePads[0]) &&
                TryFindFighterBay(alternatePads[0] + Vector3.left * 13f, 3f, fighters.Length, out alternatePads[1]) &&
                Vector3.Distance(alternatePads[0], alternatePads[1]) > 9f;
            var walkway = new GameObject("Interceptor approach waypoint").transform;
            walkway.SetParent(group.transform);
            walkway.position = InterceptorBoardingPoint(pads[0]);
            landingBoardingMarker = walkway;
        }

        bool TryFindFighterBay(Vector3 center, float radius, int occupied, out Vector3 bay)
        {
            for (int i = 0; i < 33; i++)
            {
                var offset = i == 0 ? Vector3.zero : Quaternion.Euler(0, (i - 1) % 8 * 45f, 0) *
                    Vector3.forward * (3.5f * (1 + (i - 1) / 8));
                if (!StreetFloor(center + offset, out var candidate)) continue;
                bool tooClose = false;
                for (int p = 0; p < occupied; p++)
                    if (Vector3.Distance(candidate, pads[p]) < Mathf.Max(8.5f, radius * 2f)) tooClose = true;
                if (tooClose) continue;
                if (!StreetFloor(candidate + Vector3.forward * 5.8f, out var access) ||
                    Mathf.Abs(access.y - candidate.y) > .38f || StreetPathBlocked(candidate, access, .43f)) continue;
                bool room = true;
                for (int side = 0; side < 4; side++)
                {
                    var edge = candidate + Quaternion.Euler(0, side * 90f, 0) * Vector3.forward * radius;
                    if (StreetFloor(edge, out var edgeFloor) && Mathf.Abs(edgeFloor.y - candidate.y) < .42f &&
                        !StreetPathBlocked(candidate, edgeFloor, .57f)) continue;
                    room = false;
                    break;
                }
                if (!room) continue;
                bay = candidate;
                return true;
            }
            bay = default;
            return false;
        }

        static Vector3 InterceptorBoardingPoint(Vector3 center) => Ground(center + Vector3.forward * 5.8f);

        void FollowCruiseWing(float dt)
        {
            var station = leadJet.position - leadJet.right * 20f - leadJet.forward * 8f + Vector3.up * 4f;
            mayJet.position = Vector3.MoveTowards(mayJet.position, station, 80f * dt);
            mayJet.rotation = Quaternion.RotateTowards(mayJet.rotation, leadJet.rotation, 104f * dt);
        }

        void TickOrbitalVictory(float elapsed)
        {
            if (!leadJet || !mayJet || !cinema) return;
            if (cockpitView) SetCockpitMode(false);
            float dt = Mathf.Min(.05f, Time.unscaledDeltaTime);
            FollowCruiseWing(dt);
            var focus = Vector3.Lerp(leadJet.position, mayJet.position, .38f) + leadJet.up * .9f;
            var offset = Quaternion.AngleAxis(Mathf.Lerp(4f, 48f, elapsed / 2.7f), leadJet.up) *
                (-leadJet.forward * 24f + leadJet.up * 7f);
            cinema.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
        }
    }
}
