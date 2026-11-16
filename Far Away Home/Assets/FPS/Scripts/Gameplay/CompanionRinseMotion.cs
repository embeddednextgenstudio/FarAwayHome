using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class CompanionRinseMotion
    {
        internal sealed class Joint
        {
            internal readonly Transform Bone;
            Quaternion m_Base;
            Quaternion m_Posed;
            bool m_Applied;

            internal Joint(Transform bone) => Bone = bone;

            internal void Aim(Transform child, Vector3 point, float weight)
            {
                if (!Bone || !child) return;
                m_Base = Bone.localRotation;
                Vector3 axis = child.position - Bone.position;
                Bone.rotation = Quaternion.Slerp(Quaternion.identity,
                    Quaternion.FromToRotation(axis, point - Bone.position), weight) * Bone.rotation;
                m_Posed = Bone.localRotation;
                m_Applied = true;
            }

            internal void Restore()
            {
                if (m_Applied && Bone && Quaternion.Angle(Bone.localRotation, m_Posed) < .05f)
                    Bone.localRotation = m_Base;
                m_Applied = false;
            }
        }

        readonly Transform m_Root;
        readonly Transform m_LeftHand;
        readonly Transform m_RightHand;
        readonly Joint m_LeftUpper, m_LeftLower, m_RightUpper, m_RightLower;
        readonly float m_Started;

        internal CompanionRinseMotion(Animator animator)
        {
            m_Root = animator.transform;
            m_LeftUpper = new Joint(animator.GetBoneTransform(HumanBodyBones.LeftUpperArm));
            m_LeftLower = new Joint(animator.GetBoneTransform(HumanBodyBones.LeftLowerArm));
            m_RightUpper = new Joint(animator.GetBoneTransform(HumanBodyBones.RightUpperArm));
            m_RightLower = new Joint(animator.GetBoneTransform(HumanBodyBones.RightLowerArm));
            m_LeftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            m_RightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            m_Started = Time.time;
        }

        internal void Tick()
        {
            Restore();
            if (!m_Root || !m_LeftUpper.Bone || !m_LeftLower.Bone || !m_RightUpper.Bone || !m_RightLower.Bone ||
                !m_LeftHand || !m_RightHand || DialogueCloseUp.HasInteraction) return;

            float time = Time.time - m_Started;
            float strength = .84f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time * 1.6f));
            Vector3 forward = m_Root.forward;
            Vector3 right = m_Root.right;
            Vector3 up = m_Root.up;
            Vector3 leftElbow = m_LeftUpper.Bone.position + forward * .11f - right * .095f - up * .27f;
            Vector3 leftHand = leftElbow + forward * .28f + up * (.075f + Mathf.Sin(time * 1.9f) * .045f);
            m_LeftUpper.Aim(m_LeftLower.Bone, leftElbow, strength);
            m_LeftLower.Aim(m_LeftHand, leftHand, strength);

            float wipe = .5f + .34f * Mathf.Sin(time * 5.4f);
            Vector3 rightHand = Vector3.Lerp(m_LeftLower.Bone.position, m_LeftHand.position, wipe) + forward * .055f + up * .055f;
            Vector3 rightElbow = m_RightUpper.Bone.position + forward * .13f + right * .065f - up * .26f;
            m_RightUpper.Aim(m_RightLower.Bone, rightElbow, strength);
            m_RightLower.Aim(m_RightHand, rightHand, strength);
        }

        internal void Restore()
        {
            m_LeftLower.Restore();
            m_RightLower.Restore();
            m_LeftUpper.Restore();
            m_RightUpper.Restore();
        }
    }
}
