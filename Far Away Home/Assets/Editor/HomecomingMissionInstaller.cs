#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HomecomingMissionInstaller
{
    [MenuItem("Tools/Far Away Home/Missions/Install Mission 01 - Homecoming")]
    static void Install()
    {
        if (SceneManager.GetActiveScene().path != "Assets/Main_Scene.unity")
        {
            EditorUtility.DisplayDialog("Mission 01", "Open Assets/Main_Scene.unity first. No changes made.", "OK");
            return;
        }
        GameObject root = GameObject.Find("FAH Mission 01 - Homecoming");
        if (root == null)
        {
            root = new GameObject("FAH Mission 01 - Homecoming");
            Undo.RegisterCreatedObjectUndo(root, "Create Mission 01");
        }
        HomecomingMission mission = root.GetComponent<HomecomingMission>();
        if (mission == null) mission = Undo.AddComponent<HomecomingMission>(root);

        GameObject companion = GameObject.Find("MainHub_FemaleSoldier_Companion");
        if (companion != null) mission.Companion = companion.transform;
        GameObject player = GameObject.Find("Player");
        if (player != null) mission.Player = player.transform;

        Transform ship = GameObject.Find("FAH Giant Spaceship - Generated")?.transform;
        Vector3 origin = ship != null ? ship.position : Vector3.zero;
        mission.PreparationPoint = Marker(root.transform, "01 Equipment Preparation", origin + new Vector3(36f, 1.5f, 0f));
        mission.AirlockPoint = Marker(root.transform, "02 Airlock Departure", origin + new Vector3(72f, 1.5f, 72f));
        mission.StationPoint = Marker(root.transform, "03 Research Station Arrival", origin + new Vector3(110f, 1.5f, 72f));
        mission.DataCorePoint = Marker(root.transform, "04 Data Core", origin + new Vector3(120f, 1.5f, 72f));
        mission.ReturnPoint = Marker(root.transform, "05 Return Home", origin + new Vector3(36f, 1.5f, 36f));
        mission.HostilesRequired = 0; // placeholder until real enemy death events are wired
        EditorUtility.SetDirty(mission);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Homecoming mission installed",
            "Mission controller and editable objective markers are ready. IMPORTANT: Research Station and Data Core are markers only; no station or enemies were generated. Move markers to reachable locations. HostilesRequired is 0 until enemy deaths are integrated. Save the scene and test the objective HUD.", "OK");
    }

    static Transform Marker(Transform parent, string name, Vector3 defaultPosition)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing; // preserve user adjustments
        GameObject marker = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(marker, "Create mission marker");
        marker.transform.SetParent(parent, true);
        marker.transform.position = defaultPosition;
        return marker.transform;
    }
}
#endif
