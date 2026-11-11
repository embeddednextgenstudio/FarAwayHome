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

        void Start()
        {
            random = new System.Random(RandomOffset);
            if (Home == Vector3.zero) Home = transform.position;
            agent = GetComponent<NavMeshAgent>();
            if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();
            agent.speed = WalkSpeed;
            agent.angularSpeed = 220f;
            agent.acceleration = 5f;
            agent.stoppingDistance = .45f;
            agent.radius = .32f;
            agent.height = 1.8f;
            agent.autoBraking = true;
            if (!agent.isOnNavMesh) agent.enabled = false;
            lastPosition = transform.position;
            nextDecision = Time.time + NextIdle();
        }

        void Update()
        {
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
                NavMeshPath path = new NavMeshPath();
                if (!agent.CalculatePath(hit.position, path) ||
                    path.status != NavMeshPathStatus.PathComplete) continue;
                agent.SetPath(path);
                break;
            }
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
            // Optional compatibility with common humanoid Animator controllers.
            // UMA users can supply a custom controller with these parameters.
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.type != AnimatorControllerParameterType.Float) continue;
                if (parameter.name == "Speed") animator.SetFloat("Speed", smoothedSpeed);
                else if (parameter.name == "MotionSpeed")
                    animator.SetFloat("MotionSpeed", smoothedSpeed > .12f ? 1f : 0f);
            }
        }
    }
}
