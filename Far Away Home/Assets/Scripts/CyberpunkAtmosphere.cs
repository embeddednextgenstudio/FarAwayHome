using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Keeps existing serialized CyberpunkAtmosphere references valid. Rendering starts without the old global grade.
public sealed class CyberpunkAtmosphere : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCallbacks()
    {
        SceneManager.sceneLoaded -= DisableSceneCameras;
        RenderPipelineManager.beginContextRendering -= DisableContextCameras;
        Camera.onPreCull -= DisableCamera;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded += DisableSceneCameras;
        RenderPipelineManager.beginContextRendering += DisableContextCameras;
        Camera.onPreCull += DisableCamera;
    }

    static void DisableSceneCameras(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                DisableCamera(camera);
    }

    // URP invokes this before initializing the camera stack. It also catches new runtime cameras.
    static void DisableContextCameras(ScriptableRenderContext context, List<Camera> cameras)
    {
        foreach (Camera camera in cameras)
            DisableCamera(camera);
    }

    static void DisableCamera(Camera camera)
    {
        if (!camera) return;
        if (camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) && data.renderPostProcessing)
            data.renderPostProcessing = false;
        if (camera.TryGetComponent<UnityEngine.PostProcessing.PostProcessingBehaviour>(out var legacy) && legacy.enabled)
            legacy.enabled = false;
    }
}

