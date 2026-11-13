using System;
using UnityEditor;
using UnityEngine;

// Optional editor-only nightclub prototype. No automatic scene modification.
public class FAHNeonDiscoBuilder : EditorWindow
{
    const string RootName = "FAH_NeonDisco_Preview";
    Transform location;
    GameObject maleUmaPrefab, femaleUmaPrefab;
    RuntimeAnimatorController danceController;
    int dancers = 10;
    int seed = 113;
    float spacing = 2f;

    [MenuItem("Tools/Far Away Home/Disco/Build Preview")]
    static void Open() { GetWindow<FAHNeonDiscoBuilder>("Neon Disco"); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Manual, removable preview. Assign UMA male and female prefabs already configured in your project. For actual dancing, assign a compatible dance Animator Controller. Build in Edit Mode only; scene is not auto-saved.", MessageType.Info);
        location = (Transform)EditorGUILayout.ObjectField("Club Location", location, typeof(Transform), true);
        maleUmaPrefab = (GameObject)EditorGUILayout.ObjectField("Male UMA Prefab", maleUmaPrefab, typeof(GameObject), false);
        femaleUmaPrefab = (GameObject)EditorGUILayout.ObjectField("Female UMA Prefab", femaleUmaPrefab, typeof(GameObject), false);
        danceController = (RuntimeAnimatorController)EditorGUILayout.ObjectField("Dance Controller", danceController, typeof(RuntimeAnimatorController), false);
        dancers = EditorGUILayout.IntSlider("Dancers", dancers, 2, 12);
        spacing = EditorGUILayout.Slider("Crowd Spacing", spacing, 1.5f, 3.5f);
        seed = EditorGUILayout.IntField("Seed", seed);
        if (GUILayout.Button("Build Disco Preview")) Build();
        if (GUILayout.Button("Remove Disco Preview")) Remove();
    }

    GameObject Existing()
    {
        if (!location || !location.gameObject.scene.IsValid()) return null;
        foreach (var root in location.gameObject.scene.GetRootGameObjects())
            if (root.name == RootName) return root;
        return null;
    }

    void Remove()
    {
        var root = Existing();
        if (root) Undo.DestroyObjectImmediate(root);
    }

    static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(obj, "Disco preview");
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;
        obj.transform.localScale = scale;
        if (mat) obj.GetComponent<Renderer>().sharedMaterial = mat;
        return obj;
    }

    static Material MaterialFor(Color color)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        if (!shader) return null;
        var mat = new Material(shader) { color = color, hideFlags = HideFlags.DontSaveInEditor };
        return mat;
    }

    void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Edit Mode only", "Exit Play Mode before building.", "OK");
            return;
        }
        if (!location || !maleUmaPrefab || !femaleUmaPrefab)
        {
            EditorUtility.DisplayDialog("Missing references", "Assign a location and both UMA prefabs.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Build removable disco?", "Replaces only the existing disco preview. Does not save the scene or change existing gameplay.", "Build", "Cancel")) return;
        Remove();
        var root = new GameObject(RootName);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, location.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(root, "Create disco preview");
        root.transform.position = location.position;
        root.transform.rotation = location.rotation;

        var floorMat = MaterialFor(new Color(.07f, .08f, .15f));
        var wallMat = MaterialFor(new Color(.12f, .08f, .22f));
        var cyan = MaterialFor(new Color(.02f, .75f, .95f));
        var magenta = MaterialFor(new Color(.9f, .08f, .65f));
        Cube("Dance Floor", root.transform, new Vector3(0, -.2f, 0), new Vector3(19, .4f, 17), floorMat);
        Cube("Rear Wall", root.transform, new Vector3(0, 3.5f, 8.5f), new Vector3(19, 7, .4f), wallMat);
        Cube("Left Wall", root.transform, new Vector3(-9.5f, 3.5f, 0), new Vector3(.4f, 7, 17), wallMat);
        Cube("Right Wall", root.transform, new Vector3(9.5f, 3.5f, 0), new Vector3(.4f, 7, 17), wallMat);
        Cube("Roof", root.transform, new Vector3(0, 7f, 0), new Vector3(19, .4f, 17), wallMat);
        Cube("DJ Stage", root.transform, new Vector3(0, .5f, 6.2f), new Vector3(6, 1, 3), wallMat);
        Cube("DJ Console", root.transform, new Vector3(0, 1.4f, 6.4f), new Vector3(3.5f, .8f, 1), cyan);
        for (int i = 0; i < 8; i++)
        {
            float x = -7f + i * 2f;
            Cube("Floor Light " + i, root.transform, new Vector3(x, .02f, -4f), new Vector3(1.4f, .04f, 1.4f), i % 2 == 0 ? cyan : magenta);
        }
        for (int i = 0; i < 4; i++)
        {
            var lamp = new GameObject("Neon Light " + i);
            Undo.RegisterCreatedObjectUndo(lamp, "Disco light");
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.localPosition = new Vector3(i % 2 == 0 ? -6f : 6f, 5.8f, i < 2 ? -4f : 4f);
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 9f;
            light.intensity = 2.2f;
            light.color = i % 2 == 0 ? Color.cyan : Color.magenta;
        }
        var random = new System.Random(seed);
        for (int i = 0; i < dancers; i++)
        {
            var prefab = i % 2 == 0 ? maleUmaPrefab : femaleUmaPrefab;
            var actor = PrefabUtility.InstantiatePrefab(prefab, location.gameObject.scene) as GameObject;
            if (!actor) continue;
            Undo.RegisterCreatedObjectUndo(actor, "Add UMA dancer");
            actor.name = "UMA_Dancer_" + (i + 1);
            actor.transform.SetParent(root.transform, false);
            int column = i % 4;
            int row = i / 4;
            actor.transform.localPosition = new Vector3((column - 1.5f) * spacing + ((float)random.NextDouble() - .5f) * .4f, 0f, -2f + row * spacing);
            actor.transform.localRotation = Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0);
            if (danceController)
            {
                var animator = actor.GetComponentInChildren<Animator>();
                if (animator) animator.runtimeAnimatorController = danceController;
            }
        }
        Selection.activeGameObject = root;
        Debug.Log("[FAH Disco] Created removable nightclub preview. Assign a compatible dance controller for actual dancing. Scene not saved.", root);
    }
}
