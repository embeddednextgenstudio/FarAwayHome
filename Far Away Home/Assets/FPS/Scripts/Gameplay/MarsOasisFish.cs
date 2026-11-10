using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Decorative fish that swim below the CURRENT lake surface, even if the lake
    /// has been moved or rotated after generation.
    /// </summary>
    public sealed class MarsOasisFish : MonoBehaviour
    {
        public Vector3 PoolCenter;
        public float OrbitRadius = 3f;
        public float Speed = 0.65f;
        public float Phase;
        // Legacy fallback height used when no active water surface can be found.
        public float WaterHeight;

        [Tooltip("Optional override. Leave empty to find the active V4/V3 lake surface.")]
        public Transform WaterSurface;
        [Min(0.1f)] public float DepthBelowSurface = 0.65f;
        [Tooltip("Disabled by default: fish swim at a fixed depth without bobbing.")]
        public bool EnableVerticalSwimming = false;
        [Min(0f)] public float VerticalSwimAmplitude = 0.04f;

        void OnEnable() { FindWaterSurface(); }

        void FindWaterSurface()
        {
            if (WaterSurface != null && WaterSurface.gameObject.activeInHierarchy) return;
            WaterSurface = null;
            Transform pool = transform.parent;
            if (pool == null) return;
            Transform v4 = pool.Find("FAH Mars Lake V4 - Corrected/Water - controlled teal");
            Transform v3 = pool.Find("FAH Mars Lake V3/Irregular blue-green water");
            Transform original = pool.Find("Shallow water surface (decorative)");
            if (v4 != null && v4.gameObject.activeInHierarchy) WaterSurface = v4;
            else if (v3 != null && v3.gameObject.activeInHierarchy) WaterSurface = v3;
            else if (original != null && original.gameObject.activeInHierarchy) WaterSurface = original;
        }

        void Update()
        {
            if (WaterSurface == null || !WaterSurface.gameObject.activeInHierarchy)
                FindWaterSurface();

            float a = Phase + Time.time * Speed;
            Vector3 local = PoolCenter + new Vector3(Mathf.Cos(a) * OrbitRadius, 0f,
                Mathf.Sin(a) * OrbitRadius);
            Vector3 world = transform.parent != null
                ? transform.parent.TransformPoint(local) : local;

            if (WaterSurface != null)
            {
                // Transform a point on the water plane into world space, so moving
                // or rotating the water doesn't leave the fish behind.
                Vector3 onPlane = WaterSurface.InverseTransformPoint(world);
                onPlane.y = 0f;
                Vector3 surfacePoint = WaterSurface.TransformPoint(onPlane);
                Vector3 down = -WaterSurface.up.normalized;
                world = surfacePoint + down * DepthBelowSurface;
            }
            else
            {
                Vector3 fallback = local;
                fallback.y += WaterHeight;
                world = transform.parent != null
                    ? transform.parent.TransformPoint(fallback) : fallback;
            }

            if (EnableVerticalSwimming)
                world += Vector3.up * (Mathf.Sin(Time.time * 1.1f + Phase) * VerticalSwimAmplitude);

            transform.position = world;
            Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a))
                * (Speed < 0f ? -1f : 1f);
            Vector3 direction = transform.parent != null
                ? transform.parent.TransformDirection(tangent) : tangent;
            if (direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }
    }
}
