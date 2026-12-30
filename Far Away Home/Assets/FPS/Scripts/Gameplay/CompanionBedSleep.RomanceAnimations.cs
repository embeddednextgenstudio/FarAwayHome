using UnityEngine;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    public sealed partial class CompanionBedSleep
    {
        enum HomeMenuPage { Commands, Massage, RomanceAnimations, Shower }
        const string LyingDownState = "Home Lie Down";

        static readonly (string label, string state)[] RomanceOptions =
        {
            ("Blow a kiss", "Home Blow A Kiss"),
            ("Kiss 1", "Home Imported Kiss"),
            ("Kiss 2", "Home Alternate Kiss"),
            ("Lie down on bed", LyingDownState),
            ("Cinematic kiss (30s)", "Dressed cinematic kiss")
        };

        HomeMenuPage m_MenuPage;
        float m_ImportedRomanceEnds = -1f;
        string m_ImportedRomanceState;
        BoxCollider m_RomanceMattress;
        Transform m_RomanceHips;

        bool PlayImportedRomance(int option)
        {
            if (!HomeCompanionComputer.DevelopmentUnlocked) return false;
            if (option == 4) return StartCinematicRoseyKiss();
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
            if (state != RomanceOptions[0].state) RecordPartnerAttention();
            PlayHomeActivity("Home Standing Pose", HomeActivityAnchor, inPlace: true);
        }

        Transform m_GazeHead;
        Avatar m_GazeAvatar;
        Vector3 m_HeadLocalForward;
        Quaternion m_GazeBase, m_GazeResult;
        bool m_GazeApplied;
        Quaternion m_GazeOffset = Quaternion.identity;
        PlayerCharacterController m_GazePlayer;

        void LateUpdate()
        {
            if (IsResting)
            {
                MaintainRestPose();
                return;
            }
            if (!VehicleSeated && !PhotoMode.IsStaged(this))
            {
                PlaceLyingPoseOnBed();
                ApplyHomePoseClearance();
                UpdateCompanionGaze();
            }
            TickSecondaryMotion();
        }

        void RestoreCompanionGaze()
        {
            if (m_GazeApplied && m_GazeHead && Quaternion.Angle(m_GazeHead.localRotation, m_GazeResult) < .05f)
                m_GazeHead.localRotation = m_GazeBase;
            m_GazeApplied = false;
        }

        void UpdateCompanionGaze()
        {
            RestoreCompanionGaze();
            if (!m_Animator || !m_Animator.avatar || !m_Animator.avatar.isValid || !m_Animator.isHuman) return;
            if (!m_GazeHead || m_GazeAvatar != m_Animator.avatar)
            {
                m_GazeAvatar = m_Animator.avatar;
                m_GazeHead = m_Animator.GetBoneTransform(HumanBodyBones.Head);
                if (!m_GazeHead) return;
                m_HeadLocalForward = m_GazeHead.InverseTransformDirection(transform.forward);
                m_GazeOffset = Quaternion.identity;
            }

            var state = m_Animator.GetCurrentAnimatorStateInfo(0);
            bool resting = state.IsName(SleepingStateName) || m_RomanceMattress;
            bool photo = PhotoMode.TryGetCompanionGazeTarget(out Vector3 target, out bool enabled);
            if (!photo)
            {
                if (!m_GazePlayer && m_PlayerInput) m_PlayerInput.TryGetComponent(out m_GazePlayer);
                enabled = m_GazePlayer && !m_GazePlayer.IsDead && HasCommandFocus && !IsSeparated;
                if (enabled && m_GazePlayer.PlayerCamera) target = m_GazePlayer.PlayerCamera.transform.position;
                else enabled = false;
            }

            Quaternion desired = Quaternion.identity;
            Vector3 toward = target - m_GazeHead.position;
            if (enabled && !resting && toward.sqrMagnitude > .09f && toward.sqrMagnitude < 100f &&
                Vector3.Dot(transform.forward, toward.normalized) > -.2f)
            {
                Vector3 forward = m_GazeHead.TransformDirection(m_HeadLocalForward);
                desired = Quaternion.RotateTowards(Quaternion.identity,
                    Quaternion.FromToRotation(forward, toward), 38f);
            }

            m_GazeOffset = Quaternion.Slerp(m_GazeOffset, desired,
                1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            if (Quaternion.Angle(m_GazeOffset, Quaternion.identity) < .05f) return;
            m_GazeBase = m_GazeHead.localRotation;
            m_GazeHead.rotation = m_GazeOffset * m_GazeHead.rotation;
            m_GazeResult = m_GazeHead.localRotation;
            m_GazeApplied = true;
        }

        void PlaceLyingPoseOnBed()
        {
            if (!m_RomanceMattress || !m_RomanceHips) return;
            float pelvisHeight = m_RomanceMattress.bounds.max.y + .13f;
            transform.position += Vector3.up * (pelvisHeight - m_RomanceHips.position.y);
        }

        BoxCollider FindHomeMattress()
        {
            if(AssignedHomeMattress)return AssignedHomeMattress;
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
