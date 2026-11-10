#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HomecomingWaypointInstaller
{
    [MenuItem("Tools/Far Away Home/Missions/Enable Mission Waypoint Indicators")]
    static void Install()
    {
        GameObject root = GameObject.Find("FAH Mission 01 - Homecoming");
        HomecomingMission mission = root != null ? root.GetComponent<HomecomingMission>() : null;
        if (mission == null)
        {
            EditorUtility.DisplayDialog("Mission waypoints",
                "Open Main_Scene and install Mission 01 - Homecoming first.", "OK");
            return;
        }
        HomecomingWaypointHUD waypoint = root.GetComponent<HomecomingWaypointHUD>();
        if (waypoint == null) waypoint = Undo.AddComponent<HomecomingWaypointHUD>(root);
        waypoint.Mission = mission;
        waypoint.ShowWaypoint = true;
        EditorUtility.SetDirty(waypoint);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Mission waypoints enabled",
            "Mission 01 now shows a direction marker and distance to the next objective. Verify Player, Companion and mission marker references in the Inspector, then save Main_Scene and test in Play Mode.", "OK");
    }
}
#endif
