using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Subtle decorative water movement; never moves colliders or changes terrain.</summary>
    public sealed class MarsLakeWaterMotion : MonoBehaviour
    {
        public float BobAmplitude = 0.035f;
        public float BobFrequency = 0.55f;
        Vector3 startPosition;
        void OnEnable() { startPosition = transform.localPosition; }
        void Update()
        {
            Vector3 p = startPosition;
            p.y += Mathf.Sin(Time.time * BobFrequency * Mathf.PI * 2f) * BobAmplitude;
            transform.localPosition = p;
        }
    }
}
