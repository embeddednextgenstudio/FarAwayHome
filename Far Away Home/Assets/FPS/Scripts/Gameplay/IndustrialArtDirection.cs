using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    /// <summary>Applies the shared industrial grade to gameplay cameras, including vehicle and cinematic cameras.</summary>
    [DefaultExecutionOrder(-500)]
    internal sealed class IndustrialArtDirection : MonoBehaviour
    {
        struct CameraSettings
        {
            public bool Post;
            public LayerMask Mask;
            public AntialiasingMode AA;
        }

        static IndustrialArtDirection instance;
        readonly Dictionary<UniversalAdditionalCameraData, CameraSettings> cameras = new();
        Volume volume;
        VolumeProfile grade;
        ColorAdjustments color;
        WhiteBalance white;
        Vignette vignette;
        Bloom bloom;
        Tonemapping tone;
        MotionBlur blur;
        FilmGrain grain;
        DepthOfField focus;
        readonly Dictionary<string,Volume> zoneGrades = new();
        string lastScene;

        void ZoneGrade(string zone,float exposure,float saturation,float temperature)
        {
            var child=new GameObject(zone+" grade");
            child.transform.SetParent(transform,false);
            var layer=child.AddComponent<Volume>();
            layer.isGlobal=true; layer.priority=151; layer.weight=0;
            layer.sharedProfile=ScriptableObject.CreateInstance<VolumeProfile>();
            var gradeColor=layer.sharedProfile.Add<ColorAdjustments>();
            gradeColor.postExposure.Override(exposure);
            gradeColor.saturation.Override(saturation);
            layer.sharedProfile.Add<WhiteBalance>().temperature.Override(temperature);
            zoneGrades.Add(zone,layer);
        }
        MarsDayNightWeather mars;
        EarthDistrict earth;
        float nextCameraScan, nextWeatherScan;
        Camera[] cameraBuffer = new Camera[8];
        UniversalRenderPipelineAsset budget;
        RenderPipelineAsset previous;
        FAHQuality.Tier? lastTier;
        void ApplyBudget()
        {
            if (InvasionGraphicsBudget.Reduced) return;
            if (!volume.enabled || !FAHQuality.Enabled)
            {
                if (budget && QualitySettings.renderPipeline == budget) QualitySettings.renderPipeline = previous;
                if (budget) Destroy(budget);
                budget=null; lastTier=null;
                return;
            }
            if (lastTier==FAHQuality.Level) return;
            if (!budget) previous=QualitySettings.renderPipeline;
            var config=FAHQuality.Current;
            bool high=FAHQuality.Level>=FAHQuality.Tier.High && SystemInfo.supportsComputeShaders;
            // Avoid Forward's per-renderer light swaps on busy streets.
            bool clustered=FAHQuality.Level>=FAHQuality.Tier.Medium && SystemInfo.supportsComputeShaders && config.clusteredPipeline;
            var source=clustered ? config.clusteredPipeline : config.economyPipeline;
            if(!source) source=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if(!source)return;
            var old=budget;
            budget=Instantiate(source);
            budget.hideFlags=HideFlags.HideAndDontSave;
            budget.useSRPBatcher=true;
            if(high && config.allowResidentDrawer && SystemInfo.supportsInstancing && SystemInfo.supportsComputeShaders &&
                SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D12)
            {
                budget.gpuResidentDrawerMode=GPUResidentDrawerMode.InstancedDrawing;
                budget.gpuResidentDrawerEnableOcclusionCullingInCameras=true;
            }
            if(FAHQuality.Level==FAHQuality.Tier.Low)
            {
                budget.renderScale=Mathf.Min(.78f,source.renderScale);
                budget.msaaSampleCount=1;
            }
            QualitySettings.renderPipeline=budget;
            if(old)Destroy(old);
            var b=FAHQuality.Current.Limits;
            // The rescue ship can expose 24 point-light faces in one view.
            budget.additionalLightsShadowmapResolution=2048;
            budget.shadowDistance=Mathf.Clamp(b.shadows,10,120);
            budget.shadowCascadeCount=Mathf.Clamp(b.cascades,1,4);
            lastTier=FAHQuality.Level;
        }

        internal static bool Active => IsGameplayScene(SceneManager.GetActiveScene());

        static bool IsGameplayScene(Scene scene) => scene.name is
            "Main_Scene" or "MainScene" or "Earth" or "ShipInterior" or "OrbitalPrison" or "FAHStreetSlice";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (instance) return;
            var root = new GameObject("FAH Industrial Art Direction");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<IndustrialArtDirection>();
        }

        void Awake()
        {
            gameObject.AddComponent<FAHFrameMeter>();
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 150f;
            grade = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = grade;
            color = grade.Add<ColorAdjustments>(true);
            white = grade.Add<WhiteBalance>(true);
            vignette = grade.Add<Vignette>(true);
            bloom = grade.Add<Bloom>(true);
            tone=grade.Add<Tonemapping>();
            blur=grade.Add<MotionBlur>();
            blur.mode.Override(MotionBlurMode.CameraOnly);
            blur.intensity.Override(.08f);
            grain=grade.Add<FilmGrain>();
            grain.intensity.Override(.08f);
            focus=grade.Add<DepthOfField>();
            focus.mode.Override(DepthOfFieldMode.Gaussian);
            focus.gaussianStart.Override(3f);
            focus.gaussianEnd.Override(10f);
            ZoneGrade("Moon",.14f,-12,-4);
            ZoneGrade("Space",.10f,-6,-5);
            ZoneGrade("Prison",.22f,-10,-6);
            ZoneGrade("Ship",.17f,-12,3);
            ZoneGrade("Earth",.04f,-8,3);
            SceneManager.activeSceneChanged += SceneChanged;
            SceneChanged(default, SceneManager.GetActiveScene());
        }

        void SceneChanged(Scene previous, Scene current)
        {
            lastScene=current.name;
            if (lastScene=="Main_Scene")
            {
                var plume=Resources.Load<Material>("LunarVapor");
                if(plume)
                    foreach(var jet in FindObjectsByType<ParticleSystemRenderer>(FindObjectsInactive.Include))
                        if(!jet.sharedMaterial && jet.name.StartsWith("Cold Gas Jet ")) jet.sharedMaterial=plume;
            }
            volume.enabled = IsGameplayScene(current);
            foreach(var layer in zoneGrades.Values) {layer.enabled=volume.enabled;layer.weight=0;}
            mars = null;
            earth = null;
            nextCameraScan = nextWeatherScan = 0f;
            if (!volume.enabled) RestoreCameras();
        }

        readonly Dictionary<UniversalAdditionalLightData,int> originalShadowTiers = new();
        void BudgetLocalShadows()
        {
            // A point light needs six atlas tiles. Fixed 256px tiles fit two points
            // and four spots without the atlas changing resolution as the view rotates.
            foreach (var lamp in FindObjectsByType<Light>())
            {
                if (lamp.shadows == LightShadows.None || lamp.type == LightType.Directional) continue;
                var data = lamp.GetUniversalAdditionalLightData();
                if (originalShadowTiers.ContainsKey(data)) continue;
                originalShadowTiers.Add(data,data.additionalLightsShadowResolutionTier);
                data.additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
            }
        }

        Vector3 lastEye;
        float speed;
        UniversalAdditionalCameraData depthOwner;
        CameraOverrideOption oldDepth;
        void SetMistDepth(Camera cam)
        {
            if (depthOwner && depthOwner.GetComponent<Camera>()==cam) return;
            if (depthOwner) depthOwner.requiresDepthOption=oldDepth;
            depthOwner=cam ? cam.GetUniversalAdditionalCameraData() : null;
            if (!depthOwner) return;
            oldDepth=depthOwner.requiresDepthOption;
            depthOwner.requiresDepthTexture=true;
        }
        GameObject mist;
        Material mistMaterial;
        void SunMist(Camera eye,bool visible)
        {
            SetMistDepth(visible ? eye : null);
            if (mist) mist.SetActive(visible);
            if (!visible) return;
            if (!mist)
            {
                var shader = Resources.Load<Shader>("FAHSunMist");
                if (!shader) return;
                mist = GameObject.CreatePrimitive(PrimitiveType.Quad);
                mist.name = "Canopy scattering";
                mist.GetComponent<Collider>().enabled=false;
                var mesh=mist.GetComponent<MeshRenderer>();
                mesh.shadowCastingMode=ShadowCastingMode.Off;
                mesh.sharedMaterial=mistMaterial=new Material(shader);
            }
            mistMaterial.SetVector("_MistEye",eye.transform.position);
            var tr=mist.transform;
            tr.SetPositionAndRotation(eye.transform.position+eye.transform.forward*(eye.nearClipPlane+.1f),eye.transform.rotation);
            tr.localScale=Vector3.one*8;
        }

        void LateUpdate()
        {
            ApplyBudget();
            if (!volume.enabled) { SunMist(null,false); return; }
            if (Time.unscaledTime >= nextCameraScan)
            {
                nextCameraScan = Time.unscaledTime + .25f;
                if (Camera.allCamerasCount>cameraBuffer.Length) cameraBuffer=new Camera[Camera.allCamerasCount+4];
                int count=Camera.GetAllCameras(cameraBuffer);
                for (int i=0;i<count;i++)
                {
                    var camera=cameraBuffer[i];
                    if (!camera || camera.cameraType != CameraType.Game || camera.targetTexture) continue;
                    var data = camera.GetUniversalAdditionalCameraData();
                    if (data.renderType != CameraRenderType.Base) continue;
                    if (!cameras.ContainsKey(data)) cameras.Add(data, new CameraSettings { Post = data.renderPostProcessing, Mask = data.volumeLayerMask, AA = data.antialiasing });
                    data.renderPostProcessing = true;
                    data.volumeLayerMask |= 1;
                    if (cameras[data].AA == AntialiasingMode.None)
                        data.antialiasing = FAHQuality.Enabled && FAHQuality.Level >= FAHQuality.Tier.Medium
                            ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
                            : AntialiasingMode.FastApproximateAntialiasing;
                }
            }
            if (Time.unscaledTime >= nextWeatherScan)
            {
                nextWeatherScan = Time.unscaledTime + 2f;
                BudgetLocalShadows();
                if (!mars) mars = FindAnyObjectByType<MarsDayNightWeather>();
                if (!earth) earth = FindAnyObjectByType<EarthDistrict>();
            }
            var scene = lastScene;
            bool enhance=FAHQuality.Enabled;
            var tier=FAHQuality.Level;
            string region=FAHFrameMeter.Zone;
            foreach(var pair in zoneGrades)
                pair.Value.weight=Mathf.MoveTowards(pair.Value.weight,enhance && pair.Key==region?1f:0f,Time.unscaledDeltaTime*2);
            tone.mode.Override(enhance ? (tier>=FAHQuality.Tier.High ? TonemappingMode.ACES : TonemappingMode.Neutral) : TonemappingMode.None);
            tone.active=enhance;
            var eye = Camera.main;
            bool cinematic = enhance && tier>=FAHQuality.Tier.High && eye && !eye.orthographic;
            float travel = eye ? Vector3.Distance(eye.transform.position,lastEye) : 0;
            if (eye) lastEye=eye.transform.position;
            float pace=travel/Mathf.Max(.001f,Time.unscaledDeltaTime);
            speed = pace>150 ? 0 : Mathf.Lerp(speed,pace,1-Mathf.Exp(-8*Time.unscaledDeltaTime));
            bool airCombat = MarsInvasion.CityAirCombat || MarsInvasion.RemoteBattle;
            blur.active=cinematic && !airCombat && !DialogueCloseUp.IsActive && speed>.75f;
            blur.intensity.Override(.16f*Mathf.InverseLerp(.75f,22f,speed));
            grain.active=enhance && !airCombat && tier==FAHQuality.Tier.Ultra;
            focus.active=enhance && tier>=FAHQuality.Tier.High && (DialogueCloseUp.IsActive || FAHStreetSlice.InDialogue);
            bool earthSurface = scene == "Earth" || MarsInvasion.OnShadowsEarth;
            bool surface = earthSurface || (scene is "Main_Scene" or "FAHStreetSlice") && region!="Moon" && region!="Space" && !MarsInvasion.SuppressSurfaceWeather;
            float hour = earthSurface && earth ? earth.Hour : mars ? mars.TimeOfDay : 12f;
            float day = surface ? Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-.12f,.25f,Mathf.Sin((hour-6f)*Mathf.PI/12f))) : .65f;
            SunMist(eye, cinematic && !airCombat && surface && day>.1f && !DialogueCloseUp.IsActive);
            if (focus.active)
            {
                float depth = DialogueCloseUp.EyeDepth;
                focus.gaussianStart.Override(depth+.38f);
                focus.gaussianEnd.Override(depth+4.8f);
            }
            color.postExposure.Override(surface ? Mathf.Lerp(.16f,-.08f,day) : .08f);
            color.contrast.Override(surface ? 8f : 13f);
            color.saturation.Override(surface ? 0f : -13f);
            color.colorFilter.Override(surface ? Color.Lerp(new Color(.91f,.96f,1f),new Color(1f,.98f,.93f),day) : new Color(.97f,.99f,1f));
            white.temperature.Override(surface ? Mathf.Lerp(-7f,5f,day) : -2f);
            white.tint.Override(scene == "OrbitalPrison" ? 0f : -2f);
            vignette.intensity.Override(surface ? .12f : .10f);
            vignette.smoothness.Override(.55f);
            bloom.threshold.Override(1.25f);
            bloom.intensity.Override((surface ? Mathf.Lerp(.22f,.13f,day) : .17f)*(enhance?FAHQuality.Current.Limits.bloom:1f));
            bloom.scatter.Override(.52f);
            bloom.tint.Override(new Color(1f,.96f,.9f));
        }

        void RestoreCameras()
        {
            foreach (var pair in cameras)
            {
                if (!pair.Key) continue;
                pair.Key.renderPostProcessing = pair.Value.Post;
                pair.Key.volumeLayerMask = pair.Value.Mask;
                pair.Key.antialiasing = pair.Value.AA;
            }
            cameras.Clear();
        }

        void OnDestroy()
        {
            SetMistDepth(null);
            if (mist) Destroy(mist);
            if (mistMaterial) Destroy(mistMaterial);
            if (Application.isPlaying)
                foreach (var entry in originalShadowTiers)
                    if (entry.Key) entry.Key.additionalLightsShadowResolutionTier = entry.Value;
            SceneManager.activeSceneChanged -= SceneChanged;
            if (budget && QualitySettings.renderPipeline==budget) QualitySettings.renderPipeline=previous;
            if (budget && !InvasionGraphicsBudget.Reduced) Destroy(budget);
            RestoreCameras();
            foreach(var layer in zoneGrades.Values) if(layer && layer.sharedProfile) Destroy(layer.sharedProfile);
            if (grade) Destroy(grade);
            if (instance == this) instance = null;
        }
    }
}
