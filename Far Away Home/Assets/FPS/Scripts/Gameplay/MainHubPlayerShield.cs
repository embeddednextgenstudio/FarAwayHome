using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Automatically grants short-duration damage protection with visible energy-shield feedback.</summary>
    [RequireComponent(typeof(Health))]
    public class MainHubPlayerShield : MonoBehaviour
    {
        [Min(0.1f)] public float ShieldDuration = 5f;
        [Min(0.1f)] public float RechargeDuration = 30f;
        [Header("Visuals")]
        [Range(0.05f, 0.5f)] public float ShieldOpacity = 0.16f;
        public Color ShieldColor = new Color(0.12f, 0.8f, 1f, 1f);

        Health m_Health;
        bool m_IsActive;
        bool m_PreviousInvincible;
        float m_ActiveUntil;
        float m_ReadyAt;
        float m_LastKnownHealth;
        float m_ActivatedAt;
        GUIStyle m_HudStyle;
        GameObject m_ShieldShell;
        Renderer m_ShieldRenderer;
        Material m_ShieldMaterial;
        Color m_OriginalCameraBackground;
        Camera m_PlayerCamera;
        bool m_HasCameraBackground;

        public bool IsShieldActive => m_IsActive;
        public float RechargeRemaining => Mathf.Max(0f, m_ReadyAt - Time.time);

        void Awake()
        {
            m_Health = GetComponent<Health>();
            m_LastKnownHealth = m_Health != null ? m_Health.CurrentHealth : 0f;
            CreateShieldVisual();
        }

        void Update()
        {
            if (m_Health == null)
                return;

            float currentHealth = m_Health.CurrentHealth;

            if (m_IsActive && (Time.time >= m_ActiveUntil || currentHealth <= 0f))
                DeactivateShield();

            // The triggering hit has already been applied; the shield protects against follow-up damage.
            if (!m_IsActive && currentHealth > 0f &&
                currentHealth < m_LastKnownHealth && Time.time >= m_ReadyAt)
            {
                ActivateShield();
            }

            m_LastKnownHealth = currentHealth;
            UpdateShieldVisual();
        }

        void CreateShieldVisual()
        {
            Collider bodyCollider = GetComponent<Collider>();
            CharacterController character = GetComponent<CharacterController>();
            Bounds bounds;

            if (bodyCollider != null)
                bounds = bodyCollider.bounds;
            else if (character != null)
                bounds = character.bounds;
            else
                bounds = new Bounds(transform.position + Vector3.up, new Vector3(1f, 2f, 1f));

            m_ShieldShell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            m_ShieldShell.name = "AutomaticEnergyShieldVisual";
            m_ShieldShell.transform.SetParent(transform, false);
            m_ShieldShell.transform.localPosition = transform.InverseTransformPoint(bounds.center);
            float diameter = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) * 2.35f;
            m_ShieldShell.transform.localScale = Vector3.one * diameter;

            Collider shellCollider = m_ShieldShell.GetComponent<Collider>();
            if (shellCollider != null)
                Destroy(shellCollider);

            m_ShieldRenderer = m_ShieldShell.GetComponent<Renderer>();
            m_ShieldRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_ShieldRenderer.receiveShadows = false;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            if (shader != null)
            {
                m_ShieldMaterial = new Material(shader);
                ConfigureTransparentMaterial(m_ShieldMaterial);
                m_ShieldRenderer.material = m_ShieldMaterial;
            }

            m_ShieldShell.SetActive(false);

            m_PlayerCamera = GetComponentInChildren<Camera>();
            if (m_PlayerCamera != null)
            {
                m_OriginalCameraBackground = m_PlayerCamera.backgroundColor;
                m_HasCameraBackground = true;
            }
        }

        static void ConfigureTransparentMaterial(Material material)
        {
            material.renderQueue = 3000;
            if (material.HasProperty("_Surface"))
                material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend"))
                material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_SrcBlend"))
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend"))
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite"))
                material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.EnableKeyword("_EMISSION");
        }

        void ActivateShield()
        {
            if (m_Health == null || m_Health.CurrentHealth <= 0f)
                return;

            m_PreviousInvincible = m_Health.Invincible;
            m_Health.Invincible = true;
            m_IsActive = true;
            m_ActivatedAt = Time.time;
            m_ActiveUntil = Time.time + ShieldDuration;
            m_ReadyAt = m_ActiveUntil + RechargeDuration;

            if (m_ShieldShell != null)
                m_ShieldShell.SetActive(true);
        }

        void DeactivateShield()
        {
            if (!m_IsActive)
                return;

            m_IsActive = false;
            if (m_Health != null)
                m_Health.Invincible = m_PreviousInvincible;
            if (m_ShieldShell != null)
                m_ShieldShell.SetActive(false);
        }

        void UpdateShieldVisual()
        {
            if (!m_IsActive || m_ShieldMaterial == null)
                return;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);
            float remaining = Mathf.Clamp01((m_ActiveUntil - Time.time) / Mathf.Max(0.1f, ShieldDuration));
            float alpha = ShieldOpacity * (0.72f + pulse * 0.28f) * (0.65f + remaining * 0.35f);
            Color tint = new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, alpha);

            if (m_ShieldMaterial.HasProperty("_BaseColor"))
                m_ShieldMaterial.SetColor("_BaseColor", tint);
            if (m_ShieldMaterial.HasProperty("_Color"))
                m_ShieldMaterial.SetColor("_Color", tint);
            if (m_ShieldMaterial.HasProperty("_EmissionColor"))
                m_ShieldMaterial.SetColor("_EmissionColor", ShieldColor * (1.1f + pulse * 0.8f));
        }

        void OnDisable()
        {
            DeactivateShield();
        }

        void OnDestroy()
        {
            if (m_ShieldMaterial != null)
                Destroy(m_ShieldMaterial);
        }

        void OnGUI()
        {
            if (m_Health == null || m_Health.CurrentHealth <= 0f)
                return;

            if (m_IsActive)
                DrawFirstPersonShieldOverlay();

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
                ? "ENERGY SHIELD ACTIVE  " + Mathf.Max(0f, m_ActiveUntil - Time.time).ToString("0.0") + "s"
                : RechargeRemaining > 0f
                    ? "SHIELD RECHARGING  " + RechargeRemaining.ToString("0") + "s"
                    : "ENERGY SHIELD READY";

            GUI.Box(new Rect(Screen.width - 270f, 18f, 250f, 42f), label, m_HudStyle);
        }

        void DrawFirstPersonShieldOverlay()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
            float thickness = 5f + pulse * 5f;
            Color previous = GUI.color;
            GUI.color = new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, 0.38f + pulse * 0.22f);

            // A screen-edge energy shimmer remains visible from the first-person camera.
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, Screen.height - thickness, Screen.width, thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, 0f, thickness, Screen.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(Screen.width - thickness, 0f, thickness, Screen.height), Texture2D.whiteTexture);

            float flash = Mathf.Clamp01(1f - (Time.time - m_ActivatedAt) / 0.22f);
            if (flash > 0f)
            {
                GUI.color = new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, flash * 0.14f);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            }

            GUI.color = previous;
        }
    }
}
