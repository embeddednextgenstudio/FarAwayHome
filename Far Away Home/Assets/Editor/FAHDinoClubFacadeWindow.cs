using UnityEditor;
using UnityEngine;

// Opt-in, removable decorative facade for the existing nightclub.
// Assign an existing dinosaur prefab manually; no runtime behaviour is installed.
public class FAHDinoClubFacadeWindow : EditorWindow
{
    GameObject dinosaurPrefab;
    float statueScale = 2f;
    const string ClubName = "FAH_NeonDisco_Building";
    const string FacadeName = "FAH_DinoClub_Facade";

    [MenuItem("Tools/Far Away Home/Disco/Add Dino Club Facade")]
    static void Open() { GetWindow<FAHDinoClubFacadeWindow>("Dino Club Facade"); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Adds removable neon signage, entry lights and a STATIC decorative dinosaur statue to the existing nightclub. Assign a dinosaur PREFAB from Project. No scene is saved automatically.", MessageType.Info);
        dinosaurPrefab = (GameObject)EditorGUILayout.ObjectField("Dinosaur Prefab", dinosaurPrefab, typeof(GameObject), false);
        statueScale = EditorGUILayout.Slider("Statue Scale", statueScale, .5f, 4f);
        if (GUILayout.Button("Build Facade Preview")) Build();
        if (GUILayout.Button("Remove Facade")) Remove();
    }

