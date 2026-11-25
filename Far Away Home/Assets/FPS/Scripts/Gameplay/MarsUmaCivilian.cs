using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Lightweight civilian ambient behavior; never touches the UMA recipe,
    /// player controller, mission system, or companion AI.
    /// Requires a baked NavMesh to walk. Without one, civilians remain idle.
    /// </summary>
    public sealed class MarsUmaCivilian : MonoBehaviour
    {
        public enum CivilianRole { Engineer, Scientist, Explorer, Settler, Technician }
        public CivilianRole Role = CivilianRole.Settler;
        public Vector3 Home;
        [Min(2f)] public float WanderRadius = 15f;
        public bool EnableWandering = true;
        public int RandomOffset = 1;
        [Range(.5f, 5f)] public float WalkSpeed = 1.6f;
        [Range(1f, 30f)] public float MinIdleSeconds = 4f;
        [Range(2f, 60f)] public float MaxIdleSeconds = 12f;

        NavMeshAgent agent;
        Animator animator;
        Vector3 lastPosition;
        float nextDecision;
        float smoothedSpeed;
        System.Random random;
        NavMeshPath wanderPath;
        RuntimeAnimatorController animatorController;
        bool hasSpeed;
        bool hasMotionSpeed;
        float nextGreetingCheck;
        static float nextAmbientGreeting;
        AudioSource ambientVoice;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetAmbientVoice()
        {
            nextAmbientGreeting = 0f;
        }
        static readonly int Speed = Animator.StringToHash("Speed");
        static readonly int MotionSpeed = Animator.StringToHash("MotionSpeed");

        void Start()
        {
            random = new System.Random(RandomOffset);
            if (Home == Vector3.zero) Home = transform.position;
            agent = GetComponent<NavMeshAgent>();
            if (agent != null && (!EnableWandering || !agent.isOnNavMesh)) agent.enabled = false;
            if (EnableWandering && (agent == null || !agent.enabled))
            {
                var filter = new NavMeshQueryFilter
                {
                    agentTypeID = agent != null ? agent.agentTypeID : NavMesh.GetSettingsByIndex(0).agentTypeID,
                    areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas
                };
                if (NavMesh.SamplePosition(transform.position, out var ground, 2.5f, filter) &&
                    Mathf.Abs(ground.position.y - transform.position.y) <= 1f)
                {
                    transform.position = ground.position + Vector3.up * (agent != null ? agent.baseOffset : 0f);
                    if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();
                    else agent.enabled = true;
                }
            }
            lastPosition = transform.position;
            nextDecision = Time.time + NextIdle();
            nextGreetingCheck = Time.time + 3f + (RandomOffset & 7);
            if (agent == null || !agent.enabled) return;
            wanderPath = new NavMeshPath();
            agent.speed = WalkSpeed;
            agent.angularSpeed = 220f;
            agent.acceleration = 5f;
            agent.stoppingDistance = .45f;
            agent.radius = .32f;
            agent.height = 1.8f;
            agent.autoBraking = true;
            if (!agent.isOnNavMesh) agent.enabled = false;
        }

        void Update()
        {
            if (Time.time >= nextGreetingCheck) TryAmbientGreeting();
            if (agent == null || !agent.enabled || !agent.isOnNavMesh ||
                !EnableWandering) return;
            if (Time.time < nextDecision) return;
            if (agent.pathPending) return;
            if (agent.hasPath && agent.remainingDistance > agent.stoppingDistance + .25f)
                return;
            nextDecision = Time.time + NextIdle();
            if (random.NextDouble() < .35) return;
            for (int i = 0; i < 8; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = Mathf.Sqrt((float)random.NextDouble()) * WanderRadius;
                Vector3 destination = Home + new Vector3(
                    Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(destination, out hit, 2.5f, agent.areaMask))
                    continue;
                if (!agent.CalculatePath(hit.position, wanderPath) ||
                    wanderPath.status != NavMeshPathStatus.PathComplete) continue;
                agent.SetPath(wanderPath);
                break;
            }
        }

        void TryAmbientGreeting()
        {
            nextGreetingCheck = Time.time + 3.5f;
            if (Time.time < nextAmbientGreeting || smoothedSpeed > 1.4f ||
                FieldTerminal.CapturesInput || Social.SocialWorld.CapturesInput ||
                CompanionDialogue.Current || MarsInvasion.CapturesInput || PhotoMode.IsActive) return;
            var view = Camera.main;
            if (!view || !view.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>()) return;
            Vector3 direction = view.transform.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 5f * 5f || Vector3.Dot(transform.forward, direction.normalized) < .45f) return;
            var avatar = GetComponentInChildren<UMA.CharacterSystem.DynamicCharacterAvatar>();
            string race = avatar ? avatar.activeRace.name : null;
            bool female = race != null && race.IndexOf("female", System.StringComparison.OrdinalIgnoreCase) >= 0;
            var clip = NpcVoice.Line("greeting", female);
            if (!clip) return;
            if (!ambientVoice)
            {
                var emitter = new GameObject("Civilian voice");
                emitter.transform.SetParent(transform, false);
                emitter.transform.localPosition = Vector3.up * 1.55f;
                ambientVoice = emitter.AddComponent<AudioSource>();
                ambientVoice.playOnAwake = false;
                ambientVoice.spatialBlend = 1f;
                ambientVoice.rolloffMode = AudioRolloffMode.Linear;
                ambientVoice.minDistance = 2f;
                ambientVoice.maxDistance = 10f;
                ambientVoice.dopplerLevel = 0f;
            }
            ambientVoice.pitch = .93f + (RandomOffset & 7) * .02f;
            ambientVoice.clip = clip;
            ambientVoice.volume = .55f;
            ambientVoice.Play();
            nextAmbientGreeting = Time.time + 26f;
            nextGreetingCheck = Time.time + 70f;
            var lips = GetComponentInChildren<CompanionAudioLipSync>();
            if (!lips) lips = gameObject.AddComponent<CompanionAudioLipSync>();
            lips.SetStoryVoice(ambientVoice);
        }

        float NextIdle()
        {
            float min = Mathf.Max(0f, MinIdleSeconds);
            float max = Mathf.Max(min, MaxIdleSeconds);
            return min + (float)random.NextDouble() * (max - min);
        }

        void LateUpdate()
        {
            if (animator == null || animator.runtimeAnimatorController == null)
                animator = GetComponentInChildren<Animator>();
            Vector3 delta = transform.position - lastPosition;
            lastPosition = transform.position;
            delta.y = 0f;
            float measured = Time.deltaTime > .0001f && delta.magnitude < 2f ?
                delta.magnitude / Time.deltaTime : 0f;
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, measured,
                1f - Mathf.Exp(-Time.deltaTime * 9f));
            if (animator == null || animator.runtimeAnimatorController == null) return;
            if (animatorController != animator.runtimeAnimatorController)
            {
                animatorController = animator.runtimeAnimatorController;
                hasSpeed = hasMotionSpeed = false;
                foreach (var parameter in animator.parameters)
                {
                    if (parameter.type != AnimatorControllerParameterType.Float) continue;
                    hasSpeed |= parameter.nameHash == Speed;
                    hasMotionSpeed |= parameter.nameHash == MotionSpeed;
                }
            }
            if (hasSpeed) animator.SetFloat(Speed, smoothedSpeed);
            if (hasMotionSpeed) animator.SetFloat(MotionSpeed, smoothedSpeed > .12f ? 1f : 0f);
        }
    }
}
