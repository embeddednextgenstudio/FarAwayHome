#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Redirects the FPS sample scene to the actual Far Away Home scene at editor startup.
/// Only redirects the known sample scene, never unrelated scenes or dirty edits.
/// </summary>
[InitializeOnLoad]
public static class FarAwayHomeDefaultScene
{
    const string MainScene = "Assets/Main_Scene.unity";
    const string SampleScene = "Assets/FPS/Scenes/MainScene.unity";
    const string Preference = "FarAwayHome.OpenMainSceneOnStartup";
    const string SessionKey = "FarAwayHome.DefaultSceneCheckedThisEditorSession";

    static FarAwayHomeDefaultScene()
    {
        EditorApplication.delayCall += CheckStartupScene;
    }

    [MenuItem("Tools/Far Away Home/Editor/Automatically Open Main_Scene On Startup")]
    static void Toggle()
    {
        bool next = !EditorPrefs.GetBool(Preference, true);
        EditorPrefs.SetBool(Preference, next);
        Debug.Log("Far Away Home: automatic Main_Scene startup " + (next ? "enabled" : "disabled") + ".");
    }

    [MenuItem("Tools/Far Away Home/Editor/Automatically Open Main_Scene On Startup", true)]
    static bool ValidateToggle()
    {
        Menu.SetChecked("Tools/Far Away Home/Editor/Automatically Open Main_Scene On Startup",
            EditorPrefs.GetBool(Preference, true));
        return true;
    }

    [MenuItem("Tools/Far Away Home/Editor/Open Main_Scene Now")]
    static void OpenNow()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScene) == null)
        {
            Debug.LogWarning("Far Away Home: cannot find " + MainScene);
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
    }

    static void CheckStartupScene()
    {
        if (SessionState.GetBool(SessionKey, false)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += CheckStartupScene;
            return;
        }
        SessionState.SetBool(SessionKey, true);
        if (!EditorPrefs.GetBool(Preference, true)) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScene) == null) return;

        // Never override another user's active work or a deliberate different scene.
        if (SceneManager.sceneCount != 1) return;
        Scene current = SceneManager.GetActiveScene();
        if (!current.IsValid() || current.path != SampleScene || current.isDirty) return;

        EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
        Debug.Log("Far Away Home: opened Main_Scene instead of the FPS sample MainScene.");
    }
}
#endif