    static Transform FindClub()
    {
        foreach (var obj in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (obj.name == ClubName) return obj.transform;
        return null;
    }

    static Material Mat(string name, Color color, bool emission)
    {
        const string folder = "Assets/FAHDinoClubMaterials";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "FAHDinoClubMaterials");
        string path = folder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader || !shader.isSupported) { Debug.LogError("Dino Club requires a supported URP/Lit shader."); return null; }
        var m = new Material(shader);
        m.SetColor("_BaseColor", color);
        if (emission) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", color * 2.5f); }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static GameObject Cube(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(obj, "Build Dino Club facade");
        obj.name = name; obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos; obj.transform.localScale = size;
        obj.GetComponent<Renderer>().sharedMaterial = mat;
        return obj;
    }

    static void Light(Transform parent, string name, Vector3 pos, Color color)
    {
        var obj = new GameObject(name); Undo.RegisterCreatedObjectUndo(obj, "Dino Club light");
        obj.transform.SetParent(parent, false); obj.transform.localPosition = pos;
        var l = obj.AddComponent<Light>(); l.type = LightType.Point; l.color = color; l.range = 9f; l.intensity = 2f;
    }

    static void Label(Transform parent, string message, Vector3 pos, float size, Color color)
    {
        // TextMeshPro is not required. Native TextMesh faces toward local -Z (the building front).
        var obj = new GameObject(message);
        Undo.RegisterCreatedObjectUndo(obj, "Dino Club sign");
        obj.transform.SetParent(parent, false); obj.transform.localPosition = pos;
        var mesh = obj.AddComponent<TextMesh>();
        mesh.text = message; mesh.fontSize = 100; mesh.characterSize = size / 10f;
        mesh.anchor = TextAnchor.MiddleCenter; mesh.alignment = TextAlignment.Center;
        mesh.color = color;
        // Default TextMesh faces local +Z; rotate to face the building's front (-Z).
        obj.transform.localRotation = Quaternion.Euler(0, 180, 0);
    }

    void Remove()
    {
        var club = FindClub();
        if (!club) return;
        var old = club.Find(FacadeName);
        if (old) Undo.DestroyObjectImmediate(old.gameObject);
    }

    void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorUtility.DisplayDialog("Edit Mode", "Exit Play Mode first.", "OK"); return; }
        var club = FindClub();
        if (!club) { EditorUtility.DisplayDialog("No nightclub", "Build FAH_NeonDisco_Building first.", "OK"); return; }
        if (!dinosaurPrefab || !EditorUtility.IsPersistent(dinosaurPrefab))
        { EditorUtility.DisplayDialog("Dinosaur prefab required", "Drag an existing dinosaur prefab from the Project window.", "OK"); return; }
        if (!EditorUtility.DisplayDialog("Build Dino Club facade?", "Replaces only FAH_DinoClub_Facade. Your nightclub, NPCs and dinosaur source prefab remain unchanged.", "Build", "Cancel")) return;
        Remove();
        var root = new GameObject(FacadeName); Undo.RegisterCreatedObjectUndo(root, "Dino Club facade");
        root.transform.SetParent(club, false);
        var floor = club.Find("Solid Walkable Floor");
        var roof = club.Find("Roof");
        if (!floor || !roof) { Undo.DestroyObjectImmediate(root); Debug.LogError("Missing nightclub floor/roof."); return; }
        float w = floor.localScale.x, d = floor.localScale.z, front = -d / 2f - .34f, top = roof.localPosition.y;
        var cyan = Mat("CyanNeon", new Color(.02f,.75f,1f), true);
        var pink = Mat("PinkNeon", new Color(1f,.02f,.42f), true);
        var dark = Mat("DarkSign", new Color(.035f,.025f,.07f), false);
        if (!cyan || !pink || !dark) { Undo.DestroyObjectImmediate(root); return; }
        Cube(root.transform, "Sign Backboard", new Vector3(0, top+1.25f, front), new Vector3(10f, 2.4f, .24f), dark);
        Cube(root.transform, "Sign Top Neon", new Vector3(0, top+2.5f, front-.15f), new Vector3(10.2f,.12f,.12f), pink);
        Cube(root.transform, "Sign Bottom Neon", new Vector3(0, top, front-.15f), new Vector3(10.2f,.12f,.12f), cyan);
        Label(root.transform, "DINO", new Vector3(0, top+1.72f, front-.25f), 1.0f, new Color(1f,.15f,.6f));
        Label(root.transform, "NIGHT CLUB", new Vector3(0, top+.75f, front-.25f), .55f, Color.cyan);
        Cube(root.transform, "Entrance Neon Top", new Vector3(0, 4.5f, front), new Vector3(4.4f,.16f,.18f), pink);
        foreach (int side in new[]{-1,1})
        {
            Cube(root.transform, "Entrance Neon Pillar", new Vector3(side*2.2f,2.25f,front), new Vector3(.16f,4.5f,.18f), side<0?cyan:pink);
            Cube(root.transform, "Building Edge Neon", new Vector3(side*(w/2f-.5f),3.5f,front), new Vector3(.13f,6.8f,.13f), cyan);
        }
        Light(root.transform, "Pink Facade Light", new Vector3(-4,top+1,front-1.5f), Color.magenta);
        Light(root.transform, "Cyan Facade Light", new Vector3(4,top+1,front-1.5f), Color.cyan);
        var statue = (GameObject)PrefabUtility.InstantiatePrefab(dinosaurPrefab, club.gameObject.scene);
        if (!statue) { Debug.LogError("Unable to instantiate dinosaur prefab."); return; }
        Undo.RegisterCreatedObjectUndo(statue, "Dino Club statue");
        statue.name = "STATIC Rooftop Dinosaur";
        statue.transform.SetParent(root.transform, false);
        statue.transform.localPosition = new Vector3(0, top+2.8f, 2f);
        statue.transform.localRotation = Quaternion.Euler(0,90,0);
        statue.transform.localScale = Vector3.one * statueScale;
        // Remove all scripts and animators from this decorative clone, preserving renderers.
        foreach (var b in statue.GetComponentsInChildren<MonoBehaviour>(true)) if (b) b.enabled = false;
        foreach (var a in statue.GetComponentsInChildren<Animator>(true)) a.enabled = false;
        foreach (var a in statue.GetComponentsInChildren<Animation>(true)) a.enabled = false;
        foreach (var rb in statue.GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic = true; rb.useGravity = false; }
        foreach (var col in statue.GetComponentsInChildren<Collider>(true)) col.enabled = false;
        Selection.activeGameObject = root;
        Debug.Log("[FAH Disco] Decorative Dino Club facade generated. Check statue scale/orientation, lighting and sign before saving.",root);
    }
}
