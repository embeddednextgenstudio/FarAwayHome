using System.Collections.Generic;
using FarAwayHome.LivingWorld;
using UnityEngine;
using UnityEngine.AI;
using Unity.FPS.Game;

namespace FarAwayHome.Gameplay
{
    internal static class CivilianEvacuation
    {
        const float RunningSpeed = 4.5f;
        static readonly Dictionary<Transform, Escape> Active = new();
        static readonly List<Transform> Expired = new();
        static readonly float[] ExitAngles = { 0f, -32f, 32f, -67f, 67f, -100f, 100f };

        sealed class Escape
        {
            public Vector3 threat, destination;
            public float expires, nextRoute, originalSpeed, urgentUntil, priority;
            public bool hasDestination, destinationHasCover, hiding, changedSpeed;
            public NavMeshAgent agent;
            public readonly NavMeshPath path = new();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Active.Clear();
            Expired.Clear();
        }

        internal static void RaiseAlarm(IReadOnlyList<Vector3> threats, float radius, float duration = 30f,
            System.Func<Transform, Vector3, bool> canNotice = null, float prioritySeconds = 0f)
        {
            float limit = radius * radius;
            Expired.Clear();
            foreach (var pair in Active)
                if (!pair.Key || !pair.Key.gameObject.activeInHierarchy) Expired.Add(pair.Key);
            foreach (var actor in Expired)
            {
                var state = Active[actor];
                if (state.changedSpeed && state.agent) state.agent.speed = state.originalSpeed;
                Active.Remove(actor);
            }

            foreach (var resident in Object.FindObjectsByType<Social.SocialResidentActor>())
                TryAlert(resident);
            foreach (var walker in Object.FindObjectsByType<MeridianStreetWalker>())
                TryAlert(walker);
            foreach (var civilian in Object.FindObjectsByType<MarsUmaCivilian>())
                if (!civilian.GetComponent<Social.SocialResidentActor>() &&
                    !civilian.GetComponent<FAHLivingWorldAgent>()) TryAlert(civilian);
            foreach (var walker in Object.FindObjectsByType<FAHLivingWorldAgent>())
                if (!walker.GetComponent<Social.SocialResidentActor>()) TryAlert(walker);

            void TryAlert(MonoBehaviour actor)
            {
                if (!actor || !actor.isActiveAndEnabled || MarsInvasion.ResidentTakingSide(actor.transform) ||
                    actor.GetComponentInParent<MainHubFemaleSoldierCompanion>() ||
                    actor.GetComponentInParent<RecruitedCompanionOrigin>()) return;
                var health = actor.GetComponent<Health>();
                if (health && health.CurrentHealth <= 0f) return;
                Vector3 threat = default;
                float nearest = limit;
                bool inRange = false;
                foreach (var point in threats)
                {
                    float distance = (actor.transform.position - point).sqrMagnitude;
                    if (distance >= nearest || (canNotice != null && !canNotice(actor.transform, point))) continue;
                    threat = point;
                    nearest = distance;
                    inRange = true;
                }
                if (!inRange) return;
                Alert(actor.transform, threat, duration, prioritySeconds);
            }
        }

        internal static void Alert(Transform actor, Vector3 threat, float duration, float prioritySeconds = 0f)
        {
            if (!actor || !actor.gameObject.activeInHierarchy || CivilianMedicalResponse.IsDowned(actor)) return;
            if (!Active.TryGetValue(actor, out var state))
                Active[actor] = state = new Escape();
            state.expires = Mathf.Max(state.expires, Time.time + duration);
            if (Time.time < state.urgentUntil && prioritySeconds <= state.priority) return;
            state.threat = threat;
            if (prioritySeconds <= 0f) return;
            state.urgentUntil = Time.time + prioritySeconds;
            state.priority = prioritySeconds;
            state.hiding = false;
            state.hasDestination = false;
            state.nextRoute = Time.time;
        }

        internal static void Forget(Transform actor)
        {
            if (actor && Active.TryGetValue(actor, out var state) && !state.changedSpeed)
                Active.Remove(actor);
        }

        internal static bool IsSheltered(Transform actor) => Active.TryGetValue(actor, out var state) && state.hiding && Time.time < state.expires;
        internal static bool IsAlarmed(Transform actor) => Active.TryGetValue(actor, out var state) && Time.time < state.expires;

