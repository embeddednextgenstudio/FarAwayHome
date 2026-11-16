using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class HomeCompanionGlasses
    {
        readonly Animator m_Animator;
        readonly GameObject m_Prefab;
        readonly bool m_Scarf;
        GameObject m_Instance;
        Quaternion m_HeadRotation;
        Transform m_Head;
        Renderer[] m_Renderers;
        Material m_Frame;

        public HomeCompanionGlasses(Animator animator, GameObject prefab, bool scarf = false)
        {
            m_Animator = animator;
            m_Prefab = prefab;
            m_Scarf = scarf;
        }

        public void Apply(bool visible, int layer, Material hologram)
        {
            if (!visible)
            {
                if (m_Instance) m_Instance.SetActive(false);
                return;
            }

            if (!m_Prefab || !m_Animator || !m_Animator.isHuman) return;
            Transform head = m_Animator.GetBoneTransform(HumanBodyBones.Head);
            Transform left = m_Animator.GetBoneTransform(HumanBodyBones.LeftEye);
            Transform right = m_Animator.GetBoneTransform(HumanBodyBones.RightEye);
            if (!head) return;
            if (!m_Instance || head != m_Head)
            {
                if (m_Instance) Object.Destroy(m_Instance);
                m_Head = head;
                m_HeadRotation = Quaternion.Inverse(head.rotation) * m_Animator.transform.rotation;
                m_Instance = Object.Instantiate(m_Prefab, head);
                m_Instance.name = m_Scarf ? "Designer Headscarf" : "Designer Glasses";
                m_Renderers = m_Instance.GetComponentsInChildren<Renderer>(true);
                m_Frame = m_Renderers[0].sharedMaterial;
            }

            // The normalized frame is centered between the eyes, with its front facing +Z.
            float eyeDistance = left && right
                ? Vector3.Distance(head.InverseTransformPoint(left.position), head.InverseTransformPoint(right.position))
                : .065f;
            Quaternion rotation = m_HeadRotation;
            float fit = Mathf.Clamp(eyeDistance / .065f, .83f, 1.22f);
            Vector3 bridge = left && right
                ? head.InverseTransformPoint((left.position + right.position) * .5f)
                : rotation * new Vector3(0f, .068f, .077f);
            m_Instance.transform.SetLocalPositionAndRotation(
                bridge + rotation * (m_Scarf ? Vector3.zero : new Vector3(0f, .003f, .028f * fit)), rotation);
            m_Instance.transform.localScale = Vector3.one * fit;
            foreach (Renderer renderer in m_Renderers)
            {
                renderer.gameObject.layer = layer;
                renderer.sharedMaterial = hologram ? hologram : m_Frame;
            }
            m_Instance.SetActive(true);
        }
    }
}
