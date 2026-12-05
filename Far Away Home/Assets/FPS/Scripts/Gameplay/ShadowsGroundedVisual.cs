using UnityEngine;
using System.Collections.Generic;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(220)]
    internal sealed class ShadowsGroundedVisual : MonoBehaviour
    {
        Transform visual, neck;
        CompanionAudioLipSync speech;
        Quaternion lastHeadPose = Quaternion.identity, lastHeadOffset = Quaternion.identity;
        bool posedHead;
        SkinnedMeshRenderer[] shoes;
        Mesh baked;
        readonly List<Vector3> vertices = new();
        float baseY, correction, refreshAfter;

        internal void Bind(Transform rig)
        {
            visual = rig;
            baseY = rig.localPosition.y;
            var animator = rig.GetComponentInChildren<Animator>();
            if (animator && animator.isHuman)
                neck = animator.GetBoneTransform(HumanBodyBones.Head);
            var found = new List<SkinnedMeshRenderer>();
            foreach (var renderer in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (renderer.name.Contains("shoe", System.StringComparison.OrdinalIgnoreCase) ||
                    (renderer.sharedMesh && renderer.sharedMesh.name.Contains("shoe", System.StringComparison.OrdinalIgnoreCase)))
                    found.Add(renderer);
            shoes = found.ToArray();
            baked = new Mesh { name = "Mission foot contact sample" };
        }

        void LateUpdate()
        {
            TickSpeakingPose();
            if (!visual || shoes == null || shoes.Length == 0) return;
            if (Time.unscaledTime >= refreshAfter)
            {
                refreshAfter = Time.unscaledTime + .075f;
                float bottom = float.PositiveInfinity;
                foreach (var shoe in shoes)
                {
                    if (!shoe || !shoe.enabled) continue;
                    shoe.BakeMesh(baked);
                    baked.GetVertices(vertices);
                    foreach (var point in vertices)
                        bottom = Mathf.Min(bottom, shoe.transform.TransformPoint(point).y);
                }
                if (!float.IsInfinity(bottom))
                {
                    float existingOffset = visual.localPosition.y - baseY;
                    correction = Mathf.Clamp(existingOffset + transform.position.y - bottom + .018f, -.75f, .4f);
                }
            }
            Vector3 local = visual.localPosition;
            local.y = Mathf.Lerp(local.y, baseY + correction, 1f - Mathf.Exp(-Time.deltaTime * 18f));
            visual.localPosition = local;
        }

        void TickSpeakingPose()
        {
            if (!neck) return;
            if (!speech) speech = GetComponent<CompanionAudioLipSync>();
            Quaternion neutral = neck.localRotation;
            if (posedHead && Quaternion.Angle(neutral, lastHeadPose) < .02f)
                neutral *= Quaternion.Inverse(lastHeadOffset);
            float amount = speech ? speech.MouthAmount : 0f;
            lastHeadOffset = Quaternion.Euler(amount * Mathf.Sin(Time.time * 4.1f) * 4.2f,
                amount * Mathf.Sin(Time.time * 2.8f) * 3f, 0f);
            lastHeadPose = neutral * lastHeadOffset;
            neck.localRotation = lastHeadPose;
            posedHead = true;
        }

        void OnDestroy()
        {
            if (baked) Destroy(baked);
        }
    }
}