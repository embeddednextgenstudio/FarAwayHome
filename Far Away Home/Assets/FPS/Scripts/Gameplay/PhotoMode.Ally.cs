using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class PhotoMode
    {
        static readonly string[] AllyPoses = { "Relaxed", "Portrait", "Hero", "Wave", "Thoughtful", "Action ready" };
        static readonly string[] AllyExpressions = { "Neutral", "Smile", "Grin", "Surprised", "Focused", "Skeptical" };
        bool m_AllyEditorOpen;
        int m_EditedAlly;
        readonly RaycastHit[] m_AllyFloorHits = new RaycastHit[16];

        sealed class PortraitFace
        {
            readonly List<(Transform Bone, Vector3 Position, Quaternion Rotation, int Role)> bones = new();

            public PortraitFace(Animator animator)
            {
                foreach (var bone in animator.GetComponentsInChildren<Transform>(true))
                {
                    string name = bone.name.ToLowerInvariant();
                    if (name is "jaw" or "jaw_master") Add(bone, 0);
                    else if (name is "eyebrow_l" or "eyebrow_r" or "brow_inner.l" or "brow_inner.r") Add(bone, 1);
                    else if (name is "lip_up_2_l" or "lip_under_l" or "mouth_corner.l") Add(bone, 2);
                    else if (name is "lip_up_2_r" or "lip_under_r" or "mouth_corner.r") Add(bone, 3);
                }
                var jaw = animator.GetBoneTransform(HumanBodyBones.Jaw);
                if (jaw && !bones.Exists(entry => entry.Role == 0)) Add(jaw, 0);
            }

            void Add(Transform bone, int role) => bones.Add((bone, bone.localPosition, bone.localRotation, role));

            public void Restore()
            {
                foreach (var (bone, position, rotation, _) in bones)
                {
                    if (!bone) continue;
                    bone.SetLocalPositionAndRotation(position, rotation);
                }
            }

            public void Apply(int expression, Animator animator)
            {
                Restore();
                var (jaw, brow, lift, spread) = expression switch
                {
                    1 => (2f, .001f, .006f, .004f),
                    2 => (6f, .003f, .010f, .007f),
                    3 => (15f, .009f, -.002f, -.002f),
                    4 => (0f, -.005f, -.003f, -.001f),
                    5 => (0f, .004f, -.004f, 0f),
                    _ => (0f, 0f, 0f, 0f)
                };
                var root = animator.transform;
                foreach (var (bone, position, rotation, role) in bones)
                {
                    if (!bone || !bone.parent) continue;
                    if (role == 0)
                    {
                        Vector3 axis = bone.parent.InverseTransformDirection(root.right);
                        bone.localRotation = Quaternion.AngleAxis(jaw, axis) * rotation;
                    }
                    else
                    {
                        float vertical = role == 1 ? brow : lift;
                        float lateral = role == 2 ? -spread : role == 3 ? spread : 0f;
                        bone.localPosition = position + bone.parent.InverseTransformVector(root.up * vertical + root.right * lateral);
                    }
                }
            }
        }

        static bool CanStageAlly(CompanionBedSleep ally, out Animator animator)
        {
            animator = ally.GetComponent<Animator>();
            return ally.isActiveAndEnabled && !ally.VehicleSeated && !ally.IsSeparated &&
                ally.IsPhotoAvailable && animator && animator.avatar && animator.avatar.isValid && animator.isHuman &&
                ally.TryGetComponent<Unity.FPS.Game.Health>(out var health) && health.CurrentHealth > 0f;
        }

        void ToggleAllyEditor()
        {
            if (m_AllyEditorOpen) { m_AllyEditorOpen = false; return; }
            if (m_MountedCamera || !m_Player)
            {
                ShowPhotoStatus("Ally controls are available on foot.");
                return;
            }

            if (m_GroupGuests.Count == 0)
            {
                CompanionBedSleep nearest = null;
                Animator animator = null;
                float distance = 144f;
                foreach (var ally in FindObjectsByType<CompanionBedSleep>())
                {
                    float squared = (ally.transform.position - m_Player.transform.position).sqrMagnitude;
                    if (squared >= distance || !CanStageAlly(ally, out var candidate)) continue;
                    nearest = ally;
                    animator = candidate;
                    distance = squared;
                }
                if (!nearest) { ShowPhotoStatus("Move within 12 m of an ally, then open Ally controls."); return; }
                StageGuest(nearest, animator, FindGroupFloor(nearest.transform.position), nearest.transform.rotation);
            }

            m_EditedAlly = Mathf.Clamp(m_EditedAlly, 0, m_GroupGuests.Count - 1);
            m_AllyEditorOpen = true;
        }

        void UpdateAllyEditor(Keyboard keys, Gamepad pad)
        {
            if (m_GroupGuests.Count == 0) { m_AllyEditorOpen = false; return; }
            if (keys?.backspaceKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true)
            {
                ClearGroup();
                ShowPhotoStatus("Ally staging cleared.");
                return;
            }

            if (keys?.tabKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true)
                m_EditedAlly = (m_EditedAlly + 1) % m_GroupGuests.Count;
            var item = m_GroupGuests[m_EditedAlly];
            if (!item.Guest || !item.Animator) return;
            bool nextPose = keys?.digit1Key.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true;
            bool nextExpression = keys?.digit2Key.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true;
            if (nextPose)
            {
                item.PoseIndex = (item.PoseIndex + 1) % AllyPoses.Length;
                ApplyAllyPose(item);
            }
            if (nextExpression)
            {
                item.ExpressionIndex = (item.ExpressionIndex + 1) % AllyExpressions.Length;
                item.Face.Apply(item.ExpressionIndex, item.Animator);
            }

            Vector2 move = pad?.leftStick.ReadValue() ?? Vector2.zero;
            float turn = 0f;
            if (keys != null)
            {
                move.x += (keys.rightArrowKey.isPressed ? 1f : 0f) - (keys.leftArrowKey.isPressed ? 1f : 0f);
                move.y += (keys.upArrowKey.isPressed ? 1f : 0f) - (keys.downArrowKey.isPressed ? 1f : 0f);
                turn += (keys.eKey.isPressed ? 1f : 0f) - (keys.qKey.isPressed ? 1f : 0f);
            }
            if (pad != null) turn += pad.rightShoulder.ReadValue() - pad.leftShoulder.ReadValue();
            float dt = Mathf.Min(.06f, Time.unscaledDeltaTime);
            var actor = item.Guest.transform;
            if (Mathf.Abs(turn) > .01f) actor.Rotate(Vector3.up, turn * dt * 90f, Space.World);
            if (move.sqrMagnitude < .01f) return;
            move = Vector2.ClampMagnitude(move, 1f);
            var facing = Quaternion.Euler(0f, m_Yaw, 0f);
            Vector3 point = item.Floor + facing * new Vector3(move.x, 0f, move.y) * (1.35f * dt);
            if ((point - item.StagingOrigin).sqrMagnitude > 64f || !TryMoveAllyToFloor(item, ref point)) return;
            item.Floor = point;
            AlignAllyFeet(item);
        }

        bool TryMoveAllyToFloor(GroupGuest item, ref Vector3 point)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * .32f, Vector3.down, m_AllyFloorHits, .77f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = m_AllyFloorHits[i];
                if (hit.distance >= nearest || hit.normal.y < .45f || hit.transform.IsChildOf(m_Player.transform) ||
                    hit.transform.GetComponentInParent<CompanionBedSleep>()) continue;
                nearest = hit.distance;
                point.y = hit.point.y + .025f;
            }
            return !float.IsPositiveInfinity(nearest) && ClearGroupSpot(point, item.Guest);
        }

        static void ApplyAllyPose(GroupGuest item)
        {
            var neutral = new HumanPose
            {
                bodyPosition = item.Pose.bodyPosition, bodyRotation = Quaternion.identity,
                muscles = new float[HumanTrait.MuscleCount]
            };
            var names = HumanTrait.MuscleName;
            for (int i = 0; i < names.Length; i++)
            {
                bool right = names[i].StartsWith("Right ", StringComparison.Ordinal);
                neutral.muscles[i] = names[i] switch
                {
                    "Head Tilt Left-Right" => item.PoseIndex is 1 or 4 ? .27f : 0f,
                    "Head Turn Left-Right" => item.PoseIndex == 1 ? -.23f : 0f,
                    "Chest Twist Left-Right" => item.PoseIndex is 1 or 5 ? .27f : 0f,
                    "Spine Front-Back" => item.PoseIndex == 5 ? .22f : item.PoseIndex == 2 ? -.15f : 0f,
                    _ when names[i].EndsWith("Arm Down-Up", StringComparison.Ordinal) =>
                        item.PoseIndex == 3 && right ? .68f : item.PoseIndex is 2 or 5 ? -.51f : -.74f,
                    _ when names[i].EndsWith("Arm Front-Back", StringComparison.Ordinal) =>
                        item.PoseIndex == 4 && right ? .65f : item.PoseIndex == 5 ? .53f : 0f,
                    _ when names[i].EndsWith("Forearm Stretch", StringComparison.Ordinal) =>
                        item.PoseIndex switch { 2 => -.62f, 3 or 4 when right => -.83f, 5 => -.53f, _ => -.10f },
                    _ when names[i].EndsWith("Leg Front-Back", StringComparison.Ordinal) && names[i].Contains("Upper") =>
                        item.PoseIndex == 5 ? (right ? .23f : -.18f) : 0f,
                    _ => 0f
                };
            }

            using var handler = new HumanPoseHandler(item.Animator.avatar, item.Animator.transform);
            handler.SetHumanPose(ref neutral);
            AlignAllyFeet(item);
            item.Face.Apply(item.ExpressionIndex, item.Animator);
        }

        static void AlignAllyFeet(GroupGuest item)
        {
            var actor = item.Guest.transform;
            actor.position = item.Floor;
            var left = item.Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var right = item.Animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (left && right) actor.position += Vector3.up * (item.Floor.y + .067f - Mathf.Min(left.position.y, right.position.y));
        }

        string AllyEditorHelp()
        {
            var item = m_GroupGuests[m_EditedAlly];
            if (!item.Guest) return "Ally unavailable    K / D-pad Right · Close";
            return $"{item.Guest.CompanionName}    1 / X · Pose: {AllyPoses[item.PoseIndex]}    2 / Y · Face: {AllyExpressions[item.ExpressionIndex]}\n" +
                "Arrows / left stick · Move ally    Q, E / bumpers · Rotate    Tab / D-pad Left · Next ally\n" +
                "Click / A · Photo    Backspace / D-pad Down · Clear    K / D-pad Right · Back to camera";
        }
    }
}
