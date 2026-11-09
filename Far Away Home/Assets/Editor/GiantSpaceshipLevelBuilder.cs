#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Non-destructive modular spaceship blockout. Select an anchor object before running.</summary>
public static class GiantSpaceshipLevelBuilder
{
    const float Room = 24f;
    const float Gap = 12f;
    const float Height = 8f;
    const float Door = 6f;
    const float Wall = 0.6f;
    const float Step = Room + Gap;
    static Transform root;
    static Material floorMat, wallMat, accentMat, glassMat;
    static readonly string[,] Names =
    {
        { "Engineering", "Reactor Core", "Cargo Bay" },
        { "Crew Quarters", "Central Atrium", "Medical Bay" },
        { "Armory", "Command Bridge", "Hangar" }
    };

    [MenuItem("Tools/Far Away Home/Build Giant Spaceship Level")]
    public static void Build()
    {
        // New separate root: existing Main Hub, player, companions and beds are untouched.
        GameObject anchor = Selection.activeGameObject;
        Vector3 origin = anchor != null ? anchor.transform.position : new Vector3(0f, 0f, 100f);
        GameObject parent = new GameObject("FAH Giant Spaceship - Generated");
        Undo.RegisterCreatedObjectUndo(parent, "Create Giant Spaceship");
        parent.transform.position = origin;
        root = parent.transform;
        floorMat = MaterialFor("Deck - dark metal", new Color(0.11f, 0.16f, 0.22f));
        wallMat = MaterialFor("Bulkhead - steel", new Color(0.23f, 0.32f, 0.41f));
        accentMat = MaterialFor("Trim - cyan", new Color(0.04f, 0.74f, 0.91f));
        glassMat = MaterialFor("Panels - blue", new Color(0.09f, 0.27f, 0.43f));

        for (int z = 0; z < 3; z++)
        for (int x = 0; x < 3; x++)
            BuildRoom(x, z);

        // Only internal corridors are connected; outer hull is fully sealed.
        for (int z = 0; z < 3; z++)
        for (int x = 0; x < 3; x++)
        {
            if (x < 2) Corridor(x, z, true);
            if (z < 2) Corridor(x, z, false);
        }
        Box("Ship Lower Hull", root, new Vector3(Step, -1.4f, Step), new Vector3(3 * Step + 8f, 1.8f, 3 * Step + 8f), wallMat);
        Box("Ship Upper Hull", root, new Vector3(Step, Height + 1.1f, Step), new Vector3(3 * Step + 8f, 1.6f, 3 * Step + 8f), wallMat);
        Selection.activeGameObject = parent;
        EditorSceneManager.MarkSceneDirty(parent.scene);
        Debug.Log("Giant Spaceship created at " + origin + ". Bake NavMesh for AI, then move/position player spawn inside. Existing scene content was not changed.", parent);
    }

    static void BuildRoom(int x, int z)
    {
        string name = Names[z, x];
        Transform room = new GameObject(name).transform;
        room.SetParent(root, false);
        room.localPosition = new Vector3(x * Step, 0f, z * Step);
        Box("Walkable Deck", room, new Vector3(0f, -0.25f, 0f), new Vector3(Room, 0.5f, Room), floorMat);
        Box("Ceiling", room, new Vector3(0f, Height + 0.2f, 0f), new Vector3(Room, 0.4f, Room), wallMat);

        WallSegments(room, true, Room / 2f, x < 2);
        WallSegments(room, true, -Room / 2f, x > 0);
        WallSegments(room, false, Room / 2f, z < 2);
        WallSegments(room, false, -Room / 2f, z > 0);

        // Sci-fi perimeter lighting and identifiable room accents.
        Box("North Light Strip", room, new Vector3(0, 0.18f, Room / 2f - 0.8f), new Vector3(Room - 2f, 0.12f, 0.25f), accentMat);
        Box("South Light Strip", room, new Vector3(0, 0.18f, -Room / 2f + 0.8f), new Vector3(Room - 2f, 0.12f, 0.25f), accentMat);
        Box("Ceiling Spine", room, new Vector3(0, Height - 0.18f, 0), new Vector3(1.1f, 0.12f, Room - 2f), accentMat);

        switch (name)
        {
            case "Reactor Core":
                Cylinder("Reactor Pedestal", room, new Vector3(0, 1.0f, 0), new Vector3(3.8f, 1f, 3.8f), wallMat);
                Cylinder("Reactor Column", room, new Vector3(0, 3.5f, 0), new Vector3(2.2f, 2.4f, 2.2f), accentMat);
                break;
            case "Central Atrium":
                for (int a = -1; a <= 1; a += 2)
                for (int b = -1; b <= 1; b += 2)
                    Box("Atrium Pillar", room, new Vector3(a * 8f, Height / 2f, b * 8f), new Vector3(1.2f, Height, 1.2f), wallMat);
                break;
            case "Cargo Bay":
            case "Hangar":
                for (int i = 0; i < 4; i++)
                    Box("Supply Crate " + (i + 1), room, new Vector3(-7f + i * 4.5f, 1.0f, 7f), new Vector3(2.5f, 2f, 2.5f), glassMat);
                break;
            case "Medical Bay":
                for (int i = 0; i < 3; i++)
                    Box("Medical Bed " + (i + 1), room, new Vector3(-7f + i * 6f, 0.6f, 6f), new Vector3(2.5f, 1.2f, 5f), glassMat);
                break;
            case "Crew Quarters":
                for (int i = 0; i < 3; i++)
                    Box("Bunk " + (i + 1), room, new Vector3(-7f + i * 6f, 0.5f, 7f), new Vector3(2.8f, 1f, 4f), glassMat);
                break;
            case "Command Bridge":
                Box("Command Console", room, new Vector3(0f, 1f, 6f), new Vector3(9f, 2f, 2.5f), glassMat);
                break;
            case "Engineering":
            case "Armory":
                for (int i = 0; i < 3; i++)
                    Box("Equipment Station " + (i + 1), room, new Vector3(-7f + i * 7f, 1.3f, 7.5f), new Vector3(3f, 2.6f, 2f), glassMat);
                break;
        }
    }

