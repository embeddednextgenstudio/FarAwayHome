#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Non-destructive research-station blockout and mission objective placement.</summary>
public static class HomecomingResearchStationBuilder
{
    const string RootName = "FAH Mission 01 - Research Station";
    const string MissionName = "FAH Mission 01 - Homecoming";

    [MenuItem("Tools/Far Away Home/Missions/Build Mission 01 Research Station")]
    static void Build()
    {
        if (SceneManager.GetActiveScene().path != "Assets/Main_Scene.unity")
        {
            EditorUtility.DisplayDialog("Research station", "Open Assets/Main_Scene.unity first.", "OK");
            return;
        }
        GameObject missionObject = GameObject.Find(MissionName);
        HomecomingMission mission = missionObject != null ? missionObject.GetComponent<HomecomingMission>() : null;
        if (mission == null)
        {
            EditorUtility.DisplayDialog("Research station", "First run Tools > Far Away Home > Missions > Install Mission 01 - Homecoming.", "OK");
            return;
        }
        GameObject existing = GameObject.Find(RootName);
        if (existing != null)
        {
            Selection.activeGameObject = existing;
            EditorUtility.DisplayDialog("Research station", "Station already exists. Existing geometry and manual edits were preserved.", "OK");
            return;
        }

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build research station");
        // Offset from spaceship: adjust the root to suit your exterior terrain.
        Transform ship = GameObject.Find("FAH Giant Spaceship - Generated")?.transform;
        root.transform.position = (ship != null ? ship.position : Vector3.zero) + new Vector3(155f, 0f, 72f);

        Material hull = MaterialFor("FAH Station Hull", new Color(.15f, .22f, .29f));
        Material floor = MaterialFor("FAH Station Floor", new Color(.08f, .12f, .17f));
        Material glow = MaterialFor("FAH Station Cyan", new Color(.04f, .75f, .93f));
        Material core = MaterialFor("FAH Station Core", new Color(.11f, .96f, .84f));

        // Three contiguous rooms (entrance -> laboratory -> vault) connected along Z.
        string[] roomNames = { "01 Airlock Lobby", "02 Abandoned Laboratory", "03 Data Vault" };
        for (int i = 0; i < roomNames.Length; i++)
        {
            Transform room = new GameObject(roomNames[i]).transform;
            room.SetParent(root.transform, false);
            room.localPosition = new Vector3(0f, 0f, i * 24f);
            Box(room, "Floor", new Vector3(0f, -.35f, 0f), new Vector3(18f, .7f, 20f), floor);
            Box(room, "Ceiling", new Vector3(0f, 6.4f, 0f), new Vector3(18f, .5f, 20f), hull);
            Box(room, "Left Hull", new Vector3(-9f, 3f, 0f), new Vector3(.6f, 6f, 20f), hull);
            Box(room, "Right Hull", new Vector3(9f, 3f, 0f), new Vector3(.6f, 6f, 20f), hull);
            // Front and rear walls with 5m wide central openings, except final rear wall.
            for (int side = -1; side <= 1; side += 2)
            {
                bool sealedEnd = (i == 0 && side < 0) || (i == 2 && side > 0);
                if (sealedEnd)
                    Box(room, "Sealed Bulkhead", new Vector3(0f, 3f, side * 10f),
                        new Vector3(18f, 6f, .6f), hull);
                else
                {
                    Box(room, "Door Left", new Vector3(-5.75f, 3f, side * 10f), new Vector3(6.5f, 6f, .6f), hull);
                    Box(room, "Door Right", new Vector3(5.75f, 3f, side * 10f), new Vector3(6.5f, 6f, .6f), hull);
                    Box(room, "Door Header", new Vector3(0f, 5.2f, side * 10f), new Vector3(5f, 1.6f, .6f), glow);
                }
            }
            Box(room, "Ceiling Light", new Vector3(0f, 6.05f, 0f), new Vector3(.35f, .2f, 15f), glow);
            if (i == 1)
            {
                for (int j = 0; j < 4; j++)
                {
                    float x = j % 2 == 0 ? -5.8f : 5.8f;
                    float z = j < 2 ? -5f : 5f;
                    Box(room, "Research Workbench " + j, new Vector3(x, .9f, z), new Vector3(3f, 1.8f, 2f), hull);
                    Box(room, "Console Screen " + j, new Vector3(x, 2.05f, z), new Vector3(2.3f, .5f, .18f), glow);
                }
            }
            if (i == 2)
            {
                Box(room, "Vault Pedestal", new Vector3(0f, .9f, 3f), new Vector3(3f, 1.8f, 3f), hull);
                Box(room, "Vault Light", new Vector3(0f, 1.85f, 3f), new Vector3(2f, .12f, 2f), glow);
            }
        }
        // Bridge the 4m gaps between rooms. All walking surfaces are at Y=0.
        for (int i = 0; i < 2; i++)
        {
            Transform passage = new GameObject("Connected Passage " + i).transform;
            passage.SetParent(root.transform, false);
            passage.localPosition = new Vector3(0f, 0f, i * 24f + 12f);
            Box(passage, "Passage Floor", new Vector3(0f, -.35f, 0f), new Vector3(5f, .7f, 4.6f), floor);
            Box(passage, "Passage Roof", new Vector3(0f, 6.4f, 0f), new Vector3(5f, .5f, 4.6f), hull);
            Box(passage, "Passage Left", new Vector3(-2.5f, 3f, 0f), new Vector3(.4f, 6f, 4.6f), hull);
            Box(passage, "Passage Right", new Vector3(2.5f, 3f, 0f), new Vector3(.4f, 6f, 4.6f), hull);
        }

        Transform coreMarker = new GameObject("Mission Data Core - Interact E or X").transform;
        coreMarker.SetParent(root.transform, false);
        coreMarker.localPosition = new Vector3(0f, 2.55f, 51f);
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Glowing Data Core";
        visual.transform.SetParent(coreMarker, false);
        visual.transform.localScale = new Vector3(.85f, .85f, .85f);
        visual.GetComponent<Renderer>().sharedMaterial = core;
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        mission.DataCorePoint = coreMarker;
        // Reposition existing markers, keeping the mission component and other objects intact.
        if (mission.StationPoint != null) mission.StationPoint.position = root.transform.TransformPoint(new Vector3(0f, 1.5f, 0f));
        EditorUtility.SetDirty(mission);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Research station built",
            "Created an enclosed 3-room station and a visible data core. Station is a blockout; no hostile robots have been spawned. Place existing enemy prefabs inside, add HomecomingHostileObjective to each enemy root, assign Mission and EnemyHealth, and set HostilesRequired to the number placed. Bake NavMesh if your bots require it. Save the scene.", "OK");
    }

    static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static Material MaterialFor(string name, Color color)
    {
        const string folder = "Assets/FarAwayHomeGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        string path = folder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        mat = new Material(shader) { color = color };
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
#endif
