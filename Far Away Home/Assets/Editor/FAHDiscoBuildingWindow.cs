using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Standalone, manual editor-only building. No changes to game scenes until Build is clicked.
public sealed class FAHDiscoBuildingWindow : EditorWindow
{
    const string RootName = "FAH_NeonDisco_Building";
    Transform location;
    float width = 22f, depth = 20f;

    [MenuItem("Tools/Far Away Home/Disco/Build Building Only")]
    static void Open() { GetWindow<FAHDiscoBuildingWindow>("Disco Building"); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Builds a removable physical nightclub in the current scene. Does not spawn characters, alter NPCs, or save the scene.", MessageType.Info);
        location = (Transform)EditorGUILayout.ObjectField("Entrance Location", location, typeof(Transform), true);
        width = EditorGUILayout.Slider("Width", width, 16f, 32f);
        depth = EditorGUILayout.Slider("Depth", depth, 16f, 32f);
        if (GUILayout.Button("Build Nightclub")) Build();
        if (GUILayout.Button("Repair Existing Nightclub Materials")) RepairMaterials();
        if (GUILayout.Button("Remove Nightclub")) Remove();
    }

    GameObject FindRoot()
    {
        if (!location || !location.gameObject.scene.IsValid()) return null;
        foreach (var obj in location.gameObject.scene.GetRootGameObjects())
            if (obj.name == RootName) return obj;
        return null;
    }

    void Remove()
    {
        var root = FindRoot();
        if (root) Undo.DestroyObjectImmediate(root);
    }

    const string MaterialFolder = "Assets/FAHDiscoMaterials";

