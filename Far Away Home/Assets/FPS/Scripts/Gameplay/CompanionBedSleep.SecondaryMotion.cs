using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class CompanionBedSleep
    {
        readonly Dictionary<SkinnedMeshRenderer, HipSkin> hipSkins = new();
        SoftTissueSpring chestLeft, chestRight, hipLeft, hipRight;
        Transform motionPelvis;

        void InitializeSecondaryMotion()
        {
            if (!MaximeVoice.IsMaxime(this) || m_UmaWardrobe || !m_Animator ||
                !m_Animator.avatar || !m_Animator.avatar.isValid || !m_Animator.isHuman) return;
            foreach (var bone in m_Animator.GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == "breast_l") chestLeft = new SoftTissueSpring(bone, null, 3.8f, .036f);
                if (bone.name == "breast_r") chestRight = new SoftTissueSpring(bone, null, 3.8f, .036f);
            }

            motionPelvis = m_Animator.GetBoneTransform(HumanBodyBones.Hips);
            var leftLeg = m_Animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            var rightLeg = m_Animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            if (!motionPelvis || !leftLeg || !rightLeg || !BaseLayerLowerBody) return;
            hipLeft = CreateHipSpring("Left hip secondary motion", leftLeg);
            hipRight = CreateHipSpring("Right hip secondary motion", rightLeg);
            AddHipSkin(HomePants as SkinnedMeshRenderer);
            AddHipSkin(BaseLayerLowerBody);
            AddHipSkin(fittedLingerie);
        }

        SoftTissueSpring CreateHipSpring(string label, Transform leg)
        {
            var bone = new GameObject(label).transform;
            bone.SetParent(motionPelvis, false);
            return new SoftTissueSpring(bone, leg, 3.1f, .032f);
        }

        void AddHipSkin(SkinnedMeshRenderer renderer)
        {
            if (hipLeft == null || !renderer || !renderer.sharedMesh || !renderer.sharedMesh.isReadable ||
                hipSkins.ContainsKey(renderer)) return;

            var source = renderer.sharedMesh;
            var bones = renderer.bones;
            var bindPoses = source.bindposes;
            int pelvisIndex = Array.IndexOf(bones, motionPelvis);
            if (pelvisIndex < 0 || bones.Length != bindPoses.Length) return;

            var points = source.vertices;
            var weights = source.boneWeights;
            if (points.Length != weights.Length) return;
            // Both garment renderers are under the model root. Classify their bind vertices in the fitted body's space.
            var toBody = BaseLayerLowerBody.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            var influences = new List<(int Bone, float Weight)>(5);
            Predicate<(int Bone, float Weight)> canTransfer = entry => entry.Bone == pelvisIndex && entry.Weight > .04f;
            int left = bones.Length, right = left + 1;
            bool changed = false;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 point = toBody.MultiplyPoint3x4(points[i]);
                float x = (Mathf.Abs(point.x) - .087f) / .132f;
                float y = (point.y - 1.095f) / .145f;
                float z = (point.z + .145f) / .117f;
                float falloff = Mathf.Clamp01(1f - (x * x + y * y + z * z));
                if (falloff < .04f) continue;

                var weight = weights[i];
                influences.Clear();
                influences.Add((weight.boneIndex0, weight.weight0));
                influences.Add((weight.boneIndex1, weight.weight1));
                influences.Add((weight.boneIndex2, weight.weight2));
                influences.Add((weight.boneIndex3, weight.weight3));
                int sourceSlot = influences.FindIndex(canTransfer);
                if (sourceSlot < 0) continue;

                var original = influences[sourceSlot];
                float spring = original.Weight * Mathf.SmoothStep(0f, .88f, falloff);
                if (spring < .015f || spring < weight.weight3) continue;
                influences[sourceSlot] = (pelvisIndex, original.Weight - spring);
                influences.Add((point.x < 0f ? left : right, spring));
                influences.Sort((a, b) => b.Weight.CompareTo(a.Weight));
                var a = influences[0];
                var b = influences[1];
                var c = influences[2];
                var d = influences[3];
                float total = a.Weight + b.Weight + c.Weight + d.Weight;
                weights[i] = new BoneWeight
                {
                    boneIndex0 = a.Bone, boneIndex1 = b.Bone, boneIndex2 = c.Bone, boneIndex3 = d.Bone,
                    weight0 = a.Weight / total, weight1 = b.Weight / total, weight2 = c.Weight / total, weight3 = d.Weight / total
                };
                changed = true;
            }
            if (!changed) return;

            // The spring bones start at the pelvis origin, so they share its bind pose.
            var posed = Instantiate(source);
            posed.name = source.name;
            posed.bindposes = new List<Matrix4x4>(bindPoses) { bindPoses[pelvisIndex], bindPoses[pelvisIndex] }.ToArray();
            posed.boneWeights = weights;
            hipSkins.Add(renderer, new HipSkin(source, bones, posed));
            renderer.bones = new List<Transform>(bones) { hipLeft.Bone, hipRight.Bone }.ToArray();
            renderer.sharedMesh = posed;
        }

        Mesh OriginalHipMesh(SkinnedMeshRenderer renderer) =>
            hipSkins.TryGetValue(renderer, out var skin) ? skin.Source : renderer.sharedMesh;

        Transform[] OriginalHipBones(SkinnedMeshRenderer renderer) =>
            hipSkins.TryGetValue(renderer, out var skin) ? skin.Bones : renderer.bones;

        void TickSecondaryMotion()
        {
            float delta = Time.deltaTime;
            if (delta <= 0f) return;
            if (VehicleSeated || IsSeparated || !m_Animator || !m_Animator.isActiveAndEnabled)
            {
                ResetSecondaryMotion();
                return;
            }
            bool fitted = fittedLingerie && fittedLingerie.enabled;
            float chestResponse = fitted ? .72f : .32f;
            float hipResponse = fitted ? .61f : .32f;
            chestLeft?.Tick(delta, chestResponse);
            chestRight?.Tick(delta, chestResponse);
            hipLeft?.Tick(delta, hipResponse);
            hipRight?.Tick(delta, hipResponse);
        }

        void ResetSecondaryMotion()
        {
            chestLeft?.Reset();
            chestRight?.Reset();
            hipLeft?.Reset();
            hipRight?.Reset();
        }

        void DisposeSecondaryMotion()
        {
            foreach (var pair in hipSkins)
            {
                var skin = pair.Value;
                if (pair.Key && pair.Key.sharedMesh == skin.Posed)
                {
                    pair.Key.sharedMesh = skin.Source;
                    pair.Key.bones = skin.Bones;
                }
                Destroy(skin.Posed);
            }
            hipSkins.Clear();
            if (hipLeft?.Bone) Destroy(hipLeft.Bone.gameObject);
            if (hipRight?.Bone) Destroy(hipRight.Bone.gameObject);
        }

        readonly struct HipSkin
        {
            public readonly Mesh Source, Posed;
            public readonly Transform[] Bones;

            public HipSkin(Mesh source, Transform[] bones, Mesh posed)
            {
                Source = source;
                Bones = bones;
                Posed = posed;
            }
        }

        sealed class SoftTissueSpring
        {
            public readonly Transform Bone;
            readonly Transform driver;
            readonly float frequency, travel;
            Vector3 basePosition, lastApplied, lastAnchor, anchorVelocity, offset, velocity;
            bool sampled, applied;

            public SoftTissueSpring(Transform bone, Transform driver, float frequency, float travel)
            {
                Bone = bone;
                this.driver = driver;
                this.frequency = frequency;
                this.travel = travel;
            }

            public void Tick(float delta, float response)
            {
                RemoveOffset();
                var parent = Bone.parent;
                if (!parent) return;
                basePosition = Bone.localPosition;
                Vector3 anchor = parent.TransformPoint(basePosition);
                if (driver) anchor = Vector3.Lerp(anchor, driver.position, .19f);
                if (!sampled || delta > .1f || (anchor - lastAnchor).sqrMagnitude > .45f)
                {
                    Reset();
                    lastAnchor = anchor;
                    sampled = true;
                    return;
                }

                Vector3 nextVelocity = (anchor - lastAnchor) / delta;
                nextVelocity = Vector3.Lerp(anchorVelocity, nextVelocity, 1f - Mathf.Exp(-21f * delta));
                Vector3 impulse = Vector3.ClampMagnitude((anchorVelocity - nextVelocity) * response, 1.3f);
                lastAnchor = anchor;
                anchorVelocity = nextVelocity;
                velocity += impulse;

                float omega = 2f * Mathf.PI * frequency;
                int steps = Mathf.CeilToInt(delta / .008f);
                float step = delta / steps;
                for (int i = 0; i < steps; i++)
                {
                    velocity -= (offset * (omega * omega) + velocity * (.73f * omega)) * step;
                    offset += velocity * step;
                }
                if (offset.sqrMagnitude > travel * travel)
                {
                    offset = offset.normalized * travel;
                    velocity -= Vector3.Project(velocity, offset);
                }
                Bone.localPosition = lastApplied = basePosition + parent.InverseTransformVector(offset);
                applied = true;
            }

            public void Reset()
            {
                RemoveOffset();
                sampled = false;
                anchorVelocity = offset = velocity = Vector3.zero;
            }

            void RemoveOffset()
            {
                // If the Animator supplied a fresh pose, its value is already the new baseline.
                if (applied && Bone && (Bone.localPosition - lastApplied).sqrMagnitude < 1e-10f)
                    Bone.localPosition = basePosition;
                applied = false;
            }
        }
    }
}
