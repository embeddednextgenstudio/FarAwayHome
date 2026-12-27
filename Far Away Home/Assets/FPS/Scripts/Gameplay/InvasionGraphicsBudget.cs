using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    internal static class InvasionGraphicsBudget
    {
        const int ConstrainedVramMb = 6400;
        static bool active;
        static bool shadowsProfile;
        static int previousMipLimit;
        static RenderPipelineAsset previousPipeline;
        static UniversalRenderPipelineAsset invasionPipeline;

        internal static bool Reduced => active;
        internal static bool ShadowsReduced => active && shadowsProfile;

        internal static void PrepareLaunch(bool shadows)
        {
            int vram = SystemInfo.graphicsMemorySize;
            shadowsProfile = shadows;
            if (shadows || vram <= 0 || vram <= ConstrainedVramMb || SystemInfo.systemMemorySize <= 16500)
                Apply();
            if (shadowsProfile && invasionPipeline)
            {
                invasionPipeline.renderScale = Mathf.Min(invasionPipeline.renderScale, .72f);
                invasionPipeline.msaaSampleCount = 1;
                invasionPipeline.shadowCascadeCount = 1;
            }
            Application.lowMemory -= OnLowMemory;
            Application.lowMemory += OnLowMemory;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            SceneManager.activeSceneChanged += OnSceneChanged;
        }

        static void OnLowMemory() => Apply();

        static void Apply()
        {
            if (active) return;
            active = true;
            previousMipLimit = QualitySettings.globalTextureMipmapLimit;
            QualitySettings.globalTextureMipmapLimit = Mathf.Max(previousMipLimit, 2);

            previousPipeline = QualitySettings.renderPipeline;
            var source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            // Keep the Forward+ light list in constrained missions too. Forward swaps
            // the four lights assigned to each surface as combat lights move.
            if (SystemInfo.supportsComputeShaders && FAHQuality.Current.clusteredPipeline)
                source = FAHQuality.Current.clusteredPipeline;
            if (source)
            {
                invasionPipeline = Object.Instantiate(source);
                invasionPipeline.name = shadowsProfile ? "Mission 2 rendering budget" : "Mission 1 reduced GPU memory";
                invasionPipeline.hideFlags = HideFlags.HideAndDontSave;
                invasionPipeline.renderScale = Mathf.Min(source.renderScale, .72f);
                invasionPipeline.mainLightShadowmapResolution = Mathf.Min(source.mainLightShadowmapResolution, 1024);
                invasionPipeline.shadowCascadeCount = 1;
                invasionPipeline.msaaSampleCount = 1;
                invasionPipeline.shadowDistance = Mathf.Min(source.shadowDistance, 35f);
                invasionPipeline.additionalLightsShadowmapResolution = Mathf.Min(source.additionalLightsShadowmapResolution, 1024);
                QualitySettings.renderPipeline = invasionPipeline;
            }
            Debug.Log($"[Mission graphics] Reduced GPU memory profile active ({SystemInfo.graphicsMemorySize} MB reported VRAM).");
        }

        static void OnSceneChanged(Scene previous, Scene next)
        {
            if (previous.name == "Main_Scene" && next.name != "Main_Scene") Restore();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Restore()
        {
            Application.lowMemory -= OnLowMemory;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            shadowsProfile = false;
            if (!active) return;
            active = false;
            QualitySettings.globalTextureMipmapLimit = previousMipLimit;
            if (invasionPipeline && QualitySettings.renderPipeline == invasionPipeline)
                QualitySettings.renderPipeline = previousPipeline;
            if (invasionPipeline) Object.Destroy(invasionPipeline);
            previousPipeline = null;
            invasionPipeline = null;
        }
    }
}
