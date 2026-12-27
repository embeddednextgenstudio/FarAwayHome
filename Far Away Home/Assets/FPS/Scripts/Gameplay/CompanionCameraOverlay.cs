using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Rendering.Universal;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Live picture-in-picture front-facing action camera following this companion.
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
        bool m_Initialized, m_ShowFeed, m_FeedUnavailable;
        double m_NextCapture;
        FlightCommsBackdrop m_Backdrop;
        const double CaptureInterval = 1.0 / 6.0;
        static readonly List<CompanionCameraOverlay> active = new();
        static CompanionCameraOverlay selected;
        static double nextSelection;
        internal static Transform OrbitalCommsSubject;
        Transform m_CommsHead;

        public static void SetFlightComms(Transform subject, bool enabled)
        {
            if (!enabled)
            {
                if (OrbitalCommsSubject == subject) OrbitalCommsSubject = null;
                return;
            }
            if (!subject || !subject.GetComponent<MainHubFemaleSoldierCompanion>()) return;
            if (!subject.TryGetComponent<CompanionCameraOverlay>(out _))
                subject.gameObject.AddComponent<CompanionCameraOverlay>();
            OrbitalCommsSubject = subject;
        }
        bool IsOrbitalComms => OrbitalCommsSubject == transform;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFeeds() { active.Clear(); selected = null; nextSelection = 0; OrbitalCommsSubject = null; }

        static void SelectFeed()
        {
            if (OrbitalCommsSubject)
            {
                selected = OrbitalCommsSubject.GetComponent<CompanionCameraOverlay>();
                return;
            }
            if (Time.unscaledTimeAsDouble < nextSelection && selected && selected.isActiveAndEnabled && selected.ShowCamera) return;
            nextSelection = Time.unscaledTimeAsDouble + .5;
            selected = null;
            var view = Camera.main;
            float closest = float.PositiveInfinity;
            foreach (var candidate in active)
            {
                if (!candidate || !candidate.isActiveAndEnabled || !candidate.ShowCamera) continue;
                var home = candidate.m_Home;
                if (home && (!home.isActiveAndEnabled || home.VehicleSeated || home.IsSeparated)) continue;
                if (home && home == CompanionBedSleep.CommandOwner) { selected = candidate; break; }
                float distance = view ? (view.transform.position-candidate.transform.position).sqrMagnitude : 0;
                if (distance >= closest) continue;
                closest = distance; selected = candidate;
            }
        }

        void OnEnable()
        {
            m_Home = GetComponent<CompanionBedSleep>();
            if (!active.Contains(this)) active.Add(this);
            nextSelection = 0;
        }

        void Initialize()
        {
            if (m_Initialized) return;
            TextureWidth = InvasionGraphicsBudget.ShadowsReduced ? 192 :
                InvasionGraphicsBudget.Reduced ? 256 : Mathf.Clamp(TextureWidth, 256, 384);
            TextureHeight = TextureWidth * 9 / 16;
            m_Texture = new RenderTexture(TextureWidth, TextureHeight, 16, RenderTextureFormat.ARGB32)
            {
                name = "Female Companion Ally Cam",
                useMipMap = false,
                autoGenerateMips = false
            };
            if (!m_Texture.Create())
            {
                Destroy(m_Texture);
                m_Texture = null;
                m_FeedUnavailable = true;
                return;
            }
            m_CameraObject = new GameObject("Companion Ally Camera (runtime)");
            // Keep the camera independent of the companion's animator and sleeping root motion.
            m_CameraObject.transform.position = DesiredPosition();
            m_CameraObject.transform.rotation = DesiredRotation(m_CameraObject.transform.position);
            m_Camera = m_CameraObject.AddComponent<Camera>();
            m_Camera.enabled = false;
            var data = m_Camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false; data.renderShadows = false;
            data.requiresColorTexture = false; data.requiresDepthTexture = false;
            m_Camera.targetTexture = m_Texture;
            m_Camera.fieldOfView = SelfieFieldOfView;
            m_Camera.nearClipPlane = .04f;
            m_Camera.cullingMask = VisibleLayers;
            m_Camera.depth = -100f;
            m_Camera.clearFlags = CameraClearFlags.Skybox;
            m_Camera.allowHDR = false;
            m_Camera.allowMSAA = false;
            m_Camera.farClipPlane = ViewDistance;
            m_Initialized = true;
        }

        [Header("Front-facing action camera")]
        [Range(.45f, 1.5f)] public float SelfieDistance = .85f;
        [Range(0f, .35f)] public float SelfieSideOffset = .12f;
        [Range(50f, 95f)] public float SelfieFieldOfView = 75f;

        Vector3 DesiredPosition()
        {
            if (!m_CommsHead)
            {
                var animator = GetComponentInChildren<Animator>();
                if (animator && animator.isHuman) m_CommsHead = animator.GetBoneTransform(HumanBodyBones.Head);
            }
            if (IsOrbitalComms)
                return CommsTarget() + transform.forward * .86f + transform.right * .13f + Vector3.up * .03f;

            Vector3 target = CommsTarget();
            return target + transform.forward * SelfieDistance +
                   transform.right * SelfieSideOffset + Vector3.up * .04f;
        }

        Vector3 CommsTarget() => m_CommsHead ? m_CommsHead.position - Vector3.up * .035f : transform.position + Vector3.up * 1.52f;

        Quaternion DesiredRotation(Vector3 position)
        {
            Vector3 target = CommsTarget() - Vector3.up * (IsOrbitalComms ? 0f : .15f);
            Vector3 direction = target - position;
            return direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction, Vector3.up) : transform.rotation;
        }

        void LateUpdate()
        {
            SelectFeed();
            var wingman = MarsInvasion.FlightCommsWingman(transform);
            if (!wingman && m_Backdrop)
            {
                m_Backdrop.enabled = false;
                Destroy(m_Backdrop);
                m_Backdrop = null;
            }
            // During combat, keep the radio audio and leave the main view unobstructed.
            m_ShowFeed = !(IsOrbitalComms && MarsInvasion.CombatProfile != null) &&
                !(MarsInvasion.ShadowsOutsideMeridian && MarsInvasion.HasStoryCaption) &&
                (!MarsInvasion.CapturesInput || IsOrbitalComms) && !MarsInvasion.FreeFlightActive &&
                selected == this && (IsOrbitalComms || (ShowCamera && CompanionDialogue.Current)) && !PhotoMode.CapturesInput &&
                !FieldTerminal.CapturesInput && !HomeCompanionComputer.CapturesInput &&
                !DialogueCloseUp.IsActive && !HomePoolGame.IsAnyActive &&
                !RoseyKissCutscene.IsActive && !LakeRaceIntroduction.IsActive && !CinemaMovieScreen.IsScreening;
            if (!m_ShowFeed)
            {
                if (m_Camera) m_Camera.enabled = false;
                if (m_Backdrop) m_Backdrop.enabled = false;
                m_NextCapture = 0;
                return;
            }
            if (!m_Initialized && !m_FeedUnavailable) Initialize();
            if (!m_Camera) return;
            double now = Time.unscaledTimeAsDouble;
            m_Camera.enabled = m_ShowFeed && now >= m_NextCapture;
            if (!m_ShowFeed)
            {
                m_NextCapture = 0;
                return;
            }
            if (m_Camera.enabled)
            {
                if (InvasionGraphicsBudget.ShadowsReduced) m_NextCapture = now + .33;
                else if (InvasionGraphicsBudget.Reduced) m_NextCapture = now + .14;
                else if (wingman) m_NextCapture = m_NextCapture > 0
                    ? System.Math.Max(now, m_NextCapture + 1.0 / 24.0) : now + 1.0 / 24.0;
                else m_NextCapture = now + CaptureInterval;
            }
            m_Camera.fieldOfView = IsOrbitalComms ? 35f : SelfieFieldOfView;
            m_Camera.cullingMask = IsOrbitalComms ? (VisibleLayers | (1 << gameObject.layer)) : VisibleLayers;
            m_Camera.clearFlags = IsOrbitalComms ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
            m_Camera.backgroundColor = new Color(.025f, .067f, .10f);
            m_Camera.farClipPlane = IsOrbitalComms ? 1.8f : Mathf.Min(ViewDistance,25f);
            float t = IsOrbitalComms ? 1f : 1f - Mathf.Exp(-FollowSmoothing * Time.deltaTime);
            // Keep the camera on the front side even during rapid turns or teleports.
            Vector3 desired = DesiredPosition();
            Vector3 position = Vector3.Lerp(m_CameraObject.transform.position, desired, t);
            if (Vector3.Dot(position - CommsTarget(), transform.forward) < SelfieDistance * .65f ||
                (position - desired).sqrMagnitude > .25f) position = desired;
            m_CameraObject.transform.SetPositionAndRotation(position, DesiredRotation(position));
            if (wingman)
            {
                m_Backdrop = FlightCommsBackdrop.Attach(m_Camera, wingman, MarsInvasion.FlightCommsInOrbit, gameObject.layer,
                    m_Backdrop ? null : MarsInvasion.CommsStreakMaterial);
                m_Backdrop.enabled = true;
            }
        }

        void OnGUI()
        {
            if ((MarsInvasion.CapturesInput && !IsOrbitalComms) || CarrierSuiteShower.CapturesInput) return;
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
            GUI.Label(new Rect(x + 8f, y + height, width - 16f, labelHeight), IsOrbitalComms ? "● MAXIME  |  WING COMMS" : "● ALLY CAM  |  LIVE", m_LabelStyle);
            GUI.color = previous;
        }

        void OnDisable() { active.Remove(this); if (selected == this) selected = null; nextSelection = 0; Cleanup(); }
        void OnDestroy() { Cleanup(); }

        void Cleanup()
        {
            m_Backdrop = null;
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