    static Material MakeMat(Color color, bool glow = false)
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets", "FAHDiscoMaterials");
        string name = glow ? (color.b > color.r ? "NeonCyan" : "NeonPink")
                           : (color.r < .07f ? "DarkFloor" : "DarkWall");
        string path = MaterialFolder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader || !shader.isSupported)
        {
            EditorUtility.DisplayDialog("URP shader unavailable", "The Universal Render Pipeline/Lit shader is unavailable. Check your project's active render pipeline before generating materials.", "OK");
            return null;
        }
        var mat = new Material(shader);
        mat.SetColor("_BaseColor", color);
        if (glow)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 1.5f);
        }
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    void RepairMaterials()
    {
        var root = FindRoot();
        if (!root)
        {
            EditorUtility.DisplayDialog("Nightclub not found", "Assign Disco_Location from the same scene first.", "OK");
            return;
        }
        var dark = MakeMat(new Color(.045f, .055f, .10f));
        var wall = MakeMat(new Color(.11f, .09f, .19f));
        var cyan = MakeMat(new Color(.02f, .7f, 1f), true);
        var pink = MakeMat(new Color(1f, .08f, .55f), true);
        if (!dark || !wall || !cyan || !pink) return;
        foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            string n = renderer.gameObject.name;
            Material mat = n == "Dance Tile" ? (((Mathf.RoundToInt(renderer.transform.localPosition.x / 1.65f) +
                Mathf.RoundToInt(renderer.transform.localPosition.z / 1.65f)) & 1) == 0 ? cyan : pink)
                : n.Contains("Neon") || n.Contains("Strip") || n.Contains("Header") ?
                    (n.Contains("Right") || n.Contains("Header") || n.Contains("Bar") ? pink : cyan)
                : n.Contains("Wall") || n.Contains("Stage") || n.Contains("Counter") || n.Contains("L intel") ? wall : dark;
            Undo.RecordObject(renderer, "Repair nightclub material");
            renderer.sharedMaterial = mat;
            EditorUtility.SetDirty(renderer);
        }
        Debug.Log("[FAH Disco] Reassigned persistent URP materials to existing nightclub. Review before saving scene.", root);
    }

    static GameObject Block(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(obj, "Build nightclub");
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;
        obj.transform.localScale = size;
        if (mat) obj.GetComponent<Renderer>().sharedMaterial = mat;
        return obj;
    }

    static void Lamp(Transform parent, string name, Vector3 pos, Color color)
    {
        var obj = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(obj, "Build nightclub light");
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;
        var light = obj.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 10f;
        light.intensity = 2f;
        light.color = color;
    }

    void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Edit Mode only", "Exit Play Mode first.", "OK");
            return;
        }
        if (!location || !location.gameObject.scene.IsValid())
        {
            EditorUtility.DisplayDialog("Choose location", "Create an empty GameObject at ground level, then assign its Transform.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Create nightclub?", "Replaces only the existing FAH_NeonDisco_Building root in this scene. Does not save the scene.", "Build", "Cancel")) return;
        Remove();
        var root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, location.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(root, "Build nightclub");
        root.transform.SetPositionAndRotation(location.position, location.rotation);

        var dark = MakeMat(new Color(.045f, .055f, .10f));
        var wall = MakeMat(new Color(.11f, .09f, .19f));
        var cyan = MakeMat(new Color(.02f, .7f, 1f), true);
        var pink = MakeMat(new Color(1f, .08f, .55f), true);
        float halfW = width * .5f, halfD = depth * .5f;
        Block("Solid Walkable Floor", root.transform, new Vector3(0, -.15f, 0), new Vector3(width, .3f, depth), dark);
        Block("Back Wall", root.transform, new Vector3(0, 3.5f, halfD), new Vector3(width, 7f, .4f), wall);
        Block("Left Wall", root.transform, new Vector3(-halfW, 3.5f, 0), new Vector3(.4f, 7f, depth), wall);
        Block("Right Wall", root.transform, new Vector3(halfW, 3.5f, 0), new Vector3(.4f, 7f, depth), wall);
        float doorW = 4f;
        Block("Front Wall Left", root.transform, new Vector3(-(width + doorW) * .25f, 3.5f, -halfD), new Vector3((width - doorW) * .5f, 7f, .4f), wall);
        Block("Front Wall Right", root.transform, new Vector3((width + doorW) * .25f, 3.5f, -halfD), new Vector3((width - doorW) * .5f, 7f, .4f), wall);
        Block("Entrance Lintel", root.transform, new Vector3(0, 5.7f, -halfD), new Vector3(doorW, 2.6f, .4f), wall);
        Block("Roof", root.transform, new Vector3(0, 7.1f, 0), new Vector3(width, .3f, depth), dark);
        Block("Neon Entrance Header", root.transform, new Vector3(0, 6.5f, -halfD - .26f), new Vector3(6f, .18f, .18f), pink);
        Block("Left Entrance Strip", root.transform, new Vector3(-doorW*.5f, 2.2f, -halfD-.3f), new Vector3(.15f, 4.4f, .15f), cyan);
        Block("Right Entrance Strip", root.transform, new Vector3(doorW*.5f, 2.2f, -halfD-.3f), new Vector3(.15f, 4.4f, .15f), cyan);

        Block("DJ Stage", root.transform, new Vector3(0, .4f, halfD-2.4f), new Vector3(7f, .8f, 3f), wall);
        Block("DJ Desk", root.transform, new Vector3(0, 1.25f, halfD-2.4f), new Vector3(4.5f, .9f, 1.2f), dark);
        Block("DJ Desk Neon", root.transform, new Vector3(0, 1.4f, halfD-3.02f), new Vector3(4.2f, .15f, .12f), cyan);
        Block("Bar Counter", root.transform, new Vector3(halfW-2f, .7f, 1f), new Vector3(1.5f, 1.4f, 7f), wall);
        Block("Bar Neon", root.transform, new Vector3(halfW-2f, 1.43f, 1f), new Vector3(1.6f, .08f, 7.1f), pink);

        for (int x = -3; x <= 3; x++)
            for (int z = -3; z <= 2; z++)
                Block("Dance Tile", root.transform, new Vector3(x*1.65f, .025f, z*1.65f),
                    new Vector3(1.55f, .05f, 1.55f), ((x+z)&1)==0 ? cyan : pink);

        Block("Ceiling Neon Left", root.transform, new Vector3(-halfW+1f, 6.8f, 0), new Vector3(.12f, .12f, depth-2f), cyan);
        Block("Ceiling Neon Right", root.transform, new Vector3(halfW-1f, 6.8f, 0), new Vector3(.12f, .12f, depth-2f), pink);
        Lamp(root.transform, "Cyan Club Light", new Vector3(-5f, 5.5f, 0), Color.cyan);
        Lamp(root.transform, "Pink Club Light", new Vector3(5f, 5.5f, 0), Color.magenta);
        Lamp(root.transform, "Warm DJ Light", new Vector3(0, 5.5f, halfD-3f), new Color(1f, .4f, .15f));

        var crowdArea = new GameObject("Future UMA Dancers - EMPTY");
        Undo.RegisterCreatedObjectUndo(crowdArea, "Create dancer placeholder");
        crowdArea.transform.SetParent(root.transform, false);
        Selection.activeGameObject = root;
        Debug.Log("[FAH Disco] Building-only preview generated. No NPCs changed or spawned. Scene not saved.", root);
    }
}
