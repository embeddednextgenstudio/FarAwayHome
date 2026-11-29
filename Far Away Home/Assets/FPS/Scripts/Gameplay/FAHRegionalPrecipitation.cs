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

        [Header("Wet streets and vehicles")]
        public bool WetSurfaces = true;
        [Min(1f)] public float DryingSeconds = 45f;
        [Range(0f,1f)] public float SurfaceWetness;
        readonly System.Collections.Generic.Dictionary<Renderer, WetSurface> wetRenderers = new();
        readonly MaterialPropertyBlock wetBlock = new();
        float nextWetScan, nextWetUpdate;
        sealed class WetSurface
        {
            public Material material;
            public Color color;
            public float smoothness;
            public bool road;
        }
        void RegisterWet(Renderer renderer, bool road)
        {
            if (!renderer || !renderer.enabled || wetRenderers.ContainsKey(renderer)) return;
            var mats = renderer.sharedMaterials;
            // Do not change multi-material meshes, glass, emissive trim or character skins.
            if (mats.Length != 1 || !mats[0]) return;
            var m = mats[0];
            if (!m.HasProperty("_BaseColor") || !m.HasProperty("_Smoothness") ||
                (m.HasProperty("_Surface") && m.GetFloat("_Surface") > .5f) ||
                m.IsKeywordEnabled("_EMISSION")) return;
            renderer.GetPropertyBlock(wetBlock);
            wetRenderers.Add(renderer,new WetSurface {
                material=m, road=road,
                color=wetBlock.HasColor("_BaseColor")?wetBlock.GetColor("_BaseColor"):m.GetColor("_BaseColor"),
                smoothness=wetBlock.HasFloat("_Smoothness")?wetBlock.GetFloat("_Smoothness"):m.GetFloat("_Smoothness")
            });
        }
        void ScanWetSurfaces()
        {
            foreach(var road in FindObjectsByType<CinderRoadSurface>(FindObjectsSortMode.None))
                RegisterWet(road.GetComponent<Renderer>(),true);
            foreach(var car in FindObjectsByType<MeridianTrafficCar>(FindObjectsSortMode.None))
                RegisterCar(car.transform);
            foreach(var car in FindObjectsByType<FAHPhoenixGTController>(FindObjectsSortMode.None))
                RegisterCar(car.transform);
            foreach(var car in FindObjectsByType<MarsTwoSeatRover>(FindObjectsSortMode.None))
                RegisterCar(car.transform);
        }
        void RegisterCar(Transform car)
        {
            foreach(var renderer in car.GetComponentsInChildren<MeshRenderer>())
            {
                string n=renderer.name.ToLowerInvariant();
                if(n.Contains("glass")||n.Contains("window")||n.Contains("tyre")||n.Contains("tire")||n.Contains("seat")||n.Contains("light"))continue;
                if(n=="sport car"||n=="hood"||n=="left door"||n=="right door"||
                    n.Contains("bodywork")||n.Contains("chassis")||n.Contains("bonnet")||n.Contains("body shell"))
                    RegisterWet(renderer,false);
            }
        }
        void ApplyWet(Renderer renderer,WetSurface state,float amount)
        {
            if(!renderer||renderer.sharedMaterial!=state.material)return;
            renderer.GetPropertyBlock(wetBlock);
            wetBlock.SetColor("_BaseColor",Color.Lerp(state.color,state.color*(state.road?.55f:.86f),amount));
            // Preserve alpha, including any authored paint tint.
            var color=wetBlock.GetColor("_BaseColor");color.a=state.color.a;wetBlock.SetColor("_BaseColor",color);
            wetBlock.SetFloat("_Smoothness",Mathf.Lerp(state.smoothness,Mathf.Max(state.smoothness,state.road?.94f:.97f),amount));
            renderer.SetPropertyBlock(wetBlock);
        }
        void UpdateWetSurfaces(float dt)
        {
            float target=WetSurfaces?Mathf.Clamp01(rainAmount*1.5f):0f;
            SurfaceWetness=Mathf.MoveTowards(SurfaceWetness,target,dt/(target>SurfaceWetness?7f:Mathf.Max(1f,DryingSeconds)));
            if(SurfaceWetness<=0f && target<=0f)
            {
                if(wetRenderers.Count>0)RestoreWetSurfaces();
                return;
            }
            if(Time.time>=nextWetScan)
            {
                nextWetScan=Time.time+5f;
                var stale=new System.Collections.Generic.List<Renderer>();
                foreach(var pair in wetRenderers)if(!pair.Key||pair.Key.sharedMaterial!=pair.Value.material)stale.Add(pair.Key);
                foreach(var renderer in stale)wetRenderers.Remove(renderer);
                ScanWetSurfaces();
            }
            if(Time.time<nextWetUpdate)return;
            nextWetUpdate=Time.time+.2f;
            foreach(var pair in wetRenderers)ApplyWet(pair.Key,pair.Value,SurfaceWetness);
        }
        void RestoreWetSurfaces()
        {
            foreach(var pair in wetRenderers)ApplyWet(pair.Key,pair.Value,0f);
            wetRenderers.Clear();SurfaceWetness=0f;nextWetScan=0f;nextWetUpdate=0f;
        }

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
            RestoreWetSurfaces();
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
            UpdateWetSurfaces(dt);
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
