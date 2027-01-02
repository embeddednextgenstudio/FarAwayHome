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
        public bool ExtendedProtection;
        float m_ActivatedAt;
        float hitAt = -10f;
        Vector3 hitDirection;
        AudioClip hitClip;
        AudioSource hitSound;
        GUIStyle m_HudStyle;
        GameObject m_ShieldShell;
        Renderer m_ShieldRenderer;
        Material m_ShieldMaterial;

        public bool ShowStatusHUD=true;
        public bool IsShieldActive => m_IsActive;
        public float RechargeRemaining => Mathf.Max(0f, m_ReadyAt - Time.time);

        void Awake()
        {
            m_Health = GetComponent<Health>();
            if (FreeRoamEconomy.Instance && GetComponent<Unity.FPS.Gameplay.PlayerCharacterController>())
                ExtendedProtection=FreeRoamEconomy.Instance.Data.extendedShield;
            CreateShieldVisual();
        }

        void OnEnable()
        {
            if (m_Health) m_Health.OnDamaged += OnDamage;
        }

        void OnDamage(float amount, GameObject source)
        {
            if (amount>0f && !IsAlly && GetComponent<Unity.FPS.Gameplay.PlayerCharacterController>())
            {
                hitAt = Time.unscaledTime;
                hitDirection = source ? source.transform.position-transform.position : Vector3.zero;
                if (!hitClip)
                {
                    hitSound=gameObject.AddComponent<AudioSource>();
                    hitSound.playOnAwake=false;
                    hitSound.spatialBlend=0f;
                    var samples=new float[4800];
                    for (int i=0;i<samples.Length;i++)
                    {
                        float t=i/48000f;
                        samples[i]=Mathf.Sin(6.283f*(210f*t-720f*t*t))*Mathf.Exp(-35f*t);
                    }
                    hitClip=AudioClip.Create("Suit impact",samples.Length,1,48000,false);
                    hitClip.SetData(samples,0);
                }
                hitSound.PlayOneShot(hitClip,.55f);
            }
            if (amount > 0f && source && !m_IsActive && Time.time >= m_ReadyAt &&
                source.transform.root != transform.root && m_Health.CurrentHealth > 0f)
                ActivateShield();
        }

        void Update()
        {
            if (m_Health == null)
                return;

            float currentHealth = m_Health.CurrentHealth;

            if (m_IsActive && (Time.time >= m_ActiveUntil || currentHealth <= 0f))
                DeactivateShield();

            UpdateShieldVisual();
        }

        Material m_EdgeMaterial;
        Mesh m_PanelMesh;
        LineRenderer m_Edge, m_Scan;
        public bool IsAlly;

        void CreateShieldVisual()
        {
            m_ShieldShell = new GameObject("Holographic energy barrier");
            m_ShieldShell.transform.SetParent(transform, false);
            m_ShieldShell.transform.localPosition = new Vector3(0f, 1f, .85f);
            // Curved, angular silhouette, with a narrow waist and broad shoulders.
            Vector3[] rim = {
                new(-.32f,1.02f,0), new(.32f,1.02f,0),
                new(.76f,.68f,-.14f), new(.72f,.22f,-.12f),
                new(.46f,-.83f,-.06f), new(.30f,-1.02f,0),
                new(-.30f,-1.02f,0), new(-.46f,-.83f,-.06f),
                new(-.72f,.22f,-.12f), new(-.76f,.68f,-.14f)
            };
            var vertices = new Vector3[rim.Length + 1];
            vertices[0] = new Vector3(0,0,.12f);
            System.Array.Copy(rim,0,vertices,1,rim.Length);
            var triangles = new int[rim.Length * 6];
            for (int i=0;i<rim.Length;i++)
            {
                int j=i*6, next=(i+1)%rim.Length+1;
                triangles[j]=0; triangles[j+1]=i+1; triangles[j+2]=next;
                triangles[j+3]=0; triangles[j+4]=next; triangles[j+5]=i+1;
            }
            m_PanelMesh = new Mesh { name = "Energy barrier panel", vertices = vertices, triangles = triangles };
            m_PanelMesh.RecalculateNormals();
            m_PanelMesh.RecalculateBounds();
            m_ShieldShell.AddComponent<MeshFilter>().sharedMesh = m_PanelMesh;
            m_ShieldRenderer = m_ShieldShell.AddComponent<MeshRenderer>();
            m_ShieldRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_ShieldRenderer.receiveShadows = false;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (shader)
            {
                m_ShieldMaterial = new Material(shader);
                ConfigureTransparentMaterial(m_ShieldMaterial);
                m_ShieldRenderer.sharedMaterial = m_ShieldMaterial;
                m_EdgeMaterial = new Material(shader);
                ConfigureTransparentMaterial(m_EdgeMaterial);
                m_EdgeMaterial.renderQueue = 3001;
                m_Edge = MakeLine("Shield perimeter", rim, true, .025f);
                m_Scan = MakeLine("Energy scan", new Vector3[3], false, .018f);
            }
            else m_ShieldRenderer.enabled = false;
            m_ShieldShell.SetActive(false);
        }

        LineRenderer MakeLine(string label, Vector3[] points, bool loop, float width)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(m_ShieldShell.transform,false);
            var line = obj.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = loop;
            line.positionCount = points.Length;
            line.SetPositions(points);
            line.widthMultiplier = width;
            line.numCornerVertices = 2;
            line.sharedMaterial = m_EdgeMaterial;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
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
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
        }

        internal bool DeployForTeam(MainHubPlayerShield partner)
        {
            if (!isActiveAndEnabled || m_IsActive || Time.time < m_ReadyAt || !m_Health || m_Health.CurrentHealth <= 0f)
                return false;
            ActivateShield();
            if (partner && partner != this && partner.isActiveAndEnabled && !partner.m_IsActive &&
                (partner.transform.position-transform.position).sqrMagnitude < 20.25f)
                partner.ActivateShield();
            return true;
        }

        void ActivateShield()
        {
            if (m_Health == null || m_Health.CurrentHealth <= 0f)
                return;

            m_PreviousInvincible = m_Health.Invincible;
            m_Health.Invincible = true;
            m_IsActive = true;
            m_ActivatedAt = Time.time;
            m_ActiveUntil = Time.time + (ExtendedProtection ? 10f : ShieldDuration);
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

            bool cinematic = MoonMission.InFlight || MoonMission.CinematicActive || MoonMission.PilotingMech ||
                (!IsAlly && Time.time-m_ActivatedAt>.55f);
            if (m_ShieldShell.activeSelf == cinematic) m_ShieldShell.SetActive(!cinematic);
            if (cinematic) return;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
            float remaining = Mathf.Clamp01((m_ActiveUntil - Time.time) / Mathf.Max(0.1f, ShieldDuration));
            float alpha = ShieldOpacity * (0.72f + pulse * 0.28f) * (0.65f + remaining * 0.35f);
            var camera = FarAwayHome.Gameplay.InvasionTacticalCamera.WorldView;
            bool chase = camera && transform == camera.transform.parent;
            m_ShieldRenderer.enabled = !chase;
            m_Scan.enabled = !chase;
            m_Edge.enabled = !chase || !InvasionTacticalCamera.TuckedInCover;
            Color tint = new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, alpha * .32f);

            if (m_EdgeMaterial)
            {
                Color edge = new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, chase ? .42f : .65f + pulse * .15f);
                if (m_EdgeMaterial.HasProperty("_BaseColor")) m_EdgeMaterial.SetColor("_BaseColor", edge);
                if (m_EdgeMaterial.HasProperty("_Color")) m_EdgeMaterial.SetColor("_Color", edge);
                float y = Mathf.Lerp(-.75f,.85f,Mathf.Repeat((Time.time-m_ActivatedAt)*.8f,1f));
                float w = Mathf.Lerp(.34f,.65f,Mathf.Clamp01((y+1f)/1.6f));
                m_Scan.SetPosition(0,new Vector3(-w,y,-.08f));
                m_Scan.SetPosition(1,new Vector3(0,y,.13f));
                m_Scan.SetPosition(2,new Vector3(w,y,-.08f));
            }
            if (m_ShieldMaterial.HasProperty("_BaseColor"))
                m_ShieldMaterial.SetColor("_BaseColor", tint);
            if (m_ShieldMaterial.HasProperty("_Color"))
                m_ShieldMaterial.SetColor("_Color", tint);
            if (m_ShieldMaterial.HasProperty("_EmissionColor"))
                m_ShieldMaterial.SetColor("_EmissionColor", ShieldColor * (.16f + pulse * .12f));
        }

        void OnDisable()
        {
            if (m_Health) m_Health.OnDamaged -= OnDamage;
            DeactivateShield();
        }

        void OnDestroy()
        {
            if (hitClip) Destroy(hitClip);
            if (hitSound) Destroy(hitSound);
            if (m_ShieldMaterial != null) Destroy(m_ShieldMaterial);
            if (m_EdgeMaterial) Destroy(m_EdgeMaterial);
            if (m_PanelMesh) Destroy(m_PanelMesh);
            if (m_ShieldShell) Destroy(m_ShieldShell);
        }

        void OnGUI()
        {
            if (IsAlly || FarAwayHome.Gameplay.PhotoMode.IsActive) return;
            if (m_Health == null || m_Health.CurrentHealth <= 0f)
                return;

            float age=Time.unscaledTime-hitAt;
            if (age<.8f && Event.current.type==EventType.Repaint)
            {
                var camera=Camera.main;
                Vector3 local=camera ? camera.transform.InverseTransformDirection(hitDirection) : hitDirection;
                var direction=new Vector2(local.x,-local.z).normalized;
                var center=new Vector2(Screen.width*.5f,Screen.height*.5f);
                var position=center+direction*Screen.height*.145f;
                var oldColor=GUI.color;
                var matrix=GUI.matrix;
                GUI.color=new Color(1f,.26f,.13f,1f-age/.8f);
                GUIUtility.RotateAroundPivot(Mathf.Atan2(direction.x,-direction.y)*Mathf.Rad2Deg,position);
                GUI.DrawTexture(new Rect(position.x-22f,position.y-2f,44f,4f),Texture2D.whiteTexture);
                GUI.matrix=matrix;
                GUI.color=oldColor;
            }
            if (m_IsActive && Time.time-m_ActivatedAt<.55f)
                DrawFirstPersonShieldOverlay();
            if(!ShowStatusHUD || !m_IsActive)return;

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
            float thickness = 1f + pulse;
            Color previous = GUI.color;
            GUI.color = new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b,
                .25f * Mathf.Clamp01(1f-(Time.time-m_ActivatedAt)/.55f));

            // A screen-edge energy shimmer remains visible from the first-person camera.
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, Screen.height - thickness, Screen.width, thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, 0f, thickness, Screen.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(Screen.width - thickness, 0f, thickness, Screen.height), Texture2D.whiteTexture);

            float flash = Mathf.Clamp01(1f - (Time.time - m_ActivatedAt) / 0.22f);
            if (flash > 0f)
            {
                GUI.color = new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, flash * 0.035f);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            }

            GUI.color = previous;
        }
    }
}
