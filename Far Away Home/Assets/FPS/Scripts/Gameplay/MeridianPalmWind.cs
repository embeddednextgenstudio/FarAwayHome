using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed class MeridianPalmWind : MonoBehaviour
    {
        static readonly Vector3 DefaultWind = new(1f, 0f, .25f);
        readonly List<Palm> palms = new();
        Transform[] bones;
        Matrix4x4[] bindPoses;
        MarsAtmosphereController atmosphere;

        readonly struct Palm
        {
            public readonly Transform Lower, Upper, Crown;
            public readonly Vector3 Base, Top;
            public readonly float Phase;

            public Palm(Transform lower, Transform upper, Transform crown, Vector3 start, Vector3 top, int seed)
            {
                Lower = lower;
                Upper = upper;
                Crown = crown;
                Base = start;
                Top = top;
                Phase = seed * 1.618f;
            }
        }

        internal void AddPalm(Vector3 start, Vector3 middle, Vector3 top, int seed)
        {
            var lower = Pivot(transform, "Palm base", start);
            var upper = Pivot(lower, "Upper trunk", middle - start);
            var crown = Pivot(upper, "Fronds", top - middle);
            palms.Add(new Palm(lower, upper, crown, start, top, seed));
        }

        static Transform Pivot(Transform parent, string name, Vector3 position)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = position;
            return joint;
        }

        internal void Skin(GameObject part, Mesh mesh, Material material, bool fronds)
        {
            if (bones == null)
            {
                bones = new Transform[palms.Count * 3 + 1];
                bindPoses = new Matrix4x4[bones.Length];
                bones[0] = transform;
                for (int i = 0; i < palms.Count; i++)
                {
                    bones[i * 3 + 1] = palms[i].Lower;
                    bones[i * 3 + 2] = palms[i].Upper;
                    bones[i * 3 + 3] = palms[i].Crown;
                }
                for (int i = 0; i < bones.Length; i++)
                    bindPoses[i] = bones[i].worldToLocalMatrix * transform.localToWorldMatrix;
            }

            var vertices = mesh.vertices;
            var weights = new BoneWeight[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 point = vertices[i];
                int index = NearestPalm(point);
                Palm palm = palms[index];
                int lower = index * 3 + 1;
                if (fronds)
                {
                    Vector3 radius = point - palm.Top;
                    radius.y = 0;
                    weights[i] = Blend(lower + 1, lower + 2, Ease(.18f, 2.85f, radius.magnitude));
                }
                else
                {
                    float height = Mathf.InverseLerp(palm.Base.y, palm.Top.y, point.y);
                    weights[i] = height < .55f
                        ? Blend(0, lower, Ease(.02f, .55f, height))
                        : Blend(lower, lower + 1, Ease(.55f, .98f, height));
                }
            }

            mesh.bindposes = bindPoses;
            mesh.boneWeights = weights;
            var renderer = part.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            renderer.bones = bones;
            renderer.rootBone = transform;
            renderer.quality = SkinQuality.Bone2;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var bounds = mesh.bounds;
            bounds.Expand(new Vector3(3f, 1.5f, 3f));
            renderer.localBounds = bounds;
        }

        int NearestPalm(Vector3 point)
        {
            float smallest = float.PositiveInfinity;
            int nearest = 0;
            for (int i = 0; i < palms.Count; i++)
            {
                Vector3 delta = point - palms[i].Base;
                float distance = delta.x * delta.x + delta.z * delta.z;
                if (distance >= smallest) continue;
                smallest = distance;
                nearest = i;
            }
            return nearest;
        }

        static float Ease(float from, float to, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        static BoneWeight Blend(int first, int second, float amount) => amount <= .5f
            ? new BoneWeight { boneIndex0 = first, weight0 = 1 - amount, boneIndex1 = second, weight1 = amount }
            : new BoneWeight { boneIndex0 = second, weight0 = amount, boneIndex1 = first, weight1 = 1 - amount };

        void Start() => atmosphere = FindAnyObjectByType<MarsAtmosphereController>();

        void LateUpdate()
        {
            Vector3 direction = atmosphere ? atmosphere.WindDirection : DefaultWind;
            var wind = transform.InverseTransformDirection(direction);
            wind.y = 0;
            if (wind.sqrMagnitude < .001f) wind = Vector3.right;
            wind.Normalize();
            Vector3 bend = Vector3.Cross(Vector3.up, wind);
            float strength = atmosphere ? Mathf.Clamp(atmosphere.WindSpeed / .18f, 0f, 1.75f) : 1f;
            float time = Time.time;
            foreach (var palm in palms)
            {
                float travel = Vector3.Dot(palm.Base, wind) * .075f;
                float gust = Mathf.PerlinNoise(time * .34f - travel, 2.8f);
                float sway = strength * (1.3f + 3.9f * gust + .85f * Mathf.Sin(time * 1.65f + palm.Phase));
                float side = strength * Mathf.Sin(time * 1.15f - travel + palm.Phase) * 1.1f;
                palm.Lower.localRotation = Quaternion.AngleAxis(sway * .38f, bend) *
                    Quaternion.AngleAxis(side * .5f, wind);
                palm.Upper.localRotation = Quaternion.AngleAxis(sway * .72f, bend) *
                    Quaternion.AngleAxis(side, wind);
                palm.Crown.localRotation = Quaternion.AngleAxis(strength * (2.1f * gust +
                    2.4f * Mathf.Sin(time * 3.9f + palm.Phase)), bend) *
                    Quaternion.AngleAxis(strength * 2.3f * Mathf.Sin(time * 5.2f - palm.Phase), wind);
            }
        }
    }
}
