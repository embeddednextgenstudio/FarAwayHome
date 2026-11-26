using FarAwayHome.Exploration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PlanetExpeditionPrototypeInstaller
{
    [MenuItem("Tools/Far Away Home/Exploration/Create Expedition Test Scene")]
    static void Create()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var sun = new GameObject("Expedition Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.2f;
        sun.transform.rotation = Quaternion.Euler(45,-30,0);
        RenderSettings.ambientLight = Color.gray;
        new GameObject("Expedition Player").AddComponent<PlanetExpeditionPrototype>();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Expedition test scene created. Press Play; save under a new scene name if desired.");
    }
}
