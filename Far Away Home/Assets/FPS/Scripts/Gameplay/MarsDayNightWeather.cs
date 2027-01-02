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
        public bool UseVertexDustCards = true;
        FAHWeatherCards dustCards;
        bool prisonSunSuppressed, sunBeforePrison;
        static readonly Vector3[] UrbanLightingCenters = { new(21,-14,-96), new(1240,-12,-25) };
        GameObject skyTrafficRoot;
        GameObject generatedPrecipitation;
        [Min(10f)] public float AverageClearSeconds = 240f;
        [Min(5f)] public float StormDurationSeconds = 65f;
        [Min(1f)] public float TransitionSeconds = 12f;
        [Range(0f,1f)] public float MaxStormStrength = .9f;
        public Color StormFog = new Color(.46f,.24f,.13f);
        [Range(.001f,.08f)] public float StormFogDensity = .026f;
        public ParticleSystem DustParticles;
        public bool ForceStormForTesting = false;
        [Range(0f,1f)] public float CurrentStormStrength;

        internal float InvasionBlackout { get; set; }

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
        bool hasSkyExposure, animeSky;
        float timer;
        float clearInterval;
        bool stormActive;
        float stormElapsed;
        ParticleSystem.EmissionModule emission;
        ParticleSystemRenderer dustRenderer;
        Material dustFallback, previousDustMaterial;
        Texture2D dustSprite;

        // Avoid UnityEditor dependencies in runtime code.
        enum AmbientModeBackup { Skybox, Trilight, Flat, Custom }
        void OnEnable()
        {
            if (!Application.isPlaying) return;
            Capture();
            ConfigureLivingWeather();
            dustCards = new FAHWeatherCards(transform);
            clearInterval = NextClearInterval();
            timer = 0f;
            if (DustParticles != null)
            {
                SetUpDustMaterial();
                emission = DustParticles.emission;
                emission.enabled = false;
            }
        }
        void SetUpDustMaterial()
        {
            dustRenderer = DustParticles.GetComponent<ParticleSystemRenderer>();
            if (!dustRenderer) return;
            previousDustMaterial = dustRenderer.sharedMaterial;
            if (previousDustMaterial && previousDustMaterial.shader &&
                previousDustMaterial.shader.isSupported &&
                previousDustMaterial.shader.name != "Hidden/InternalErrorShader") return;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader || !shader.isSupported) return;
            const int side = 32;
            dustSprite = new Texture2D(side,side,TextureFormat.RGBA32,false);
            dustSprite.name = "Soft Martian dust sprite";
            dustSprite.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[side*side];
            for (int y=0;y<side;y++)
                for (int x=0;x<side;x++)
                {
                    float distance = new Vector2((x+.5f)/side-.5f,(y+.5f)/side-.5f).magnitude*2f;
                    float haze = 1f-Mathf.SmoothStep(0f,1f,distance);
                    pixels[y*side+x] = new Color32(255,239,215,(byte)(haze*haze*230f));
                }
            dustSprite.SetPixels32(pixels);
            dustSprite.Apply(false,true);
            dustFallback = new Material(shader) { name = "Mars dust runtime material", renderQueue = 3000 };
            dustFallback.SetTexture("_BaseMap",dustSprite);
            dustFallback.SetFloat("_Surface",1f);
            dustFallback.SetFloat("_ZWrite",0f);
            dustFallback.SetFloat("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            dustFallback.SetFloat("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            dustFallback.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            dustRenderer.sharedMaterial = dustFallback;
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
            var painter = Resources.Load<Shader>("AnimeMarsSky");
            animeSky = painter && painter.isSupported;
            if (animeSky)
            {
                skyboxInstance = new Material(painter) { name = "Mars dynamic industrial sky" };
                RenderSettings.skybox = skyboxInstance;
            }
            else if (Shader.Find("Skybox/Procedural") is Shader fallback && fallback.isSupported)
            {
                skyboxInstance = new Material(fallback) { name = "Mars atmosphere fallback" };
                skyboxInstance.SetColor("_SkyTint",new Color(.44f,.56f,.59f));
                skyboxInstance.SetColor("_GroundColor",new Color(.45f,.29f,.19f));
                originalSkyExposure = 1.05f;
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
            if (skyTrafficRoot) Destroy(skyTrafficRoot);
            if (generatedPrecipitation) Destroy(generatedPrecipitation);
            skyTrafficRoot = null;
            generatedPrecipitation = null;
            dustCards?.Dispose(); dustCards=null;
            if (prisonSunSuppressed && Sun) Sun.enabled = sunBeforePrison;
            prisonSunSuppressed = false;
            if (!stored) return;
            if (dustFallback)
            {
                if (dustRenderer && dustRenderer.sharedMaterial == dustFallback)
                    dustRenderer.sharedMaterial = previousDustMaterial;
                Destroy(dustFallback);
                Destroy(dustSprite);
                dustFallback = null;
                dustSprite = null;
            }
            RenderSettings.fog = previousFog;
            RenderSettings.fogMode = previousFogMode;
            RenderSettings.fogColor = previousFogColor;
            RenderSettings.fogDensity = previousFogDensity;
            RenderSettings.ambientMode = (UnityEngine.Rendering.AmbientMode)(int)previousAmbientMode;
            RenderSettings.ambientLight = previousAmbient;
            RenderSettings.sun = previousSun;
            RestoreNightShadows();
            if (LegacySun != null && LegacySun != Sun) LegacySun.enabled = previousLegacyEnabled;
            if (skyboxInstance)
            {
                if (RenderSettings.skybox == skyboxInstance) RenderSettings.skybox = previousSkybox;
                if (skyboxInstance != null) Destroy(skyboxInstance);
                skyboxInstance = null;
                hasSkyExposure = false;
                animeSky = false;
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
        internal void SetTimeOfDay(float hour)
        {
            if (!isActiveAndEnabled || MarsInvasion.OnShadowsEarth || OrbitalPrisonWalkthrough.CampaignTransportActive || MoonMission.AwayFromMars) return;
            TimeOfDay = Mathf.Repeat(hour, 24f);
            UpdateLighting();
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (OrbitalPrisonWalkthrough.CampaignTransportActive || MoonMission.AwayFromMars)
            {
                if (!prisonSunSuppressed && Sun) { sunBeforePrison = Sun.enabled; Sun.enabled = false; prisonSunSuppressed = true; }
                HideLocalDust();
                return;
            }
            if (prisonSunSuppressed && Sun) { Sun.enabled = sunBeforePrison; prisonSunSuppressed = false; }
            if (MarsInvasion.OnShadowsEarth) { HideLocalDust(); return; }
            float dt = Time.deltaTime;
            if (AdvanceTime) TimeOfDay = Mathf.Repeat(TimeOfDay + dt * 24f / Mathf.Max(60f,FullDaySeconds),24f);
            UpdateWeather(dt);
            UpdateLighting();
        }
        void HideLocalDust()
        {
            dustCards?.Update(null,0f,0f,0f);
            if (!DustParticles) return;
            emission = DustParticles.emission; emission.enabled = false;
            DustParticles.Clear(true);
        }
        void UpdateWeather(float dt)
        {
            bool wetFront = precipitation && precipitation.CloudCover > .14f && !ForceStormForTesting;
            if (!EnableSandstorms || wetFront)
            {
                stormActive = false;
                if (wetFront) timer = 0f;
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
            if (MarsInvasion.SuppressSurfaceWeather) { HideLocalDust(); return; }
            if (PlayerCamera == null && Camera.main != null) PlayerCamera = Camera.main.transform;
            bool cards = UseVertexDustCards && dustCards != null && dustCards.Valid;
            dustCards?.Update(PlayerCamera,0,0,cards?CurrentStormStrength:0);
            if (DustParticles != null)
            {
                if (PlayerCamera == null && Camera.main != null) PlayerCamera = Camera.main.transform;
                if (PlayerCamera != null) DustParticles.transform.position = PlayerCamera.position + Vector3.up * DustFollowHeight;
                emission = DustParticles.emission;
                emission.enabled = !cards && CurrentStormStrength > .02f;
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

        FAHRegionalPrecipitation precipitation;
        float nextPrecipitationLookup;

        void ConfigureLivingWeather()
        {
            foreach (var candidate in FindObjectsByType<FAHRegionalPrecipitation>(FindObjectsInactive.Include))
                if (!candidate.EarthRegion && candidate.gameObject.scene == gameObject.scene)
                { precipitation = candidate; break; }
            if (!precipitation)
            {
                generatedPrecipitation = new GameObject("Mars weather fronts");
                generatedPrecipitation.transform.SetParent(transform,false);
                precipitation = generatedPrecipitation.AddComponent<FAHRegionalPrecipitation>();
            }
            precipitation.gameObject.SetActive(true);
            precipitation.enabled = true;
            precipitation.AutomaticWeather = true;
            precipitation.AllowRain = true;
            precipitation.AllowSnow = true;
            precipitation.AllowThunderstorms = true;
            precipitation.ChangeEverySeconds = Mathf.Min(precipitation.ChangeEverySeconds,150f);
            precipitation.MinimumLightningInterval = Mathf.Min(precipitation.MinimumLightningInterval,8f);
            precipitation.MaximumLightningInterval = Mathf.Min(precipitation.MaximumLightningInterval,20f);
            skyTrafficRoot = new GameObject("Mars atmospheric flight traffic");
            skyTrafficRoot.transform.SetParent(transform,false);
            skyTrafficRoot.AddComponent<FAHSkyTraffic>().Bind(this,precipitation);
        }
        void UpdateLighting()
        {
            float angle = (TimeOfDay - 6f) * 15f;
            float sunHeight = Mathf.Sin(angle * Mathf.Deg2Rad);
            float daylight = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-.10f,.23f,sunHeight));
            float twilight = 1f - Mathf.Clamp01(Mathf.Abs(sunHeight) * 3.5f);
            // The raid cuts city power. Sunlight and the star field still follow the clock.
            float blackout = Mathf.Clamp01(InvasionBlackout) * (1f - daylight * .85f);
            float storm = CurrentStormStrength;
            if (!precipitation && Time.time >= nextPrecipitationLookup)
            {
                nextPrecipitationLookup = Time.time + 3f;
                foreach (var candidate in FindObjectsByType<FAHRegionalPrecipitation>())
                    if (!candidate.EarthRegion && candidate.gameObject.scene == gameObject.scene)
                    { precipitation = candidate; break; }
            }
            float cloud = precipitation && precipitation.isActiveAndEnabled ? precipitation.CloudCover : 0f;
            float skyDim = Mathf.Lerp(1f,.55f,cloud);
            if (animeSky && skyboxInstance)
            {
                Vector3 direction = Quaternion.Euler(angle,SunAzimuth,0f) * Vector3.back;
                skyboxInstance.SetVector("_SunDirection", new Vector4(direction.x,direction.y,direction.z,0f));
                skyboxInstance.SetFloat("_Daylight", daylight);
                skyboxInstance.SetFloat("_Twilight", twilight);
                skyboxInstance.SetFloat("_Dust", storm);
                skyboxInstance.SetFloat("_CloudCover", cloud);
                skyboxInstance.SetFloat("_Snow", precipitation ? precipitation.SnowCover : 0f);
                skyboxInstance.SetFloat("_Lightning", precipitation ? precipitation.LightningFlash : 0f);
            }
            if (skyboxInstance && (!RenderSettings.skybox || !RenderSettings.skybox.shader.isSupported ||
                RenderSettings.skybox.shader.name == "Hidden/InternalErrorShader"))
                RenderSettings.skybox = skyboxInstance;
            // Keep the original exposure controls available if the anime shader cannot load.
            if (hasSkyExposure && skyboxInstance != null)
                skyboxInstance.SetFloat("_Exposure",Mathf.Lerp(originalSkyExposure*.08f,originalSkyExposure,daylight)*skyDim);
            UpdateNightShadows(NightKeyIntensity > 0f && !NightKeyUsesShadows && daylight < .12f);
            float urban = 0f;
            if (PlayerCamera && gameObject.scene.name == "Main_Scene")
            {
                var location = PlayerCamera.position;
                foreach (var center in UrbanLightingCenters)
                {
                    var offset = location - center;
                    float distance = new Vector2(offset.x, offset.z).magnitude;
                    urban = Mathf.Max(urban, 1f - Mathf.InverseLerp(240f, 520f, distance));
                }
                urban *= Mathf.InverseLerp(450f, 180f, location.y) * (1f - storm);
            }
            if (Sun != null)
            {
                Quaternion dayRotation = Quaternion.Euler(angle,SunAzimuth,0f);
                Color dayColor = Color.Lerp(Color.Lerp(NoonSunColor,SunsetSunColor,twilight),new Color(.72f,.79f,.88f),cloud*.65f);
                dayColor = Color.Lerp(dayColor, new Color(1f,.79f,.51f), urban * (1f-cloud*.8f));
                if (NightKeyIntensity > 0f)
                {
                    Quaternion nightRotation = Quaternion.Euler(34f,SunAzimuth + 125f,0f);
                    Sun.transform.rotation = Quaternion.Slerp(nightRotation,dayRotation,daylight);
                    Sun.intensity = Mathf.Lerp(NightKeyIntensity,MaxSunIntensity,daylight) * skyDim * (1f-.8f*storm) * Mathf.Lerp(1f,.34f,blackout);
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
            RenderSettings.ambientLight = Color.Lerp(Color.Lerp(NightAmbient,DayAmbient,daylight) * Mathf.Lerp(1f,.7f,cloud) * (1f-.55f*storm), new Color(.12f,.15f,.21f),blackout);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(Color.Lerp(NightFog,Color.Lerp(DayFog,new Color(.49f,.64f,.8f),.48f),daylight),StormFog,storm),NightFog,blackout);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor,new Color(.34f,.39f,.46f)*Mathf.Lerp(.3f,1f,daylight),cloud*.65f*(1f-storm));
            RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight,
                Color.Lerp(new Color(.047f,.083f,.085f),new Color(.20f,.27f,.235f),daylight),urban*(1f-blackout*.7f));
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor,
                Color.Lerp(new Color(.065f,.105f,.12f), new Color(.57f,.55f,.39f), daylight), urban*.78f*(1f-blackout));
            RenderSettings.fogDensity = Mathf.Max(Mathf.Lerp(ClearFogDensity,StormFogDensity,storm),ClearFogDensity+cloud*.004f);
        }
    }
}
