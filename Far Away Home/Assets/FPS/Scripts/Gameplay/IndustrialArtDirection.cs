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
            if (!budget)
            {
                if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset source) return;
                previous=QualitySettings.renderPipeline;
                budget=Instantiate(source);
                budget.hideFlags=HideFlags.HideAndDontSave;
                budget.useSRPBatcher=true;
                QualitySettings.renderPipeline=budget;
            }
            var b=FAHQuality.Current.Limits;
            budget.shadowDistance=Mathf.Clamp(b.shadows,10,120);
            budget.shadowCascadeCount=Mathf.Clamp(b.cascades,1,4);
            lastTier=FAHQuality.Level;
        }

        internal static bool Active => IsGameplayScene(SceneManager.GetActiveScene());

        static bool IsGameplayScene(Scene scene) => scene.name is
            "Main_Scene" or "MainScene" or "Earth" or "ShipInterior" or "OrbitalPrison";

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
            SceneManager.activeSceneChanged += SceneChanged;
            SceneChanged(default, SceneManager.GetActiveScene());
        }

        void SceneChanged(Scene previous, Scene current)
        {
            volume.enabled = IsGameplayScene(current);
            mars = null;
            earth = null;
            nextCameraScan = nextWeatherScan = 0f;
            if (!volume.enabled) RestoreCameras();
        }

        void LateUpdate()
        {
            ApplyBudget();
            if (!volume.enabled) return;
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
                    if (data.antialiasing == AntialiasingMode.None) data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                }
            }
            if (Time.unscaledTime >= nextWeatherScan)
            {
                nextWeatherScan = Time.unscaledTime + 2f;
                if (!mars) mars = FindAnyObjectByType<MarsDayNightWeather>();
                if (!earth) earth = FindAnyObjectByType<EarthDistrict>();
            }
            var scene = SceneManager.GetActiveScene().name;
            bool earthSurface = scene == "Earth" || MarsInvasion.OnShadowsEarth;
            bool surface = earthSurface || scene == "Main_Scene" && !MarsInvasion.SuppressSurfaceWeather;
            float hour = earthSurface && earth ? earth.Hour : mars ? mars.TimeOfDay : 12f;
            float day = surface ? Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-.12f,.25f,Mathf.Sin((hour-6f)*Mathf.PI/12f))) : .65f;
            color.postExposure.Override(surface ? Mathf.Lerp(.16f,-.08f,day) : .08f);
            color.contrast.Override(surface ? 18f : 13f);
            color.saturation.Override(surface ? -18f : -13f);
            color.colorFilter.Override(surface ? Color.Lerp(new Color(.91f,.96f,1f),new Color(1f,.98f,.93f),day) : new Color(.97f,.99f,1f));
            white.temperature.Override(surface ? Mathf.Lerp(-7f,5f,day) : -2f);
            white.tint.Override(scene == "OrbitalPrison" ? 0f : -2f);
            vignette.intensity.Override(surface ? .12f : .10f);
            vignette.smoothness.Override(.55f);
            bloom.threshold.Override(1.25f);
            bloom.intensity.Override(surface ? Mathf.Lerp(.22f,.13f,day) : .17f);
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
            SceneManager.activeSceneChanged -= SceneChanged;
            if (budget && QualitySettings.renderPipeline==budget) QualitySettings.renderPipeline=previous;
            if (budget && !InvasionGraphicsBudget.Reduced) Destroy(budget);
            RestoreCameras();
            if (grade) Destroy(grade);
            if (instance == this) instance = null;
        }
    }
}
