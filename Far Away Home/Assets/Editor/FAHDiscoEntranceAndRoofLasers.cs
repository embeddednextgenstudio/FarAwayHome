#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class FAHDiscoEntranceAndRoofLasers : EditorWindow
{
    const string ClubName = "FAH_NeonDisco_Building";
    const string DoorName = "FAH_SciFi_Sliding_Entrance";
    const string RoofName = "FAH_Rooftop_Disco_Lasers";
    Transform club;
    Transform entranceOverride;
    bool clearFacadeObstructions = true;
    bool installDoor = true, installRoofLasers = true;
    int laserCount = 8;
    float laserLength = 16f;

    [MenuItem("Tools/Far Away Home/Disco/Install Sci-Fi Door and Rooftop Lasers")]
    static void Open() { GetWindow<FAHDiscoEntranceAndRoofLasers>("Disco Entrance + Roof"); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Adds a text-free automatic entrance and optional rooftop laser beams to the existing club. Keeps the nightclub, dancers and existing lights. Edit Mode only; scene is not saved.", MessageType.Info);
        club = (Transform)EditorGUILayout.ObjectField("Nightclub root (optional)", club, typeof(Transform), true);
        installDoor = EditorGUILayout.Toggle("Automatic sliding door", installDoor);
        entranceOverride = (Transform)EditorGUILayout.ObjectField("Entrance anchor (optional)", entranceOverride, typeof(Transform), true);
        clearFacadeObstructions = EditorGUILayout.Toggle("Clear windows and misplaced signs at entrance", clearFacadeObstructions);
        installRoofLasers = EditorGUILayout.Toggle("Rooftop disco lasers", installRoofLasers);
        laserCount = EditorGUILayout.IntSlider("Rooftop laser count", laserCount, 4, 16);
        laserLength = EditorGUILayout.Slider("Laser beam length", laserLength, 8f, 35f);
        if (GUILayout.Button("Install / Refresh Selected Effects")) Install();
        if (GUILayout.Button("Remove Only These Effects")) Remove();
    }

    Transform FindClub()
    {
        if (club && club.name == ClubName && club.gameObject.scene.IsValid()) return club;
        foreach (var sceneRoot in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (sceneRoot.name == ClubName) return sceneRoot.transform;
            var nested = FindNamed(sceneRoot.transform, ClubName);
            if (nested) return nested;
        }
        return null;
    }
    static Transform FindNamed(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform child in root)
        {
            var result = FindNamed(child, name);
            if (result) return result;
        }
        return null;
    }
    static void Clear(Transform root, string name)
    {
        var existing = root.Find(name);
        if (existing) Undo.DestroyObjectImmediate(existing.gameObject);
    }
    static GameObject Group(Transform parent, string name, Vector3 localPosition)
    {
        var obj = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(obj, "Create nightclub effect");
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPosition;
        return obj;
    }
    static Material Mat(string name, Color color, bool glow)
    {
        const string folder = "Assets/FAHDiscoMaterials";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "FAHDiscoMaterials");
        string path = folder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        if (!shader) return null;
        m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (glow && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * 3f);
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
    static GameObject Cube(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Create nightclub detail");
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        if (r && mat) r.sharedMaterial = mat;
        if (!collider) Undo.DestroyObjectImmediate(go.GetComponent<Collider>());
        return go;
    }
    void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorUtility.DisplayDialog("Edit Mode required", "Exit Play Mode before installing.", "OK"); return; }
        var root = FindClub();
        if (!root) { EditorUtility.DisplayDialog("Nightclub not found", "Select FAH_NeonDisco_Building or open the scene containing it.", "OK"); return; }
        var floor = FindNamed(root, "Solid Walkable Floor");
        var roof = FindNamed(root, "Roof");
        if (!floor || !roof) { EditorUtility.DisplayDialog("Missing club geometry", "Expected Solid Walkable Floor and Roof under the existing nightclub.", "OK"); return; }
        float depth = floor.localScale.z;
        float width = floor.localScale.x;
        float height = roof.localPosition.y;
        var metal = Mat("Door_Dark_Alloy", new Color(.035f,.055f,.085f), false);
        var panel = Mat("Door_Titanium", new Color(.11f,.16f,.22f), false);
        var cyan = Mat("Door_Cyan_Emission", new Color(.02f,.75f,1f), true);
        var magenta = Mat("Door_Magenta_Emission", new Color(1f,.04f,.55f), true);
        if (installDoor)
        {
            Clear(root, DoorName);
            var entry = Group(root, DoorName, new Vector3(0f, 0f, -depth*.5f - .85f));
            if (entranceOverride && entranceOverride.gameObject.scene == root.gameObject.scene)
            {
                entry.transform.position = entranceOverride.position;
                entry.transform.rotation = entranceOverride.rotation;
            }
            if (clearFacadeObstructions) ClearEntranceObstructions(root, entry.transform);
            // Door opening in original builder is 4m wide, 4.4m high.
            Cube(entry.transform, "Left Reinforced Jamb", new Vector3(-2.13f,2.2f,0), new Vector3(.25f,4.4f,.42f),metal,true);
            Cube(entry.transform, "Right Reinforced Jamb", new Vector3(2.13f,2.2f,0), new Vector3(.25f,4.4f,.42f),metal,true);
            Cube(entry.transform, "Top Reinforced Beam", new Vector3(0,4.45f,0), new Vector3(4.6f,.3f,.42f),metal,false);
            Cube(entry.transform, "Top Cyan Light", new Vector3(0,4.38f,-.24f), new Vector3(4.15f,.07f,.08f),cyan,false);
            var left = Group(entry.transform,"Sliding Panel Left",new Vector3(-1f,2.12f,0));
            var right = Group(entry.transform,"Sliding Panel Right",new Vector3(1f,2.12f,0));
            Cube(left.transform,"Left Armor",Vector3.zero,new Vector3(1.94f,4.15f,.16f),panel,true);
            Cube(right.transform,"Right Armor",Vector3.zero,new Vector3(1.94f,4.15f,.16f),panel,true);
            Cube(left.transform,"Left Edge Glow",new Vector3(.88f,0,-.11f),new Vector3(.08f,3.85f,.07f),cyan,false);
            Cube(right.transform,"Right Edge Glow",new Vector3(-.88f,0,-.11f),new Vector3(.08f,3.85f,.07f),magenta,false);
            for (int i=0;i<3;i++)
            {
                float y=-1.15f+i*1.15f;
                Cube(left.transform,"Left Panel Groove "+i,new Vector3(-.12f,y,-.095f),new Vector3(1.45f,.055f,.04f),metal,false);
                Cube(right.transform,"Right Panel Groove "+i,new Vector3(.12f,y,-.095f),new Vector3(1.45f,.055f,.04f),metal,false);
            }
            var controller = Undo.AddComponent<FAHDiscoAutomaticDoor>(entry);
            controller.leftPanel=left.transform;
            controller.rightPanel=right.transform;
            controller.slideDistance=2f;
            controller.openDistance=4.5f;
        }
        if (installRoofLasers)
        {
            Clear(root, RoofName);
            var group = Group(root, RoofName, new Vector3(0,height+.4f,0));
            for (int i=0;i<laserCount;i++)
            {
                float angle = i * Mathf.PI * 2f / laserCount;
                Vector3 pos = new Vector3(Mathf.Cos(angle)*width*.32f, .45f, Mathf.Sin(angle)*depth*.32f);
                var pivot=Group(group.transform,"Roof Laser "+(i+1),pos);
                pivot.transform.localRotation=Quaternion.Euler(-18f,angle*Mathf.Rad2Deg,0f);
                Cube(pivot.transform,"Laser Emitter",Vector3.zero,new Vector3(.45f,.55f,.55f),metal,false);
                var beam=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Undo.RegisterCreatedObjectUndo(beam,"Create rooftop laser");
                beam.name="Emissive Laser Beam";
                beam.transform.SetParent(pivot.transform,false);
                beam.transform.localRotation=Quaternion.Euler(90f,0f,0f);
                beam.transform.localPosition=Vector3.forward*(laserLength*.5f);
                beam.transform.localScale=new Vector3(.035f,laserLength*.5f,.035f);
                Undo.DestroyObjectImmediate(beam.GetComponent<Collider>());
                beam.GetComponent<Renderer>().sharedMaterial=(i%2==0?cyan:magenta);
                var mover=Undo.AddComponent<FAHDiscoRoofLaserMotion>(pivot);
                mover.phase=i*1.23f;
                mover.speed=.45f+(i%3)*.12f;
            }
        }
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeTransform=root;
        Debug.Log("[FAH Disco] Installed text-free sliding entrance and/or animated rooftop laser beams. Scene not saved.",root);
    }
    // Clear only generated facade renderers/signs intersecting the nightclub doorway.
    // Disabling components is Undo-able and preserves all source building geometry.
    static void ClearEntranceObstructions(Transform clubRoot, Transform door)
    {
        int cleared = 0;
        var scene = clubRoot.gameObject.scene;
        foreach (var rootObject in scene.GetRootGameObjects())
        {
            bool facadeRoot = rootObject.name == "FAH_SciFi_ArchitectureV2" ||
                              rootObject.name == "FAH_SciFi_VisualUpgrade";
            bool signRoot = rootObject.name == "FAH_Neon_Street_Signs";
            if (!facadeRoot && !signRoot) continue;
            foreach (var renderer in rootObject.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled) continue;
                // Door is 4m wide and 4.4m tall. Use a modest buffer for trim.
                Vector3 local = door.InverseTransformPoint(renderer.bounds.center);
                Vector3 ext = renderer.bounds.extents;
                float radius = ext.magnitude;
                if (Mathf.Abs(local.x) > 2.35f + radius ||
                    local.y < -radius || local.y > 4.55f + radius ||
                    Mathf.Abs(local.z) > 1.65f + radius) continue;
                // Only disable nearby generated components, not the original wall or entrance.
                Undo.RecordObject(renderer, "Clear nightclub doorway overlay");
                renderer.enabled = false;
                EditorUtility.SetDirty(renderer);
                cleared++;
            }
        }
        Debug.Log("[FAH Disco] Disabled " + cleared +
                  " overlapping generated facade/sign renderers at entrance. Undo restores them.", clubRoot);
    }

    void Remove()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var root=FindClub();
        if (!root) return;
        Clear(root,DoorName);
        Clear(root,RoofName);
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
    }
}
#endif
