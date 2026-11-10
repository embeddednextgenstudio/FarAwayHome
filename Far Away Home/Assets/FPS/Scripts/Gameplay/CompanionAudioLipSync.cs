using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Audio-reactive companion mouth motion. Supports a jaw bone (civilian_girl)
    /// or an optional mouth-open blendshape. Uses existing CompanionDialogue voice source.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CompanionAudioLipSync : MonoBehaviour
    {
        [Header("Voice")]
        [Tooltip("The FEMALE companion's dialogue AudioSource, not the player voice source.")]
        public AudioSource VoiceSource;
        [Range(0.1f, 20f)] public float AudioSensitivity = 6f;
        [Range(0f, 1f)] public float MinimumAudibleLevel = 0.015f;
        [Min(0.1f)] public float SmoothingSpeed = 16f;

        [Header("Jaw bone fallback (civilian_girl has a jaw transform)")]
        public Transform Jaw;
        [Tooltip("Jaw local rotation axis. Flip sign if the jaw moves upward instead of opening.")]
        public Vector3 JawLocalAxis = Vector3.right;
        [Range(0f, 30f)] public float MaxJawDegrees = 12f;

        [Header("Optional blendshape (takes priority over jaw)")]
        public SkinnedMeshRenderer MouthRenderer;
        [Tooltip("Blendshape name, e.g. mouthOpen or JawOpen. Leave empty for automatic name detection.")]
        public string MouthBlendShapeName = "";
        [Range(0f, 100f)] public float MaxBlendShapeWeight = 75f;

        readonly float[] m_Samples = new float[256];
        int m_ShapeIndex = -1;
        float m_Amount;
        [Header("Debug (Play Mode)")]
        [SerializeField] float m_LiveAudioLevel;
        [SerializeField] float m_LiveMouthAmount;
        float m_VoiceUntil;
        float m_VoiceStarted;
        AudioClip m_CurrentClip;

        /// <summary>Called when female dialogue starts via PlayOneShot; isPlaying is not reliable for one-shots.</summary>
        public void NotifyVoiceStarted(AudioClip clip)
        {
            if (clip == null) return;
            m_CurrentClip = clip;
            m_VoiceStarted = Time.unscaledTime;
            m_VoiceUntil = m_VoiceStarted + clip.length;
        }

        public void StopVoice()
        {
            m_VoiceUntil = 0f;
            m_CurrentClip = null;
        }
        float m_OriginalShapeWeight;
        Quaternion m_LastAppliedJawOffset = Quaternion.identity;
        Quaternion m_LastJawResult;
        bool m_HasAppliedJaw;

        void Awake()
        {
            if (VoiceSource == null)
            {
                CompanionDialogue dialogue = GetComponent<CompanionDialogue>();
                if (dialogue != null) VoiceSource = dialogue.VoiceSource;
            }
            if (Jaw == null) Jaw = FindChild(transform, "jaw");
            FindBlendShape();
        }

        void FindBlendShape()
        {
            if (MouthRenderer != null)
            {
                m_ShapeIndex = ShapeIndex(MouthRenderer);
            }
            else
            {
                foreach (SkinnedMeshRenderer renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    int index = ShapeIndex(renderer);
                    if (index < 0) continue;
                    MouthRenderer = renderer;
                    m_ShapeIndex = index;
                    break;
                }
            }
            if (MouthRenderer != null && m_ShapeIndex >= 0)
                m_OriginalShapeWeight = MouthRenderer.GetBlendShapeWeight(m_ShapeIndex);
        }

        int ShapeIndex(SkinnedMeshRenderer renderer)
        {
            if (renderer.sharedMesh == null) return -1;
            Mesh mesh = renderer.sharedMesh;
            if (!string.IsNullOrEmpty(MouthBlendShapeName))
                return mesh.GetBlendShapeIndex(MouthBlendShapeName);
            string[] preferred = { "mouthOpen", "jawOpen", "Mouth_Open", "Jaw_Open", "viseme_aa", "A" };
            foreach (string name in preferred)
            {
                int index = mesh.GetBlendShapeIndex(name);
                if (index >= 0) return index;
            }
            return -1;
        }

        static Transform FindChild(Transform parent, string name)
        {
            if (string.Equals(parent.name, name, System.StringComparison.OrdinalIgnoreCase)) return parent;
            foreach (Transform child in parent)
            {
                Transform match = FindChild(child, name);
                if (match != null) return match;
            }
            return null;
        }

        void LateUpdate()
        {
            // PlayOneShot dialogue clips also contribute to AudioSource.GetOutputData.
            float target = 0f;
            bool voiceActive = m_CurrentClip != null && Time.unscaledTime < m_VoiceUntil;
            if (VoiceSource != null && (voiceActive || VoiceSource.isPlaying))
            {
                VoiceSource.GetOutputData(m_Samples, 0);
                float sum = 0f;
                for (int i = 0; i < m_Samples.Length; i++) sum += m_Samples[i] * m_Samples[i];
                float rms = Mathf.Sqrt(sum / m_Samples.Length);
                m_LiveAudioLevel = rms;
                target = rms <= MinimumAudibleLevel ? 0f :
                    Mathf.Clamp01((rms - MinimumAudibleLevel) * AudioSensitivity);
                // Some Unity versions do not expose PlayOneShot samples via GetOutputData.
                // Fall back to a modest syllable-like jaw movement while the notified clip plays.
                if (voiceActive && target < 0.025f)
                {
                    float elapsed = Time.unscaledTime - m_VoiceStarted;
                    float envelope = Mathf.Min(1f, elapsed * 12f, (m_VoiceUntil - Time.unscaledTime) * 12f);
                    target = Mathf.Max(0f, envelope) * (0.25f + 0.35f * Mathf.Abs(Mathf.Sin(elapsed * 17f)));
                }
            }
            if (VoiceSource == null || !VoiceSource.enabled || !VoiceSource.gameObject.activeInHierarchy)
                m_LiveAudioLevel = 0f;
            m_Amount = Mathf.MoveTowards(m_Amount, target, SmoothingSpeed * Time.unscaledDeltaTime);
            m_LiveMouthAmount = m_Amount;

            if (MouthRenderer != null && m_ShapeIndex >= 0)
            {
                MouthRenderer.SetBlendShapeWeight(m_ShapeIndex,
                    Mathf.Lerp(m_OriginalShapeWeight, MaxBlendShapeWeight, m_Amount));
            }
            else if (Jaw != null)
            {
                // If Animator did not rewrite the jaw this frame, undo our previous offset
                // before applying a fresh one to avoid cumulative rotation.
                Quaternion baseRotation = Jaw.localRotation;
                if (m_HasAppliedJaw && Quaternion.Angle(baseRotation, m_LastJawResult) < .05f)
                    baseRotation = baseRotation * Quaternion.Inverse(m_LastAppliedJawOffset);
                Vector3 axis = JawLocalAxis.sqrMagnitude > .001f ? JawLocalAxis.normalized : Vector3.right;
                m_LastAppliedJawOffset = Quaternion.AngleAxis(m_Amount * MaxJawDegrees, axis);
                m_LastJawResult = baseRotation * m_LastAppliedJawOffset;
                Jaw.localRotation = m_LastJawResult;
                m_HasAppliedJaw = true;
            }
        }

        void OnDisable()
        {
            if (MouthRenderer != null && m_ShapeIndex >= 0)
                MouthRenderer.SetBlendShapeWeight(m_ShapeIndex, m_OriginalShapeWeight);
            if (Jaw != null && m_HasAppliedJaw && Quaternion.Angle(Jaw.localRotation, m_LastJawResult) < .05f)
                Jaw.localRotation = Jaw.localRotation * Quaternion.Inverse(m_LastAppliedJawOffset);
            m_HasAppliedJaw = false;
            m_Amount = 0f;
            StopVoice();
        }
    }
}
