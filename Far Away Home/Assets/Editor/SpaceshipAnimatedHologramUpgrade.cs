#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Adds motion to the existing atrium orb and decorative holograms to other ship rooms.</summary>
public static class SpaceshipAnimatedHologramUpgrade
{
    const string ShipName = "FAH Giant Spaceship - Generated";
    const string CinematicName = "Cinematic Sci-Fi Detail Pass";
    const string UpgradeName = "Animated Holograms Upgrade";
    static Material cyan, violet, amber, metal;

    [MenuItem("Tools/Far Away Home/Add Animated Holograms")]
    public static void Apply()
    {
        GameObject ship = GameObject.Find(ShipName);
        if (ship == null) { Debug.LogError("Generated spaceship not found in open scene."); return; }
        cyan = Material("Hologram Bright Cyan", new Color(.08f,.8f,1f), true);
        violet = Material("Hologram Violet", new Color(.55f,.2f,1f), true);
        amber = Material("Hologram Amber", new Color(1f,.5f,.08f), true);
        metal = Material("Hologram Dark Pedestal", new Color(.12f,.19f,.27f), false);

        int animatedRings = 0, newDisplays = 0;
        Transform atrium = ship.transform.Find("Central Atrium");
        Transform existingCore = atrium != null ? atrium.Find(CinematicName + "/Atrium Holographic Navigation Core") : null;
        if (existingCore != null)
        {
            int i = 0;
            foreach (Transform child in existingCore)
            {
                if (child.name != "Hologram Orb Ring") continue;
                SpaceshipHologramMotion motion = child.GetComponent<SpaceshipHologramMotion>();
                if (motion == null)
                {
                    motion = Undo.AddComponent<SpaceshipHologramMotion>(child.gameObject);
                    motion.DegreesPerSecond = i == 0 ? new Vector3(0, 13, 4) :
                        i == 1 ? new Vector3(7, -18, 0) : new Vector3(-9, 11, 5);
                    animatedRings++;
                }
                i++;
            }
        }
        else Debug.LogWarning("Atrium orb not found. Apply 'Add Cinematic Spaceship Detail' first to create it.");

        foreach (Transform room in ship.transform)
        {
            if (room.name != "Central Atrium" && room.name != "Command Bridge" &&
                room.name != "Reactor Core" && room.name != "Engineering" &&
                room.name != "Medical Bay" && room.name != "Crew Quarters" &&
                room.name != "Armory" && room.name != "Cargo Bay" && room.name != "Hangar") continue;
            if (room.Find(UpgradeName) != null) continue;
            GameObject root = new GameObject(UpgradeName);
            Undo.RegisterCreatedObjectUndo(root, "Create spaceship holograms");
            root.transform.SetParent(room, false);
            if (room.name == "Central Atrium")
            {
                // Keep the center free for the existing large orb.
                Display(root.transform, "Starmap Display Left", new Vector3(-8, 0, -7), cyan, .95f);
                Display(root.transform, "Starmap Display Right", new Vector3(8, 0, 7), violet, .95f);
            }
            else if (room.name == "Reactor Core")
            {
                Display(root.transform, "Reactor Diagnostics", new Vector3(-7, 0, -7), amber, 1.2f);
                Display(root.transform, "Energy Readout", new Vector3(7, 0, -7), cyan, 1.2f);
            }
            else if (room.name == "Command Bridge")
            {
                Display(root.transform, "Tactical Radar", new Vector3(-8, 0, 4), cyan, 1.15f);
                Display(root.transform, "Navigation Projection", new Vector3(8, 0, 4), violet, 1.15f);
            }
            else
            {
                Display(root.transform, "Floating Room Status", new Vector3(-8, 0, -7), cyan, .8f);
            }
            newDisplays++;
        }
        EditorSceneManager.MarkSceneDirty(ship.scene);
        Debug.Log("Animated holograms: configured " + animatedRings + " existing atrium rings and added holograms to " + newDisplays + " rooms. Save scene.", ship);
    }

    static void Display(Transform parent, string name, Vector3 pos, Material color, float radius)
    {
        GameObject station = new GameObject(name);
        station.transform.SetParent(parent, false);
        station.transform.localPosition = pos;
        Cube("Projection Base", station.transform, new Vector3(0,.42f,0), new Vector3(2.4f,.84f,2.4f), metal);
        Cube("Projector Light", station.transform, new Vector3(0,.88f,0), new Vector3(1.85f,.08f,1.85f), color);
        GameObject projection = new GameObject("Animated Projection");
        projection.transform.SetParent(station.transform, false);
        projection.transform.localPosition = new Vector3(0,2.3f,0);
        var motion = projection.AddComponent<SpaceshipHologramMotion>();
        motion.DegreesPerSecond = new Vector3(0, 17, 0);
        motion.BobAmplitude = .12f;
        motion.BobFrequency = .3f;
        for (int ring = 0; ring < 3; ring++)
        {
            GameObject hoop = new GameObject("Rotating Hologram Orbit");
            hoop.transform.SetParent(projection.transform, false);
            hoop.transform.localRotation = Quaternion.Euler(ring * 55f, ring * 35f, ring * 20f);
            var spin = hoop.AddComponent<SpaceshipHologramMotion>();
            spin.DegreesPerSecond = ring == 0 ? new Vector3(0,0,12) :
                ring == 1 ? new Vector3(0,0,-16) : new Vector3(0,0,9);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                GameObject seg = Cube("Energy Arc", hoop.transform,
                    new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0),
                    new Vector3(.5f * radius, .055f, .055f), color);
                seg.transform.localRotation = Quaternion.Euler(0,0,a*Mathf.Rad2Deg+90f);
            }
        }
        Cube("Floating Data Core", projection.transform, Vector3.zero, new Vector3(.45f,.45f,.45f), color);
    }

    static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition = pos;
        obj.transform.localScale = size;
        obj.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(obj.GetComponent<Collider>());
        return obj;
    }

    static Material Material(string name, Color color, bool emissive)
    {
        const string folder = "Assets/FarAwayHomeGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        string path = folder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        mat = new Material(shader) { name = name, color = color };
        if (emissive)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 2.5f);
        }
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }
}
#endif
