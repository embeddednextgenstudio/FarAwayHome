using UnityEngine;

namespace FarAwayHome.World
{
    /// <summary>Subtle optional emission animation for generated sci-fi signage.</summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class FAHSciFiSignPulse : MonoBehaviour
    {
        [Range(0f, 1f)] public float PulseAmount = .22f;
        [Range(.05f, 3f)] public float Speed = .65f;
        public Color EmissionColor = new Color(.1f, .85f, 1f);
        public float EmissionStrength = 2f;
        Renderer targetRenderer;
        MaterialPropertyBlock block;
        void Awake()
        {
            targetRenderer = GetComponent<Renderer>();
            block = new MaterialPropertyBlock();
        }
        void Update()
        {
            if (!targetRenderer) return;
            float strength = EmissionStrength * (1f - PulseAmount +
                PulseAmount * (.5f + .5f * Mathf.Sin(Time.time * Speed * 6.283185f)));
            targetRenderer.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", EmissionColor * strength);
            targetRenderer.SetPropertyBlock(block);
        }
    }
}
