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
        public const string WeatherPreferenceKey = "FAH.WeatherOverride";
        public static int WeatherOverride => Mathf.Clamp(PlayerPrefs.GetInt(WeatherPreferenceKey,0),0,4);
        public static void SetWeatherOverride(int choice)
        {
            PlayerPrefs.SetInt(WeatherPreferenceKey,Mathf.Clamp(choice,0,4));
            PlayerPrefs.Save();
            foreach(var controller in FindObjectsByType<FAHRegionalPrecipitation>(FindObjectsSortMode.None))
                controller.ApplyManualWeather();
        }
        void ApplyManualWeather()
        {
            int choice=WeatherOverride;
            timer=0;
            if(choice==0)return;
            Mode=(WeatherMode)(choice-1);
            rainAmount=Mode==WeatherMode.Thunderstorm?Mathf.Clamp01(WeatherIntensity*1.25f):Mode==WeatherMode.Rain?WeatherIntensity:0;
            snowAmount=Mode==WeatherMode.Snow?WeatherIntensity:0;
            if(!FollowTarget && Camera.main)FollowTarget=Camera.main.transform;
            ApplyLocalPrecipitation();
        }
        [Header("Weather")]
        public WeatherMode Mode = WeatherMode.Clear;
        public bool AutomaticWeather = true;
        public bool UseVertexWeatherCards = true;
        FAHWeatherCards weatherCards;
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
        internal EarthDistrict EarthRegion { get; set; }
        FAHWeatherLightning lightning;
        [Header("Lightning")]
        [Min(1f)] public float MinimumLightningInterval = 12f;
        [Min(1f)] public float MaximumLightningInterval = 30f;
        [Range(0f,4f)] public float LightningPeakIntensity = 2.5f;

        [Header("Wet streets and vehicles")]
        public bool WetSurfaces = true;
        [Min(1f)] public float DryingSeconds = 45f;
        [Range(0f,1f)] public float SurfaceWetness;
        [Range(0f,1f)] public float SurfaceSnow;
        readonly System.Collections.Generic.Dictionary<Renderer, WetSurface> wetRenderers = new();
        MaterialPropertyBlock wetBlock;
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
            wetBlock ??= new MaterialPropertyBlock();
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
            if (EarthRegion)
            {
                var districtRoot = EarthRegion.transform.parent ? EarthRegion.transform.parent : EarthRegion.transform;
                foreach (var renderer in districtRoot.GetComponentsInChildren<MeshRenderer>())
                {
                    string name = renderer.name.ToLowerInvariant();
                    if (name.Contains("asphalt") || name.Contains("road") || name.Contains("runway") || name.Contains("paving"))
                        RegisterWet(renderer,true);
                }
            }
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
        void ApplyWet(Renderer renderer,WetSurface state,float amount,float snow = 0f)
        {
            if(!renderer||renderer.sharedMaterial!=state.material)return;
            wetBlock ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(wetBlock);
            var wetColor = Color.Lerp(state.color,state.color*(state.road?.40f:.80f),amount);
            wetBlock.SetColor("_BaseColor", Color.Lerp(wetColor, new Color(.86f,.91f,.94f,state.color.a), snow * (state.road ? .58f : .07f)));
            // Preserve alpha, including any authored paint tint.
            var color=wetBlock.GetColor("_BaseColor");color.a=state.color.a;wetBlock.SetColor("_BaseColor",color);
            wetBlock.SetFloat("_Smoothness",Mathf.Lerp(Mathf.Lerp(state.smoothness,Mathf.Max(state.smoothness,state.road?.92f:.95f),amount),.25f,snow*(state.road?1f:.12f)));
            renderer.SetPropertyBlock(wetBlock);
        }
        void UpdateWetSurfaces(float dt)
        {
            float target=WetSurfaces?Mathf.Clamp01(rainAmount*1.5f):0f;
            SurfaceWetness=Mathf.MoveTowards(SurfaceWetness,target,dt/(target>SurfaceWetness?7f:Mathf.Max(1f,DryingSeconds)));
            float snowTarget = WetSurfaces ? Mathf.Clamp01(snowAmount * 1.15f) : 0f;
            SurfaceSnow = Mathf.MoveTowards(SurfaceSnow,snowTarget,dt/(snowTarget>SurfaceSnow?12f:Mathf.Max(1f,DryingSeconds)));
            if(SurfaceWetness<=0f && target<=0f && SurfaceSnow<=0f && snowTarget<=0f)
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
            foreach(var pair in wetRenderers)ApplyWet(pair.Key,pair.Value,SurfaceWetness,SurfaceSnow);
        }
        void RestoreWetSurfaces()
        {
            foreach(var pair in wetRenderers)ApplyWet(pair.Key,pair.Value,0f);
            wetRenderers.Clear();SurfaceWetness=0f;SurfaceSnow=0f;nextWetScan=0f;nextWetUpdate=0f;
        }

        [Header("Wet characters")]
        public bool WetCharacters=true;
        [Min(10f)] public float CharacterWetnessRadius=80f;
        FAHCharacterWetness characterWetness;

        ParticleSystem splashes;
        AudioSource rainAudio;
        AudioClip rainClip;
        float nextSplash;
        void ConfigureRain()
        {
            if(!RainParticles)return;
            var main=RainParticles.main;
            main.startSpeed=0;main.startLifetime=.85f;main.startSize=new ParticleSystem.MinMaxCurve(.012f,.026f);
            main.startColor=new Color(.72f,.8f,.86f,.24f);main.maxParticles=2200;
            var velocity=RainParticles.velocityOverLifetime;
            velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
            velocity.x=2f;velocity.y=-17f;velocity.z=.4f;
            var renderer=RainParticles.GetComponent<ParticleSystemRenderer>();
            renderer.lengthScale=1.5f;renderer.velocityScale=.018f;
            if(!splashes){
                var go=new GameObject("Local rain impacts");go.transform.SetParent(transform,false);
                splashes=go.AddComponent<ParticleSystem>();splashes.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var m=splashes.main;m.loop=true;m.startLifetime=.23f;m.startSize=new ParticleSystem.MinMaxCurve(.025f,.055f);
                m.startSpeed=0;m.gravityModifier=1.5f;m.simulationSpace=ParticleSystemSimulationSpace.World;m.maxParticles=500;
                m.startColor=new Color(.76f,.83f,.88f,.28f);
                var e=splashes.emission;e.enabled=false;var shape=splashes.shape;shape.enabled=false;
                splashes.GetComponent<ParticleSystemRenderer>().sharedMaterial=renderer.sharedMaterial;splashes.Play();
            }
            if(!rainAudio){
                const int rate=22050;var samples=new float[rate*4];var random=new System.Random(42);float low=0;
                for(int i=0;i<samples.Length;i++){float white=(float)random.NextDouble()*2-1;low=.91f*low+.09f*white;samples[i]=.32f*low+.065f*white;}
                rainClip=AudioClip.Create("Rain ambience",samples.Length,1,rate,false);rainClip.SetData(samples,0);
                rainAudio=gameObject.AddComponent<AudioSource>();rainAudio.clip=rainClip;rainAudio.loop=true;rainAudio.spatialBlend=0;rainAudio.volume=0;
            }
        }
        void UpdateRainDetail(Transform target, float localRain)
        {
            if(rainAudio){
                rainAudio.volume = localRain * .38f;
                if (localRain > .02f && !rainAudio.isPlaying) rainAudio.Play();
                else if (localRain <= .02f && rainAudio.isPlaying) rainAudio.Stop();
            }
            if (!splashes || !target || localRain < .05f || Time.time < nextSplash) return;
            nextSplash=Time.time+.07f;
            for(int i=0;i<Mathf.CeilToInt(localRain * 9f);i++){
                Vector2 offset=Random.insideUnitCircle*14;
                Vector3 origin = target.position + new Vector3(offset.x, 3f, offset.y);
                if(!Physics.Raycast(origin,Vector3.down,out var hit,12,~0,QueryTriggerInteraction.Ignore))continue;
                if(hit.normal.y<.65f||!hit.collider.GetComponentInParent<CinderRoadSurface>())continue;
                for(int j=0;j<3;j++){
                    var p=new ParticleSystem.EmitParams{position=hit.point+hit.normal*.035f,velocity=Vector3.up*Random.Range(.4f,1.3f)+Random.insideUnitSphere*.5f};
                    splashes.Emit(p,1);
                }
            }
        }
        void OnDestroy(){if(rainClip)Destroy(rainClip);}
        float timer;
        internal float CloudCover => Mathf.Clamp01(Mathf.Max(rainAmount,snowAmount)*(Mode==WeatherMode.Thunderstorm?1.55f:1.25f));
        internal float SnowCover => snowAmount;
        internal float LightningFlash => lightningFlash;
        float rainAmount;
        float snowAmount;
        float lightningTimer;
        float lightningFlash;
        WeatherMode lastMode;
        void OnEnable()
        {
            if(Application.isPlaying)
            {
                ConfigureRain(); weatherCards = new FAHWeatherCards(transform);
                lightning = new FAHWeatherLightning(transform);
                if (!LightningLight)
                {
                    var flash = new GameObject("Storm flash");flash.transform.SetParent(transform,false);
                    LightningLight = flash.AddComponent<Light>();
                    LightningLight.type = LightType.Point;
                    LightningLight.range = 90f;
                    LightningLight.color = new Color(.70f,.81f,1f);
                    LightningLight.shadows = LightShadows.None;
                }
            }
            timer = 0f;
            lightningTimer = Random.Range(MinimumLightningInterval, Mathf.Max(MinimumLightningInterval,MaximumLightningInterval));
            lastMode = Mode;
            if (LightningLight) { LightningLight.enabled = false; LightningLight.intensity = 0f; }
        }
        void OnDisable()
        {
            weatherCards?.Dispose(); weatherCards=null;
            lightning?.Dispose(); lightning=null;
            RestoreWetSurfaces();
            characterWetness?.Dispose();
            if(rainAudio)rainAudio.Stop();
            if(splashes)splashes.Clear();
            SetEmission(RainParticles,0f);
            SetEmission(SnowParticles,0f);
            if (LightningLight) LightningLight.enabled = false;
        }
        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            var camera = MarsInvasion.EnvironmentCamera;
            if (!camera) camera = Camera.main;
            if (camera) FollowTarget = camera.transform;
            bool localRegion = !OrbitalPrisonWalkthrough.CampaignTransportActive && (EarthRegion ? FollowTarget && Mathf.Abs(FollowTarget.position.y - EarthRegion.transform.position.y) < 150f : !MarsInvasion.SuppressSurfaceWeather);
            if (!localRegion)
            {
                lightningFlash = 0f;
                lightning?.Show(0f);
                if (LightningLight) LightningLight.enabled = false;
                if (wetRenderers.Count>0) RestoreWetSurfaces();
                characterWetness?.Dispose();
                ApplyLocalPrecipitation();
                return;
            }

            float dt = Time.deltaTime;
            int weatherOverride=WeatherOverride;
            if(weatherOverride>0)
            {
                Mode=(WeatherMode)(weatherOverride-1);
                timer=0f;
            }
            else if (AutomaticWeather)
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
            float rainTarget = Mode == WeatherMode.Thunderstorm ? Mathf.Clamp01(WeatherIntensity*1.25f) : Mode == WeatherMode.Rain ? WeatherIntensity : 0f;
            float snowTarget = Mode == WeatherMode.Snow ? WeatherIntensity : 0f;
            rainAmount = Mathf.MoveTowards(rainAmount,rainTarget,step);
            snowAmount = Mathf.MoveTowards(snowAmount,snowTarget,step);
            UpdateWetSurfaces(dt);
            bool exposed = ApplyLocalPrecipitation();
            if (WetCharacters && exposed)
            {
                characterWetness ??= new FAHCharacterWetness();
                characterWetness.Tick(FollowTarget, rainAmount, CharacterWetnessRadius);
            }
            else characterWetness?.Dispose();
            if (Mode == WeatherMode.Thunderstorm && rainAmount > .1f)
            {
                lightningTimer -= dt;
                if (lightningTimer <= 0f)
                {
                    lightningFlash = Random.Range(.6f,1f);
                    lightning?.Strike(FollowTarget);
                    lightningTimer = Random.Range(MinimumLightningInterval,
                        Mathf.Max(MinimumLightningInterval,MaximumLightningInterval));
                }
            }
            lightningFlash = Mathf.MoveTowards(lightningFlash, 0f, dt * 3.5f);
            lightning?.Show(lightningFlash);
            if (LightningLight)
            {
                LightningLight.intensity = LightningPeakIntensity * lightningFlash * (exposed ? 1f : .08f);
                LightningLight.enabled = lightningFlash > .02f;
            }
        }
        bool ApplyLocalPrecipitation()
        {
            var camera = MarsInvasion.EnvironmentCamera;
            if (!camera) camera = Camera.main;
            var target = camera ? camera.transform : FollowTarget;
            bool hasPrecipitation = rainAmount > .001f || snowAmount > .001f;
            bool region = !OrbitalPrisonWalkthrough.CampaignTransportActive && (EarthRegion ? target && Mathf.Abs(target.position.y - EarthRegion.transform.position.y) < 150f : !MarsInvasion.SuppressSurfaceWeather);
            bool exposed = target && region &&
                (!hasPrecipitation || !HasOverheadCover(target.position));
            float localRain = exposed ? rainAmount : 0f;
            float localSnow = exposed ? snowAmount : 0f;
            if (target)
            {
                Vector3 origin = target.position + Vector3.up * 10f;
                if (RainParticles) RainParticles.transform.position = origin;
                if (SnowParticles) SnowParticles.transform.position = origin;
                if (LightningLight) LightningLight.transform.position = target.position + Vector3.up * 18f;
            }

            bool cards = UseVertexWeatherCards && weatherCards != null && weatherCards.Valid;
            weatherCards?.Update(target, cards ? localRain : 0f, cards ? localSnow : 0f);
            SetEmission(RainParticles, cards ? 0f : localRain * 1250f);
            SetEmission(SnowParticles, cards ? 0f : localSnow * 55f);
            if (!exposed)
            {
                if (RainParticles && RainParticles.particleCount > 0) RainParticles.Clear();
                if (SnowParticles && SnowParticles.particleCount > 0) SnowParticles.Clear();
                if (splashes && splashes.particleCount > 0) splashes.Clear();
            }
            UpdateRainDetail(target, localRain);
            return exposed;
        }

        static bool HasOverheadCover(Vector3 eye)
        {
            const float roofSearch = 42f;
            // Roof meshes may expose only the top face to physics queries.
            return Physics.Raycast(eye + Vector3.up * roofSearch, Vector3.down, roofSearch - .25f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        WeatherMode PickWeather()
        {
            // Avoid long runs of identical weather while allowing clear breaks between systems.
            var choices = new System.Collections.Generic.List<WeatherMode>(5);
            if (Mode != WeatherMode.Clear) { choices.Add(WeatherMode.Clear); choices.Add(WeatherMode.Clear); }
            if (AllowRain && Mode != WeatherMode.Rain) choices.Add(WeatherMode.Rain);
            if (AllowSnow && Mode != WeatherMode.Snow) choices.Add(WeatherMode.Snow);
            if (AllowThunderstorms && AllowRain && Mode != WeatherMode.Thunderstorm) choices.Add(WeatherMode.Thunderstorm);
            return choices.Count == 0 ? WeatherMode.Clear : choices[Random.Range(0,choices.Count)];
        }
        static void SetEmission(ParticleSystem particles,float rate)
        {
            if (!particles) return;
            if (FAHQuality.Enabled)
                rate=Mathf.Min(rate,FAHQuality.Current.Limits.weatherParticles/Mathf.Max(.1f,particles.main.startLifetime.constantMax));
            var emission = particles.emission;
            emission.enabled = rate > .05f;
            emission.rateOverTime = rate;
            if (emission.enabled && !particles.isPlaying) particles.Play();
        }
    }
}
