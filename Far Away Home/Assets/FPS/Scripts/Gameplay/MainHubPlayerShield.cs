using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    /// <summary>Short-duration player damage protection activated with P and recharged after a cooldown.</summary>
    [RequireComponent(typeof(Health), typeof(PlayerInputHandler))]
    public class MainHubPlayerShield : MonoBehaviour
    {
        [Min(0.1f)] public float ShieldDuration = 5f;
        [Min(0.1f)] public float RechargeDuration = 30f;

        Health m_Health;
        PlayerInputHandler m_Input;
        bool m_IsActive;
        bool m_PreviousInvincible;
        float m_ActiveUntil;
        float m_ReadyAt;
        GUIStyle m_HudStyle;

        public bool IsShieldActive => m_IsActive;
        public float RechargeRemaining => Mathf.Max(0f, m_ReadyAt - Time.time);

        void Awake()
        {
            m_Health = GetComponent<Health>();
            m_Input = GetComponent<PlayerInputHandler>();
        }

        void Update()
        {
            if (m_IsActive && (Time.time >= m_ActiveUntil || m_Health.CurrentHealth <= 0f))
                DeactivateShield();

            if (m_IsActive || Time.time < m_ReadyAt || m_Input == null || !m_Input.CanProcessInput())
                return;

            if (Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame)
                ActivateShield();
        }

        void ActivateShield()
        {
            if (m_Health == null || m_Health.CurrentHealth <= 0f)
                return;

            m_PreviousInvincible = m_Health.Invincible;
            m_Health.Invincible = true;
            m_IsActive = true;
            m_ActiveUntil = Time.time + ShieldDuration;
            m_ReadyAt = m_ActiveUntil + RechargeDuration;
        }

        void DeactivateShield()
        {
            if (!m_IsActive)
                return;

            m_IsActive = false;
            if (m_Health != null)
                m_Health.Invincible = m_PreviousInvincible;
        }

        void OnDisable()
        {
            DeactivateShield();
        }

        void OnGUI()
        {
            if (m_Health == null || m_Health.CurrentHealth <= 0f)
                return;

            if (m_HudStyle == null)
            {
                m_HudStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 16,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = Color.white }
                };
            }

            string label = m_IsActive
                ? "SHIELD ACTIVE  " + Mathf.Max(0f, m_ActiveUntil - Time.time).ToString("0.0") + "s"
                : RechargeRemaining > 0f
                    ? "SHIELD RECHARGING  " + RechargeRemaining.ToString("0") + "s"
                    : "SHIELD READY  [P]";

            GUI.Box(new Rect(Screen.width - 250f, 18f, 230f, 42f), label, m_HudStyle);
        }
    }
}