    // xNormal = wall perpendicular to X, otherwise perpendicular to Z.
    static void WallSegments(Transform room, bool xNormal, float side, bool doorway)
    {
        float half = Room / 2f;
        if (!doorway)
        {
            Box("Sealed Outer Bulkhead", room, xNormal ? new Vector3(side, Height / 2f, 0) : new Vector3(0, Height / 2f, side),
                xNormal ? new Vector3(Wall, Height, Room) : new Vector3(Room, Height, Wall), wallMat);
            return;
        }
        float length = (Room - Door) / 2f;
        float center = Door / 2f + length / 2f;
        for (int sign = -1; sign <= 1; sign += 2)
            Box("Door Side Bulkhead", room, xNormal ? new Vector3(side, Height / 2f, sign * center) : new Vector3(sign * center, Height / 2f, side),
                xNormal ? new Vector3(Wall, Height, length) : new Vector3(length, Height, Wall), wallMat);
        Box("Door Header", room, xNormal ? new Vector3(side, Height - 0.7f, 0) : new Vector3(0, Height - 0.7f, side),
            xNormal ? new Vector3(Wall + 0.1f, 1.4f, Door) : new Vector3(Door, 1.4f, Wall + 0.1f), accentMat);
    }

    static void Corridor(int x, int z, bool alongX)
    {
        Transform corridor = new GameObject("Passage " + x + "-" + z + (alongX ? " East" : " North")).transform;
        corridor.SetParent(root, false);
        corridor.localPosition = new Vector3(x * Step + (alongX ? Room / 2f + Gap / 2f : 0f),
            0f, z * Step + (alongX ? 0f : Room / 2f + Gap / 2f));
        float length = Gap + 0.5f;
        Box("Passage Floor", corridor, new Vector3(0, -0.25f, 0),
            alongX ? new Vector3(length, 0.5f, Door) : new Vector3(Door, 0.5f, length), floorMat);
        Box("Passage Ceiling", corridor, new Vector3(0, Height + 0.2f, 0),
            alongX ? new Vector3(length, 0.4f, Door) : new Vector3(Door, 0.4f, length), wallMat);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Box("Corridor Bulkhead", corridor, alongX ? new Vector3(0, Height / 2f, sign * Door / 2f) : new Vector3(sign * Door / 2f, Height / 2f, 0),
                alongX ? new Vector3(length, Height, Wall) : new Vector3(Wall, Height, length), wallMat);
            Box("Corridor Light", corridor, alongX ? new Vector3(0, 0.15f, sign * (Door / 2f - 0.45f)) : new Vector3(sign * (Door / 2f - 0.45f), 0.15f, 0),
                alongX ? new Vector3(length, 0.1f, 0.15f) : new Vector3(0.15f, 0.1f, length), accentMat);
        }
    }

    static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        obj.transform.localScale = size;
        obj.GetComponent<Renderer>().sharedMaterial = mat;
        return obj;
    }

    static void Cylinder(string name, Transform parent, Vector3 position, Vector3 scale, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        obj.transform.localScale = scale;
        obj.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static Material MaterialFor(string name, Color color)
    {
        const string dir = "Assets/FarAwayHomeGenerated";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        string path = dir + "/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader) { name = name, color = color };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
#endif