        internal static bool Tick(Transform actor, NavMeshAgent agent, out float speed)
        {
            speed = 0f;
            if (!Active.TryGetValue(actor, out var state)) return false;
            bool onNav = agent && agent.isActiveAndEnabled && agent.isOnNavMesh;
            if (Time.time >= state.expires || MarsInvasion.ResidentTakingSide(actor))
            {
                if (onNav)
                {
                    agent.ResetPath();
                    agent.isStopped = false;
                }
                if (state.changedSpeed && state.agent) state.agent.speed = state.originalSpeed;
                Active.Remove(actor);
                return false;
            }


            if (onNav && !state.changedSpeed)
            {
                state.agent = agent;
                state.originalSpeed = agent.speed;
                state.changedSpeed = true;
                agent.speed = RunningSpeed;
                agent.ResetPath();
            }
            if (!state.hasDestination && !state.hiding && Time.time >= state.nextRoute)
            {
                state.nextRoute = Time.time + .7f;
                ChooseExit(actor, onNav ? agent : null, state);
            }
            if (state.hasDestination)
            {
                if ((state.destination - actor.position).sqrMagnitude < 1.1f)
                {
                    state.hasDestination = false;
                    state.hiding = state.destinationHasCover || (actor.position - state.threat).sqrMagnitude >= 68f * 68f;
                    if (onNav) agent.isStopped = true;
                }
                else if (onNav)
                {
                    speed = agent.velocity.magnitude;
                    if (!agent.pathPending && (!agent.hasPath || agent.pathStatus != NavMeshPathStatus.PathComplete))
                    {
                        state.hasDestination = false;
                        state.nextRoute = Time.time + .2f;
                    }
                }
                else if (CityStreet.Step(actor, state.destination, RunningSpeed * Time.deltaTime)) speed = RunningSpeed;
                else
                {
                    state.hasDestination = false;
                    state.nextRoute = Time.time + .2f;
                }
            }
            else if (onNav) agent.isStopped = true;
            return true;
        }

        static void ChooseExit(Transform actor, NavMeshAgent agent, Escape state)
        {
            Vector3 start = actor.position;
            Vector3 away = Vector3.ProjectOnPlane(start - state.threat, Vector3.up).normalized;
            if (away.sqrMagnitude < .5f) away = actor.forward;
            Vector3 best = default;
            bool bestHasCover = false;
            float bestScore = float.NegativeInfinity;
            // A street barricade may rule out every long route. Look for a short escape
            // around its end before giving up on a pedestrian without a NavMesh agent.
            int samples = agent ? ExitAngles.Length : ExitAngles.Length * 2;
            for (int i = 0; i < samples; i++)
            {
                if (i == ExitAngles.Length && !float.IsNegativeInfinity(bestScore)) break;
                float angle = ExitAngles[i % ExitAngles.Length];
                float reach = i >= ExitAngles.Length ? 4f : i < 3 ? 19f : 11f;
                Vector3 sample = start + Quaternion.Euler(0f, angle, 0f) * away * reach;
                if (agent)
                {
                    if (!NavMesh.SamplePosition(sample, out var hit, 3f, agent.areaMask)) continue;
                    sample = hit.position;
                    if (PrivateResidence.Contains(sample) || !agent.CalculatePath(sample, state.path) ||
                        state.path.status != NavMeshPathStatus.PathComplete || PrivateResidence.Crosses(state.path)) continue;
                }
                else
                {
                    if (!CityStreet.OpenPoint(sample, out var foot) || PrivateResidence.Crosses(start, foot) ||
                        Physics.Linecast(start + Vector3.up * .75f, foot + Vector3.up * .75f, out var obstacle,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                        !obstacle.transform.IsChildOf(actor)) continue;
                    sample = foot;
                }
                bool covered = Physics.Linecast(state.threat + Vector3.up * 1.35f, sample + Vector3.up * 1.2f,
                    out var wall, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    !wall.collider.attachedRigidbody && !wall.transform.IsChildOf(actor) &&
                    !wall.collider.GetComponentInParent<Damageable>();
                float safety = (sample - state.threat).magnitude;
                if (safety < (start - state.threat).magnitude + 2f) continue;
                float score = safety + (covered ? 25f : 0f) - Vector3.Distance(start, sample) * .4f;
                if (score <= bestScore) continue;
                bestScore = score;
                best = sample;
                bestHasCover = covered;
            }
            if (float.IsNegativeInfinity(bestScore)) return;
            if (agent)
            {
                if (!agent.CalculatePath(best, state.path) || !agent.SetPath(state.path)) return;
                agent.isStopped = false;
            }
            state.destination = best;
            state.destinationHasCover = bestHasCover;
            state.hasDestination = true;
        }

    }
}
