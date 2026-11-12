#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class FarAwayHomeScannerMechInstaller : EditorWindow
{
    const string MechName = "FAH Assault Mech - Prototype";
    const string ScannerName = "FAH Planetary Scanner";
    GameObject assaultMechModel;

    [MenuItem("Tools/Far Away Home/Gameplay/Install Scanner and Assault Mech")]
    static void Open() => GetWindow<FarAwayHomeScannerMechInstaller>("Scanner + Assault Mech");

    void OnGUI()
    {
        EditorGUILayout.LabelField("Planetary Scanner + Assault Mech", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("The scanner works on tagged scan targets. The mech uses a lightweight placeholder chassis unless you provide an imported Assault Mech prefab. Install in Main_Scene, outside Play Mode.", MessageType.Info);
        assaultMechModel = (GameObject)EditorGUILayout.ObjectField("Optional Assault Mech Model", assaultMechModel, typeof(GameObject), false);
        if (GUILayout.Button("Install Scanner + Mech", GUILayout.Height(35))) Install();
    }

    void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Installation", "Exit Play Mode first.", "OK"); return;
        }
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != "Assets/Main_Scene.unity")
        {
            EditorUtility.DisplayDialog("Installation", "Open Assets/Main_Scene.unity first.", "OK"); return;
        }
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("Installation", "Player-tagged GameObject not found.", "OK"); return;
        }

        FarAwayHomeScanner scanner = player.GetComponent<FarAwayHomeScanner>();
        if (scanner == null) scanner = Undo.AddComponent<FarAwayHomeScanner>(player);
        scanner.ViewCamera = player.GetComponentInChildren<Camera>(true);
        EditorUtility.SetDirty(scanner);

        // Scan targets on existing alien vegetation and wildlife, without colliders blocking movement.
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!t.gameObject.scene.IsValid()) continue;
            bool flower = t.name == "Luminous Flower" || t.name == "Crystal Frond";
            bool wildlife = t.name == "Hovering Alien Pollinator" || t.name == "Gliding Dino Bird";
            if (!flower && !wildlife) continue;
            FarAwayHomeScanTarget target = t.GetComponent<FarAwayHomeScanTarget>();
            if (target == null) target = Undo.AddComponent<FarAwayHomeScanTarget>(t.gameObject);
            target.Subject = t.name;
            target.Classification = wildlife ? "Xenofauna" : "Xenobotany";
            target.Description = wildlife
                ? "A mobile alien organism adapted to this planet's exposed terrain. Observe its movement and habitat."
                : "A resilient extraterrestrial plant. Its luminous structures may aid pollination or communication.";
            if (t.GetComponent<Collider>() == null)
            {
                SphereCollider collider = Undo.AddComponent<SphereCollider>(t.gameObject);
                collider.isTrigger = true;
                collider.radius = wildlife ? 1.1f : 1.6f;
                collider.center = wildlife ? Vector3.zero : Vector3.up * 1f;
            }
        }

        GameObject existing = GameObject.Find(MechName);
        if (existing == null)
        {
            GameObject mech = new GameObject(MechName);
            Undo.RegisterCreatedObjectUndo(mech, "Create Assault Mech");
            mech.transform.position = player.transform.position + player.transform.forward * 12f;
            mech.transform.rotation = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
            FarAwayHomeAssaultMech controller = mech.AddComponent<FarAwayHomeAssaultMech>();
            GameObject cockpit = new GameObject("Pilot Seat");
            cockpit.transform.SetParent(mech.transform, false);
            cockpit.transform.localPosition = new Vector3(0f, 2.4f, .2f);
            controller.Cockpit = cockpit.transform;
            if (assaultMechModel != null)
            {
                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(assaultMechModel);
                model.name = "Assault Mech - Imported Visual";
                model.transform.SetParent(mech.transform, false);
                model.transform.localPosition = Vector3.zero;
                foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
                    c.enabled = false;
            }
            else
            {
                AddPart(mech.transform, PrimitiveType.Cube, "Armored Torso",
                    new Vector3(0f,2.1f,0f),new Vector3(2.1f,1.6f,1.7f));
                AddPart(mech.transform, PrimitiveType.Cube, "Left Leg",
                    new Vector3(-.75f,.85f,0f),new Vector3(.55f,1.7f,.65f));
                AddPart(mech.transform, PrimitiveType.Cube, "Right Leg",
                    new Vector3(.75f,.85f,0f),new Vector3(.55f,1.7f,.65f));
                AddPart(mech.transform, PrimitiveType.Cylinder, "Left Cannon",
                    new Vector3(-1.3f,2.3f,.8f),new Vector3(.35f,1.1f,.35f));
                AddPart(mech.transform, PrimitiveType.Cylinder, "Right Cannon",
                    new Vector3(1.3f,2.3f,.8f),new Vector3(.35f,1.1f,.35f));
            }
        }
        EditorSceneManager.MarkSceneDirty(player.scene);
        Selection.activeGameObject = player;
        EditorUtility.DisplayDialog("Scanner and mech installed",
            "Scanner: hold Q while aiming at alien flora/fauna. Mech: approach and press E, WASD to move, left-click to fire, E to exit. Save Main_Scene. These are first-pass prototypes; test before relying on them for combat.", "OK");
    }

    static void AddPart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = pos;
        part.transform.localScale = scale;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
    }
}
#endif
