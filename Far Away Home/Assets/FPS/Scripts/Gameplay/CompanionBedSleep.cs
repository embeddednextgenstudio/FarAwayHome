using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Puts the Main Hub companion to sleep when her collider enters a trigger tagged "bed".
    /// Assign the Sleeping Idle clip and optionally a SleepPoint on the mattress in the Inspector.
    /// </summary>
    [RequireComponent(typeof(MainHubFemaleSoldierCompanion))]
    public sealed class CompanionBedSleep : MonoBehaviour
    {
        [Header("Bed")]
        [Tooltip("Optional: child transform on the bed defining the companion's sleeping root position and rotation.")]
        public Transform SleepPoint;
        public Vector3 LocalSleepOffset = Vector3.zero;
        public Vector3 LocalSleepEulerAngles = Vector3.zero;

        [Header("Animation")]
        [Tooltip("Assign Assets/civilian_girl/Sleeping Idle animation clip.")]
        public AnimationClip SleepingIdleClip;
        [Tooltip("Animator state name containing SleepingIdleClip in the companion's controller.")]
        public string SleepingStateName = "Sleeping Idle";
        [Min(0f)] public float CrossFadeSeconds = 0.15f;

        [Header("Wake")]
        public KeyCode WakeKey = KeyCode.None;

        Animator m_Animator;
        NavMeshAgent m_Agent;
        MainHubFemaleSoldierCompanion m_Companion;
        MainHubCompanionAnimatorDriver m_Driver;
        bool m_Sleeping;
        bool m_CompanionWasEnabled;
        bool m_DriverWasEnabled;
        bool m_AgentWasEnabled;
        bool m_ApplyRootMotionWasEnabled;

        void Awake()
        {
            m_Animator = GetComponent<Animator>();
            m_Agent = GetComponent<NavMeshAgent>();
            m_Companion = GetComponent<MainHubFemaleSoldierCompanion>();
            m_Driver = GetComponent<MainHubCompanionAnimatorDriver>();
        }

        void OnTriggerEnter(Collider other)
        {
            if (!m_Sleeping && other.isTrigger && other.CompareTag("bed"))
                BeginSleep(other.transform);
        }

        void OnTriggerStay(Collider other)
        {
            if (!m_Sleeping && other.isTrigger && other.CompareTag("bed"))
                BeginSleep(other.transform);
        }

        void Update()
        {
            if (m_Sleeping && WakeKey != KeyCode.None && Input.GetKeyDown(WakeKey))
                WakeUp();
        }

        public void BeginSleep(Transform bed)
        {
            if (m_Sleeping || bed == null) return;
            if (m_Animator == null || m_Animator.runtimeAnimatorController == null)
            {
                Debug.LogWarning("Companion sleeping requires an Animator Controller.", this);
                return;
            }
            if (SleepingIdleClip == null)
            {
                Debug.LogWarning("Assign the Sleeping Idle animation clip on CompanionBedSleep.", this);
                return;
            }
            if (string.IsNullOrEmpty(SleepingStateName) ||
                !m_Animator.HasState(0, Animator.StringToHash(SleepingStateName)))
            {
                Debug.LogWarning("Add an Animator state named '" + SleepingStateName +
                    "' containing the Sleeping Idle clip on layer 0.", this);
                return;
            }

            m_Sleeping = true;
            m_CompanionWasEnabled = m_Companion != null && m_Companion.enabled;
            m_DriverWasEnabled = m_Driver != null && m_Driver.enabled;
            m_AgentWasEnabled = m_Agent != null && m_Agent.enabled;
            m_ApplyRootMotionWasEnabled = m_Animator.applyRootMotion;

            if (m_Companion != null) m_Companion.enabled = false;
            if (m_Driver != null) m_Driver.enabled = false;
            if (m_Agent != null && m_Agent.enabled)
            {
                if (m_Agent.isOnNavMesh)
                {
                    m_Agent.isStopped = true;
                    m_Agent.ResetPath();
                }
                m_Agent.enabled = false;
            }

            Transform point = SleepPoint != null ? SleepPoint : bed;
            transform.SetPositionAndRotation(
                point.TransformPoint(LocalSleepOffset),
                point.rotation * Quaternion.Euler(LocalSleepEulerAngles));
            m_Animator.applyRootMotion = false;
            m_Animator.CrossFadeInFixedTime(SleepingStateName, CrossFadeSeconds, 0);
        }

        public void WakeUp()
        {
            if (!m_Sleeping) return;
            m_Sleeping = false;
            m_Animator.applyRootMotion = m_ApplyRootMotionWasEnabled;
            // Restore navigation only at a valid nearby NavMesh location.
            if (m_Agent != null && m_AgentWasEnabled &&
                NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                m_Agent.enabled = true;
                m_Agent.Warp(hit.position);
                m_Agent.isStopped = false;
            }
            if (m_Driver != null) m_Driver.enabled = m_DriverWasEnabled;
            if (m_Companion != null) m_Companion.enabled = m_CompanionWasEnabled;
            // Return to the controller default state; not every controller has an "Idle" state.
            m_Animator.Play(0, 0, 0f);
        }

        void OnDisable()
        {
            if (m_Sleeping) WakeUp();
        }
    }
}
