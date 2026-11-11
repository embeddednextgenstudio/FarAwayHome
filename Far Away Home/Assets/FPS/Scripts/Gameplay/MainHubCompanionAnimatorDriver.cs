using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Drives companion locomotion and automatically selects the standing gunplay pose
    /// while the companion is firing and has come to a stop.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class MainHubCompanionAnimatorDriver : MonoBehaviour
    {
        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int MotionSpeedHash = Animator.StringToHash("MotionSpeed");
        static readonly int GroundedHash = Animator.StringToHash("Grounded");
        static readonly int FreeFallHash = Animator.StringToHash("FreeFall");
        static readonly int ShootingHash = Animator.StringToHash("CompanionShooting");

        [Min(0.01f)] public float StandingSpeedThreshold = 0.18f;

        Animator m_Animator;
        NavMeshAgent m_Agent;
        Vector3 m_LastPosition;
        bool m_WantsToShoot;
        bool m_HasShootingParameter;

        void Awake()
        {
            m_Animator = GetComponent<Animator>();
            m_Agent = GetComponent<NavMeshAgent>();
            m_LastPosition = transform.position;
            if (m_Animator != null && m_Animator.runtimeAnimatorController != null)
            {
                foreach (AnimatorControllerParameter parameter in m_Animator.parameters)
                {
                    if (parameter.name == "CompanionShooting" &&
                        parameter.type == AnimatorControllerParameterType.Bool)
                    {
                        m_HasShootingParameter = true;
                        break;
                    }
                }

                if (!m_HasShootingParameter)
                    Debug.LogWarning("The companion Animator Controller is missing the CompanionShooting bool parameter. Re-run the Main Hub FPS setup command.", this);
            }
        }

        public void SetShooting(bool shooting)
        {
            m_WantsToShoot = shooting;
        }

        public void ResetAfterVehicleExit()
        {
            m_WantsToShoot = false;
            m_LastPosition = transform.position;
            if (m_Animator == null) return;
            if (m_HasShootingParameter) m_Animator.SetBool(ShootingHash, false);
            m_Animator.SetFloat(SpeedHash, 0f);
            m_Animator.SetFloat(MotionSpeedHash, 0f);
            m_Animator.SetBool(GroundedHash, true);
            m_Animator.SetBool(FreeFallHash, false);
        }

        void OnEnable()
        {
            m_LastPosition = transform.position;
            m_WantsToShoot = false;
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

            bool standingAndFiring = m_WantsToShoot && speed <= StandingSpeedThreshold;
            if (m_HasShootingParameter)
                m_Animator.SetBool(ShootingHash, standingAndFiring);
            m_Animator.SetFloat(SpeedHash, speed, 0.12f, Time.deltaTime);
            m_Animator.SetFloat(MotionSpeedHash, speed > 0.1f ? 1f : 0f);
            m_Animator.SetBool(GroundedHash, true);
            m_Animator.SetBool(FreeFallHash, false);
        }
    }
}