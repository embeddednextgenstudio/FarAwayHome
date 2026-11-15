using UnityEngine;

namespace FarAwayHome.LivingWorld
{
    /// <summary>Named walking/social destination; place on navigable ground.</summary>
    public sealed class FAHLivingWorldZone : MonoBehaviour
    {
        public enum ZoneKind { Daytime, Nightlife, Social, Home }
        public ZoneKind Kind = ZoneKind.Daytime;
        [Min(.1f)] public float Radius = 2f;
        public bool AllowSocializing = true;
        public Transform Seat;
        public Vector3 SamplePoint(int seed)
        {
            var rng = new System.Random(seed);
            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
            float radius = Mathf.Sqrt((float)rng.NextDouble()) * Radius;
            return transform.position + new Vector3(Mathf.Cos(angle)*radius,0f,Mathf.Sin(angle)*radius);
        }
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Kind == ZoneKind.Nightlife ? Color.magenta : Kind == ZoneKind.Home ? Color.cyan : Color.green;
            Gizmos.DrawWireSphere(transform.position,Radius);
        }
    }
}
