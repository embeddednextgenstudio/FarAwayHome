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

        [Header("Locomotion synchronization")]
        [Min(0.01f)] public float IdleMovementThreshold = 0.12f;
        [Min(0.01f)] public float FullWalkSpeed = 3.8f;
        [Min(0.01f)] public float SpeedSmoothing = 0.18f;
        [Min(1f)] public float TeleportDistance = 2.5f;
        [Tooltip("If enabled, the companion faces her walking direction when not firing.")]
        public bool FaceTravelDirection = true;
        [Min(1f)] public float TurnDegreesPerSecond = 420f;

        Animator m_Animator;
        NavMeshAgent m_Agent;
        Vector3 m_LastPosition;
        bool m_WantsToShoot;
        bool m_HasShootingParameter;
        float m_SmoothedSpeed;
        bool m_Initialized;

        void Awake()
        {
            m_Animator = GetComponent<Animator>();
            m_Agent = GetComponent<NavMeshAgent>();
            m_LastPosition = transform.position;
            m_Initialized = true;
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
            m_SmoothedSpeed = 0f;
            m_Initialized = true;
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
            m_SmoothedSpeed = 0f;
            m_Initialized = true;
            m_WantsToShoot = false;
        }

        // LateUpdate runs after companion movement and NavMesh updates. Using
        // the actual world displacement avoids stale agent velocity triggering
        // walk animations while the character is blocked or turning in place.
        void LateUpdate()
        {
            if (m_Animator == null || m_Animator.runtimeAnimatorController == null)
                return;

            Vector3 current = transform.position;
            if (!m_Initialized)
            {
                m_LastPosition = current;
                m_Initialized = true;
            }
            Vector3 displacement = current - m_LastPosition;
            m_LastPosition = current;
            displacement.y = 0f;
            float dt = Time.deltaTime;
            float distance = displacement.magnitude;
            float measuredSpeed = 0f;
            if (dt > 0.0001f && distance < TeleportDistance)
                measuredSpeed = distance / dt;

            // A very small displacement is noise, not a walking step.
            if (measuredSpeed < IdleMovementThreshold)
                measuredSpeed = 0f;

            // Prevent animation speed spikes from path corrections and sudden
            // changes in direction; smooth down to idle when stationary.
            measuredSpeed = Mathf.Clamp(measuredSpeed,0f,FullWalkSpeed * 1.5f);
            float response = 1f - Mathf.Exp(-dt / Mathf.Max(.01f,SpeedSmoothing));
            m_SmoothedSpeed = Mathf.Lerp(m_SmoothedSpeed,measuredSpeed,response);
            if (measuredSpeed == 0f && m_SmoothedSpeed < IdleMovementThreshold)
                m_SmoothedSpeed = 0f;

            if (FaceTravelDirection && (m_Agent == null || !m_Agent.enabled || !m_Agent.updateRotation) && !m_WantsToShoot &&
                measuredSpeed > IdleMovementThreshold && distance > .0001f)
            {
                Quaternion facing = Quaternion.LookRotation(displacement.normalized,Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,facing,TurnDegreesPerSecond * dt);
            }

            bool standingAndFiring = m_WantsToShoot && measuredSpeed <= StandingSpeedThreshold;
            if (m_HasShootingParameter)
                m_Animator.SetBool(ShootingHash,standingAndFiring);
            m_Animator.SetFloat(SpeedHash,m_SmoothedSpeed);
            m_Animator.SetFloat(MotionSpeedHash,m_SmoothedSpeed > IdleMovementThreshold ? 1f : 0f);
            m_Animator.SetBool(GroundedHash,true);
            m_Animator.SetBool(FreeFallHash,false);
        }
    }
}