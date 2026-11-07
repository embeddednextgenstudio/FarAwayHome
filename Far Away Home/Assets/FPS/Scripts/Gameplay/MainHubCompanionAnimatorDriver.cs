using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Drives the humanoid locomotion controller from either NavMeshAgent movement or
    /// the companion's safe fallback movement when no baked NavMesh is available nearby.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class MainHubCompanionAnimatorDriver : MonoBehaviour
    {
        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int MotionSpeedHash = Animator.StringToHash("MotionSpeed");
        static readonly int GroundedHash = Animator.StringToHash("Grounded");
        static readonly int FreeFallHash = Animator.StringToHash("FreeFall");

        Animator m_Animator;
        NavMeshAgent m_Agent;
        Vector3 m_LastPosition;

        void Awake()
        {
            m_Animator = GetComponent<Animator>();
            m_Agent = GetComponent<NavMeshAgent>();
            m_LastPosition = transform.position;
        }

        void Update()
        {
            if (m_Animator == null || m_Animator.runtimeAnimatorController == null)
                return;

            float speed = 0f;
            if (m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
                speed = m_Agent.velocity.magnitude;

            float measuredSpeed = Time.deltaTime > 0f
                ? Vector3.Distance(transform.position, m_LastPosition) / Time.deltaTime
                : 0f;
            speed = Mathf.Max(speed, measuredSpeed);
            m_LastPosition = transform.position;

            m_Animator.SetFloat(SpeedHash, speed, 0.12f, Time.deltaTime);
            m_Animator.SetFloat(MotionSpeedHash, speed > 0.1f ? 1f : 0f);
            m_Animator.SetBool(GroundedHash, true);
            m_Animator.SetBool(FreeFallHash, false);
        }
    }
}