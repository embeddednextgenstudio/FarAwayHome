using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class InvasionTransportAsset : ScriptableObject
    {
        [SerializeField] FAHHoverbike tandem;

        public static Transform BuildTandemShell(FAHHoverbike prefab, Transform parent, string label)
        {
            var root = new GameObject(label).transform;
            root.SetParent(parent, false);
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var source) || !source.enabled) continue;
                var part = new GameObject(filter.name).transform;
                part.SetParent(root, false);
                part.SetLocalPositionAndRotation(prefab.transform.InverseTransformPoint(filter.transform.position),
                    Quaternion.Inverse(prefab.transform.rotation) * filter.transform.rotation);
                var scale = prefab.transform.lossyScale;
                var partScale = filter.transform.lossyScale;
                part.localScale = new Vector3(partScale.x / scale.x, partScale.y / scale.y, partScale.z / scale.z);
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
            }
            return root;
        }

        internal static VehicleSeatPose CopySeat(FAHHoverbike prefab, VehicleSeatPose pose, Transform shell)
        {
            if (!pose.Seat) return pose;
            var seat = new GameObject(pose.Seat.name).transform;
            seat.SetParent(shell, false);
            seat.SetLocalPositionAndRotation(prefab.transform.InverseTransformPoint(pose.Seat.position),
                Quaternion.Inverse(prefab.transform.rotation) * pose.Seat.rotation);
            pose.Seat = seat;
            return pose;
        }

        public static FAHHoverbike LoadTandem()
        {
            var asset = Resources.Load<InvasionTransportAsset>("WorldAdditions/InvasionTransport");
            return asset ? asset.tandem : null;
        }
    }

    [DefaultExecutionOrder(800)]
    internal sealed class EnemyHovercraftSeat : MonoBehaviour
    {
        VehicleSeatPose pose;
        Animator rig;
        Transform hips;
        bool posed;

        internal void Bind(VehicleSeatPose seat)
        {
            pose = seat;
            transform.SetParent(seat.Seat, true);
            posed = false;
        }

        void LateUpdate()
        {
            if (!pose.Seat) return;
            if (!posed || !hips || (rig && rig.enabled)) ApplySeat();
            if (hips) transform.position += pose.Seat.position - hips.position;
        }

        void ApplySeat()
        {
            rig = GetComponentInChildren<Animator>(true);
            if (!rig || !rig.avatar || !rig.avatar.isValid || !rig.isHuman) return;
            if (!rig.hasTransformHierarchy) AnimatorUtility.DeoptimizeTransformHierarchy(rig.gameObject);
            rig.applyRootMotion = false;
            if (!posed)
            {
                rig.enabled = true;
                rig.Rebind();
                rig.Update(0f);
            }
            hips = rig.GetBoneTransform(HumanBodyBones.Hips);
            posed = new MountedVehicleCrew().ApplyPose(rig, transform, pose, restoreOnExit: true);
        }
    }

}
