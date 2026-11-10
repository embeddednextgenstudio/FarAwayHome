#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using Unity.FPS.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Uses a selected, existing enemy prefab rather than guessing which bot prefab is correct.</summary>
public static class HomecomingEncounterInstaller
{
    [MenuItem("Tools/Far Away Home/Missions/Populate Station With Selected Enemy Prefab")]
    static void Populate()
    {
        GameObject prefab = Selection.activeObject as GameObject;
        if (prefab == null || !PrefabUtility.IsPartOfPrefabAsset(prefab))
        {
            EditorUtility.DisplayDialog("Mission 01 enemies", "Select an enemy PREFAB asset in the Project window first (not a scene instance).", "OK");
            return;
        }
        Health prefabHealth = prefab.GetComponentInChildren<Health>(true);
        if (prefabHealth == null)
        {
            EditorUtility.DisplayDialog("Mission 01 enemies", "Selected prefab has no FPS Health component. Select a real hostile bot prefab.", "OK");
            return;
        }
        GameObject station = GameObject.Find("FAH Mission 01 - Research Station");
        GameObject missionObject = GameObject.Find("FAH Mission 01 - Homecoming");
        HomecomingMission mission = missionObject != null ? missionObject.GetComponent<HomecomingMission>() : null;
        if (station == null || mission == null)
        {
            EditorUtility.DisplayDialog("Mission 01 enemies", "Install Mission 01 and build the Research Station first.", "OK");
            return;
        }
        Transform group = station.transform.Find("Mission Hostiles");
        if (group == null)
        {
            GameObject go = new GameObject("Mission Hostiles");
            Undo.RegisterCreatedObjectUndo(go, "Create encounter group");
            go.transform.SetParent(station.transform, false);
            group = go.transform;
        }
        // Do not duplicate an already installed encounter or overwrite manually edited bots.
        if (group.childCount > 0)
        {
            EditorUtility.DisplayDialog("Mission 01 enemies", "Enemy encounter already exists. Existing enemies preserved.", "OK");
            return;
        }
        Vector3[] positions = {
            new Vector3(-4f, 0f, 24f),
            new Vector3(4f, 0f, 29f),
            new Vector3(0f, 0f, 45f)
        };
        for (int i = 0; i < positions.Length; i++)
        {
            GameObject enemy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, station.scene);
            Undo.RegisterCreatedObjectUndo(enemy, "Place Mission 01 enemy");
            enemy.name = "Homecoming Hostile " + (i + 1);
            enemy.transform.SetParent(group, true);
            enemy.transform.position = station.transform.TransformPoint(positions[i]);
            enemy.transform.rotation = station.transform.rotation;
            HomecomingHostileObjective tracker = enemy.GetComponent<HomecomingHostileObjective>();
            if (tracker == null) tracker = Undo.AddComponent<HomecomingHostileObjective>(enemy);
            tracker.Mission = mission;
            tracker.EnemyHealth = enemy.GetComponentInChildren<Health>(true);
            EditorUtility.SetDirty(tracker);
        }
        mission.HostilesRequired = positions.Length;
        EditorUtility.SetDirty(mission);
        EditorSceneManager.MarkSceneDirty(station.scene);
        Selection.activeGameObject = group.gameObject;
        EditorUtility.DisplayDialog("Encounter installed",
            "Placed 3 instances of your selected enemy prefab in the station and linked their Health.OnDie events to Mission 01. Bake/update NavMesh before Play Mode, check enemy positions, and test combat. Existing enemies were not modified.", "OK");
    }
}
#endif
