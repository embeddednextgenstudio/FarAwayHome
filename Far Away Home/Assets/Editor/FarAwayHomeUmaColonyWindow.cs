#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Uses a user-configured UMA DynamicCharacterAvatar prefab; no UMA assembly
/// reference, so project compiles even when UMA is stored outside Git.
/// </summary>
public sealed class FarAwayHomeUmaColonyWindow : EditorWindow
{
    GameObject avatarPrefab;
    int population = 12;
    float radius = 160f;
    bool requireNavMesh = true;
    bool wander = true;

    [MenuItem("Tools/Far Away Home/World/Populate Mars With UMA Civilians")]
    static void Open() => GetWindow<FarAwayHomeUmaColonyWindow>("UMA Mars Civilians");

    void OnGUI()
    {
        EditorGUILayout.LabelField("Populate Mars with UMA 3", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Assign a configured UMA DynamicCharacterAvatar prefab with race, wardrobe and an Animator. " +
            "The prefab must already generate correctly in Play Mode. This tool creates a population spawner, " +
            "not the UMA race/wardrobe assets.", MessageType.Info);
        avatarPrefab = (GameObject)EditorGUILayout.ObjectField(
            "UMA Avatar Prefab", avatarPrefab, typeof(GameObject), false);
        population = EditorGUILayout.IntSlider("Civilian Count", population, 1, 35);
        radius = EditorGUILayout.Slider("Colony Radius (m)", radius, 30f, 350f);
        requireNavMesh = EditorGUILayout.Toggle("Require Baked NavMesh", requireNavMesh);
        wander = EditorGUILayout.Toggle("Wander When Possible", wander);
        EditorGUILayout.Space();
        if (GUILayout.Button("Create / Update UMA Colony Population", GUILayout.Height(34)))
            Install();
        EditorGUILayout.HelpBox(
            "NPCs spawn when you enter Play Mode. For smooth walking, bake a NavMesh on Mars terrain. " +
            "If Require Baked NavMesh is on and no NavMesh exists, no NPCs will spawn. " +
            "Disable that option to preview stationary civilians.", MessageType.Warning);
    }

    void Install()
    {
        if (avatarPrefab == null)
        {
            EditorUtility.DisplayDialog("UMA Mars Civilians",
                "Assign a working UMA character prefab first.", "OK");
            return;
        }
        if (!PrefabUtility.IsPartOfPrefabAsset(avatarPrefab))
        {
            EditorUtility.DisplayDialog("UMA Mars Civilians",
                "Please drag a prefab asset from the Project window, not a scene object.", "OK");
            return;
        }
        bool umaFound = false;
        foreach (MonoBehaviour component in avatarPrefab.GetComponentsInChildren<MonoBehaviour>(true))
            if (component != null && component.GetType().Name == "DynamicCharacterAvatar")
            { umaFound = true; break; }
        if (!umaFound)
        {
            if (!EditorUtility.DisplayDialog("UMA component not found",
                "This prefab does not appear to contain DynamicCharacterAvatar. " +
                "It may not generate UMA characters. Use it anyway?", "Use Prefab", "Cancel"))
                return;
        }
        const string rootName = "FAH Mars UMA Civilian Population";
        GameObject root = GameObject.Find(rootName);
        if (root == null)
        {
            root = new GameObject(rootName);
            Undo.RegisterCreatedObjectUndo(root, "Create UMA civilian population");
            Vector3 center = Vector3.zero;
            GameObject terrain = GameObject.Find("FAH Mars Planetary Surroundings");
            if (terrain != null)
            {
                Renderer largest = null;
                float area = 0f;
                foreach (MeshRenderer renderer in terrain.GetComponentsInChildren<MeshRenderer>(true))
                {
                    float candidate = renderer.bounds.size.x * renderer.bounds.size.z;
                    if (candidate <= area) continue;
                    area = candidate;
                    largest = renderer;
                }
                center = largest != null ? largest.bounds.center : terrain.transform.position;
            }
            // Place the colony around the playable hub, not at an arbitrary
            // generated terrain corner. User can reposition this root later.
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) center = player.transform.position;
            root.transform.position = center;
        }
        MarsUmaPopulation controller = root.GetComponent<MarsUmaPopulation>();
        if (controller == null) controller = Undo.AddComponent<MarsUmaPopulation>(root);
        Undo.RecordObject(controller, "Configure UMA civilian population");
        controller.CharacterPrefabs = new[] { avatarPrefab };
        controller.PopulationCount = population;
        controller.ColonyRadius = radius;
        controller.RequireNavMesh = requireNavMesh;
        controller.EnableWandering = wander;
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("UMA Mars Civilians",
            "Configured " + population + " UMA civilians. Save the scene and press Play. " +
            "You can add more UMA prefab variants to Character Prefabs on the population component.",
            "OK");
    }
}
#endif
