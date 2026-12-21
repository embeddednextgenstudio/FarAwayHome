using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Cheap distance culling for static, combined Mars detail chunks.</summary>
    public sealed class MarsDetailDistanceCulling : MonoBehaviour
    {
        [Min(30f)] public float VisibleDistance = 240f;
        [Min(.1f)] public float CheckInterval = .75f;
        public MeshRenderer[] Chunks;
        float nextCheck;
        Transform viewer;

        void Update()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + Mathf.Max(.1f, CheckInterval);
            if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
            if (viewer == null || Chunks == null) return;
            Vector3 position = viewer.position;
            float range=FAHQuality.Enabled ? Mathf.Min(VisibleDistance,FAHQuality.Current.Limits.detailRange*2f) : VisibleDistance;
            float maxDistance2 = range*range;
            foreach (MeshRenderer renderer in Chunks)
            {
                if (renderer == null) continue;
                Vector3 nearest = renderer.bounds.ClosestPoint(position);
                float dx = nearest.x - position.x;
                float dz = nearest.z - position.z;
                float dy = nearest.y - position.y;
                bool visible = dx * dx + dz * dz + dy*dy <= maxDistance2;
                if (renderer.enabled != visible) renderer.enabled = visible;
            }
        }

        void OnDisable()
        {
            if (Chunks == null) return;
            foreach (MeshRenderer renderer in Chunks)
                if (renderer != null) renderer.enabled = true;
        }
    }
}
