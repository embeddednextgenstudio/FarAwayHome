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

        public float MouthAmount => m_Amount;
        public float LiveAudioLevel => m_LiveAudioLevel;
        public bool HasMouthRig => Jaw || MouthRenderer && m_ShapeIndex >= 0;
        sealed class LipBone
        {
            public Transform Bone;
            public Vector3 Direction, LastOffset, LastResult;
            public bool Applied;
        }
        LipBone[] m_FacialLips;
        bool m_RoseyRig;
        bool m_UmaSpeech;
        bool m_Naomi;
        readonly float[] m_Samples = new float[256];
        int m_ShapeIndex = -1;
        float m_Amount, articulation;
        int roundIndex=-1, wideIndex=-1;
        float roundRest, wideRest;

        // A short-term spectral tilt estimate distinguishes sustained vowels
        // from noisy consonants. Compare adjacent samples on the same channel.
        static float Brightness(float[] samples,int stride,float energy)
        {
            float change=0;
            for(int i=stride;i<samples.Length;i++)
            {
                float d=samples[i]-samples[i-stride];
                change+=d*d;
            }
            return Mathf.InverseLerp(.003f,.13f,change/Mathf.Max(.000001f,energy));
        }

        void ShapeVowel(float amount)
        {
            if(!MouthRenderer) return;
            if(roundIndex>=0) MouthRenderer.SetBlendShapeWeight(roundIndex,roundRest+amount*(1-articulation)*24);
            if(wideIndex>=0) MouthRenderer.SetBlendShapeWeight(wideIndex,wideRest+amount*articulation*32);
        }
        [Header("Debug (Play Mode)")]
        [SerializeField] float m_LiveAudioLevel;
        [SerializeField] float m_LiveMouthAmount;
        readonly float[] m_ClipSamples = new float[1024];
        float m_NextRigCheck;
        float m_VoiceStarted;
        AudioClip m_CurrentClip;
        AudioSource m_StoryVoice;
        SuiteFace m_SuiteFace;

        internal void BeginSuiteExpression(SuiteExpression expression, float duration)
        {
            EndSuiteExpression();
            m_SuiteFace = new SuiteFace(transform, expression, duration);
        }

        internal void EndSuiteExpression()
        {
            m_SuiteFace?.Restore();
            m_SuiteFace = null;
        }

        internal void SetStoryVoice(AudioSource source) => m_StoryVoice = source;

        internal void ClearStoryVoice(AudioSource source)
        {
            if (m_StoryVoice == source) m_StoryVoice = null;
        }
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
            m_Naomi = GetComponentInChildren<HomeUmaCompanion>() is { IsNaomi: true };
            if (VoiceSource == null)
            {
                CompanionDialogue dialogue = GetComponent<CompanionDialogue>();
                if (dialogue != null) VoiceSource = dialogue.VoiceSource;
            }
            BindRig();
        }

        internal void UseNaomiRig()
        {
            m_Naomi = true;
            BindRig();
        }

        void BindRig()
        {
            if (!Jaw) Jaw = FindChild(transform, "lowerJaw") ?? FindChild(transform, "jaw") ?? FindChild(transform, "Mandible") ?? FindChild(transform, "CC_Base_JawRoot");
            if(Jaw&&Jaw.name=="CC_Base_JawRoot")JawLocalAxis=Jaw.InverseTransformDirection(transform.right);
            if (Jaw && Jaw.name == "lowerJaw" && !m_RoseyRig)
            {
                m_RoseyRig = true;
                JawLocalAxis = Jaw.InverseTransformDirection(transform.right);
                m_FacialLips = new[]
                {
                    FacialLip("lipLowerMiddle", new Vector3(0,-.006f,.0005f)),
                    FacialLip("lipLowerInner.L", new Vector3(-.0005f,-.0045f,.0005f)),
                    FacialLip("lipLowerInner.R", new Vector3(.0005f,-.0045f,.0005f)),
                    FacialLip("lipLowerOuter.L", new Vector3(-.0007f,-.0025f,0)),
                    FacialLip("lipLowerOuter.R", new Vector3(.0007f,-.0025f,0)),
                    FacialLip("lipUpperMiddle", new Vector3(0,.001f,0)),
                    FacialLip("lipCorner.L", new Vector3(-.001f,-.0006f,0)),
                    FacialLip("lipCorner.R", new Vector3(.001f,-.0006f,0))
                };
            }
            if (Jaw && Jaw.name == "Mandible" && !m_UmaSpeech && m_Naomi)
            {
                m_UmaSpeech = true;
                JawLocalAxis = Jaw.InverseTransformDirection(transform.right);
                MaxJawDegrees = 6.5f;
                SmoothingSpeed = 12f;
                AudioSensitivity = 9f;
                MinimumAudibleLevel = .008f;
                m_FacialLips = new[]
                {
                    FacialLip("LipsSuperior", new Vector3(0,.0018f,0)),
                    FacialLip("LipsInferior", new Vector3(0,-.0012f,0)),
                    FacialLip("LeftLips", new Vector3(-.003f,.0005f,0)),
                    FacialLip("RightLips", new Vector3(.003f,.0005f,0))
                };
            }
            if (!Jaw)
            {
                var animator = GetComponentInChildren<Animator>();
                if (animator && animator.isHuman && animator.avatar && animator.avatar.isValid)
                    Jaw = animator.GetBoneTransform(HumanBodyBones.Jaw);
            }
            if (m_ShapeIndex < 0) FindBlendShape();
        }

        LipBone FacialLip(string name, Vector3 direction)
        {
            return new LipBone { Bone = FindChild(transform, name), Direction = direction };
        }

        void UpdateFacialLips(float amount)
        {
            if (m_FacialLips == null) return;
            foreach (var lip in m_FacialLips)
            {
                if (!lip.Bone || !lip.Bone.parent) continue;
                Vector3 baseline = lip.Bone.localPosition;
                if (lip.Applied && (baseline-lip.LastResult).sqrMagnitude < .0000000001f)
                    baseline -= lip.LastOffset;
                var direction=lip.Direction;
                direction.x*=articulation*2.6f-.7f;
                direction.z+=.0018f*(1-articulation);
                if (m_UmaSpeech && lip.Bone.name == "LipsInferior")
                    direction.y *= 1f - .6f * articulation;
                direction *= amount * (m_Naomi ? .48f : 1f);
                Vector3 world = transform.TransformDirection(direction) * Mathf.Abs(transform.lossyScale.y);
                lip.LastOffset = lip.Bone.parent.InverseTransformVector(world);
                lip.LastResult = baseline + lip.LastOffset;
                lip.Bone.localPosition = lip.LastResult;
                lip.Applied = true;
            }
        }

        void RestoreFacialLips()
        {
            if (m_FacialLips == null) return;
            foreach (var lip in m_FacialLips)
            {
                if (lip.Bone && lip.Applied && (lip.Bone.localPosition-lip.LastResult).sqrMagnitude < .0000000001f)
                    lip.Bone.localPosition -= lip.LastOffset;
                lip.Applied = false;
            }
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
            {
                m_OriginalShapeWeight = MouthRenderer.GetBlendShapeWeight(m_ShapeIndex);
                var mesh=MouthRenderer.sharedMesh;
                roundIndex=mesh.GetBlendShapeIndex("viseme_O");
                if(roundIndex<0) roundIndex=mesh.GetBlendShapeIndex("mouthPucker");
                wideIndex=mesh.GetBlendShapeIndex("viseme_E");
                if(roundIndex==m_ShapeIndex) roundIndex=-1;
                if(wideIndex==m_ShapeIndex) wideIndex=-1;
                if(roundIndex>=0) roundRest=MouthRenderer.GetBlendShapeWeight(roundIndex);
                if(wideIndex>=0) wideRest=MouthRenderer.GetBlendShapeWeight(wideIndex);
            }
        }

        int ShapeIndex(SkinnedMeshRenderer renderer)
        {
            if (renderer.sharedMesh == null) return -1;
            Mesh mesh = renderer.sharedMesh;
            if (!string.IsNullOrEmpty(MouthBlendShapeName))
                return mesh.GetBlendShapeIndex(MouthBlendShapeName);
            string[] preferred = { "mouthOpen", "jawOpen", "Mouth_Open", "Jaw_Open", "UMA Player Jaw Open", "viseme_aa", "A" };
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
            bool storyActive = m_StoryVoice && m_StoryVoice.isPlaying;
            var source = storyActive ? m_StoryVoice : VoiceSource;
            var clip = storyActive ? source.clip : m_CurrentClip;
            bool voiceActive = source && source.isPlaying;
            if ((voiceActive || m_GumMouth.HasValue || m_Naomi) && !Jaw &&
                (m_ShapeIndex < 0 || !MouthRenderer) && Time.unscaledTime >= m_NextRigCheck)
            {
                m_ShapeIndex = -1;
                BindRig();
                m_NextRigCheck = Time.unscaledTime + .25f;
            }
            if (voiceActive)
            {
                source.GetOutputData(m_Samples, 0);
                float sum = 0f;
                for (int i = 0; i < m_Samples.Length; i++) sum += m_Samples[i] * m_Samples[i];
                float brightness=Brightness(m_Samples,1,sum);
                float rms = Mathf.Sqrt(sum / m_Samples.Length);
                m_LiveAudioLevel = rms;
                target = rms <= MinimumAudibleLevel ? 0f :
                    Mathf.Clamp01((rms - MinimumAudibleLevel) * AudioSensitivity);
                if (rms < .001f && clip && clip.loadState == AudioDataLoadState.Loaded &&
                    clip.loadType == AudioClipLoadType.DecompressOnLoad)
                {
                    int sample = source.clip == clip ? source.timeSamples :
                        Mathf.FloorToInt((Time.unscaledTime - m_VoiceStarted) * clip.frequency * source.pitch);
                    if (sample >= 0 && sample + m_ClipSamples.Length / clip.channels < clip.samples &&
                        clip.GetData(m_ClipSamples, sample))
                    {
                        float energy = 0f;
                        foreach (float value in m_ClipSamples) energy += value * value;
                        brightness=Brightness(m_ClipSamples,clip.channels,energy);
                        m_LiveAudioLevel = Mathf.Sqrt(energy / m_ClipSamples.Length);
                        target = Mathf.Clamp01((m_LiveAudioLevel - MinimumAudibleLevel) * AudioSensitivity);
                    }
                }
                articulation=Mathf.Lerp(articulation,brightness,1-Mathf.Exp(-22*Time.unscaledDeltaTime));
                target*=1-.48f*articulation;
                if (m_UmaSpeech)
                {
                    // Soft consonants close the lips faster than sustained vowels.
                    target = Mathf.Sqrt(target) * (1f - .55f * articulation);
                    if (m_LiveAudioLevel < MinimumAudibleLevel) target = 0f;
                }
            }
            m_Amount = Mathf.MoveTowards(m_Amount, voiceActive ? target : m_GumMouth ?? 0f, SmoothingSpeed * Time.unscaledDeltaTime);
            if (m_Naomi && m_Amount < .025f) m_Amount = 0f;
            m_LiveMouthAmount = m_Amount;
            if (m_SuiteFace != null && !m_SuiteFace.Apply(m_Amount)) EndSuiteExpression();
            UpdateFacialLips(m_Amount);
            ShapeVowel(m_Amount);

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
                float degrees = m_Amount * MaxJawDegrees;
                if (m_UmaSpeech)
                {
                    // The generated mandible's local axes differ between UMA builds.
                    // Resolve the hinge in the unposed jaw frame after animation.
                    axis = Quaternion.Inverse(baseRotation) * Jaw.parent.InverseTransformDirection(transform.right);
                    degrees = m_Amount * (m_Naomi ? 2.2f : 4f);
                }
                m_LastAppliedJawOffset = Quaternion.AngleAxis(degrees, axis);
                m_LastJawResult = baseRotation * m_LastAppliedJawOffset;
                Jaw.localRotation = m_LastJawResult;
                m_HasAppliedJaw = true;
            }
        }

        void OnDisable()
        {
            EndSuiteExpression();
            RestoreFacialLips();
            ShapeVowel(0);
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
