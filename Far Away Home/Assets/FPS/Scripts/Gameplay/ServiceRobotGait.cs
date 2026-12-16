using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class ServiceRobotGait
    {
        sealed class Foot
        {
            internal readonly CompanionRinseMotion.Limb Leg;
            internal readonly Vector3 Offset;
            internal readonly Quaternion Rest;
            internal Vector3 Planted, Goal;
            internal Quaternion Rotation, GoalRotation;
            internal float Time;

            internal Foot(Transform root, Transform thigh, Transform shin, Transform ankle)
            {
                Leg = new CompanionRinseMotion.Limb(thigh, shin, ankle);
                Offset = root.InverseTransformPoint(ankle.position);
                Rest = Quaternion.Inverse(root.rotation) * ankle.rotation;
            }
        }

        readonly Transform root;
        readonly Foot left, right;
        Foot stepping;
        bool planted;
        const float Duration = .28f;

        internal ServiceRobotGait(Transform root, Transform leftThigh, Transform leftShin, Transform leftAnkle,
            Transform rightThigh, Transform rightShin, Transform rightAnkle)
        {
            this.root = root;
            left = new Foot(root, leftThigh, leftShin, leftAnkle);
            right = new Foot(root, rightThigh, rightShin, rightAnkle);
        }

        internal float Update(Vector3 velocity, bool grounded)
        {
            left.Leg.Restore();
            right.Leg.Restore();
            if (!grounded)
            {
                stepping = null;
                planted = false;
                return 0f;
            }
            if (!planted)
            {
                SetDown(left);
                SetDown(right);
                planted = true;
            }

            Vector3 lead = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(velocity, Vector3.up) * .17f, .29f);
            if (stepping == null)
            {
                Vector3 leftGoal = FindPlacement(left, lead);
                Vector3 rightGoal = FindPlacement(right, lead);
                float leftDrift = (left.Planted - leftGoal).sqrMagnitude;
                float rightDrift = (right.Planted - rightGoal).sqrMagnitude;
                float limit = lead.sqrMagnitude > .018f ? .26f : .095f;
                if (Mathf.Max(leftDrift, rightDrift) > limit * limit)
                {
                    stepping = leftDrift >= rightDrift ? left : right;
                    stepping.Goal = stepping == left ? leftGoal : rightGoal;
                    stepping.GoalRotation = root.rotation * stepping.Rest;
                    stepping.Time = 0f;
                }
            }

            float swing = 0f;
            Foot moving = stepping;
            if (stepping != null)
            {
                stepping.Time += Time.deltaTime;
                float t = Mathf.Clamp01(stepping.Time / Duration);
                Solve(stepping, StepPosition(stepping.Planted, stepping.Goal, t),
                    Quaternion.Slerp(stepping.Rotation, stepping.GoalRotation, Mathf.SmoothStep(0f, 1f, t)));
                swing = (stepping == left ? 1f : -1f) * Mathf.Sin(t * Mathf.PI) * 11f;
                if (t >= 1f)
                {
                    stepping.Planted = stepping.Goal;
                    stepping.Rotation = stepping.GoalRotation;
                    stepping = null;
                }
            }
            if (moving != left) Solve(left, left.Planted, left.Rotation);
            if (moving != right) Solve(right, right.Planted, right.Rotation);
            return swing;
        }

        void SetDown(Foot foot)
        {
            foot.Planted = FindPlacement(foot, Vector3.zero);
            foot.Rotation = root.rotation * foot.Rest;
        }

        Vector3 FindPlacement(Foot foot, Vector3 lead)
        {
            Vector3 point = root.TransformPoint(foot.Offset) + lead;
            var probe = new Vector3(point.x, root.position.y, point.z);
            if (CityStreet.LocalGround(root, probe, .32f, .43f, out var surface))
                point.y += surface.y - root.position.y;
            return point;
        }

        void Solve(Foot foot, Vector3 goal, Quaternion rotation)
        {
            Vector3 bend = foot.Leg.Lower.Bone.position - foot.Leg.Upper.Bone.position;
            foot.Leg.Reach(goal, bend, preferPole: true, endOrientation: rotation);
        }

        internal static Vector3 StepPosition(Vector3 start, Vector3 end, float t) =>
            Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t)) +
            Vector3.up * (Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * .125f);
    }
}
