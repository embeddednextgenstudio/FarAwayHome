using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.LivingWorld
{
    /// <summary>
    /// Lightweight optional NPC brain: schedule-based wandering, social pauses, and animation hooks.
    /// Uses NavMeshAgent when a baked NavMesh is present; otherwise stays in place safely.
    /// </summary>
    public sealed partial class FAHLivingWorldAgent : MonoBehaviour
    {
        public FAHLivingWorldClock Clock;
        public FAHLivingWorldZone[] Zones;
        public float WalkSpeed = 1.7f;
        public float ArrivalDistance = 1.1f;
        public float SocialDistance = 2.3f;
        public Vector2 WaitSeconds = new Vector2(3f,8f);
        public bool EnableSocializing = true;
        public bool EnableNightlife = true;
        public string WalkingParameter = "IsWalking";
        public string SocialTrigger = "Social";
        public string DanceTrigger = "Dance";

        NavMeshAgent nav;
        Animator animator;
        FAHLivingWorldZone destination;
        FAHLivingWorldAgent partner;
        float nextDecision;
        float socialUntil;
        bool isWalking;
        int visits;
        bool hasNavMesh;
        NavMeshPath wanderPath;

        void Awake()
        {
            nav = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>(true);
        }

        void Start()
        {
            FarAwayHome.Gameplay.CivilianMedicalResponse.Attach(gameObject);
            if (!Clock) Clock = FindFirstObjectByType<FAHLivingWorldClock>();
            if (Zones == null || Zones.Length == 0)
                Zones = FindObjectsByType<FAHLivingWorldZone>(FindObjectsSortMode.None);
            if (EnableRoutineV2) { StartRoutine(); return; }
            if (nav)
            {
                nav.speed = WalkSpeed;
                nav.stoppingDistance = ArrivalDistance;
                wanderPath = new NavMeshPath();
                TryBindWanderAgent();
            }
            nextDecision = Time.time + Random.Range(.3f,2f);
        }

        void Update()
        {
            if (FarAwayHome.Gameplay.MarsInvasion.RemoteBattle) return;
            if (FarAwayHome.Gameplay.CivilianEvacuation.Tick(transform, nav, out float escapeSpeed))
            {
                SetWalking(escapeSpeed > .12f);
                nextDecision = 0f;
                return;
            }
            if (m_WithCouple) return;
            if (EnableRoutineV2) { TickRoutine(); return; }
            if (socialWithPlayer)
            {
                StopWalking();
                return;
            }
            if (partner && Time.time < socialUntil)
            {
                StopWalking();
                Vector3 direction = partner.transform.position - transform.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > .05f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation,
                        Quaternion.LookRotation(direction), 170f*Time.deltaTime);
                return;
            }
            if (partner && Time.time >= socialUntil) partner = null;
            if (destination && nav && hasNavMesh && nav.enabled && !nav.pathPending &&
                nav.remainingDistance <= nav.stoppingDistance + .15f)
            {
                if (Clock && Clock.IsNight && destination.Kind == FAHLivingWorldZone.ZoneKind.Nightlife)
                    TriggerIfPresent(DanceTrigger);
                destination = null;
                StopWalking();
                nextDecision = Time.time + Random.Range(WaitSeconds.x,WaitSeconds.y);
                return;
            }
            if (Time.time < nextDecision) return;
            nextDecision = Time.time + Random.Range(WaitSeconds.x,WaitSeconds.y);
            if (EnableSocializing && TrySocialize()) return;
            PickDestination();
        }

        void TryBindWanderAgent()
        {
            hasNavMesh = nav && nav.enabled && nav.isOnNavMesh;
            if (!nav) return;
            if (hasNavMesh) return;
            nav.enabled = false;
            var filter = new NavMeshQueryFilter { agentTypeID = nav.agentTypeID, areaMask = nav.areaMask };
            if (!NavMesh.SamplePosition(transform.position, out var ground, 3f, filter) ||
                Mathf.Abs(ground.position.y - transform.position.y) > 1f) return;
            transform.position = ground.position + Vector3.up * nav.baseOffset;
            nav.enabled = true;
            hasNavMesh = nav.isOnNavMesh;
            if (!hasNavMesh) nav.enabled = false;
        }

        bool TrySocialize()
        {
            var others = FindObjectsByType<FAHLivingWorldAgent>(FindObjectsSortMode.None);
            foreach (var other in others)
            {
                if (!other || other == this || !other.isActiveAndEnabled || other.EnableRoutineV2 || other.partner ||
                    Vector3.Distance(transform.position,other.transform.position) > SocialDistance)
                    continue;
                if (Random.value > .45f) continue;
                float duration = Random.Range(2.5f,5.5f);
                partner = other;
                other.partner = this;
                socialUntil = Time.time + duration;
                other.socialUntil = socialUntil;
                StopWalking();
                other.StopWalking();
                TriggerIfPresent(SocialTrigger);
                other.TriggerIfPresent(other.SocialTrigger);
                return true;
            }
            return false;
        }

        void PickDestination()
        {
            if (!hasNavMesh || !nav || !nav.enabled || !nav.isOnNavMesh)
                TryBindWanderAgent();
            if (!hasNavMesh || Zones == null || Zones.Length == 0)
            {
                StopWalking();
                return;
            }
            bool night = Clock && Clock.IsNight && EnableNightlife;
            // At night, prefer nightlife/social destinations; by day, daytime/social.
            for (int attempt=0;attempt<12;attempt++)
            {
                var zone = Zones[Random.Range(0,Zones.Length)];
                if (!zone || !zone.isActiveAndEnabled) continue;
                bool suitable = night
                    ? zone.Kind == FAHLivingWorldZone.ZoneKind.Nightlife ||
                      zone.Kind == FAHLivingWorldZone.ZoneKind.Social
                    : zone.Kind == FAHLivingWorldZone.ZoneKind.Daytime ||
                      zone.Kind == FAHLivingWorldZone.ZoneKind.Social ||
                      zone.Kind == FAHLivingWorldZone.ZoneKind.Home;
                if (!suitable) continue;
                var sample = zone.SamplePoint(transform.position.GetHashCode() ^ (++visits * 7919));
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(sample,out hit,Mathf.Max(2f,zone.Radius),nav.areaMask)) continue;
                if (!nav.CalculatePath(hit.position, wanderPath) ||
                    wanderPath.status != NavMeshPathStatus.PathComplete || !nav.SetPath(wanderPath)) continue;
                nav.isStopped = false;
                destination = zone;
                SetWalking(true);
                return;
            }
            StopWalking();
        }

        void StopWalking()
        {
            if (nav && nav.enabled && nav.isOnNavMesh && !nav.isStopped)
            {
                if (EnableRoutineV2 && nav.isOnOffMeshLink) return;
                nav.isStopped = true;
                nav.ResetPath();
            }
            destination = null;
            SetWalking(false);
        }

        void SetWalking(bool walking)
        {
            if (walking && nav && nav.enabled && nav.isOnNavMesh) nav.isStopped = false;
            if (isWalking == walking) return;
            isWalking = walking;
            if (animator && HasParameter(WalkingParameter,AnimatorControllerParameterType.Bool))
                animator.SetBool(WalkingParameter,walking);
        }

        bool HasParameter(string name,AnimatorControllerParameterType type)
        {
            if (!animator || string.IsNullOrEmpty(name)) return false;
            foreach (var p in animator.parameters)
                if (p.name == name && p.type == type) return true;
            return false;
        }

        void TriggerIfPresent(string name)
        {
            if (HasParameter(name,AnimatorControllerParameterType.Trigger))
                animator.SetTrigger(name);
        }

        void OnDisable()
        {
            if (startedRoutine) DisableRoutine();
            else residents.Remove(this);
            EndDialogue();
            if (partner && partner.partner == this) partner.partner = null;
            partner = null;
        }
    }
}
