#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Adds decorative sci-fi details to an existing generated ship without rebuilding or moving it.</summary>
public static class GiantSpaceshipInteriorUpgrade
{
    const string GeneratedName = "FAH Giant Spaceship - Generated";
    const string DetailName = "Sci-Fi Interior Upgrade";
    static Material metal, dark, cyan, amber, screen;

    [MenuItem("Tools/Far Away Home/Upgrade Spaceship Interiors")]
    public static void Upgrade()
    {
        GameObject ship = GameObject.Find(GeneratedName);
        if (ship == null)
        {
            Debug.LogError("Generate the spaceship first using Tools > Far Away Home > Build Giant Spaceship Level.");
            return;
        }
        metal = Material("Spaceship Trim Steel", new Color(0.23f, 0.33f, 0.44f), false);
        dark = Material("Spaceship Dark Panels", new Color(0.055f, 0.085f, 0.14f), false);
        cyan = Material("Spaceship Cyan Glow", new Color(0.02f, 0.8f, 1f), true);
        amber = Material("Spaceship Amber Glow", new Color(1f, 0.43f, 0.08f), true);
        screen = Material("Spaceship Console Screen", new Color(0.05f, 0.5f, 0.8f), true);

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        int count = 0;
        foreach (Transform room in ship.transform)
        {
            if (!IsRoom(room.name)) continue;
            Transform existing = room.Find(DetailName);
            if (existing != null)
            {
                Debug.Log("Skipping already upgraded room: " + room.name, room);
                continue;
            }
            GameObject details = new GameObject(DetailName);
            Undo.RegisterCreatedObjectUndo(details, "Add spaceship room details");
            details.transform.SetParent(room, false);
            Transform parent = details.transform;
            DecorateRoom(parent, room.name);
            AddDoors(parent, room.name);
            count++;
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(ship.scene);
        Debug.Log("Upgraded " + count + " rooms. Existing rooms, ship position, companion and Main Hub are unchanged. Save the scene.", ship);
    }

    static bool IsRoom(string name)
    {
        switch (name)
        {
            case "Engineering": case "Reactor Core": case "Cargo Bay":
            case "Crew Quarters": case "Central Atrium": case "Medical Bay":
            case "Armory": case "Command Bridge": case "Hangar": return true;
            default: return false;
        }
    }

    static void DecorateRoom(Transform parent, string name)
    {
        // Wall panels are thin and close to the perimeter to preserve a walkable center.
        for (int i = -1; i <= 1; i++)
        {
            float p = i * 7.5f;
            if (i != 0)\n            {\n                Cube("North Bulkhead Panel", parent, new Vector3(p, 3.5f, 11.6f), new Vector3(5.5f, 5.5f, 0.16f), dark, false);\n                Cube("South Bulkhead Panel", parent, new Vector3(p, 3.5f, -11.6f), new Vector3(5.5f, 5.5f, 0.16f), dark, false);\n                Cube("East Bulkhead Panel", parent, new Vector3(11.6f, 3.5f, p), new Vector3(0.16f, 5.5f, 5.5f), dark, false);\n                Cube("West Bulkhead Panel", parent, new Vector3(-11.6f, 3.5f, p), new Vector3(0.16f, 5.5f, 5.5f), dark, false);\n            }
        }
        for (int i = -1; i <= 1; i++)
        {
            float p = i * 7f;
            Cube("Deck Light Rail", parent, new Vector3(p, 0.04f, -9.8f), new Vector3(0.16f, 0.08f, 3f), cyan, false);
            Cube("Ceiling Light Bar", parent, new Vector3(p, 7.65f, 0f), new Vector3(3.2f, 0.1f, 0.4f), cyan, false);
        }
        // Two actual lights per room; glow strips are emissive but not additional realtime lights.
        PointLight("Blue Interior Fill", parent, new Vector3(-6f, 6.9f, 0f), new Color(0.22f, 0.66f, 1f), 5f, 15f);
        PointLight("Warm Interior Fill", parent, new Vector3(6f, 6.9f, 0f), new Color(1f, 0.75f, 0.55f), 2.5f, 13f);

        switch (name)
        {
            case "Central Atrium":
                for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                {
                    Cube("Holographic Wayfinder", parent, new Vector3(i * 7.7f, 2.6f, j * 7.7f),
                        new Vector3(1.4f, 2.2f, 0.12f), screen, false);
                }
                Cube("Atrium Floor Emblem", parent, new Vector3(0, 0.04f, 0), new Vector3(5f, 0.08f, 5f), dark, false);
                Cube("Atrium Floor Emblem Glow", parent, new Vector3(0, 0.095f, 0), new Vector3(4f, 0.04f, 0.18f), cyan, false);
                break;
            case "Command Bridge":
                Cube("Captain Chair Base", parent, new Vector3(0, 0.55f, 0), new Vector3(2.1f, 1.1f, 2f), metal, true);
                Cube("Captain Chair Back", parent, new Vector3(0, 1.65f, 0.85f), new Vector3(2f, 2.2f, 0.4f), dark, true);
                for (int i = -1; i <= 1; i++)
                {
                    Cube("Navigation Terminal", parent, new Vector3(i * 5f, 1.2f, -6.5f), new Vector3(3.2f, 1.7f, 1.3f), metal, true);
                    Cube("Navigation Display", parent, new Vector3(i * 5f, 2.1f, -6.5f), new Vector3(2.9f, 0.1f, 1.1f), screen, false);
                }
                break;
            case "Reactor Core":
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    Vector3 pos = new Vector3(Mathf.Sin(a) * 5f, 0.15f, Mathf.Cos(a) * 5f);
                    Cube("Reactor Safety Light", parent, pos, new Vector3(0.6f, 0.14f, 0.6f), amber, false);
                }
                PointLight("Reactor Glow", parent, new Vector3(0, 4f, 0), Color.cyan, 6f, 12f);
                break;
            case "Crew Quarters":
                for (int i = -1; i <= 1; i++)
                {
                    Cube("Personal Locker", parent, new Vector3(i * 6f, 1.8f, -9.5f), new Vector3(2.2f, 3.6f, 1.6f), metal, true);
                    Cube("Locker Display", parent, new Vector3(i * 6f, 2.3f, -8.65f), new Vector3(1.3f, 0.5f, 0.08f), screen, false);
                }
                break;
            case "Medical Bay":
                for (int i = -1; i <= 1; i++)
                    Cube("Patient Monitor", parent, new Vector3(i * 6f, 2.2f, 9.5f), new Vector3(1.7f, 1.1f, 0.12f), screen, false);
                break;
            case "Hangar":
            case "Cargo Bay":
                for (int i = -1; i <= 1; i++)
                    Cube("Cargo Guide Light", parent, new Vector3(i * 5.5f, 0.06f, 0), new Vector3(0.22f, 0.12f, 13f), amber, false);
                break;
            default:
                for (int i = -1; i <= 1; i++)
                    Cube("Equipment Status Display", parent, new Vector3(i * 6f, 2.6f, -11.4f), new Vector3(2.1f, 1.3f, 0.1f), screen, false);
                break;
        }
    }

