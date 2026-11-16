using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class CompanionBedSleep
    {
        enum HomeMenuPage { Commands, Massage, Relationship, RomanceAnimations, Shower }
        const string LyingDownState = "Home Lie Down";

        static readonly (string label, string state)[] RomanceOptions =
        {
            ("Blow a kiss", "Home Blow A Kiss"),
            ("Kiss 1", "Home Imported Kiss"),
            ("Kiss 2", "Home Alternate Kiss"),
            ("Lie down on bed", LyingDownState)
        };

        HomeMenuPage m_MenuPage;
        float m_ImportedRomanceEnds = -1f;
        string m_ImportedRomanceState;
        BoxCollider m_RomanceMattress;
        Transform m_RomanceHips;

        bool PlayImportedRomance(int option)
        {
            if (!CanSpendTimeTogether() || !IsInsideHome(transform.position)) return false;
            if ((m_PlayerInput.transform.position - transform.position).sqrMagnitude > 9f)
            {
                ShowHomeMessage("Move closer to your companion.");
                return false;
            }

            InterruptHomeRoutine();
            string state = RomanceOptions[option].state;
            bool lying = state == LyingDownState;
            if (!PlayHomeActivity(state, lying ? HomeSleepAnchor : HomeActivityAnchor,
                inPlace: !lying && !IsInHomeBed && !IsInSeatedPose))
                return false;

            if (lying)
            {
                m_RomanceMattress = FindHomeMattress();
                if (m_RomanceMattress && m_Animator.isHuman && m_Animator.avatar && m_Animator.avatar.isValid)
                {
                    transform.rotation = Quaternion.LookRotation(-m_RomanceMattress.transform.forward);
                    Vector3 center = m_RomanceMattress.bounds.center;
                    transform.position = new Vector3(center.x, transform.position.y, center.z);
                    m_RomanceHips = m_Animator.GetBoneTransform(HumanBodyBones.Hips);
                    PlaceLyingPoseOnBed();
                }
            }
            else
            {
                Vector3 facing = Vector3.ProjectOnPlane(m_PlayerInput.transform.position - transform.position, Vector3.up);
                if (facing.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(facing);
            }

            m_ImportedRomanceState = state;
            m_ImportedRomanceEnds = Time.time + m_Animator.GetCurrentAnimatorStateInfo(0).length;
            return true;
        }

        void UpdateImportedRomance()
        {
            if (m_ImportedRomanceEnds < 0f || Time.time < m_ImportedRomanceEnds) return;
            string state = m_ImportedRomanceState;
            m_ImportedRomanceEnds = -1f;
            m_ImportedRomanceState = null;
            if (!m_Animator.GetCurrentAnimatorStateInfo(0).IsName(state) || !CanSpendTimeTogether()) return;
            if (state == LyingDownState) return;
            if (state == RomanceOptions[0].state) RecordFriendlyAttention();
            else RecordPartnerAttention();
            PlayHomeActivity("Home Standing Pose", HomeActivityAnchor, inPlace: true);
        }

        void LateUpdate() => PlaceLyingPoseOnBed();

        void PlaceLyingPoseOnBed()
        {
            if (!m_RomanceMattress || !m_RomanceHips) return;
            float pelvisHeight = m_RomanceMattress.bounds.max.y + .13f;
            transform.position += Vector3.up * (pelvisHeight - m_RomanceHips.position.y);
        }

        BoxCollider FindHomeMattress()
        {
            var bedHair = GetComponent<CompanionBedHair>();
            return bedHair && bedHair.Mattress ? bedHair.Mattress :
                HomeInterior.transform.parent?.Find("Bedroom Furniture/Mattress")?.GetComponent<BoxCollider>();
        }

        void ClearImportedRomance()
        {
            m_ImportedRomanceEnds = -1f;
            m_ImportedRomanceState = null;
            m_RomanceMattress = null;
            m_RomanceHips = null;
        }
    }
}
