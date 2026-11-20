using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Live picture-in-picture third-person camera following this companion.
    /// Uses a separate RenderTexture and IMGUI overlay, without changing the player's FPS camera.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MainHubFemaleSoldierCompanion))]
    public sealed class CompanionCameraOverlay : MonoBehaviour
    {
        [Header("ALLY CAM — Compact Top Right")]
        public bool ShowCamera = true;
        [Range(0.15f, 0.45f)] public float ScreenWidthFraction = 0.18f;
        [Min(8f)] public float ScreenMargin = 20f;
        [Range(0.5f, 5f)] public float CameraDistance = 2.7f;
        [Range(0f, 3f)] public float CameraHeight = 1.45f;
        [Range(0f, 2f)] public float LookAtHeight = 1.0f;
        [Range(0f, 2f)] public float SideOffset = 0.35f;
        [Range(25f, 80f)] public float FieldOfView = 52f;
        [Range(1f, 30f)] public float FollowSmoothing = 14f;
        [Tooltip("Layers visible to the companion camera. Default excludes Unity's UI layer.")]
        public LayerMask VisibleLayers = ~(1 << 5);
        [Header("Render quality")]
        [Range(256, 1024)] public int TextureWidth = 512;
        [Range(144, 576)] public int TextureHeight = 288;
        [Min(10f)] public float ViewDistance = 45f;

        Camera m_Camera;
        CompanionBedSleep m_Home;
        RenderTexture m_Texture;
        GameObject m_CameraObject;
        GUIStyle m_LabelStyle;
        bool m_Initialized, m_ShowFeed;
        double m_NextCapture;
        const double CaptureInterval = 1.0 / 15.0;

        void OnEnable()
        {
            m_Home = GetComponent<CompanionBedSleep>();
            Initialize();
        }

        void Initialize()
        {
            if (m_Initialized) return;
            m_Texture = new RenderTexture(TextureWidth, TextureHeight, 16, RenderTextureFormat.ARGB32)
            {
                name = "Female Companion Ally Cam",
                useMipMap = false,
                autoGenerateMips = false
            };
            m_Texture.Create();
            m_CameraObject = new GameObject("Companion Ally Camera (runtime)");
            // Keep the camera independent of the companion's animator and sleeping root motion.
            m_CameraObject.transform.position = DesiredPosition();
            m_CameraObject.transform.rotation = DesiredRotation(m_CameraObject.transform.position);
            m_Camera = m_CameraObject.AddComponent<Camera>();
            m_Camera.targetTexture = m_Texture;
            m_Camera.fieldOfView = FieldOfView;
            m_Camera.cullingMask = VisibleLayers;
            m_Camera.depth = -100f;
            m_Camera.clearFlags = CameraClearFlags.Skybox;
            m_Camera.allowHDR = false;
            m_Camera.allowMSAA = false;
            m_Camera.farClipPlane = ViewDistance;
            m_Initialized = true;
        }

        Vector3 DesiredPosition()
        {
            return transform.position - transform.forward * CameraDistance +
                   Vector3.up * CameraHeight + transform.right * SideOffset;
        }

        Quaternion DesiredRotation(Vector3 position)
        {
            Vector3 target = transform.position + Vector3.up * LookAtHeight;
            Vector3 direction = target - position;
            return direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction, Vector3.up) : transform.rotation;
        }

        void LateUpdate()
        {
            if (!m_Initialized) Initialize();
            if (m_Camera == null) return;
            m_ShowFeed = ShowCamera && !PhotoMode.IsActive && !DialogueCloseUp.IsActive && !HomePoolGame.IsAnyActive && (m_Home == null ||
                (m_Home.isActiveAndEnabled && m_Home.HasCommandFocus && !m_Home.VehicleSeated));
            double now = Time.unscaledTimeAsDouble;
            m_Camera.enabled = m_ShowFeed && now >= m_NextCapture;
            if (!m_ShowFeed)
            {
                m_NextCapture = 0;
                return;
            }
            if (m_Camera.enabled) m_NextCapture = now + CaptureInterval;
            m_Camera.fieldOfView = FieldOfView;
            m_Camera.cullingMask = VisibleLayers;
            float t = 1f - Mathf.Exp(-FollowSmoothing * Time.deltaTime);
            m_CameraObject.transform.position = Vector3.Lerp(m_CameraObject.transform.position, DesiredPosition(), t);
            m_CameraObject.transform.rotation = Quaternion.Slerp(m_CameraObject.transform.rotation,
                DesiredRotation(m_CameraObject.transform.position), t);
        }

        void OnGUI()
        {
            if ((RoseyKissCutscene.IsActive || LakeRaceIntroduction.IsActive || CinemaMovieScreen.IsScreening)) return;
            if (Event.current.type != EventType.Repaint || PhotoMode.IsActive) return;
            if (m_Camera == null || !m_ShowFeed || m_Texture == null) return;
            // Cap existing serialized instances too: old scenes may still contain 0.28.
            float width = Mathf.Min(Screen.width * Mathf.Min(ScreenWidthFraction, 0.18f), Screen.width - 2f * ScreenMargin);
            float height = width * (float)TextureHeight / TextureWidth;
            float labelHeight = Mathf.Max(24f, Screen.height * 0.034f);
            float x = Screen.width - width - ScreenMargin;
            // Reserve space for the mission/status HUD at the very top of the screen.
            float y = ScreenMargin + Mathf.Max(45f, Screen.height * 0.09f);
            if (y < 0f) return;

            Color previous = GUI.color;
            GUI.color = new Color(0.025f, 0.055f, 0.07f, 0.92f);
            GUI.DrawTexture(new Rect(x - 3f, y - 3f, width + 6f, height + labelHeight + 6f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x, y, width, height), m_Texture, ScaleMode.StretchToFill, false);

            if (m_LabelStyle == null)
                m_LabelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleLeft,
                    fontStyle = FontStyle.Bold
                };
            m_LabelStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.022f), 13, 23);
            m_LabelStyle.normal.textColor = new Color(0.5f, 1f, 0.86f);
            GUI.Label(new Rect(x + 8f, y + height, width - 16f, labelHeight), "● ALLY CAM  |  LIVE", m_LabelStyle);
            GUI.color = previous;
        }

        void OnDisable() { Cleanup(); }
        void OnDestroy() { Cleanup(); }

        void Cleanup()
        {
            if (m_Camera != null) m_Camera.targetTexture = null;
            if (m_CameraObject != null) Destroy(m_CameraObject);
            if (m_Texture != null) { m_Texture.Release(); Destroy(m_Texture); }
            m_Camera = null;
            m_CameraObject = null;
            m_Texture = null;
            m_Initialized = m_ShowFeed = false;
            m_NextCapture = 0;
        }
    }
}
