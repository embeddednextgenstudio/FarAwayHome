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

            internal void SetWorldRotation(Quaternion rotation)
            {
                if (!Bone) return;
                m_Base = Bone.localRotation;
                Bone.rotation = rotation;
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

        internal sealed class Limb
        {
            internal readonly Joint Upper, Lower, End;

            internal Limb(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end)
                : this(animator.GetBoneTransform(upper), animator.GetBoneTransform(lower), animator.GetBoneTransform(end))
            {
            }

            internal Limb(Transform upper, Transform lower, Transform end)
            {
                Upper = new Joint(upper);
                Lower = new Joint(lower);
                End = new Joint(end);
            }

            internal void Reach(Vector3 target, Vector3 pole, bool preferPole = false, Quaternion? endOrientation = null)
            {
                if (!Upper.Bone || !Lower.Bone || !End.Bone) return;
                Vector3 origin = Upper.Bone.position;
                float upperLength = Vector3.Distance(origin, Lower.Bone.position);
                float lowerLength = Vector3.Distance(Lower.Bone.position, End.Bone.position);
                Vector3 axis = target - origin;
                if (axis.sqrMagnitude < .00001f || upperLength < .005f || lowerLength < .005f) return;
                float distance = Mathf.Clamp(axis.magnitude, Mathf.Abs(upperLength - lowerLength) + .001f,
                    upperLength + lowerLength - .001f);
                axis.Normalize();
                Vector3 bend = Vector3.ProjectOnPlane(preferPole ? pole : Lower.Bone.position - origin, axis);
                if (bend.sqrMagnitude < .0001f) bend = Vector3.ProjectOnPlane(pole, axis);
                if (bend.sqrMagnitude < .0001f) return;
                float along = (upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2f * distance);
                float height = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
                Quaternion endRotation = endOrientation ?? End.Bone.rotation;
                Upper.Aim(Lower.Bone, origin + axis * along + bend.normalized * height, 1f);
                Lower.Aim(End.Bone, origin + axis * distance, 1f);
                End.SetWorldRotation(endRotation);
            }

            internal void Restore()
            {
                End.Restore();
                Lower.Restore();
                Upper.Restore();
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
            Vector3 leftElbow = m_LeftUpper.Bone.position + forward * .18f - right * .12f - up * .27f;
            Vector3 leftHand = leftElbow + forward * .28f + up * (.075f + Mathf.Sin(time * 1.9f) * .045f);
            m_LeftUpper.Aim(m_LeftLower.Bone, leftElbow, strength);
            m_LeftLower.Aim(m_LeftHand, leftHand, strength);

            float wipe = .5f + .34f * Mathf.Sin(time * 5.4f);
            Vector3 rightHand = Vector3.Lerp(m_LeftLower.Bone.position, m_LeftHand.position, wipe) + forward * .055f + up * .055f;
            Vector3 rightElbow = m_RightUpper.Bone.position + forward * .19f + right * .10f - up * .26f;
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