    static void AddDoors(Transform parent, string roomName)
    {
        // Only inner-facing openings; exterior remains sealed.
        int x = roomName == "Engineering" || roomName == "Crew Quarters" || roomName == "Armory" ? 0 :
                roomName == "Reactor Core" || roomName == "Central Atrium" || roomName == "Command Bridge" ? 1 : 2;
        int z = roomName == "Engineering" || roomName == "Reactor Core" || roomName == "Cargo Bay" ? 0 :
                roomName == "Crew Quarters" || roomName == "Central Atrium" || roomName == "Medical Bay" ? 1 : 2;
        if (x < 2) Door(parent, "East", new Vector3(11.9f, 0f, 0f), 90f);
        if (x > 0) Door(parent, "West", new Vector3(-11.9f, 0f, 0f), 90f);
        if (z < 2) Door(parent, "North", new Vector3(0f, 0f, 11.9f), 0f);
        if (z > 0) Door(parent, "South", new Vector3(0f, 0f, -11.9f), 0f);
    }

    static void Door(Transform parent, string side, Vector3 position, float yaw)
    {
        GameObject door = new GameObject("Auto Sliding Door - " + side);
        Undo.RegisterCreatedObjectUndo(door, "Create spaceship door");
        door.transform.SetParent(parent, false);
        door.transform.localPosition = position;
        door.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Cube("Door Top Indicator", door.transform, new Vector3(0, 6.65f, 0), new Vector3(5.6f, 0.18f, 0.3f), cyan, false);
        // Panels have no colliders, intentionally: NPC NavMesh traversal cannot get trapped by closing visuals.
        Transform left = Cube("Left Sliding Panel", door.transform, new Vector3(-1.4f, 3f, 0), new Vector3(2.8f, 6f, 0.18f), metal, false).transform;
        Transform right = Cube("Right Sliding Panel", door.transform, new Vector3(1.4f, 3f, 0), new Vector3(2.8f, 6f, 0.18f), metal, false).transform;
        Cube("Left Door Glow", left, new Vector3(0.45f, 0f, -0.52f), new Vector3(0.06f, 0.8f, 1.1f), cyan, false);
        Cube("Right Door Glow", right, new Vector3(-0.45f, 0f, -0.52f), new Vector3(0.06f, 0.8f, 1.1f), cyan, false);
        SpaceshipSlidingDoor controller = door.AddComponent<SpaceshipSlidingDoor>();
        controller.LeftPanel = left;
        controller.RightPanel = right;
    }

    static GameObject Cube(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material, bool solid)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPosition;
        obj.transform.localScale = localScale;
        obj.GetComponent<Renderer>().sharedMaterial = material;
        if (!solid) Object.DestroyImmediate(obj.GetComponent<Collider>());
        return obj;
    }

    static void PointLight(string name, Transform parent, Vector3 localPosition, Color color, float intensity, float range)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPosition;
        Light light = obj.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
    }

    static Material Material(string name, Color color, bool emission)
    {
        const string folder = "Assets/FarAwayHomeGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        string path = folder + "/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader) { name = name };
        material.color = color;
        if (emission)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.5f);
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
#endif
