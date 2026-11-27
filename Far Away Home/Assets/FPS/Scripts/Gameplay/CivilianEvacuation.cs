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
        static AudioClip maleCry, femaleCry;
        static float nextCry;
        static readonly float[] ExitAngles = { 0f, -32f, 32f, -67f, 67f, -100f, 100f };

        sealed class Escape
        {
            public Vector3 threat, destination;
            public float expires, nextRoute, originalSpeed;
            public bool hasDestination, destinationHasCover, hiding, changedSpeed, cried, female;
            public float cryAt;
            public NavMeshAgent agent;
            public readonly NavMeshPath path = new();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Active.Clear();
            Expired.Clear();
            nextCry = 0f;
        }

        internal static void RaiseAlarm(IReadOnlyList<Vector3> threats, float radius)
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
                TryAlert(resident, resident.GetComponent<Social.SocialIdentity>()?.Female == true);
            foreach (var walker in Object.FindObjectsByType<MeridianStreetWalker>())
                TryAlert(walker, (walker.GetEntityId().GetHashCode() & 1) == 0);
            foreach (var civilian in Object.FindObjectsByType<MarsUmaCivilian>())
                if (!civilian.PassiveDialogue && !civilian.GetComponent<Social.SocialResidentActor>() &&
                    !civilian.GetComponent<FAHLivingWorldAgent>()) TryAlert(civilian, civilian.DialogueFemale);
            foreach (var walker in Object.FindObjectsByType<FAHLivingWorldAgent>())
                if (!walker.GetComponent<Social.SocialResidentActor>()) TryAlert(walker, (walker.GetEntityId().GetHashCode() & 1) == 0);

            void TryAlert(MonoBehaviour actor, bool female)
            {
                if (!actor || !actor.isActiveAndEnabled ||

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
                    if (distance >= nearest) continue;
                    threat = point;
                    nearest = distance;
                    inRange = true;
                }
                if (!inRange) return;
                if (!Active.TryGetValue(actor.transform, out var state))
                {
                    Active[actor.transform] = state = new Escape { female = female, cryAt = Time.time + Random.Range(.035f,.75f) };
                }
                state.threat = threat;
                state.expires = Time.time + 9f;
            }
        }

        internal static bool IsSheltered(Transform actor) => Active.TryGetValue(actor, out var state) && state.hiding && Time.time < state.expires;
        internal static bool IsAlarmed(Transform actor) => Active.TryGetValue(actor, out var state) && Time.time < state.expires;

        internal static bool Tick(Transform actor, NavMeshAgent agent, out float speed)
        {
            speed = 0f;
            if (!Active.TryGetValue(actor, out var state)) return false;
            bool onNav = agent && agent.isActiveAndEnabled && agent.isOnNavMesh;
            if (Time.time >= state.expires)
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

            if (!state.cried && Time.time >= state.cryAt && Time.time >= nextCry)
            {
                var view = Camera.main;
                if (view && (view.transform.position - actor.position).sqrMagnitude < 40f * 40f)
                {
                    AudioSource.PlayClipAtPoint(Cry(state.female), actor.position + Vector3.up * 1.45f, .78f);
                    nextCry = Time.time + .38f;
                    state.cried = true;
                }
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
            for (int i = 0; i < ExitAngles.Length; i++)
            {
                float angle = ExitAngles[i];
                Vector3 sample = start + Quaternion.Euler(0f, angle, 0f) * away * (i < 3 ? 19f : 11f);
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

        static AudioClip Cry(bool female)
        {
            var cached = female ? femaleCry : maleCry;
            if (cached) return cached;
            const int sampleRate = 22050;
            var samples = new float[18743];
            var noise = new System.Random(female ? 7921 : 2701);
            float phase = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)sampleRate;
                float envelope = Mathf.Clamp01(t / .043f) * Mathf.Clamp01((.85f - t) / .26f);
                float pitch = (female ? 395f : 254f) + 57f * Mathf.Sin(t * 5.5f) + 13f * Mathf.Sin(t * 62f);
                phase += 2f * Mathf.PI * pitch / sampleRate;
                float voice = Mathf.Sin(phase) * .33f + Mathf.Sin(phase * 2f) * .32f + Mathf.Sin(phase * 3f) * .2f +
                    Mathf.Sin(phase * 5f) * .065f;
                samples[i] = (voice + ((float)noise.NextDouble() - .5f) * .19f) * envelope *
                    (.8f + Mathf.Sin(t * 36f) * .12f);
            }
            cached = AudioClip.Create(female ? "Resident alarm · high" : "Resident alarm · low", samples.Length, 1, sampleRate, false);
            cached.SetData(samples, 0);
            if (female) femaleCry = cached;
            else maleCry = cached;
            return cached;
        }
    }
}
