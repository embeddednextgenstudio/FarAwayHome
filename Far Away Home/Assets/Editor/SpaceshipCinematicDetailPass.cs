#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Additive high-detail spaceship art pass. Does not change existing gameplay or door objects.
/// Uses simple meshes and generated PBR/emissive materials; replace with production art later.
/// </summary>
public static class SpaceshipCinematicDetailPass
{
    const string ShipName = "FAH Giant Spaceship - Generated";
    const string DetailRoot = "Cinematic Sci-Fi Detail Pass";
    static Material hull, panel, trim, floor, blue, white, amber, glass;

    [MenuItem("Tools/Far Away Home/Add Cinematic Spaceship Detail")]
    public static void Apply()
    {
        GameObject ship = GameObject.Find(ShipName);
        if (ship == null)
        {
            Debug.LogError("No generated spaceship found. Open the scene with " + ShipName + ".");
            return;
        }
        hull = Mat("Cinematic Gunmetal", new Color(.12f,.17f,.23f), .7f, .72f);
        panel = Mat("Cinematic Wall Panels", new Color(.19f,.25f,.32f), .75f, .58f);
        trim = Mat("Cinematic Brushed Steel", new Color(.38f,.45f,.51f), .85f, .72f);
        floor = Mat("Cinematic Deck Tiles", new Color(.09f,.13f,.18f), .7f, .66f);
        blue = Mat("Cinematic Cyan Emission", new Color(.025f,.65f,1f), .3f, .3f, 2.6f);
        white = Mat("Cinematic White Emission", new Color(.75f,.9f,1f), .2f, .3f, 2.1f);
        amber = Mat("Cinematic Amber Emission", new Color(1f,.4f,.07f), .2f, .3f, 2.2f);
        glass = Mat("Cinematic Display Glass", new Color(.03f,.25f,.37f), .5f, .9f, 1.1f);

        int rooms = 0, passages = 0;
        foreach (Transform area in ship.transform)
        {
            bool room = IsRoom(area.name);
            bool passage = area.name.StartsWith("Passage ");
            if (!room && !passage) continue;
            if (area.Find(DetailRoot) != null) continue; // Safe to run more than once.
            GameObject root = new GameObject(DetailRoot);
            Undo.RegisterCreatedObjectUndo(root, "Create spaceship cinematic details");
            root.transform.SetParent(area, false);
            if (room) { DecorateRoom(root.transform, area.name); rooms++; }
            else { DecoratePassage(root.transform, area.name); passages++; }
        }
        EditorSceneManager.MarkSceneDirty(ship.scene);
        Debug.Log("Cinematic spaceship pass: decorated " + rooms + " rooms and " + passages +
            " passages. Existing doors and gameplay remain unchanged. Save the scene.", ship);
    }

    static bool IsRoom(string n)
    {
        switch (n)
        {
            case "Engineering": case "Reactor Core": case "Cargo Bay":
            case "Crew Quarters": case "Central Atrium": case "Medical Bay":
            case "Armory": case "Command Bridge": case "Hangar": return true;
            default: return false;
        }
    }

