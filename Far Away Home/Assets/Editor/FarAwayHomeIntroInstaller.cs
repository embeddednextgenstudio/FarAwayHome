using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FarAwayHomeIntroInstaller
{
    const string IntroScene = "Assets/FPS/Scenes/IntroMenu.unity";
    const string GameplayScene = "Assets/Main_Scene.unity";

    [MenuItem("Tools/Far Away Home/Install Cinematic Studio Intro + Press Start")]
    static void Install()
    {
        if (!System.IO.File.Exists(IntroScene))
        {
            EditorUtility.DisplayDialog("Intro installation", "Cannot find " + IntroScene, "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = EditorSceneManager.OpenScene(IntroScene, OpenSceneMode.Single);

        // Keep the existing intro scene assets intact, but disable the original
        // visible UI roots to prevent overlapping menus.
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "FAH Cinematic Studio Intro") continue;
            if (root.GetComponentInChildren<Canvas>(true) != null)
            {
                foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
                    canvas.enabled = false;
            }
        }

        GameObject host = GameObject.Find("FAH Cinematic Studio Intro");
        if (host == null) host = new GameObject("FAH Cinematic Studio Intro");
        FarAwayHomeCinematicIntro intro = host.GetComponent<FarAwayHomeCinematicIntro>();
        if (intro == null) intro = host.AddComponent<FarAwayHomeCinematicIntro>();
        intro.StartScene = "Main_Scene";

        // Try to find imported logo textures by filename. If they are not in the
        // Unity project yet, users can drag them onto the two fields later.
        if (intro.EmbeddedNextgenLogo == null)
            intro.EmbeddedNextgenLogo = FindLogo("LxtDjwpx", "ENX", "EmbeddedNextgen");
        if (intro.NovaTrinityLogo == null)
            intro.NovaTrinityLogo = FindLogo("NTS-1", "NovaTrinity", "Nova Trinity");

        EditorUtility.SetDirty(intro);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        // Preserve other enabled scenes, only make intro first and add gameplay
        // when missing. This is repeat-safe.
        var current = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        current.RemoveAll(s => s.path == IntroScene);
        current.Insert(0, new EditorBuildSettingsScene(IntroScene, true));
        if (!current.Exists(s => s.path == GameplayScene))
            current.Add(new EditorBuildSettingsScene(GameplayScene, true));
        else
            foreach (var s in current) if (s.path == GameplayScene) s.enabled = true;
        EditorBuildSettings.scenes = current.ToArray();

        EditorUtility.DisplayDialog("Cinematic intro installed",
            "IntroMenu is now the first build scene. Assign the ENX and Nova Trinity logo textures to FAH Cinematic Studio Intro if they were not found automatically. Press Play to preview. Press Enter/Space or controller A to skip and start.", "OK");
        Selection.activeGameObject = host;
    }

    static Texture2D FindLogo(params string[] names)
    {
        foreach (string name in names)
        {
            string[] ids = AssetDatabase.FindAssets(name + " t:Texture2D");
            foreach (string id in ids)
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (texture != null) return texture;
            }
        }
        return null;
    }
}
