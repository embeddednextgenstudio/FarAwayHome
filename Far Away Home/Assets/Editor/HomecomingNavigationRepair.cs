#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>One-click bake for the project's existing NavMeshComponents NavMeshSurface.</summary>
public static class HomecomingNavigationRepair
{
    [MenuItem("Tools/Far Away Home/Missions/Fix Research Station Navigation")]
    static void Fix()
    {
        GameObject station = GameObject.Find("FAH Mission 01 - Research Station");
        if (station == null)
        {
            EditorUtility.DisplayDialog("Homecoming navigation", "Open Main_Scene and build the research station first.", "OK");
            return;
        }

        Transform hostiles = station.transform.Find("Mission Hostiles");
        if (hostiles == null || hostiles.childCount == 0)
        {
            EditorUtility.DisplayDialog("Homecoming navigation", "Populate the station with an enemy prefab first. Navigation will use its actual agent type.", "OK");
            return;
        }

        NavMeshAgent firstAgent = hostiles.GetComponentInChildren<NavMeshAgent>(true);
        if (firstAgent == null)
        {
            EditorUtility.DisplayDialog("Homecoming navigation", "The mission enemies do not contain a NavMeshAgent. Check the prefab.", "OK");
            return;
        }

        // Exclude bots from surface collection, but keep floors/walls as physics geometry.
        NavMeshSurface surface = station.GetComponent<NavMeshSurface>();
        if (surface == null) surface = Undo.AddComponent<NavMeshSurface>(station);
        surface.agentTypeID = firstAgent.agentTypeID;
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.ignoreNavMeshAgent = true;
        surface.ignoreNavMeshObstacle = true;
        surface.BuildNavMesh();

        if (surface.navMeshData == null)
        {
            EditorUtility.DisplayDialog("Homecoming navigation", "NavMesh build returned no data. Check station floor colliders and agent build settings.", "OK");
            return;
        }

        const string folder = "Assets/FarAwayHomeGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        string path = folder + "/HomecomingStationNavMesh.asset";
        NavMeshData existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
        if (existing != null)
        {
            // Rebuild without overwriting an asset referenced by another scene.
            path = AssetDatabase.GenerateUniqueAssetPath(folder + "/HomecomingStationNavMesh.asset");
        }
        AssetDatabase.CreateAsset(surface.navMeshData, path);
        int adjusted = 0, missed = 0;
        NavMeshAgent[] agents = hostiles.GetComponentsInChildren<NavMeshAgent>(true);
        foreach (NavMeshAgent agent in agents)
        {
            if (agent.agentTypeID != surface.agentTypeID)
            {
                Debug.LogWarning("Mission bot uses a different NavMesh agent type: " + agent.name, agent);
                missed++;
                continue;
            }
            NavMeshHit hit;
            NavMeshQueryFilter filter = new NavMeshQueryFilter
            {
                agentTypeID = agent.agentTypeID,
                areaMask = NavMesh.AllAreas
            };
            if (NavMesh.SamplePosition(agent.transform.position, out hit, 5f, filter))
            {
                Undo.RecordObject(agent.transform, "Snap Homecoming bot to NavMesh");
                agent.transform.position = hit.position;
                adjusted++;
            }
            else
            {
                Debug.LogWarning("No NavMesh near " + agent.name + "; move it above a station floor.", agent);
                missed++;
            }
        }
        EditorUtility.SetDirty(surface);
        EditorSceneManager.MarkSceneDirty(station.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = station;
        EditorUtility.DisplayDialog("Homecoming navigation",
            "Built a NavMesh using the selected bots' agent type. Snapped " + adjusted +
            " agents to walkable areas; " + missed + " need manual attention. Save Main_Scene and test Play Mode. If bots still cannot navigate, inspect NavMesh visualization and agent radius/height.", "OK");
    }
}
#endif
