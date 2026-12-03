using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Subtle flicker for a few damaged interior lights.</summary>
    public sealed class FAHHabitatFlicker : MonoBehaviour
    {
        public Light TargetLight;
        public float FlickerProbabilityPerSecond = .25f;
        float baseline;
        float timer;
        void Awake() { if (TargetLight) baseline = TargetLight.intensity; }
        void Update()
        {
            if (!TargetLight) return;
            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                timer = Random.Range(.08f,.3f);
                bool dim = Random.value < FlickerProbabilityPerSecond * timer;
                TargetLight.intensity = dim ? baseline * Random.Range(.1f,.55f) : baseline;
            }
        }
    }
}
