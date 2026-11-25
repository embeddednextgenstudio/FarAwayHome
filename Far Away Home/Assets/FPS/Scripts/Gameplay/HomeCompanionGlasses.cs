using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class HomeCompanionGlasses
    {
        readonly Animator animator;
        readonly GameObject prefab;
        readonly bool scarf;
        HeadWearMount mount;
        Transform head;
        Renderer[] renderers;
        Material[][] materials;

        public HomeCompanionGlasses(Animator animator, GameObject prefab, bool scarf = false)
        {
            this.animator = animator;
            this.prefab = prefab;
            this.scarf = scarf;
        }

        public void Apply(bool visible, int layer, Material hologram)
        {
            if (!visible)
            {
                if (mount) mount.gameObject.SetActive(false);
                return;
            }
            if (!prefab || !animator || !animator.isHuman) return;
            Transform currentHead = animator.GetBoneTransform(HumanBodyBones.Head);
            if (!currentHead) return;

            if (!mount || head != currentHead)
            {
                if (mount)
                {
                    mount.gameObject.SetActive(false);
                    Object.Destroy(mount.gameObject);
                }
                head = currentHead;
                var instance = Object.Instantiate(prefab, head, false);
                instance.name = scarf ? "Designer Headscarf" : "Designer Glasses";
                mount = instance.AddComponent<HeadWearMount>();
                mount.Bind(animator, head, scarf, instance.transform.localScale);
                renderers = instance.GetComponentsInChildren<Renderer>(true);
                materials = new Material[renderers.Length][];
                for (int i = 0; i < renderers.Length; i++) materials[i] = renderers[i].sharedMaterials;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                if (!renderers[i]) continue;
                renderers[i].gameObject.layer = layer;
                var slots = (Material[])materials[i].Clone();
                if (hologram)
                    for (int slot = 0; slot < slots.Length; slot++) slots[slot] = hologram;
                renderers[i].sharedMaterials = slots;
            }
            mount.gameObject.SetActive(true);
            mount.Fit();
        }
    }

    [DefaultExecutionOrder(1500)]
    internal sealed class HeadWearMount : MonoBehaviour
    {
        const float AuthoredEyeSpan = .065f;
        Transform rig, head, leftEye, rightEye;
        Quaternion bindFacing;
        Vector3 prefabScale;
        bool scarf;

        internal void Bind(Animator animator, Transform headBone, bool isScarf, Vector3 authoredScale)
        {
            rig = animator.transform;
            head = headBone;
            scarf = isScarf;
            prefabScale = authoredScale;
            bindFacing = Quaternion.Inverse(head.rotation) * rig.rotation;
            leftEye = animator.GetBoneTransform(HumanBodyBones.LeftEye);
            rightEye = animator.GetBoneTransform(HumanBodyBones.RightEye);
            if (leftEye && rightEye) return;
            foreach (var bone in head.GetComponentsInChildren<Transform>(true))
            {
                string name = bone.name.ToLowerInvariant();
                if (!leftEye && (name == "l_eye" || name == "leye(fin)" || name == "eye.l" || name == "cc_base_l_eye")) leftEye = bone;
                if (!rightEye && (name == "r_eye" || name == "reye(fin)" || name == "eye.r" || name == "cc_base_r_eye")) rightEye = bone;
            }
        }

        void LateUpdate() => Fit();

        internal void Fit()
        {
            if (!head || !rig) return;
            float rigScale = Mathf.Max(.001f, rig.TransformVector(Vector3.up).magnitude);
            var facing = head.rotation * bindFacing;
            float eyeSpan = leftEye && rightEye ? Vector3.Distance(leftEye.position, rightEye.position) : 0f;
            bool reliableEyes = eyeSpan >= .034f * rigScale && eyeSpan <= .118f * rigScale;
            if (reliableEyes)
            {
                var across = (rightEye.position - leftEye.position).normalized;
                if (Vector3.Dot(across, facing * Vector3.right) < 0f) across = -across;
                var forward = Vector3.ProjectOnPlane(facing * Vector3.forward, across);
                if (forward.sqrMagnitude > .01f) facing = Quaternion.LookRotation(forward, Vector3.Cross(forward, across));
            }
            float fit = reliableEyes ? Mathf.Clamp(eyeSpan / AuthoredEyeSpan, .72f * rigScale, 1.35f * rigScale) : rigScale;
            Vector3 bridge = reliableEyes ? (leftEye.position + rightEye.position) * .5f :
                head.position + facing * (new Vector3(0f,.068f,.077f) * fit);
            transform.SetPositionAndRotation(bridge + (scarf ? Vector3.zero : facing * (new Vector3(0f,.003f,.028f) * fit)), facing);

            // FBX rigs may put unit conversion on the head or an ancestor. Convert each
            // mount axis to world metres after orienting it, including nonuniform scaling.
            Quaternion local = transform.localRotation;
            transform.localScale = new Vector3(
                prefabScale.x * fit / AxisLength(local * Vector3.right),
                prefabScale.y * fit / AxisLength(local * Vector3.up),
                prefabScale.z * fit / AxisLength(local * Vector3.forward));
        }

        float AxisLength(Vector3 axis) => Mathf.Max(.0001f, head.TransformVector(axis).magnitude);
    }
}
