using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Simple low-cost decorative fish orbiting inside a generated oasis pool.</summary>
    public sealed class MarsOasisFish : MonoBehaviour
    {
        public Vector3 PoolCenter;
        public float OrbitRadius = 3f;
        public float Speed = 0.65f;
        public float Phase;
        public float WaterHeight;
        void Update()
        {
            float a = Phase + Time.time * Speed;
            Vector3 p = PoolCenter + new Vector3(Mathf.Cos(a) * OrbitRadius,
                WaterHeight + Mathf.Sin(Time.time * 2.3f + Phase) * .09f,
                Mathf.Sin(a) * OrbitRadius);
            transform.localPosition = p;
            Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
            if (tangent.sqrMagnitude > .01f) transform.localRotation = Quaternion.LookRotation(tangent);
        }
    }
}
