using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Drives the humanoid Starter Assets locomotion controller from a companion NavMeshAgent.
    /// </summary>
    [RequireComponent(typeof(Animator), typeof(NavMeshAgent))]
    public sealed class MainHubCompanionAnimatorDriver : MonoBehaviour
    {
        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int MotionSpeedHash = Animator.StringToHash("MotionSpeed");
        static readonly int GroundedHash = Animator.StringToHash("Grounded");
        static readonly int FreeFallHash = Animator.StringToHash("FreeFall");

        Animator m_Animator;
        NavMeshAgent m_Agent;

        void Awake()
        {
            m_Animator = GetComponent<Animator>();
            m_Agent = GetComponent<NavMeshAgent>();
        }

        void Update()
        {
            if (m_Animator == null || m_Animator.runtimeAnimatorController == null || m_Agent == null)
                return;

            float speed = m_Agent.velocity.magnitude;
            m_Animator.SetFloat(SpeedHash, speed, 0.12f, Time.deltaTime);
            m_Animator.SetFloat(MotionSpeedHash, speed > 0.1f ? 1f : 0f);
            m_Animator.SetBool(GroundedHash, true);
            m_Animator.SetBool(FreeFallHash, false);
        }
    }
}
