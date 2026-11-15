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
        MainHubFemaleSoldierCompanion m_Companion;
        BoxCollider m_ClubFloor;
        FAHClubDanceProfile m_ClubDanceProfile;
        FAHClubDancePlayback m_ClubDance;
        float m_ClubDanceReadyAt;
        Vector3 m_LastPosition;
        bool m_WantsToShoot;
        bool m_HasShootingParameter;
        float m_SmoothedSpeed;
        bool m_Initialized;

        void Awake()
        {
            m_Animator = GetComponent<Animator>();
            // Navigation and fallback movement own the companion's position.
            m_Animator.applyRootMotion = false;
            m_Agent = GetComponent<NavMeshAgent>();
            m_Companion = GetComponent<MainHubFemaleSoldierCompanion>();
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

        void Start()
        {
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "FAH_NeonDisco_Building") continue;

                Transform floor = root.transform.Find("Solid Walkable Floor");
                if (!floor || !floor.TryGetComponent(out m_ClubFloor)) return;

                foreach (var dancer in root.GetComponentsInChildren<FAHUMADanceAnimatorKeeper>(true))
                {
                    if (!FAHClubDancePlayback.CanPlay(dancer.DanceProfile)) continue;
                    m_ClubDanceProfile = dancer.DanceProfile;
                    break;
                }
                return;
            }
        }

        void UpdateClubDance(Vector3 position, float measuredSpeed)
        {
            bool canDance = m_ClubDanceProfile && m_ClubFloor && m_ClubFloor.enabled &&
                m_ClubFloor.gameObject.activeInHierarchy &&
                m_Animator.isActiveAndEnabled && m_Animator.isHuman &&
                m_Companion && m_Companion.CanDance && !m_WantsToShoot &&
                measuredSpeed == 0f && IsOnClubFloor(position);

            if (!canDance)
            {
                StopClubDance();
                return;
            }

            // Wait for a settled stop so pauses between navigation updates don't start a dance.
            if (Time.time < m_ClubDanceReadyAt) return;

            if (m_ClubDance == null)
                m_ClubDance = new FAHClubDancePlayback(m_Animator, m_ClubDanceProfile,
                    GetEntityId().GetHashCode() ^ Time.frameCount, Time.time);
            m_ClubDance.Tick(Time.time);
        }

        bool IsOnClubFloor(Vector3 position)
        {
            Transform floor = m_ClubFloor.transform;
            Vector3 localOffset = floor.InverseTransformPoint(position) - m_ClubFloor.center;
            Vector3 halfSize = m_ClubFloor.size * .5f;
            float height = (localOffset.y - halfSize.y) * floor.lossyScale.y;
            return Mathf.Abs(localOffset.x) < halfSize.x && Mathf.Abs(localOffset.z) < halfSize.z &&
                height >= -.3f && height <= 1.25f;
        }

        void StopClubDance()
        {
            m_ClubDance?.Dispose();
            m_ClubDance = null;
            m_ClubDanceReadyAt = Time.time + .6f;
        }

        void OnDisable()
        {
            StopClubDance();
        }


        public void SetShooting(bool shooting)
        {
            m_WantsToShoot = shooting;
        }

        public void ResetAfterVehicleExit()
        {
            StopClubDance();
            m_WantsToShoot = false;
            m_LastPosition = transform.position;
            m_SmoothedSpeed = 0f;
            m_Initialized = true;
            if (m_Animator == null || m_Animator.runtimeAnimatorController == null) return;
            if (m_HasShootingParameter) m_Animator.SetBool(ShootingHash, false);
            m_Animator.SetFloat(SpeedHash, 0f);
            m_Animator.SetFloat(MotionSpeedHash, 1f);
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
            {
                StopClubDance();
                return;
            }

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

            UpdateClubDance(current, measuredSpeed);

            bool standingAndFiring = m_WantsToShoot && measuredSpeed <= StandingSpeedThreshold;
            if (m_HasShootingParameter)
                m_Animator.SetBool(ShootingHash,standingAndFiring);
            m_Animator.SetFloat(SpeedHash,m_SmoothedSpeed);
            // Speed selects the locomotion blend, while MotionSpeed clocks the entire state.
            m_Animator.SetFloat(MotionSpeedHash,1f);
            m_Animator.SetBool(GroundedHash,true);
            m_Animator.SetBool(FreeFallHash,false);
        }
    }
}