using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Optional camera-local rain/snow visuals and lightning. Does not own the sun,
    /// ambient lighting, skybox or fog; MarsDayNightWeather remains the authority.
    /// </summary>
    public sealed class FAHRegionalPrecipitation : MonoBehaviour
    {
        public enum WeatherMode { Clear, Rain, Snow, Thunderstorm }
        [Header("Weather")]
        public WeatherMode Mode = WeatherMode.Clear;
        public bool AutomaticWeather = true;
        [Min(10f)] public float ChangeEverySeconds = 180f;
        [Min(1f)] public float TransitionSeconds = 8f;
        [Range(0f,1f)] public float WeatherIntensity = .65f;
        [Header("Region")]
        public bool AllowRain = true;
        public bool AllowSnow = true;
        public bool AllowThunderstorms = true;
        [Header("References")]
        public Transform FollowTarget;
        public ParticleSystem RainParticles;
        public ParticleSystem SnowParticles;
        public Light LightningLight;
        [Header("Lightning")]
        [Min(1f)] public float MinimumLightningInterval = 12f;
        [Min(1f)] public float MaximumLightningInterval = 30f;
        [Range(0f,4f)] public float LightningPeakIntensity = 2.5f;

        float timer;
        float rainAmount;
        float snowAmount;
        float lightningTimer;
        float lightningFlash;
        WeatherMode lastMode;
        void OnEnable()
        {
            timer = 0f;
            lightningTimer = Random.Range(MinimumLightningInterval, Mathf.Max(MinimumLightningInterval,MaximumLightningInterval));
            lastMode = Mode;
            if (LightningLight) { LightningLight.enabled = false; LightningLight.intensity = 0f; }
        }
        void OnDisable()
        {
            SetEmission(RainParticles,0f);
            SetEmission(SnowParticles,0f);
            if (LightningLight) LightningLight.enabled = false;
        }
        void Update()
        {
            if (!Application.isPlaying) return;
            if (!FollowTarget && Camera.main) FollowTarget = Camera.main.transform;
            if (FollowTarget)
            {
                Vector3 origin = FollowTarget.position + Vector3.up * 10f;
                if (RainParticles) RainParticles.transform.position = origin;
                if (SnowParticles) SnowParticles.transform.position = origin;
                if (LightningLight) LightningLight.transform.position = FollowTarget.position + new Vector3(0f,18f,0f);
            }
            float dt = Time.deltaTime;
            if (AutomaticWeather)
            {
                timer += dt;
                if (timer >= ChangeEverySeconds)
                {
                    timer = 0f;
                    Mode = PickWeather();
                }
            }
            if (Mode != lastMode) { lastMode = Mode; lightningTimer = MinimumLightningInterval; }
            float step = dt / Mathf.Max(1f,TransitionSeconds);
            float rainTarget = (Mode == WeatherMode.Rain || Mode == WeatherMode.Thunderstorm) ? WeatherIntensity : 0f;
            float snowTarget = Mode == WeatherMode.Snow ? WeatherIntensity : 0f;
            rainAmount = Mathf.MoveTowards(rainAmount,rainTarget,step);
            snowAmount = Mathf.MoveTowards(snowAmount,snowTarget,step);
            SetEmission(RainParticles,rainAmount * 230f);
            SetEmission(SnowParticles,snowAmount * 55f);
            if (Mode == WeatherMode.Thunderstorm && rainAmount > .1f)
            {
                lightningTimer -= dt;
                if (lightningTimer <= 0f)
                {
                    lightningFlash = Random.Range(.6f,1f);
                    lightningTimer = Random.Range(MinimumLightningInterval,
                        Mathf.Max(MinimumLightningInterval,MaximumLightningInterval));
                }
            }
            lightningFlash = Mathf.MoveTowards(lightningFlash,0f,dt * 6f);
            if (LightningLight)
            {
                LightningLight.intensity = LightningPeakIntensity * lightningFlash;
                LightningLight.enabled = lightningFlash > .02f;
            }
        }
        WeatherMode PickWeather()
        {
            // Clear conditions are common; precipitation is optional per region.
            int choices = 3 + (AllowRain ? 1 : 0) + (AllowSnow ? 1 : 0) +
                (AllowThunderstorms && AllowRain ? 1 : 0);
            int roll = Random.Range(0,choices);
            if (roll < 3) return WeatherMode.Clear;
            roll -= 3;
            if (AllowRain) { if (roll-- == 0) return WeatherMode.Rain; }
            if (AllowSnow) { if (roll-- == 0) return WeatherMode.Snow; }
            return WeatherMode.Thunderstorm;
        }
        static void SetEmission(ParticleSystem particles,float rate)
        {
            if (!particles) return;
            var emission = particles.emission;
            emission.enabled = rate > .05f;
            emission.rateOverTime = rate;
        }
    }
}
