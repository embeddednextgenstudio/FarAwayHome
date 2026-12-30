using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class CompanionBedSleep
    {
        public BoxCollider AssignedHomeMattress;
        CarrierPrivateSuite m_Suite;
        (BoxCollider room, Transform wait, Transform sleep, Transform activity, BoxCollider mattress) m_PreviousHome;
        float? m_RestSpeed;
        bool m_KeepRestState;
        Transform m_RestHips;
        Vector3 m_RestPelvis;
        Quaternion m_RestRotation;
        readonly System.Collections.Generic.List<(Transform joint, Quaternion rotation)> m_RestJoints = new();
        internal bool IsResting => m_RestSpeed.HasValue;

        void UpdateSuiteResidence()
        {
            var suite = CarrierPrivateSuite.Active;
            if (ReferenceEquals(suite, m_Suite)) return;
            if (m_AtHome) EndHomeVisit();
            if (!ReferenceEquals(m_Suite, null))
            {
                SetResidence(m_PreviousHome.room, m_PreviousHome.wait, m_PreviousHome.sleep, m_PreviousHome.activity);
                AssignedHomeMattress = m_PreviousHome.mattress;
                m_PreviousHome = default;
            }
            m_Suite = suite;
            if (!suite) return;
            m_PreviousHome = (HomeInterior, HomeWaitAnchor, HomeSleepAnchor, HomeActivityAnchor, AssignedHomeMattress);
            SetResidence(suite.Room, suite.GuestMark, suite.MaximeBerth, suite.GuestMark);
            AssignedHomeMattress = suite.Mattress;
        }

        bool RestInHomeBed()
        {
            var mattress = FindHomeMattress();
            if (!mattress || !PlayHomeActivity(SleepingStateName, HomeSleepAnchor)) return false;
            HoldRestPose(mattress);
            return true;
        }

        void HoldRestPose(BoxCollider mattress)
        {
            m_RestSpeed = m_Animator.speed;
            m_Animator.speed = 0f;
            if (!mattress || !m_Animator.isHuman) return;
            m_Animator.Play(SleepingStateName, 0, .45f);
            m_Animator.Update(0f);
            var head = m_Animator.GetBoneTransform(HumanBodyBones.Head);
            var hips = m_Animator.GetBoneTransform(HumanBodyBones.Hips);
            var left = m_Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var right = m_Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (!head || !hips || !left || !right) return;
            var bed = mattress.transform;
            Vector3 body = (left.position + right.position) * .5f - hips.position;
            Vector3 front = Vector3.Cross(right.position - left.position, body);
            if (front.sqrMagnitude < .0001f) return;
            int pose = Random.Range(0, 3);
            Vector3 face = pose == 0 ? -bed.up : pose == 1 ? bed.right : -bed.right;
            transform.rotation = Quaternion.LookRotation(face, -bed.forward) *
                Quaternion.Inverse(Quaternion.LookRotation(front, body)) * transform.rotation;
            Vector3 center = mattress.bounds.center;
            float lane = m_Suite ? -.55f : 0f;
            foreach (var other in ActiveResidents)
                if (other && other != this && other.IsResting && other.HomeInterior && other.FindHomeMattress() == mattress)
                    lane = .55f;
            center += bed.right * lane;
            center.y = mattress.bounds.max.y + (m_Suite ? .055f : 0f);
            // Anchor the pelvis, then fold the arms and legs onto the duvet.
            transform.position += center + bed.up * (pose == 0 ? .12f : .155f) - hips.position;
            Vector3 across = Vector3.Cross(-bed.forward, face);
            for (int side = -1; side <= 1; side += 2)
            {
                bool isLeft = side < 0;
                var arm = new CompanionRinseMotion.Limb(m_Animator,
                    isLeft ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm,
                    isLeft ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm,
                    isLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var leg = new CompanionRinseMotion.Limb(m_Animator,
                    isLeft ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg,
                    isLeft ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg,
                    isLeft ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                float height = pose == 0 ? .08f : .15f + side * Vector3.Dot(across, bed.up) * .085f;
                Vector3 wrist = center - bed.forward * .61f + bed.up * height +
                    (pose == 0 ? bed.right * side * .27f : face * .29f);
                arm.Reach(wrist, bed.forward + (pose == 0 ? bed.right * side : face), true);
                Vector3 ankle = center + bed.forward * (pose == 0 ? .81f : .72f) +
                    bed.up * height + (pose == 0 ? bed.right * side * .12f : face * .04f);
                leg.Reach(ankle, pose == 0 ? bed.right * side : face, true);
            }
            m_RestHips = hips;
            m_KeepRestState = m_Animator.keepAnimatorStateOnDisable;
            m_Animator.keepAnimatorStateOnDisable = true;
            m_Animator.enabled = false;
            m_RestPelvis = hips.position;
            m_RestRotation = transform.rotation;
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                var joint = m_Animator.GetBoneTransform((HumanBodyBones)i);
                if (joint) m_RestJoints.Add((joint, joint.localRotation));
            }
        }

        void MaintainRestPose()
        {
            if (!m_RestHips) return;
            // Animator evaluation can reapply its root and limb transforms at speed zero.
            transform.rotation = m_RestRotation;
            foreach (var (joint, rotation) in m_RestJoints)
                if (joint) joint.localRotation = rotation;
            transform.position += m_RestPelvis - m_RestHips.position;
        }

        void ReleaseRestPose()
        {
            if (!IsResting) return;
            if (m_Animator)
            {
                if (m_RestHips)
                {
                    m_Animator.enabled = true;
                    m_Animator.keepAnimatorStateOnDisable = m_KeepRestState;
                }
                m_Animator.speed = m_RestSpeed.Value;
            }
            m_RestSpeed = null;
            m_RestHips = null;
            m_RestJoints.Clear();
        }

        internal void TryVisitCommonRoom(Transform spot)
        {
            if(UsesStaticModel||GetComponent<PoseAwareResident>()||!spot||!m_AtHome||m_MenuOpen||IsInHomeBed||m_ShowerEnd>=0||m_GestureStarted>=0||m_RomanceStarted>=0||m_ImportedRomanceEnds>=0)return;
            if(PlayHomeActivity("Home Standing Pose",spot))m_RoutineEnds=Time.time+UnityEngine.Random.Range(15f,25f);
        }

        internal void SetResidence(BoxCollider interior, Transform wait, Transform sleep, Transform activity)
        {
            bool moved=HomeActivityAnchor!=activity;
            if(HomeInterior!=interior)m_Shower=null;
            HomeInterior=interior;HomeWaitAnchor=wait;HomeSleepAnchor=sleep;HomeActivityAnchor=activity;
            if(moved&&m_HomeActivity&&activity&&m_ShowerEnd<0&&m_RomanceStarted<0&&m_ImportedRomanceEnds<0)
            {
                m_ActivityPosition=activity.position;
                transform.SetPositionAndRotation(activity.position,activity.rotation);
                if(m_Animator&&m_Animator.HasState(0,Animator.StringToHash("Home Standing Pose")))
                    m_Animator.Play("Home Standing Pose",0,0);
            }
        }
    }
}
