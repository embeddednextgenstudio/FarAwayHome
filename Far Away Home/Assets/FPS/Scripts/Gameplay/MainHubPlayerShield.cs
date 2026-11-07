using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Automatically grants short-duration damage protection after the player is hit.</summary>
    [RequireComponent(typeof(Health))]
    public class MainHubPlayerShield : MonoBehaviour
    {
        [Min(0.1f)] public float ShieldDuration = 5f;
        [Min(0.1f)] public float RechargeDuration = 30f;

        Health m_Health;
        bool m_IsActive;
        bool m_PreviousInvincible;
        float m_ActiveUntil;
        float m_ReadyAt;
        float m_LastKnownHealth;
        GUIStyle m_HudStyle;

        public bool IsShieldActive => m_IsActive;
        public float RechargeRemaining => Mathf.Max(0f, m_ReadyAt - Time.time);

        void Awake()
        {
            m_Health = GetComponent<Health>();
            m_LastKnownHealth = m_Health != null ? m_Health.CurrentHealth : 0f;
        }

        void Update()
        {
            if (m_Health == null)
                return;

            float currentHealth = m_Health.CurrentHealth;

            if (m_IsActive && (Time.time >= m_ActiveUntil || currentHealth <= 0f))
                DeactivateShield();

            // Health is reduced by the FPS damage system before this component observes the hit.
            // The shield therefore protects against follow-up damage, not the hit that triggered it.
            if (!m_IsActive && currentHealth > 0f &&
                currentHealth < m_LastKnownHealth && Time.time >= m_ReadyAt)
            {
                ActivateShield();
            }

            m_LastKnownHealth = currentHealth;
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
                ? "AUTO SHIELD ACTIVE  " + Mathf.Max(0f, m_ActiveUntil - Time.time).ToString("0.0") + "s"
                : RechargeRemaining > 0f
                    ? "SHIELD RECHARGING  " + RechargeRemaining.ToString("0") + "s"
                    : "AUTO SHIELD READY";

            GUI.Box(new Rect(Screen.width - 250f, 18f, 230f, 42f), label, m_HudStyle);
        }
    }
}