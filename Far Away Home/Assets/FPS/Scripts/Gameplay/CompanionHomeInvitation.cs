using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class CompanionHomeInvitation : MonoBehaviour
    {
        public CompanionBedSleep Companion;
        public RuntimeAnimatorController CompanionController;
        [Min(1f)] public float InvitationDistance = 6f;

        PlayerInputHandler m_Input;
        Camera m_View;
        Transform m_Head;
        Animator m_Animator;
        InputAction m_Invite;
        bool m_InvitationVisible;
        bool m_Accepted;
        float m_ConfirmationUntil;

        void Awake()
        {
            m_Animator = GetComponent<Animator>();
            if (m_Animator.avatar != null && m_Animator.isHuman)
                m_Head = m_Animator.GetBoneTransform(HumanBodyBones.Head);

            m_Invite = new InputAction("Invite companion home", InputActionType.Button, "<Keyboard>/e");
            m_Invite.AddBinding("<Gamepad>/buttonWest");
        }

        void OnEnable() => m_Invite?.Enable();
        void OnDisable() => m_Invite?.Disable();
        void OnDestroy() => m_Invite?.Dispose();

        void Update()
        {
            if (m_Accepted) return;
            if (m_Input == null)
            {
                m_Input = FindAnyObjectByType<PlayerInputHandler>();
                if (m_Input != null && m_Input.TryGetComponent(out PlayerCharacterController player))
                    m_View = player.PlayerCamera;
            }

            m_InvitationVisible = CanInvite();
            if (m_InvitationVisible && m_Invite.WasPressedThisFrame()) AcceptInvitation();
        }

        bool CanInvite()
        {
            if (Companion == null || Companion.IsSeparated || CompanionController == null || m_View == null ||
                !m_View.isActiveAndEnabled || m_View != Camera.main ||
                m_Input == null || !m_Input.CanProcessInput() ||
                DialogueCloseUp.IsActive || CompanionBedSleep.IsRomanceActive)
                return false;

            Vector3 point = m_Head ? m_Head.position : transform.position + Vector3.up * 1.5f;
            Vector3 origin = m_View.transform.position;
            if ((point - origin).sqrMagnitude > InvitationDistance * InvitationDistance) return false;

            Vector3 viewport = m_View.WorldToViewportPoint(point);
            if (viewport.z <= 0f || Mathf.Abs(viewport.x - .5f) > .19f || Mathf.Abs(viewport.y - .5f) > .23f)
                return false;

            return !Physics.Linecast(origin, point, out RaycastHit hit,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(transform);
        }

        void AcceptInvitation()
        {
            if (m_Accepted || !CanInvite()) return;
            var follower = GetComponent<MainHubFemaleSoldierCompanion>();
            var driver = GetComponent<MainHubCompanionAnimatorDriver>();
            var agent = GetComponent<NavMeshAgent>();
            if (follower == null || driver == null || agent == null) return;

            m_Animator.runtimeAnimatorController = CompanionController;
            m_Animator.applyRootMotion = false;
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 1f, NavMesh.AllAreas))
            {
                transform.position = hit.position;
                agent.enabled = true;
            }

            follower.enabled = true;
            driver.enabled = true;
            Companion.enabled = true;
            Companion.SelectForCommands();
            m_InvitationVisible = false;
            m_Accepted = true;
            m_ConfirmationUntil = Time.unscaledTime + 4f;
            m_Invite.Disable();
        }

        void OnGUI()
        {
            if (FarAwayHome.Gameplay.PhotoMode.IsActive) return;
            if (!m_InvitationVisible && Time.unscaledTime >= m_ConfirmationUntil) return;
            string name = Companion.CompanionName;
            string message = m_Accepted
                ? name + ": I'd like that. I'll meet you at your place."
                : "E / X  ·  Invite " + name + " home";
            float width = Mathf.Min(440f, Screen.width);
            GUI.Box(new Rect((Screen.width - width) * .5f, Screen.height * .66f, width, 30f), message);
        }
    }
}
