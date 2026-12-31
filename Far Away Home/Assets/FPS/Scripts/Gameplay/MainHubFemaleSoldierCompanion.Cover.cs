using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    public partial class MainHubFemaleSoldierCompanion
    {
        Vector3 coverPoint;
        float coverUntil, nextCoverSearch, nextCoverOpportunity, coverThreatUntil;
        Transform coverThreat;
        bool TakingCover => Time.time < coverUntil;

        internal bool OrderCover(Transform obstacle)
        {
            if (!m_Agent || !m_Agent.enabled || !m_Agent.isOnNavMesh) return false;
            var threat = m_CurrentTarget ? m_CurrentTarget.transform : obstacle;
            if (!CombatCover.TryFind(transform,threat,m_Agent,false,out coverPoint)) return false;
            coverUntil = Time.time+6f;
            m_NextPathTime = 0f;
            return true;
        }

        void RecordCoverThreat(float _, GameObject source)
        {
            if (!source) return;
            var actor = source.GetComponentInParent<Actor>();
            if (actor && actor.Affiliation == m_Actor.Affiliation) return;
            coverThreat = actor ? actor.transform : source.transform;
            coverThreatUntil = Time.time + 4.5f;
        }

        void UpdateCombatCover(bool wasHit)
        {
            var threat = m_CurrentTarget ? m_CurrentTarget.transform : Time.time < coverThreatUntil ? coverThreat : null;
            if (!threat || !m_Agent || !m_Agent.enabled || !m_Agent.isOnNavMesh ||
                (m_Home && m_Home.VehicleSeated)) return;
            float now = Time.time;
            bool dangerous = wasHit || m_Health.GetRatio() < .32f ||
                (threat.position - transform.position).sqrMagnitude < 25f;
            if ((!dangerous && now < nextCoverOpportunity) || now < nextCoverSearch || TakingCover) return;

            nextCoverSearch = now + .65f;
            nextCoverOpportunity = now + Random.Range(7f, 12f);
            if (CombatCover.TryFind(transform, threat, m_Agent, dangerous, out coverPoint))
            {
                coverUntil = now + (dangerous ? 3.5f : 2.7f);
                m_NextPathTime = 0f;
                m_AnimatorDriver?.SetShooting(false);
            }
        }
    }

    internal static class CombatCover
    {
        internal static bool TryFind(Transform ally, Transform threat, NavMeshAgent agent, bool retreat, out Vector3 point)
        {
            Vector3 threatEye = threat.position + Vector3.up * 1.35f;
            Vector3 away = Vector3.ProjectOnPlane(ally.position - threat.position, Vector3.up).normalized;
            if (away.sqrMagnitude < .1f) away = -ally.forward;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            var path = new NavMeshPath();
            float best = float.PositiveInfinity;
            point = ally.position;
            for (int i = 0; i < 16; i++)
            {
                Vector3 direction = Quaternion.AngleAxis(i % 8 * 45f, Vector3.up) * away;
                if (retreat && Vector3.Dot(direction, away) < -.1f) continue;
                Vector3 candidate = ally.position + direction * (i < 8 ? 3f : 6f);
                if (!NavMesh.SamplePosition(candidate, out var sample, 1.2f, filter)) continue;
                if (Mathf.Abs(sample.position.y - ally.position.y) > 1.25f) continue;
                float distance = (sample.position - ally.position).sqrMagnitude;
                if (distance < 1f || distance >= best || !Occluded(ally, threat, threatEye, sample.position)) continue;
                if (!NavMesh.CalculatePath(ally.position, sample.position, filter, path) ||
                    path.status != NavMeshPathStatus.PathComplete) continue;
                best = distance;
                point = sample.position;
            }
            if (best < float.PositiveInfinity) return true;
            if (!retreat || !NavMesh.SamplePosition(ally.position + away * 4f, out var fallback, 1.6f, filter) ||
                !NavMesh.CalculatePath(ally.position, fallback.position, filter, path) ||
                path.status != NavMeshPathStatus.PathComplete || (fallback.position - ally.position).sqrMagnitude < 1f) return false;
            point = fallback.position;
            return true;
        }

        internal static bool Occluded(Transform ally, Transform threat, Vector3 origin, Vector3 point, bool crouched = false)
        {
            return Blocked(origin, point + Vector3.up * .65f, ally, threat) &&
                   Blocked(origin, point + Vector3.up * (crouched ? .94f : 1.42f), ally, threat);
        }

        static bool Blocked(Vector3 from, Vector3 to, Transform ally, Transform threat)
        {
            // Trace from the candidate so the threat's own collider cannot mask the cover.
            return Physics.Linecast(to, from, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(ally) && !hit.transform.IsChildOf(threat) &&
                !hit.rigidbody && !hit.collider.GetComponentInParent<Unity.FPS.Game.Actor>() &&
                !hit.collider.GetComponentInParent<Unity.FPS.Game.Damageable>();
        }
    }
}
