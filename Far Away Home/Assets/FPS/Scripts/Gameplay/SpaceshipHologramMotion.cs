using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Lightweight, decorative hologram rotation and bobbing. No colliders or gameplay interaction.</summary>
    public sealed class SpaceshipHologramMotion : MonoBehaviour
    {
        public Vector3 DegreesPerSecond = new Vector3(0f, 12f, 0f);
        [Min(0f)] public float BobAmplitude = 0f;
        [Min(0f)] public float BobFrequency = .35f;
        public float PhaseOffset = 0f;

        Vector3 m_StartPosition;

        void Awake()
        {
            m_StartPosition = transform.localPosition;
        }

        void Update()
        {
            transform.Rotate(DegreesPerSecond * Time.deltaTime, Space.Self);
            if (BobAmplitude > 0f)
            {
                float wave = Mathf.Sin((Time.time * BobFrequency + PhaseOffset) * Mathf.PI * 2f);
                transform.localPosition = m_StartPosition + Vector3.up * (wave * BobAmplitude);
            }
        }
    }
}
