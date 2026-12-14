using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal enum SuiteExpression { None, Pleased, Affectionate, Wary, Skeptical }

    // One speaking turn. Bind after wardrobe changes and leave jaw rotation to lip sync.
    internal sealed class SuiteFace
    {
        sealed class Offset
        {
            public Transform Bone;
            public Vector3 Smile, Brow, Baseline, Result;
            public bool Applied;

            public void Restore()
            {
                // Animation may already have supplied a new pose this frame.
                if (Applied && Bone && (Bone.localPosition - Result).sqrMagnitude < 1e-12f)
                    Bone.localPosition = Baseline;
                Applied = false;
            }
        }

        readonly List<Offset> offsets = new List<Offset>();
        readonly SuiteExpression expression;
        readonly float start, duration;

        internal SuiteFace(Transform actor, SuiteExpression expression, float duration)
        {
            this.expression = expression;
            this.duration = duration;
            start = Time.unscaledTime;
            var bones = actor.GetComponentsInChildren<Transform>();
            Transform Find(string name) => System.Array.Find(bones, bone => bone.name == name);

            // Measure across the face so mirrored models widen their smile in the correct direction.
            void Pair(string left, string right, float lift, float spread, float brow = 0f)
            {
                var a = Find(left);
                var b = Find(right);
                if (!a || !b) return;
                Vector3 across = (a.position - b.position).normalized;
                Vector3 up = Vector3.ProjectOnPlane(actor.up, across).normalized;
                Add(a, across, 1f);
                Add(b, -across, expression == SuiteExpression.Skeptical ? -.48f : 1f);

                void Add(Transform bone, Vector3 outward, float accent)
                {
                    // Convert millimetres once into the animated parent's local space.
                    Vector3 Local(Vector3 delta) => bone.parent.InverseTransformVector(delta * .001f);
                    offsets.Add(new Offset
                    {
                        Bone = bone,
                        Smile = Local(up * lift + outward * spread),
                        Brow = Local((up - outward * .25f) * (brow * accent))
                    });
                }
            }

            if (Find("eyebrow_l"))
            {
                Pair("eyebrow_l", "eyebrow_r", 0, 0, 4);
                Pair("lip_up_2_l", "lip_up_2_r", 5, 2.4f);
                Pair("lip_up_1_l", "lip_up_1_r", 1.4f, .8f);
                Pair("lip_under_l", "lip_under_r", 2, 1.5f);
            }
            else
            {
                Pair("LeftEyebrowLow", "RightEyebrowLow", 0, 0, 3);
                Pair("LeftEyebrowMiddle", "RightEyebrowMiddle", 0, 0, 4);
                Pair("LeftEyebrowUp", "RightEyebrowUp", 0, 0, 2);
                Pair("LeftLips", "RightLips", 5, 2.4f);
                Pair("LeftCheek", "RightCheek", 2.5f, .5f);
            }
        }

        internal bool Apply(float mouth)
        {
            float elapsed = Time.unscaledTime - start;
            if (elapsed >= duration || offsets.Count == 0) return false;
            float t = elapsed / duration;
            float weight = Mathf.SmoothStep(0, 1, elapsed / .24f) *
                           Mathf.SmoothStep(0, 1, (duration - elapsed) / .32f);
            float settle = Mathf.SmoothStep(0, 1, (t - .52f) / .34f);
            float smile, brow;
            switch (expression)
            {
                case SuiteExpression.Pleased:
                    smile = .65f;
                    brow = Mathf.Lerp(.85f, .22f, t);
                    break;
                case SuiteExpression.Affectionate:
                    smile = Mathf.Lerp(.58f, 1f, Mathf.SmoothStep(0, 1, t * 1.7f));
                    brow = .28f;
                    break;
                case SuiteExpression.Wary:
                    smile = -.28f;
                    brow = Mathf.Lerp(-.45f, -.92f, settle);
                    break;
                case SuiteExpression.Skeptical:
                    smile = Mathf.Lerp(-.16f, .58f, settle);
                    brow = Mathf.Lerp(1f, .12f, settle);
                    break;
                default: return false;
            }

            // Ease the corners on open vowels without losing the underlying expression.
            smile *= 1f - .22f * mouth;
            foreach (var offset in offsets)
            {
                if (!offset.Bone) continue;
                offset.Restore();
                offset.Baseline = offset.Bone.localPosition;
                offset.Result = offset.Baseline + weight * (offset.Smile * smile + offset.Brow * brow);
                offset.Bone.localPosition = offset.Result;
                offset.Applied = true;
            }
            return true;
        }

        internal void Restore()
        {
            foreach (var offset in offsets) offset.Restore();
        }
    }
}
