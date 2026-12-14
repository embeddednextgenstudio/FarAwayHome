using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class MeridianClothingStorePreview
{
    static MeridianClothingStorePreview()
    {
        EditorSceneManager.sceneOpened += (_, _) => Refresh();
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) Remove();
            if (state == PlayModeStateChange.EnteredEditMode) Refresh();
        };
        AssemblyReloadEvents.beforeAssemblyReload += Remove;
        EditorApplication.delayCall += Refresh;
    }

    static void Refresh()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
            return;
        for (int i = 0; i < SceneManager.sceneCount; i++)
            MeridianClothingStore.Build(SceneManager.GetSceneAt(i), preview: true);
    }

    static void Remove()
    {
        foreach (var shop in Resources.FindObjectsOfTypeAll<MeridianClothingStore>())
            if (shop.gameObject.scene.IsValid() && (shop.gameObject.hideFlags & HideFlags.DontSaveInEditor) != 0)
                Object.DestroyImmediate(shop.gameObject);
    }

    [MenuItem("Tools/Far Away Home/World/Find Cut & Weave")]
    static void ShowShop()
    {
        Refresh();
        MeridianClothingStore shop = null;
        for (int i = 0; i < SceneManager.sceneCount && !shop; i++)
            shop = MeridianClothingStore.Build(SceneManager.GetSceneAt(i), preview: !EditorApplication.isPlaying);
        if (!shop)
        {
            EditorUtility.DisplayDialog("Find Cut & Weave", "Open Assets/Main_Scene.unity to view the shop.", "OK");
            return;
        }
        Selection.activeGameObject = shop.gameObject;
        EditorGUIUtility.PingObject(shop.gameObject);
        SceneView.lastActiveSceneView?.FrameSelected();
    }
}
