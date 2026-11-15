using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Optional Mars solar cycle and intermittent visual sandstorms.
    /// Works alongside MarsAtmosphereController; disable that component's
    /// distance haze so these systems do not compete for RenderSettings.fog.
    /// </summary>
    public sealed class MarsDayNightWeather : MonoBehaviour
    {
        [Header("Day / night")]
        public Light Sun;
        public Light LegacySun;
        public Transform PlayerCamera;
        [Min(5f)] public float DustFollowHeight = 5f;
        public bool AdvanceTime = true;
        [Range(0f,24f)] public float TimeOfDay = 10f;
        [Min(60f)] public float FullDaySeconds = 1200f;
        public float SunAzimuth = 25f;
        public float MaxSunIntensity = 1.1f;
        [Min(0f)] public float NightKeyIntensity;
        public Color NightKeyColor = new Color(.60f,.76f,1f);
        public bool NightKeyUsesShadows;
        public Color NoonSunColor = new Color(1f,.86f,.72f);
        public Color SunsetSunColor = new Color(1f,.43f,.24f);
        public Color NightAmbient = new Color(.025f,.035f,.075f);
        public Color DayAmbient = new Color(.30f,.25f,.23f);
        public Color NightFog = new Color(.06f,.055f,.12f);
        public Color DayFog = new Color(.55f,.31f,.22f);
        [Range(.0001f,.02f)] public float ClearFogDensity = .0013f;

        [Header("Sandstorms (visual only)")]
        public bool EnableSandstorms = true;
        [Min(10f)] public float AverageClearSeconds = 240f;
        [Min(5f)] public float StormDurationSeconds = 65f;
        [Min(1f)] public float TransitionSeconds = 12f;
        [Range(0f,1f)] public float MaxStormStrength = .9f;
        public Color StormFog = new Color(.46f,.24f,.13f);
        [Range(.001f,.08f)] public float StormFogDensity = .026f;
        public ParticleSystem DustParticles;
        public bool ForceStormForTesting = false;
        [Range(0f,1f)] public float CurrentStormStrength;

        bool stored;
        bool previousFog;
        FogMode previousFogMode;
        Color previousFogColor;
        float previousFogDensity;
        AmbientModeBackup previousAmbientMode;
        Color previousAmbient;
        Light previousSun;
        Light nightShadowSource;
        LightShadows shadowsBeforeNight;
        Quaternion previousSunRotation;
        float previousSunIntensity;
        Color previousSunColor;
        bool previousLegacyEnabled;
        Material previousSkybox;
        Material skyboxInstance;
        float originalSkyExposure;
        bool hasSkyExposure;
        float timer;
        float clearInterval;
        bool stormActive;
        float stormElapsed;
        ParticleSystem.EmissionModule emission;

        // Avoid UnityEditor dependencies in runtime code.
        enum AmbientModeBackup { Skybox, Trilight, Flat, Custom }
        void OnEnable()
        {
            if (!Application.isPlaying) return;
            Capture();
            clearInterval = NextClearInterval();
            timer = 0f;
            if (DustParticles != null)
            {
                emission = DustParticles.emission;
                emission.enabled = false;
            }
        }
        void Capture()
        {
            if (stored) return;
            previousFog = RenderSettings.fog;
            previousFogMode = RenderSettings.fogMode;
            previousFogColor = RenderSettings.fogColor;
            previousFogDensity = RenderSettings.fogDensity;
            previousAmbientMode = (AmbientModeBackup)(int)RenderSettings.ambientMode;
            previousAmbient = RenderSettings.ambientLight;
            previousSun = RenderSettings.sun;
            if (LegacySun != null && LegacySun != Sun)
            {
                previousLegacyEnabled = LegacySun.enabled;
                LegacySun.enabled = false;
            }
            previousSkybox = RenderSettings.skybox;
            if (previousSkybox != null && previousSkybox.HasProperty("_Exposure"))
            {
                skyboxInstance = new Material(previousSkybox);
                skyboxInstance.name = "Mars weather skybox runtime copy";
                originalSkyExposure = previousSkybox.GetFloat("_Exposure");
                hasSkyExposure = true;
                RenderSettings.skybox = skyboxInstance;
            }
            if (Sun != null)
            {
                previousSunRotation = Sun.transform.rotation;
                previousSunIntensity = Sun.intensity;
                previousSunColor = Sun.color;
            }
            stored = true;
        }
        void OnDisable()
        {
            if (!stored) return;
            RenderSettings.fog = previousFog;
            RenderSettings.fogMode = previousFogMode;
            RenderSettings.fogColor = previousFogColor;
            RenderSettings.fogDensity = previousFogDensity;
            RenderSettings.ambientMode = (UnityEngine.Rendering.AmbientMode)(int)previousAmbientMode;
            RenderSettings.ambientLight = previousAmbient;
            RenderSettings.sun = previousSun;
            RestoreNightShadows();
            if (LegacySun != null && LegacySun != Sun) LegacySun.enabled = previousLegacyEnabled;
            if (hasSkyExposure)
            {
                RenderSettings.skybox = previousSkybox;
                if (skyboxInstance != null) Destroy(skyboxInstance);
                skyboxInstance = null;
                hasSkyExposure = false;
            }
            if (Sun != null)
            {
                Sun.transform.rotation = previousSunRotation;
                Sun.intensity = previousSunIntensity;
                Sun.color = previousSunColor;
            }
            if (DustParticles != null) { emission = DustParticles.emission; emission.enabled = false; }
            stored = false;
        }
        float NextClearInterval() { return AverageClearSeconds * Random.Range(.65f,1.35f); }
        void Update()
        {
            if (!Application.isPlaying) return;
            float dt = Time.deltaTime;
            if (AdvanceTime) TimeOfDay = Mathf.Repeat(TimeOfDay + dt * 24f / Mathf.Max(60f,FullDaySeconds),24f);
            UpdateWeather(dt);
            UpdateLighting();
        }
        void UpdateWeather(float dt)
        {
            if (!EnableSandstorms)
            {
                stormActive = false;
                CurrentStormStrength = Mathf.MoveTowards(CurrentStormStrength,0f,dt/Mathf.Max(1f,TransitionSeconds));
            }
            else if (ForceStormForTesting)
            {
                CurrentStormStrength = Mathf.MoveTowards(CurrentStormStrength,MaxStormStrength,dt/Mathf.Max(1f,TransitionSeconds));
            }
            else
            {
                timer += dt;
                if (!stormActive && timer >= clearInterval)
                {
                    stormActive = true;
                    stormElapsed = 0f;
                    timer = 0f;
                }
                if (stormActive)
                {
                    stormElapsed += dt;
                    if (stormElapsed >= StormDurationSeconds)
                    {
                        stormActive = false;
                        timer = 0f;
                        clearInterval = NextClearInterval();
                    }
                }
                float target = stormActive ? MaxStormStrength : 0f;
                CurrentStormStrength = Mathf.MoveTowards(CurrentStormStrength,target,dt/Mathf.Max(1f,TransitionSeconds));
            }
            if (DustParticles != null)
            {
                if (PlayerCamera == null && Camera.main != null) PlayerCamera = Camera.main.transform;
                if (PlayerCamera != null) DustParticles.transform.position = PlayerCamera.position + Vector3.up * DustFollowHeight;
                emission = DustParticles.emission;
                emission.enabled = CurrentStormStrength > .02f;
                emission.rateOverTime = CurrentStormStrength * 85f;
            }
        }
        void UpdateNightShadows(bool suppress)
        {
            if (nightShadowSource != Sun || !suppress) RestoreNightShadows();
            if (!suppress || Sun == null || nightShadowSource != null) return;
            nightShadowSource = Sun;
            shadowsBeforeNight = Sun.shadows;
            Sun.shadows = LightShadows.None;
        }

        void RestoreNightShadows()
        {
            if (nightShadowSource != null) nightShadowSource.shadows = shadowsBeforeNight;
            nightShadowSource = null;
        }

        void UpdateLighting()
        {
            float angle = (TimeOfDay - 6f) * 15f;
            float sunHeight = Mathf.Sin(angle * Mathf.Deg2Rad);
            float daylight = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-.10f,.23f,sunHeight));
            float twilight = 1f - Mathf.Clamp01(Mathf.Abs(sunHeight) * 3.5f);
            float storm = CurrentStormStrength;
            // Fade starfield exposure during daylight if the assigned skybox supports _Exposure.
            if (hasSkyExposure && skyboxInstance != null)
                skyboxInstance.SetFloat("_Exposure",Mathf.Lerp(originalSkyExposure,originalSkyExposure*.08f,daylight));
            UpdateNightShadows(NightKeyIntensity > 0f && !NightKeyUsesShadows && daylight < .12f);
            if (Sun != null)
            {
                Quaternion dayRotation = Quaternion.Euler(angle,SunAzimuth,0f);
                Color dayColor = Color.Lerp(NoonSunColor,SunsetSunColor,twilight);
                if (NightKeyIntensity > 0f)
                {
                    Quaternion nightRotation = Quaternion.Euler(34f,SunAzimuth + 125f,0f);
                    Sun.transform.rotation = Quaternion.Slerp(nightRotation,dayRotation,daylight);
                    Sun.intensity = Mathf.Lerp(NightKeyIntensity,MaxSunIntensity,daylight) * (1f-.8f*storm);
                    Sun.color = Color.Lerp(NightKeyColor,dayColor,daylight);
                }
                else
                {
                    Sun.transform.rotation = dayRotation;
                    Sun.intensity = MaxSunIntensity * daylight * (1f-.8f*storm);
                    Sun.color = dayColor;
                }
                RenderSettings.sun = Sun;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(NightAmbient,DayAmbient,daylight) * (1f-.55f*storm);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(NightFog,DayFog,daylight),StormFog,storm);
            RenderSettings.fogDensity = Mathf.Lerp(ClearFogDensity,StormFogDensity,storm);
        }
    }
}
