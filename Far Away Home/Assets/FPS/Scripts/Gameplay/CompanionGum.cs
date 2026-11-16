using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(80)]
    [DisallowMultipleComponent]
    public sealed class CompanionGum : MonoBehaviour
    {
        const float BlowStarts = 2.30f;
        const float PopsAt = 3.62f;
        const float BurstLength = .11f;
        const float EndsAt = 4.85f;
        const float MaxBubbleRadius = .075f;

        float m_Started = -1f;
        bool m_Popped;
        Transform m_Head;
        Transform m_Jaw;
        Transform m_Lip;
        Vector3 m_HeadLocalForward, m_HeadLocalUp;
        Transform m_LeftEye;
        Transform m_RightEye;
        CompanionAudioLipSync m_Mouth;
        GameObject m_Bubble;
        AudioSource m_PopSource;

        internal bool IsChewing => m_Started >= 0f;

        internal void StartChewing(Animator animator)
        {
            StopChewing();
            if (!m_Bubble) BuildEffects();
            if (!m_Mouth && !TryGetComponent(out m_Mouth))
                m_Mouth = gameObject.AddComponent<CompanionAudioLipSync>();

            m_Head = null;
            m_Jaw = null;
            m_Lip = null;
            m_LeftEye = null;
            m_RightEye = null;
            if (animator && animator.avatar && animator.avatar.isValid && animator.isHuman)
            {
                m_Head = animator.GetBoneTransform(HumanBodyBones.Head);
                m_LeftEye = animator.GetBoneTransform(HumanBodyBones.LeftEye);
                m_RightEye = animator.GetBoneTransform(HumanBodyBones.RightEye);
                m_Jaw = animator.GetBoneTransform(HumanBodyBones.Jaw);
                if (m_Head)
                {
                    foreach (Transform bone in m_Head.GetComponentsInChildren<Transform>(true))
                    {
                        if (!bone.name.Equals("lipUpperMiddle", System.StringComparison.OrdinalIgnoreCase) &&
                            !bone.name.Equals("upperLip", System.StringComparison.OrdinalIgnoreCase)) continue;
                        m_Lip = bone;
                        break;
                    }
                    m_HeadLocalForward = m_Head.InverseTransformDirection(transform.forward);
                    m_HeadLocalUp = m_Head.InverseTransformDirection(transform.up);
                }
            }
            m_Popped = false;
            m_Started = Time.time;
        }

        void BuildEffects()
        {
            m_Bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            m_Bubble.name = "Bubblegum";
            m_Bubble.transform.SetParent(transform, false);
            Destroy(m_Bubble.GetComponent<Collider>());
            m_Bubble.SetActive(false);
            var renderer = m_Bubble.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", new Color(.97f, .42f, .62f));
            properties.SetColor("_Color", new Color(.97f, .42f, .62f));
            properties.SetFloat("_Smoothness", .83f);
            renderer.SetPropertyBlock(properties);

            var audio = new GameObject("Bubblegum pop audio");
            audio.transform.SetParent(transform, false);
            m_PopSource = audio.AddComponent<AudioSource>();
            m_PopSource.playOnAwake = false;
            m_PopSource.spatialBlend = 1f;
            m_PopSource.dopplerLevel = 0f;
            m_PopSource.rolloffMode = AudioRolloffMode.Linear;
            m_PopSource.minDistance = 1.5f;
            m_PopSource.maxDistance = 5f;
            m_PopSource.volume = .48f;
            m_PopSource.clip = CreatePopSound();
        }

        void LateUpdate()
        {
            if (!IsChewing) return;
            float elapsed = Time.time - m_Started;
            if (elapsed >= EndsAt)
            {
                StopChewing();
                return;
            }

            Vector3 forward = m_Head ? m_Head.TransformDirection(m_HeadLocalForward) : transform.forward;
            bool blowing = elapsed >= BlowStarts && elapsed < PopsAt;
            float chew = .5f - .5f * Mathf.Cos(elapsed * 2.25f * 2f * Mathf.PI);
            m_Mouth.SetGumMouth(blowing ? .13f : .035f + .38f * chew);
            bool bursting = elapsed >= PopsAt && elapsed < PopsAt + BurstLength;
            if (blowing || bursting)
            {
                float growth = Mathf.InverseLerp(BlowStarts, PopsAt, elapsed);
                float radius = Mathf.Lerp(.013f, MaxBubbleRadius, Mathf.SmoothStep(0f, 1f, growth));
                float burst = Mathf.InverseLerp(PopsAt, PopsAt + BurstLength, elapsed);
                Vector3 lip = MouthPosition(forward);
                m_Bubble.SetActive(true);
                m_Bubble.transform.position = lip + forward * radius * (1f - .7f * burst);
                float diameter = 2f * radius;
                m_Bubble.transform.localScale = diameter * new Vector3(
                    1f - .8f * burst, 1f - .88f * burst, 1f - burst);
            }
            else if (m_Bubble.activeSelf)
            {
                m_Bubble.SetActive(false);
            }

            if (!m_Popped && elapsed >= PopsAt)
            {
                m_Popped = true;
                m_PopSource.transform.position = MouthPosition(forward);
                m_PopSource.Play();
            }
        }

        Vector3 MouthPosition(Vector3 forward)
        {
            Vector3 up = m_Head ? m_Head.TransformDirection(m_HeadLocalUp) : transform.up;
            if (m_Lip) return m_Lip.position - up * .01f + forward * .013f;
            if (m_LeftEye && m_RightEye)
                return (m_LeftEye.position + m_RightEye.position) * .5f - up * .069f + forward * .045f;
            Transform jaw = m_Jaw ? m_Jaw : m_Mouth.Jaw;
            if (jaw) return jaw.position - up * .005f + forward * .075f;
            if (m_Head)
                return m_Head.position + up * .025f + forward * .095f;
            return transform.position + transform.up * 1.57f + forward * .10f;
        }

        internal void StopChewing()
        {
            m_Started = -1f;
            if (m_Mouth) m_Mouth.SetGumMouth(null);
            if (m_Bubble) m_Bubble.SetActive(false);
            if (m_PopSource) m_PopSource.Stop();
        }

        void OnDisable() => StopChewing();

        void OnDestroy()
        {
            if (m_PopSource && m_PopSource.clip) Destroy(m_PopSource.clip);
            if (m_PopSource) Destroy(m_PopSource.gameObject);
            if (m_Bubble) Destroy(m_Bubble);
        }

        static AudioClip CreatePopSound()
        {
            const int sampleRate = 24000;
            var samples = new float[sampleRate / 12];
            var random = new System.Random(617);
            for (int i = 0; i < samples.Length; i++)
            {
                float time = i / (float)sampleRate;
                float envelope = Mathf.Clamp01(time * 2600f) * Mathf.Exp(-time * 95f);
                float noise = (float)random.NextDouble() * 2f - 1f;
                float tone = Mathf.Sin(2f * Mathf.PI * (390f * time - 2400f * time * time));
                samples[i] = envelope * (.48f * noise + .42f * tone);
            }
            var clip = AudioClip.Create("Bubblegum pop", samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
