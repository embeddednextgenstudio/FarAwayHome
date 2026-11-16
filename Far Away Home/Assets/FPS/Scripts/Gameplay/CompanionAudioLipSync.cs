using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Audio-reactive companion mouth motion. Supports a jaw bone (civilian_girl)
    /// or an optional mouth-open blendshape. Uses existing CompanionDialogue voice source.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class CompanionAudioLipSync : MonoBehaviour
    {
        [Header("Voice")]
        [Tooltip("The character's speech source.")]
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
        readonly float[] m_ClipSamples = new float[1024];
        float m_NextRigCheck;
        float m_VoiceStarted;
        AudioClip m_CurrentClip;
        float? m_GumMouth;

        internal void SetGumMouth(float? amount) => m_GumMouth = amount;

        public void NotifyVoiceStarted(AudioSource source, AudioClip clip)
        {
            VoiceSource = source;
            NotifyVoiceStarted(clip);
        }

        public void NotifyVoiceStarted(AudioClip clip)
        {
            if (clip == null) return;
            m_CurrentClip = clip;
            m_VoiceStarted = Time.unscaledTime;
        }

        public void StopVoice()
        {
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
            BindRig();
        }

        void BindRig()
        {
            if (!Jaw) Jaw = FindChild(transform, "jaw") ?? FindChild(transform, "Mandible");
            if (!Jaw)
            {
                var animator = GetComponentInChildren<Animator>();
                if (animator && animator.isHuman && animator.avatar && animator.avatar.isValid)
                    Jaw = animator.GetBoneTransform(HumanBodyBones.Jaw);
            }
            if (m_ShapeIndex < 0) FindBlendShape();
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
            m_LiveAudioLevel = 0f;
            bool voiceActive = VoiceSource && VoiceSource.isPlaying;
            if ((voiceActive || m_GumMouth.HasValue) && !Jaw &&
                (m_ShapeIndex < 0 || !MouthRenderer) && Time.unscaledTime >= m_NextRigCheck)
            {
                m_ShapeIndex = -1;
                BindRig();
                m_NextRigCheck = Time.unscaledTime + .25f;
            }
            if (voiceActive)
            {
                VoiceSource.GetOutputData(m_Samples, 0);
                float sum = 0f;
                for (int i = 0; i < m_Samples.Length; i++) sum += m_Samples[i] * m_Samples[i];
                float rms = Mathf.Sqrt(sum / m_Samples.Length);
                m_LiveAudioLevel = rms;
                target = rms <= MinimumAudibleLevel ? 0f :
                    Mathf.Clamp01((rms - MinimumAudibleLevel) * AudioSensitivity);
                if (rms < .001f && m_CurrentClip && m_CurrentClip.loadState == AudioDataLoadState.Loaded &&
                    m_CurrentClip.loadType == AudioClipLoadType.DecompressOnLoad)
                {
                    int sample = VoiceSource.clip == m_CurrentClip ? VoiceSource.timeSamples :
                        Mathf.FloorToInt((Time.unscaledTime - m_VoiceStarted) * m_CurrentClip.frequency * VoiceSource.pitch);
                    if (sample >= 0 && sample + m_ClipSamples.Length / m_CurrentClip.channels < m_CurrentClip.samples &&
                        m_CurrentClip.GetData(m_ClipSamples, sample))
                    {
                        float energy = 0f;
                        foreach (float value in m_ClipSamples) energy += value * value;
                        m_LiveAudioLevel = Mathf.Sqrt(energy / m_ClipSamples.Length);
                        target = Mathf.Clamp01((m_LiveAudioLevel - MinimumAudibleLevel) * AudioSensitivity);
                    }
                }
            }
            m_Amount = Mathf.MoveTowards(m_Amount, m_GumMouth ?? target, SmoothingSpeed * Time.unscaledDeltaTime);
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
