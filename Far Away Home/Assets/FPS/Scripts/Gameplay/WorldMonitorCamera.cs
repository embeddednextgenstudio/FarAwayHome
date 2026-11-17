using UnityEngine;

namespace FarAwayHome.Gameplay
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class WorldMonitorCamera : MonoBehaviour
    {
        [SerializeField] Renderer[] displays;
        [SerializeField, Min(1f)] float viewingDistance = 34f;
        [SerializeField, Range(1f, 60f)] float refreshRate = 15f;

        readonly Plane[] frustumPlanes = new Plane[6];
        Camera feed;
        float nextRefresh;

        void Awake()
        {
            feed = GetComponent<Camera>();
            feed.enabled = false;
        }

        void LateUpdate()
        {
            feed.enabled = false;
            float now = Time.unscaledTime;
            if (now < nextRefresh || displays == null) return;

            var viewer = Camera.main;
            if (!viewer || viewer == feed || !viewer.isActiveAndEnabled) return;

            GeometryUtility.CalculateFrustumPlanes(viewer, frustumPlanes);
            float distanceSquared = viewingDistance * viewingDistance;
            foreach (var display in displays)
            {
                if (!display || !display.enabled || !display.gameObject.activeInHierarchy) continue;
                var bounds = display.bounds;
                if (bounds.SqrDistance(viewer.transform.position) > distanceSquared ||
                    !GeometryUtility.TestPlanesAABB(frustumPlanes, bounds)) continue;

                feed.enabled = true;
                nextRefresh = now + 1f / Mathf.Max(1f, refreshRate);
                return;
            }
        }

        void OnDisable()
        {
            if (feed) feed.enabled = false;
        }
    }
}