    static void DecorateRoom(Transform root, string name)
    {
        // Raised, inset deck tiles. Doorway lanes (center of each edge) stay clear.
        for (int x = -4; x <= 4; x++)
        for (int z = -4; z <= 4; z++)
        {
            if ((Mathf.Abs(x) <= 1 && Mathf.Abs(z) >= 3) ||
                (Mathf.Abs(z) <= 1 && Mathf.Abs(x) >= 3)) continue;
            Box("Inlaid Deck Plate", root, new Vector3(x * 2.35f, .035f, z * 2.35f),
                new Vector3(2.2f, .055f, 2.2f), floor);
        }
        // Segmented ribbing on all four walls, not across their 6m door openings.
        for (int i = -4; i <= 4; i++)
        {
            if (i == 0) continue;
            float p = i * 2.5f;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box("Wall Vertical Rib", root, new Vector3(p, 3.9f, sign * 11.35f),
                    new Vector3(.2f, 7.1f, .45f), trim);
                Box("Wall Vertical Rib", root, new Vector3(sign * 11.35f, 3.9f, p),
                    new Vector3(.45f, 7.1f, .2f), trim);
            }
        }
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Box("Wall Lower Rail", root, new Vector3(0, .52f, sign * 11.3f),
                new Vector3(22f, .22f, .35f), trim);
            Box("Wall Lower Rail", root, new Vector3(sign * 11.3f, .52f, 0),
                new Vector3(.35f, .22f, 22f), trim);
            Box("Ceiling Perimeter", root, new Vector3(0, 7.65f, sign * 10.8f),
                new Vector3(22f, .35f, .3f), hull);
            Box("Ceiling Perimeter", root, new Vector3(sign * 10.8f, 7.65f, 0),
                new Vector3(.3f, .35f, 22f), hull);
            Box("Ceiling Light Channel", root, new Vector3(0, 7.42f, sign * 9.8f),
                new Vector3(18f, .08f, .2f), white);
        }
        for (int i = -1; i <= 1; i++)
        {
            Box("Ceiling Cross Beam", root, new Vector3(i * 7.5f, 7.65f, 0),
                new Vector3(.55f, .45f, 21f), panel);
            Box("Ceiling Strip Light", root, new Vector3(i * 7.5f, 7.36f, 0),
                new Vector3(.18f, .08f, 16f), blue);
        }
        // Illuminated bulkhead portal frames; no additional collision in walkways.
        Portal(root, new Vector3(0,0,11.75f), 0);
        Portal(root, new Vector3(0,0,-11.75f), 0);
        Portal(root, new Vector3(11.75f,0,0), 90);
        Portal(root, new Vector3(-11.75f,0,0), 90);
        LightAt(root, "Soft White Area Fill", new Vector3(0, 6.6f, 0), new Color(.65f,.82f,1f), 3.8f, 19f);

        switch (name)
        {
            case "Central Atrium":
                Hologram(root);
                for (int i = -1; i <= 1; i += 2)
                    Console(root, new Vector3(i * 7f, 0, 0), 90f);
                break;
            case "Command Bridge":
                for (int i = -1; i <= 1; i++)
                    Console(root, new Vector3(i * 5.4f, 0, -7.2f), 0f);
                Box("Panoramic Navigation Display", root, new Vector3(0, 4.3f, -11.2f),
                    new Vector3(13f, 3.5f, .16f), glass);
                break;
            case "Reactor Core":
                for (int i = 0; i < 10; i++)
                {
                    float a = i * Mathf.PI / 5f;
                    GameObject ring = Box("Reactor Energy Rail", root,
                        new Vector3(Mathf.Sin(a) * 5.3f, .1f, Mathf.Cos(a) * 5.3f),
                        new Vector3(1.6f, .12f, .2f), blue);
                    ring.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                }
                break;
            case "Medical Bay":
            case "Crew Quarters":
                for (int i = -1; i <= 1; i++)
                    Console(root, new Vector3(i * 6.5f, 0, -8f), 0);
                break;
            case "Engineering":
            case "Armory":
                for (int i = -1; i <= 1; i++)
                    Console(root, new Vector3(i * 6.5f, 0, -8f), 0);
                break;
            case "Hangar":
            case "Cargo Bay":
                for (int i = -1; i <= 1; i++)
                    Box("Cargo Warning Line", root, new Vector3(i * 5f, .07f, 0),
                        new Vector3(.18f, .05f, 16f), amber);
                break;
        }
    }

    static void DecoratePassage(Transform root, string name)
    {
        bool east = name.EndsWith(" East");
        // 12m long, 6m wide. Raised trim is decorative only.
        for (int i = -2; i <= 2; i++)
        {
            float p = i * 2.2f;
            Box("Passage Deck Plate", root,
                east ? new Vector3(p,.04f,0) : new Vector3(0,.04f,p),
                east ? new Vector3(2f,.07f,5.3f) : new Vector3(5.3f,.07f,2f), floor);
            Box("Passage Ceiling Rib", root,
                east ? new Vector3(p,7.7f,0) : new Vector3(0,7.7f,p),
                east ? new Vector3(.25f,.3f,5.7f) : new Vector3(5.7f,.3f,.25f), trim);
        }
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Box("Passage Neon Guide", root,
                east ? new Vector3(0,.12f,sign * 2.65f) : new Vector3(sign * 2.65f,.12f,0),
                east ? new Vector3(11.5f,.08f,.16f) : new Vector3(.16f,.08f,11.5f), blue);
        }
        LightAt(root, "Passage Light", new Vector3(0,6.7f,0), new Color(.45f,.75f,1f), 2.2f, 11f);
    }

    static void Portal(Transform parent, Vector3 pos, float yaw)
    {
        GameObject frame = new GameObject("Illuminated Portal Frame");
        frame.transform.SetParent(parent, false);
        frame.transform.localPosition = pos;
        frame.transform.localRotation = Quaternion.Euler(0,yaw,0);
        Box("Left Light", frame.transform, new Vector3(-2.85f,3.2f,0), new Vector3(.13f,6.4f,.14f), blue);
        Box("Right Light", frame.transform, new Vector3(2.85f,3.2f,0), new Vector3(.13f,6.4f,.14f), blue);
        Box("Top Light", frame.transform, new Vector3(0,6.4f,0), new Vector3(5.8f,.13f,.14f), white);
    }

    static void Console(Transform parent, Vector3 pos, float yaw)
    {
        GameObject desk = new GameObject("Tactical Control Station");
        desk.transform.SetParent(parent, false);
        desk.transform.localPosition = pos;
        desk.transform.localRotation = Quaternion.Euler(0,yaw,0);
        Box("Console Body", desk.transform, new Vector3(0,.75f,0), new Vector3(3.4f,1.5f,1.45f), hull);
        Box("Console Metal Trim", desk.transform, new Vector3(0,1.52f,0), new Vector3(3.55f,.12f,1.6f), trim);
        Box("Interactive Screen Surface", desk.transform, new Vector3(0,1.61f,0), new Vector3(3f,.07f,1.2f), glass);
        for (int i = -2; i <= 2; i++)
            Box("Screen Indicator", desk.transform, new Vector3(i * .48f,1.66f,-.35f),
                new Vector3(.3f,.035f,.08f), i == 2 ? amber : blue);
    }

    static void Hologram(Transform parent)
    {
        GameObject holo = new GameObject("Atrium Holographic Navigation Core");
        holo.transform.SetParent(parent, false);
        Box("Base", holo.transform, new Vector3(0,.45f,0), new Vector3(4.6f,.9f,4.6f), hull);
        Box("Light Ring", holo.transform, new Vector3(0,.94f,0), new Vector3(3.8f,.1f,3.8f), blue);
        // Suspended geometric orb, assembled from visible emissive rings.
        for (int i = 0; i < 3; i++)
        {
            GameObject ring = new GameObject("Hologram Orb Ring");
            ring.transform.SetParent(holo.transform, false);
            ring.transform.localPosition = new Vector3(0,4.2f,0);
            ring.transform.localRotation = Quaternion.Euler(i * 60f, i * 45f, i * 25f);
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI / 8f;
                GameObject seg = Box("Hologram Segment", ring.transform,
                    new Vector3(Mathf.Cos(a)*1.55f,Mathf.Sin(a)*1.55f,0),
                    new Vector3(.64f,.085f,.085f), blue);
                seg.transform.localRotation = Quaternion.Euler(0,0,a*Mathf.Rad2Deg+90f);
            }
        }
        LightAt(holo.transform, "Hologram Blue Glow", new Vector3(0,4f,0), Color.cyan, 2f, 9f);
    }

    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;
        obj.transform.localScale = size;
        obj.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(obj.GetComponent<Collider>()); // visual only, never blocks doors or NavMesh
        return obj;
    }

    static void LightAt(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;
        Light l = obj.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
    }

    static Material Mat(string name, Color color, float metallic, float smoothness, float emission = 0)
    {
        const string folder = "Assets/FarAwayHomeGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        string path = folder + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        m = new Material(shader) { name = name, color = color };
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        if (emission > 0)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * emission);
        }
        AssetDatabase.CreateAsset(m,path);
        return m;
    }
}
#endif
