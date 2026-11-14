#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Builds an original, collider-free Arquivo robot dog from Unity primitives.</summary>
public static class FAHArquivoOriginalModelBuilder
{
    const string ModelName = "Arquivo ORIGINAL Robot Dog";
    const string MaterialFolder = "Assets/FPS/ArquivoOriginal";

    [MenuItem("Tools/Far Away Home/Test Lab/Replace Arquivo With Original Robot Dog")]
    public static void ReplaceInScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before replacing Arquivo.", "OK");
            return;
        }
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
            return;
        if (!scene.name.Contains("TestLab"))
        {
            EditorUtility.DisplayDialog("Test scene only",
                "Open Gameplay_TestLab first. This command deliberately does not modify other levels.", "OK");
            return;
        }
        FAHArquivoCompanion companion = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var candidate in root.GetComponentsInChildren<FAHArquivoCompanion>(true))
            {
                companion = candidate;
                break;
            }
            if (companion) break;
        }
        if (!companion)
        {
            EditorUtility.DisplayDialog("Arquivo not found",
                "Open Gameplay_TestLab containing Arquivo Companion.", "OK");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(companion.gameObject, "Replace Arquivo with original model");
        var oldVisual = companion.Visual;
        if (oldVisual && oldVisual.name != ModelName)
            oldVisual.gameObject.SetActive(false); // Preserve imported FBX for rollback.
        var existing = companion.transform.Find(ModelName);
        if (existing) Undo.DestroyObjectImmediate(existing.gameObject);

        EnsureFolder();
        var dark = GetMaterial("Arquivo_Gunmetal", new Color(.11f, .15f, .19f), 0f);
        var armor = GetMaterial("Arquivo_Armor", new Color(.23f, .28f, .33f), 0f);
        var rubber = GetMaterial("Arquivo_Rubber", new Color(.045f, .055f, .065f), 0f);
        var cyan = GetMaterial("Arquivo_Sensors", new Color(.02f, .75f, .95f), 1.6f);
        var orange = GetMaterial("Arquivo_Warning", new Color(1f, .38f, .05f), 1.3f);

        var rootModel = new GameObject(ModelName);
        Undo.RegisterCreatedObjectUndo(rootModel, "Create original Arquivo");
        rootModel.transform.SetParent(companion.transform, false);
        rootModel.transform.localPosition = Vector3.zero;
        rootModel.transform.localRotation = Quaternion.identity;
        rootModel.transform.localScale = Vector3.one;

        // Local coordinates: standing height about 0.72 m, forward = +Z.
        Part(rootModel.transform, "Main armored torso", PrimitiveType.Cube, new Vector3(0,.49f,0),
            new Vector3(.34f,.25f,.57f), dark);
        Part(rootModel.transform, "Top armor shell", PrimitiveType.Cube, new Vector3(0,.64f,-.02f),
            new Vector3(.30f,.085f,.43f), armor);
        Part(rootModel.transform, "Underside battery", PrimitiveType.Cube, new Vector3(0,.33f,-.06f),
            new Vector3(.23f,.12f,.33f), rubber);
        Part(rootModel.transform, "Rear equipment pack", PrimitiveType.Cube, new Vector3(0,.57f,-.29f),
            new Vector3(.27f,.20f,.18f), armor);

        // Head is intentionally a sensor block, not a weapon.
        Part(rootModel.transform, "Sensor head", PrimitiveType.Cube, new Vector3(0,.55f,.39f),
            new Vector3(.26f,.20f,.21f), armor);
        Part(rootModel.transform, "Front optical visor", PrimitiveType.Cube, new Vector3(0,.56f,.506f),
            new Vector3(.21f,.065f,.022f), cyan);
        Part(rootModel.transform, "Head lower jaw", PrimitiveType.Cube, new Vector3(0,.45f,.43f),
            new Vector3(.19f,.045f,.13f), rubber);
        Part(rootModel.transform, "Top status light", PrimitiveType.Cube, new Vector3(0,.71f,.22f),
            new Vector3(.075f,.018f,.12f), orange);

        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * .19f;
            string label = side < 0 ? "L" : "R";
            Part(rootModel.transform, label+" flank plate", PrimitiveType.Cube,
                new Vector3(side*.183f,.52f,0), new Vector3(.035f,.15f,.38f), armor);
            Part(rootModel.transform, label+" side glow", PrimitiveType.Cube,
                new Vector3(side*.206f,.57f,.01f), new Vector3(.008f,.016f,.21f), cyan);
            for (int front = -1; front <= 1; front += 2)
            {
                float z = front * .21f;
                string limb = label + (front > 0 ? " front" : " rear");
                Part(rootModel.transform, limb+" hip", PrimitiveType.Sphere,
                    new Vector3(x,.43f,z), new Vector3(.13f,.13f,.13f), rubber);
                Part(rootModel.transform, limb+" upper leg", PrimitiveType.Cube,
                    new Vector3(side*.255f,.32f,z), new Vector3(.085f,.22f,.085f), armor);
                Part(rootModel.transform, limb+" knee", PrimitiveType.Sphere,
                    new Vector3(side*.26f,.23f,z), new Vector3(.105f,.10f,.10f), dark);
                Part(rootModel.transform, limb+" shin", PrimitiveType.Cube,
                    new Vector3(side*.27f,.13f,z+.025f), new Vector3(.065f,.20f,.075f), dark);
                Part(rootModel.transform, limb+" foot", PrimitiveType.Cube,
                    new Vector3(side*.27f,.045f,z+.065f), new Vector3(.13f,.09f,.18f), rubber);
                Part(rootModel.transform, limb+" joint indicator", PrimitiveType.Sphere,
                    new Vector3(side*.31f,.23f,z), new Vector3(.025f,.025f,.025f), cyan);
            }
        }
        // No colliders or rigidbodies are retained. All geometry ignores raycasts.
        companion.Visual = rootModel.transform;
        companion.Follow = false;
        companion.FollowDistance = 4f;
        companion.MinimumCameraDistance = 3f;
        companion.MaximumVisualHeight = .85f;
        companion.transform.position = companion.Player
            ? companion.Player.position - companion.Player.forward * 5f + companion.Player.right * 3f
            : companion.transform.position;
        companion.gameObject.SetActive(false); // Explicit opt-in for first test.
        EditorUtility.SetDirty(companion);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = rootModel;
        EditorUtility.DisplayDialog("Original Arquivo created",
            "A new 0.72m robot dog is now assigned as Arquivo's visual. The old FBX is disabled, not deleted. " +
            "Arquivo remains disabled for safety. Save the scene, then test your FPS controls first.", "OK");
    }

    static GameObject Part(Transform parent, string name, PrimitiveType primitive,
        Vector3 localPosition, Vector3 localScale, Material material)
    {
        var obj = GameObject.CreatePrimitive(primitive);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPosition;
        obj.transform.localScale = localScale;
        obj.layer = 2; // Ignore Raycast
        var collider = obj.GetComponent<Collider>();
        if (collider) Object.DestroyImmediate(collider);
        obj.GetComponent<Renderer>().sharedMaterial = material;
        return obj;
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/FPS", "ArquivoOriginal");
    }

    static Material GetMaterial(string name, Color color, float emission)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        if (!shader) shader = Shader.Find("Sprites/Default");
        var material = new Material(shader) { name = name, color = color };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (emission > 0f)
        {
            material.EnableKeyword("_EMISSION");
            if (material.HasProperty("_EmissionColor"))
                material.SetColor("_EmissionColor", color * emission);
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
#endif
