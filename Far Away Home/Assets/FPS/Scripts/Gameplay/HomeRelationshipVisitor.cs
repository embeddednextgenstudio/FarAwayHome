using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class HomeRelationshipVisitor : MonoBehaviour
    {
        Health m_Health;
        CapsuleCollider m_Body;
        Animator m_Animator;
        Quaternion m_StandingRotation;
        float m_LastHit = -10f;
        float m_LeaveAt = -1f;
        float m_DiedAt = -1f;
        bool m_Surrendered;
        readonly Dictionary<Material, Material> m_VisitorMaterials = new();

        internal bool IsConfronted => m_Health != null;

        internal void Initialize(RuntimeAnimatorController controller)
        {
            m_StandingRotation = transform.rotation;
            m_Body = gameObject.AddComponent<CapsuleCollider>();
            m_Body.center = Vector3.up * .90f;
            m_Body.height = 1.78f;
            m_Body.radius = .31f;
            AdaptVisitorMaterials();
            m_Animator = GetComponentInChildren<Animator>();
            if (!m_Animator || !controller) return;
            m_Animator.runtimeAnimatorController = controller;
            m_Animator.applyRootMotion = false;
            if (m_Animator.HasState(0, Animator.StringToHash("Home Standing Pose")))
                m_Animator.Play("Home Standing Pose", 0, 0f);
        }

        void AdaptVisitorMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!lit) return;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (!source || !source.shader || !source.shader.name.StartsWith("Standard")) continue;
                    if (!m_VisitorMaterials.TryGetValue(source, out var converted))
                    {
                        converted = new Material(lit) { name = source.name + " (home visitor)" };
                        if (source.HasProperty("_Color")) converted.SetColor("_BaseColor", source.color);
                        if (source.HasProperty("_MainTex"))
                        {
                            converted.SetTexture("_BaseMap", source.mainTexture);
                            converted.SetTextureScale("_BaseMap", source.mainTextureScale);
                            converted.SetTextureOffset("_BaseMap", source.mainTextureOffset);
                        }
                        if (source.HasProperty("_BumpMap") && source.GetTexture("_BumpMap"))
                        {
                            converted.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
                            converted.EnableKeyword("_NORMALMAP");
                        }
                        if (source.HasProperty("_Mode") && source.GetFloat("_Mode") == 1f)
                        {
                            converted.SetFloat("_AlphaClip", 1f);
                            converted.SetFloat("_Cutoff", source.GetFloat("_Cutoff"));
                            converted.EnableKeyword("_ALPHATEST_ON");
                            converted.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                        }
                        if (source.shader.name.EndsWith("DoubleSided")) converted.SetFloat("_Cull", 0f);
                        m_VisitorMaterials.Add(source, converted);
                    }
                    materials[i] = converted;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        void OnDestroy()
        {
            foreach (var material in m_VisitorMaterials.Values)
                if (material) Destroy(material);
        }

        internal bool IsVisibleTo(Camera camera)
        {
            Vector3 point = transform.position + Vector3.up * 1.25f;
            Vector3 from = camera.transform.position;
            if ((point - from).sqrMagnitude > 42f) return false;
            Vector3 viewport = camera.WorldToViewportPoint(point);
            if (viewport.z <= 0f || Mathf.Abs(viewport.x - .5f) > .30f || Mathf.Abs(viewport.y - .5f) > .32f)
                return false;
            return !Physics.Linecast(from, point, out RaycastHit hit, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(transform);
        }

        internal void BeginConfrontation()
        {
            if (IsConfronted) return;
            m_Health = gameObject.AddComponent<Health>();
            m_Health.MaxHealth = m_Health.CurrentHealth = 100f;
            m_Health.OnDamaged += OnDamaged;
            m_Health.OnDie += OnDie;
            gameObject.AddComponent<Damageable>();
            m_LeaveAt = Time.time + 40f;
        }

        internal bool CanStrike(Vector3 playerPosition) => IsConfronted && m_DiedAt < 0f && !m_Surrendered &&
            (playerPosition - transform.position).sqrMagnitude <= 3.24f;

        internal void Strike(GameObject player)
        {
            if (!CanStrike(player.transform.position) || Time.time - m_LastHit < .52f) return;
            m_Health.TakeDamage(Mathf.Min(26f, m_Health.CurrentHealth - 1f), player);
            if (m_Health.CurrentHealth <= 1f)
            {
                m_Surrendered = true;
                m_LeaveAt = Mathf.Min(m_LeaveAt, Time.time + 8f);
            }
        }

        void OnDamaged(float amount, GameObject attacker) => m_LastHit = Time.time;

        void OnDie()
        {
            m_DiedAt = Time.time;
            m_LeaveAt = Time.time + 15f;
            if (m_Animator) m_Animator.enabled = false;
            if (m_Body) m_Body.enabled = false;
        }

        void Update()
        {
            if (m_LeaveAt >= 0f && Time.time >= m_LeaveAt)
            {
                Destroy(gameObject);
                return;
            }
            if (m_DiedAt >= 0f)
            {
                float fall = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - m_DiedAt) / .58f));
                transform.rotation = m_StandingRotation * Quaternion.Euler(-89f * fall, 0f, 0f);
            }
            else if (Time.time - m_LastHit < .38f)
            {
                float impact = Mathf.Sin(Mathf.PI * Mathf.Clamp01((Time.time - m_LastHit) / .38f));
                transform.rotation = m_StandingRotation * Quaternion.Euler(-9f * impact, 0f, 4f * impact);
            }
            else
            {
                transform.rotation = m_StandingRotation;
            }
        }
    }
}
