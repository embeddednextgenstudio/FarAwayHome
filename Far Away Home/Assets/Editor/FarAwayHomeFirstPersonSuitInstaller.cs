#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FarAwayHomeFirstPersonSuitInstaller
{
    [MenuItem("Tools/Far Away Home/Player/Install FPS Astronaut Suit and Visor")]
    static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("FPS Astronaut Suit", "Exit Play Mode first.", "OK");
            return;
        }
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("FPS Astronaut Suit",
                "No Player-tagged GameObject in the active scene. Open Main_Scene first.", "OK");
            return;
        }
        Camera camera = player.GetComponentInChildren<Camera>(true);
        if (camera == null)
        {
            EditorUtility.DisplayDialog("FPS Astronaut Suit", "Player camera not found.", "OK");
            return;
        }
        FarAwayHomeFirstPersonSuit suit = player.GetComponent<FarAwayHomeFirstPersonSuit>();
        if (suit == null) suit = Undo.AddComponent<FarAwayHomeFirstPersonSuit>(player);
        suit.ViewCamera = camera;
        EditorUtility.SetDirty(suit);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = player;
        EditorUtility.DisplayDialog("FPS Astronaut Suit",
            "Installed on Player. Save the scene, then test in Play Mode. The script creates low-poly armored arms and gloves at runtime, and adds a reactive visor overlay. " +
            "This is a lightweight visual prototype; it does not replace your weapon or create a true rendered face reflection. " +
            "Tune Arm Scale and Visor Opacity on the component.", "OK");
    }
}
#endif
