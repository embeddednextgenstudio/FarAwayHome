using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class PhotoMode
    {
        static readonly string[] CompanionPoses = { "Standing", "Seated", "Kneeling", "Lying on back", "Lying on side" };
        const string CompanionPoseHelp =
            "Arrows / left stick · Move ally    PgUp, PgDn / triggers · Height    Q, E / LB, RB · Rotate\n" +
            "T / X · Next pose    R / D-pad Down · Bed placement    V / D-pad Left · Select ally\n" +
            "P / D-pad Right · Return to camera    Click / A · Take photo";

        bool m_EditCompanion;
        GroupGuest m_PosedCompanion;
        Transform m_PhotoBed;
        Vector3 m_PosePoint, m_FloorPosePoint;
        int m_CompanionPose, m_BedSpot;
        bool m_CompanionPoseDirty;
        float m_PoseYaw, m_PoseHeight;

        static bool FindPhotoAnimator(CompanionBedSleep guest, out Animator animator)
        {
            animator = guest.GetComponentInChildren<Animator>();
            return animator && animator.avatar && animator.avatar.isValid && animator.isHuman;
        }

        void UpdateCompanionPose(Keyboard keys, Gamepad pad)
        {
            if (keys?.pKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true)
            {
                if (m_EditCompanion) { m_EditCompanion = false; return; }
                if (!m_MountedCamera && !PlayerCompanionActivities.IsActive)
                    SelectCompanionForPose(next: false);
            }
            if (!m_EditCompanion || m_PosedCompanion == null || !m_PosedCompanion.Guest) return;
            if (keys?.vKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true)
                SelectCompanionForPose(next: true);

            if (keys?.tKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true)
            {
                m_CompanionPose = (m_CompanionPose + 1) % CompanionPoses.Length;
                m_CompanionPoseDirty = true;
                ShowPhotoStatus(CompanionPoses[m_CompanionPose]);
            }
            if (keys?.rKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true)
                CyclePhotoBed();

            float Delta(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);
            float dt = Mathf.Min(.06f, Time.unscaledDeltaTime);
            var move = pad?.leftStick.ReadValue() ?? Vector2.zero;
            move.x += Delta(keys?.rightArrowKey.isPressed == true, keys?.leftArrowKey.isPressed == true);
            move.y += Delta(keys?.upArrowKey.isPressed == true, keys?.downArrowKey.isPressed == true);
            float yaw = Delta(keys?.eKey.isPressed == true || pad?.rightShoulder.isPressed == true,
                keys?.qKey.isPressed == true || pad?.leftShoulder.isPressed == true);
            float raise = Delta(keys?.pageUpKey.isPressed == true, keys?.pageDownKey.isPressed == true) +
                (pad?.rightTrigger.ReadValue() ?? 0f) - (pad?.leftTrigger.ReadValue() ?? 0f);
            m_PoseYaw = Mathf.Repeat(m_PoseYaw + yaw * 85f * dt, 360f);
            m_PoseHeight = Mathf.Clamp(m_PoseHeight + raise * dt * .55f, -.15f, .85f);
            if (move.sqrMagnitude > .018f)
            {
                Vector3 forward = Quaternion.Euler(0, m_Yaw, 0) * Vector3.forward;
                var proposed = m_PosePoint + (Vector3.Cross(Vector3.up, forward) * move.x + forward * move.y) * dt;
                if (m_PhotoBed && m_BedSpot >= 0)
                {
                    Vector3 local = m_PhotoBed.InverseTransformPoint(proposed);
                    local.x = Mathf.Clamp(local.x, -.38f, 1.68f);
                    local.z = Mathf.Clamp(local.z, -.67f, .91f);
                    local.y = .065f;
                    m_PosePoint = m_PhotoBed.TransformPoint(local);
                }
                else if ((proposed - m_FloorPosePoint).sqrMagnitude <= 16f)
                {
                    Vector3 floor = FindGroupFloor(proposed);
                    if (Mathf.Abs(floor.y - m_PosePoint.y) < .24f && ClearGroupSpot(floor, m_PosedCompanion.Guest.transform))
                        m_PosePoint = floor;
                }
            }
            if (m_CompanionPoseDirty || move.sqrMagnitude > .018f || Mathf.Abs(yaw) > .01f || Mathf.Abs(raise) > .07f)
            {
                ApplyCompanionPose();
                m_CompanionPoseDirty = false;
            }
        }

        void SelectCompanionForPose(bool next)
        {
            if (next && m_GroupGuests.Count > 1)
            {
                SetPoseGuest(m_GroupGuests[(m_GroupGuests.IndexOf(m_PosedCompanion) + 1) % m_GroupGuests.Count]);
                return;
            }
            if (!next && m_PosedCompanion != null && m_PosedCompanion.Guest)
            {
                m_EditCompanion = true;
                return;
            }

            CompanionBedSleep choice = null;
            Animator rig = null;
            float best = float.PositiveInfinity;
            foreach (var actor in FindObjectsByType<CompanionBedSleep>())
            {
                if (!actor.isActiveAndEnabled || actor.IsSeparated || actor.VehicleSeated || actor.IsResting ||
                    (next && m_PosedCompanion != null && m_PosedCompanion.Guest == actor) ||
                    !actor.TryGetComponent<Unity.FPS.Game.Health>(out var health) || health.CurrentHealth <= 0f ||
                    !FindPhotoAnimator(actor, out var animator)) continue;
                float distance = (actor.transform.position - m_Player.transform.position).sqrMagnitude;
                float rank = distance - (actor == CompanionBedSleep.CommandOwner ? 250f : 0f);
                if (distance > 18f * 18f || rank >= best) continue;
                best = rank;
                choice = actor;
                rig = animator;
            }
            if (!choice) { ShowPhotoStatus("No other nearby companion is available to pose."); return; }

            foreach (var item in m_GroupGuests)
                if (item.Guest == choice) { SetPoseGuest(item); return; }

            if (!m_GroupAnchor) m_GroupAnchor = new GameObject("Temporary companion photo pose").transform;
            Vector3 position = FindGroupFloor(choice.transform.position);
            StageGuest(choice, rig, position, Quaternion.Euler(0f, choice.transform.eulerAngles.y, 0f));
            SetPoseGuest(m_GroupGuests[m_GroupGuests.Count - 1]);
        }

        void SetPoseGuest(GroupGuest item)
        {
            m_PosedCompanion = item;
            m_EditCompanion = true;
            m_FloorPosePoint = m_PosePoint = FindGroupFloor(item.Guest.transform.position);
            m_PoseYaw = item.Guest.transform.eulerAngles.y;
            m_PoseHeight = 0f;
            m_CompanionPose = 0;
            m_CompanionPoseDirty = true;
            m_BedSpot = -1;
            m_PhotoBed = null;
            foreach (var suite in FindObjectsByType<CarrierPrivateSuite>())
                if (suite.IsHosting && suite.MaximeBerth) { m_PhotoBed = suite.MaximeBerth; break; }
            ShowPhotoStatus(item.Guest.CompanionName + " · Standing");
        }

        void CyclePhotoBed()
        {
            if (!m_PhotoBed) { ShowPhotoStatus("Bed placements are available inside the carrier’s private suite."); return; }
            m_BedSpot++;
            m_CompanionPoseDirty = true;
            m_PoseHeight = 0f;
            if (m_BedSpot >= 3)
            {
                m_BedSpot = -1;
                m_PosePoint = m_FloorPosePoint;
                m_CompanionPose = 0;
                ShowPhotoStatus("Floor placement");
                return;
            }
            Vector3 bedOffset = m_BedSpot switch
            {
                0 => new Vector3(.10f, .065f, .08f),
                1 => new Vector3(1.20f, .065f, .08f),
                _ => new Vector3(.65f, .065f, .61f)
            };
            m_PosePoint = m_PhotoBed.TransformPoint(bedOffset);
            m_PoseYaw = m_PhotoBed.eulerAngles.y;
            m_CompanionPose = m_BedSpot == 2 ? 1 : 3;
            ShowPhotoStatus(m_BedSpot == 0 ? "Bed · Left side" : m_BedSpot == 1 ? "Bed · Right side" : "Bed · Foot");
        }

        void ApplyCompanionPose()
        {
            var item = m_PosedCompanion;
            var rig = item.Animator;
            if (!rig || !rig.avatar) return;
            var actor = item.Guest.transform;
            bool reclined = m_CompanionPose >= 3;
            bool seated = m_CompanionPose == 1;
            bool kneeling = m_CompanionPose == 2;
            var pose = new HumanPose
            {
                bodyPosition = item.Pose.bodyPosition,
                bodyRotation = Quaternion.identity,
                muscles = new float[HumanTrait.MuscleCount]
            };
            var names = HumanTrait.MuscleName;
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                if (name.Contains("Arm Down-Up")) pose.muscles[i] = m_CompanionPose == 4 && name.StartsWith("Left") ? -.35f : -.77f;
                else if (name.Contains("Forearm Stretch")) pose.muscles[i] = seated || kneeling ? -.40f : -.13f;
                else if (name.Contains("Upper Leg Front-Back")) pose.muscles[i] = seated ? .7f : kneeling ? .10f : .03f;
                else if (name.Contains("Lower Leg Stretch")) pose.muscles[i] = seated ? -.63f : kneeling ? -.92f : -.06f;
                else if (name == "Spine Front-Back" && seated) pose.muscles[i] = .10f;
            }

            Quaternion facing = Quaternion.Euler(0f, m_PoseYaw, 0f);
            if (reclined)
            {
                float roll = m_CompanionPose == 4 ? 65f : 0f;
                facing *= Quaternion.AngleAxis(roll, Vector3.forward) * Quaternion.Euler(-90f, 0f, 0f);
            }
            actor.SetPositionAndRotation(m_PosePoint, facing);
            using (var handler = new HumanPoseHandler(rig.avatar, rig.transform)) handler.SetHumanPose(ref pose);

            var hips = rig.GetBoneTransform(HumanBodyBones.Hips);
            if (!hips) return;
            var left = rig.GetBoneTransform(kneeling ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.LeftFoot);
            var right = rig.GetBoneTransform(kneeling ? HumanBodyBones.RightLowerLeg : HumanBodyBones.RightFoot);
            float baseY = seated || reclined || !left || !right ? hips.position.y : Mathf.Min(left.position.y, right.position.y);
            float contact = seated && m_BedSpot < 0 ? .43f : seated || reclined ? .12f : .065f;
            Vector3 center = reclined || seated ? Vector3.ProjectOnPlane(m_PosePoint - hips.position, Vector3.up) : Vector3.zero;
            actor.position += center + Vector3.up * (m_PosePoint.y + m_PoseHeight + contact - baseY);
        }
    }
}
