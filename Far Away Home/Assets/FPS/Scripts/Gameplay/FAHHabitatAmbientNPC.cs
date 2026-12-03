using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Decorative independent NPC idle. No player reference, AI controller or physics.</summary>
    public sealed class FAHHabitatAmbientNPC : MonoBehaviour
    {
        public float TurnAmplitude = 12f;
        public float TurnSpeed = .45f;
        public float IdleBob = .018f;
        Vector3 basePosition;
        Quaternion baseRotation;
        float phase;
        void Awake()
        {
            basePosition = transform.localPosition;
            baseRotation = transform.localRotation;
            phase = Random.Range(0f,6.28f);
        }
        void Update()
        {
            transform.localPosition = basePosition + Vector3.up * (Mathf.Sin(Time.time * 1.5f + phase) * IdleBob);
            transform.localRotation = baseRotation * Quaternion.Euler(0f,
                Mathf.Sin(Time.time * TurnSpeed + phase) * TurnAmplitude,0f);
        }
    }
}
