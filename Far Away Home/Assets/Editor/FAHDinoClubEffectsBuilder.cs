using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Opt-in, scene-local decoration. No changes to existing nightclub geometry or NPCs.
public sealed class FAHDinoClubEffectsBuilder : EditorWindow
{
    const string ClubName = "FAH_NeonDisco_Building";
    const string EffectsName = "FAH_DinoClub_Effects";
    float brightness = 1.4f;
    float speed = 1f;
    bool createFloorLights = true;

    [MenuItem("Tools/Far Away Home/Disco/Create Removable Light Preview")]
    static void Open() => GetWindow<FAHDinoClubEffectsBuilder>("Dino Club Effects");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Edit Mode only. Creates a removable effects child in the active scene; never saves the scene or changes NPCs, existing tiles, building, or materials.", MessageType.Info);
        brightness = EditorGUILayout.Slider("Light Brightness", brightness, 0.1f, 3f);
        speed = EditorGUILayout.Slider("Animation Speed", speed, 0f, 3f);
        createFloorLights = EditorGUILayout.Toggle("Dance Floor Lights", createFloorLights);
        if (GUILayout.Button("Build / Replace Preview")) Build();
        if (GUILayout.Button("Remove Effects Preview")) Remove();
    }

    static Transform FindClub()
    {
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == ClubName) return go.transform;
        return null;
    }

    static void Remove()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var club = FindClub();
        if (!club) return;
        var old = club.Find(EffectsName);
        if (old) Undo.DestroyObjectImmediate(old.gameObject);
    }

    static GameObject Child(string name, Transform parent, Vector3 localPosition)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Dino Club effects");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        return go;
    }

    static Material Neon(string name, Color color)
    {
        const string folder = "Assets/FAHDinoClubEffectsMaterials";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets", "FAHDinoClubEffectsMaterials");
        string path = folder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat) return mat;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader || !shader.isSupported) return null;
        mat = new Material(shader);
        mat.SetColor("_BaseColor", color);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", color * 2.2f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static void Bar(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Dino Club neon");
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        var collider = go.GetComponent<Collider>();
        if (collider) DestroyImmediate(collider);
    }

    static void Ring(Transform parent, float radius, float height, Material mat, int segments)
    {
        var root = Child("Ceiling Neon Ring", parent, new Vector3(0, height, 0));
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            float b = (i + 1) * Mathf.PI * 2f / segments;
            Vector3 p = new Vector3(Mathf.Sin(a) * radius, 0, Mathf.Cos(a) * radius);
            Vector3 q = new Vector3(Mathf.Sin(b) * radius, 0, Mathf.Cos(b) * radius);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(go, "Dino Club ring");
            go.name = "Neon Segment";
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = (p + q) * .5f;
            go.transform.localRotation = Quaternion.LookRotation(q - p);
            go.transform.localScale = new Vector3(.09f, .09f, Vector3.Distance(p, q) + .025f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            DestroyImmediate(go.GetComponent<Collider>());
        }
    }

    static void MovingLight(Transform parent, string name, Vector3 pos, Color color,
        float brightness, float speed, float phase)
    {
        var go = Child(name, parent, pos);
        var light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.color = color;
        light.intensity = brightness;
        light.range = 13f;
        light.spotAngle = 52f;
        light.shadows = LightShadows.None;
        var mover = go.AddComponent<FAHDinoClubLightMotion>();
        mover.speed = speed;
        mover.phase = phase;
        mover.targetLocal = new Vector3(0f, .1f, 0f);
    }

    void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Edit Mode only", "Exit Play Mode first.", "OK"); return; }
        var club = FindClub();
        if (!club)
        { EditorUtility.DisplayDialog("Nightclub not found", "Open the scene containing FAH_NeonDisco_Building.", "OK"); return; }
        var floor = club.Find("Solid Walkable Floor");
        var roof = club.Find("Roof");
        if (!floor || !roof)
        { EditorUtility.DisplayDialog("Missing geometry", "Nightclub floor or roof not found; nothing changed.", "OK"); return; }
        var cyan = Neon("EffectsCyan", new Color(.02f, .7f, 1f));
        var pink = Neon("EffectsPink", new Color(1f, .05f, .6f));
        if (!cyan || !pink)
        { EditorUtility.DisplayDialog("URP shader unavailable", "URP/Lit shader is required; nothing changed.", "OK"); return; }
        if (!EditorUtility.DisplayDialog("Build removable effects?",
            "Replaces only FAH_DinoClub_Effects beneath the nightclub. Does not save your scene.", "Build", "Cancel")) return;
        Remove();
        var root = Child(EffectsName, club, Vector3.zero).transform;
        float width = floor.localScale.x;
        float depth = floor.localScale.z;
        float ceiling = roof.localPosition.y - .4f;
        Ring(root, Mathf.Min(width, depth) * .19f, ceiling - .18f, cyan, 32);
        Ring(root, Mathf.Min(width, depth) * .29f, ceiling - .20f, pink, 40);
        Ring(root, Mathf.Min(width, depth) * .39f, ceiling - .22f, cyan, 48);
        for (int side = -1; side <= 1; side += 2)
            Bar(root, "Wall Neon Accent", new Vector3(side * (width * .5f - .6f), ceiling - .3f, 0),
                new Vector3(.12f, .12f, depth - 2f), side < 0 ? cyan : pink);
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 == 0 ? -1f : 1f) * width * .3f;
            float z = (i < 2 ? -1f : 1f) * depth * .27f;
            MovingLight(root, "Animated Spot " + (i + 1), new Vector3(x, ceiling - .5f, z),
                i % 2 == 0 ? Color.cyan : new Color(1f, .1f, .65f), brightness, speed, i * 1.57f);
        }
        if (createFloorLights)
        {
            // Point lights add moving colored illumination without replacing walkable dance tiles.
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -2.8f : 2.8f);
                float z = (i < 2 ? -2.8f : 2.8f);
                var go = Child("Floor Glow " + (i + 1), root, new Vector3(x, .45f, z));
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = i % 2 == 0 ? Color.cyan : Color.magenta;
                light.range = 4.5f;
                light.intensity = brightness * .35f;
                light.shadows = LightShadows.None;
                var pulse = go.AddComponent<FAHDinoClubLightMotion>();
                pulse.pulseOnly = true;
                pulse.speed = speed;
                pulse.phase = i * 1.3f;
            }
        }
        Bar(root, "DJ Backdrop Neon", new Vector3(0, 3.7f, depth * .5f - .42f),
            new Vector3(5f, .12f, .12f), pink);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Dino Club] Effects preview generated. Test in Play Mode before saving the scene.", root);
    }
}

// A standalone, effects-only behaviour. Does not access NPCs or game systems.
public sealed class FAHDinoClubLightMotion : MonoBehaviour
{
    public float speed = 1f;
    public float phase;
    public bool pulseOnly;
    public Vector3 targetLocal = Vector3.zero;
    Light source;
    float baseIntensity;

    void Awake()
    {
        source = GetComponent<Light>();
        if (source) baseIntensity = source.intensity;
    }

    void Update()
    {
        if (!source) return;
        float t = Time.time * speed + phase;
        source.intensity = baseIntensity * (pulseOnly ? .65f + .35f * Mathf.Sin(t * 2f) :
            .85f + .15f * Mathf.Sin(t * 1.6f));
        if (!pulseOnly)
        {
            Vector3 aim = targetLocal + new Vector3(Mathf.Sin(t) * 3f, 0f, Mathf.Cos(t * .8f) * 3f);
            Vector3 direction = aim - transform.localPosition;
            if (direction.sqrMagnitude > .001f)
                transform.localRotation = Quaternion.LookRotation(direction);
        }
    }
}
