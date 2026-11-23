#if UNITY_EDITOR
using FarAwayHome.SpaceTravel;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Additive opt-in spaceports. Uses explicitly chosen city anchors;
/// never replaces terrain, city meshes, player, companion or spaceship.
/// </summary>
public sealed class FAHTwoCitySpaceportBuilder : EditorWindow
{
    Transform firstCity, secondCity, existingInterior, exteriorShip, orbitAnchor;
    Transform player, ally;
    const string RootName = "FAH Two City Spaceports - Generated";

    [MenuItem("Tools/Far Away Home/Space Travel/Build Two City Spaceports")]
    static void Open() => GetWindow<FAHTwoCitySpaceportBuilder>("Spaceports");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Set two separate city anchors in the active scene. The existing giant spaceship interior is reused. Generate only in Edit Mode; inspect clearances and save.", MessageType.Info);
        firstCity = (Transform)EditorGUILayout.ObjectField("City 1 spaceport anchor", firstCity, typeof(Transform), true);
        secondCity = (Transform)EditorGUILayout.ObjectField("City 2 spaceport anchor", secondCity, typeof(Transform), true);
        existingInterior = (Transform)EditorGUILayout.ObjectField("Existing ship interior", existingInterior, typeof(Transform), true);
        exteriorShip = (Transform)EditorGUILayout.ObjectField("Optional exterior ship model", exteriorShip, typeof(Transform), true);
        orbitAnchor = (Transform)EditorGUILayout.ObjectField("Optional orbit location", orbitAnchor, typeof(Transform), true);
        player = (Transform)EditorGUILayout.ObjectField("Player", player, typeof(Transform), true);
        ally = (Transform)EditorGUILayout.ObjectField("Companion", ally, typeof(Transform), true);
        if (GUILayout.Button("Create Both Spaceports")) Build();
    }

    void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || firstCity == null || secondCity == null)
        {
            Debug.LogError("Assign both city anchors and enter Edit Mode first."); return;
        }
        if (firstCity == secondCity || (firstCity.position - secondCity.position).sqrMagnitude < 2500f)
        {
            Debug.LogError("Spaceports need distinct city locations, at least 50 metres apart."); return;
        }
        if (GameObject.Find(RootName) != null)
        {
            Debug.LogError("Spaceports already exist. Adjust the generated root instead of overwriting it."); return;
        }
        if (existingInterior == null)
        {
            GameObject ship = GameObject.Find("FAH Giant Spaceship - Generated");
            if (ship != null) existingInterior = ship.transform;
        }
        if (existingInterior == null)
        {
            Debug.LogError("Build the existing Giant Spaceship Level or assign its root first."); return;
        }
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create two spaceports");
        FAHSpaceport a = Port(root.transform, "City 1 Spaceport", firstCity);
        FAHSpaceport b = Port(root.transform, "City 2 Spaceport", secondCity);

        var travelObject = new GameObject("FAH Space Travel Manager");
        travelObject.transform.SetParent(root.transform, false);
        var travel = travelObject.AddComponent<FAHSpaceTravelManager>();
        travel.FirstSpaceport = a; travel.SecondSpaceport = b;
        travel.InteriorRoot = existingInterior; travel.ExteriorShip = exteriorShip;
        travel.Player = player; travel.Companion = ally;
        a.TravelManager = travel; b.TravelManager = travel;

        Transform interiorArrival = existingInterior.Find("Central Atrium");
        travel.InteriorArrival = MakeAnchor(existingInterior, "Space Travel Interior Arrival",
            interiorArrival != null ? interiorArrival.localPosition + Vector3.up * 1.1f : new Vector3(36f,1.1f,36f));
        travel.OrbitAnchor = orbitAnchor != null ? orbitAnchor :
            MakeAnchor(root.transform, "Orbit Interior Anchor", new Vector3(0f, 5000f, 0f));
        Transform bridge = existingInterior.Find("Command Bridge");
        if (bridge != null)
        {
            var go = new GameObject("Flight Navigation Console");
            go.transform.SetParent(bridge, false);
            go.transform.localPosition = new Vector3(0f, 1.2f, 3f);
            var console = go.AddComponent<FAHShipBridgeConsole>();
            console.TravelManager = travel;
        }
        Transform hangar = existingInterior.Find("Hangar");
        if (hangar != null)
        {
            var go = new GameObject("Spaceport Disembark Terminal");
            go.transform.SetParent(hangar, false);
            go.transform.localPosition = new Vector3(0f, 1.1f, 8f);
            go.AddComponent<FAHShipExit>().TravelManager = travel;
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("Two city ports installed. Check anchors/collision, bake a ship NavMesh, then test launch, landing, boarding and companion follow. Save the scene.");
    }

    static FAHSpaceport Port(Transform parent, string name, Transform anchor)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = anchor.position;
        root.transform.rotation = anchor.rotation;
        var port = root.AddComponent<FAHSpaceport>();
        port.DisplayName = name;
        port.LandingAnchor = MakeAnchor(root.transform, "Ship Landing Anchor", new Vector3(0f, 1f, 0f));
        port.PlayerArrival = MakeAnchor(root.transform, "Player Arrival", new Vector3(-13f, 1f, -10f));
        port.InteractionPoint = MakeAnchor(root.transform, "Boarding Terminal", new Vector3(-13f, 1f, -6f));
        Material metal = GetMaterial("Spaceport Dock Steel", new Color(.14f, .21f, .29f));
        Material light = GetMaterial("Spaceport Guidelight", new Color(.04f, .68f, .85f));
        Cube(root.transform, "Landing Pad", new Vector3(0f, -.5f, 0f), new Vector3(34f, 1f, 34f), metal, true);
        for (int i = -1; i <= 1; i += 2)
        {
            Cube(root.transform, "Dock Light Strip", new Vector3(i * 15f, .1f, 0f), new Vector3(.4f, .15f, 30f), light, false);
            Cube(root.transform, "Access Light Strip", new Vector3(0f, .1f, i * 15f), new Vector3(30f, .15f, .4f), light, false);
        }
        Cube(root.transform, "Boarding Walkway", new Vector3(-15f, -.4f, -8f), new Vector3(10f, .8f, 5f), metal, true);
        Cube(root.transform, "Terminal Frame", new Vector3(-13f, 1.25f, -6f), new Vector3(1.8f, 2.5f, .4f), light, false);
        return port;
    }

    static Transform MakeAnchor(Transform root, string name, Vector3 local)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = local;
        return go.transform;
    }

    static void Cube(Transform root, string name, Vector3 local, Vector3 size, Material mat, bool solid)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name; cube.transform.SetParent(root, false);
        cube.transform.localPosition = local; cube.transform.localScale = size;
        cube.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!solid) DestroyImmediate(cube.GetComponent<Collider>());
    }

    static Material GetMaterial(string name, Color color)
    {
        const string folder = "Assets/FarAwayHomeGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        string path = folder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        mat = new Material(shader) { name = name };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
#endif
