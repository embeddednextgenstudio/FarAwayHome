using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FAHHoverbike
    {
        MarsInvasion mountedInvasion;
        Actor mountedTarget;
        Transform shipRaidTarget;
        Vector3 raidAim;
        ActorsManager mountedActors;
        float nextMountedScan, nextMountedShot, lastMountedShot;

        const float MountedRange = 33f;

        void TickPassengerGunner()
        {
            var ally = m_Crew.PassengerCompanion;
            if (!ally || !ally.TryGetComponent<Health>(out var health) || health.CurrentHealth <= 0f) return;
            float now = Time.time;
            if (now >= nextMountedScan)
            {
                nextMountedScan = now + .18f;
                FindMountedTarget(ally);
            }

            Vector3 aim = mountedTarget ? TargetPoint(mountedTarget) : raidAim;
            Vector3 heading = aim - PassengerSeat.Seat.position;
            bool aiming = (mountedTarget || shipRaidTarget) && InMountedArc(aim);
            m_Crew.AimSeatedPassenger(aiming ? heading : Vector3.zero,
                Mathf.Max(0, .12f - (now - lastMountedShot)) * .45f);
            if (!aiming || now < nextMountedShot) return;

            var origin = PassengerSeat.Seat.position + Vector3.up * .55f + heading.normalized * .45f;
            bool fired = mountedTarget ? ally.FireFromPickup(mountedTarget, faceTarget: false) :
                mountedInvasion && mountedInvasion.ShootFromPickup(shipRaidTarget, ally.transform, origin);
            if (!fired) return;
            lastMountedShot = now;
            nextMountedShot = now + .33f;
        }

        bool InMountedArc(Vector3 aim)
        {
            var direction = aim - PassengerSeat.Seat.position;
            if (direction.sqrMagnitude > MountedRange * MountedRange) return false;
            float offset = Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(direction, Vector3.up));
            return offset >= 26f && offset <= 112f;
        }

        static Vector3 TargetPoint(Actor actor) => actor.AimPoint ? actor.AimPoint.position : actor.transform.position + Vector3.up;

        void FindMountedTarget(MainHubFemaleSoldierCompanion ally)
        {
            mountedTarget = null;
            shipRaidTarget = null;
            if (!mountedActors) mountedActors = FindAnyObjectByType<ActorsManager>();
            float best = MountedRange * MountedRange;
            if (mountedInvasion && mountedInvasion.PickupThreat(transform.position, out var raid, out raidAim, out _, InMountedArc))
            {
                best = (raidAim - transform.position).sqrMagnitude;
                shipRaidTarget = raid;
            }
            if (!mountedActors || !ally.TryGetComponent<Actor>(out var friendly)) return;
            foreach (var actor in mountedActors.Actors)
            {
                if (!actor || actor.Affiliation == friendly.Affiliation || !actor.GetComponent("EnemyController") ||
                    !actor.gameObject.activeInHierarchy || !actor.TryGetComponent<Health>(out var hp) || hp.CurrentHealth <= 0f) continue;
                Vector3 point = TargetPoint(actor);
                float range = (point - transform.position).sqrMagnitude;
                if (range >= best || !InMountedArc(point)) continue;
                var origin = PassengerSeat.Seat.position + Vector3.up * .6f;
                if (Physics.Linecast(origin, point, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    !hit.transform.IsChildOf(actor.transform)) continue;
                best = range;
                mountedTarget = actor;
                shipRaidTarget = null;
            }
        }
    }
}
