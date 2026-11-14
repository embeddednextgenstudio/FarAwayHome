#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Builds an optional removable laser show into the existing nightclub.</summary>
public sealed class FAHDiscoLaserShowInstaller : EditorWindow
{
    const string ClubName = "FAH_NeonDisco_Building";
    const string GroupName = "FAH_Disco_LaserShow";
    const string MaterialFolder = "Assets/FAHDiscoLaserMaterials";
    int raysPerProjector = 7;
    float brightness = 1.35f;
    float speed = .75f;
    float spread = 1f;
    float width = .038f;
    bool showEnabled = true;

    [MenuItem("Tools/Far Away Home/Disco/Install DJ Laser Show")]
    static void Open() => GetWindow<FAHDiscoLaserShowInstaller>("DJ Laser Show");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Two DJ-side green/cyan laser fans plus crossing red/violet rays. " +
            "Animated visible LineRenderers, independent of existing light cones and dancers. " +
            "No strobe or gameplay damage. Rebuild replaces ONLY the generated laser group.", MessageType.Info);
        raysPerProjector = EditorGUILayout.IntSlider("Rays per DJ projector", raysPerProjector, 3, 12);
        brightness = EditorGUILayout.Slider("Laser brightness", brightness, .2f, 3f);
        speed = EditorGUILayout.Slider("Sweep speed", speed, .1f, 2.5f);
        spread = EditorGUILayout.Slider("Fan spread", spread, .2f, 2f);
        width = EditorGUILayout.Slider("Laser thickness", width, .015f, .09f);
        showEnabled = EditorGUILayout.Toggle("Laser show enabled", showEnabled);
        if (GUILayout.Button("Install / Replace DJ Lasers")) Build();
        if (GUILayout.Button("Remove DJ Lasers")) Remove();
    }

    static Transform FindClub()
    {
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            if (root.name == ClubName) return root.transform;
        return null;
    }

    static void Clear(Transform club)
    {
        if (!club) return;
        var old = club.Find(GroupName);
        if (old) Undo.DestroyObjectImmediate(old.gameObject);
    }

    void Remove()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var club = FindClub();
        if (!club) return;
        Clear(club);
        EditorSceneManager.MarkSceneDirty(club.gameObject.scene);
    }

    static Material LaserMaterial()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets", "FAHDiscoLaserMaterials");
        string path = MaterialFolder + "/DJ_Laser_Additive.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (!shader) shader = Shader.Find("Sprites/Default");
        if (!shader)
        {
            Debug.LogError("[FAH Disco Lasers] No suitable unlit shader found.");
            return null;
        }
        var mat = new Material(shader) { name = "DJ Laser Additive" };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static void AddRay(Transform group, Material material, int bank, int index, int count, Color color)
    {
        var ray = new GameObject("Laser " + bank + "-" + (index + 1));
        Undo.RegisterCreatedObjectUndo(ray, "Add DJ laser");
        ray.transform.SetParent(group, false);
        var line = Undo.AddComponent<LineRenderer>(ray);
        line.useWorldSpace = false;
        line.positionCount = 2;
        line.sharedMaterial = material;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.numCapVertices = 0;
        line.numCornerVertices = 0;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.startWidth = .04f;
        line.endWidth = .025f;
        line.startColor = color;
        line.endColor = color;
        line.SetPosition(0, new Vector3(bank == 0 || bank == 2 ? -5f : 5f, 4.6f, 6.4f));
        line.SetPosition(1, new Vector3((index - count / 2f) * 1.2f, 2.5f, 0f));
        var data = Undo.AddComponent<FAHDiscoLaserBeam>(ray);
        data.Bank = bank;
        data.Index = index;
        data.Count = count;
        data.BeamColor = color;
    }

    static void Projector(Transform group, string name, Vector3 pos, Color color)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Undo.RegisterCreatedObjectUndo(obj, "Add DJ laser projector");
        obj.name = name;
        obj.transform.SetParent(group, false);
        obj.transform.localPosition = pos;
        obj.transform.localScale = Vector3.one * .24f;
        var collider = obj.GetComponent<Collider>();
        if (collider) Undo.DestroyObjectImmediate(collider);
        var renderer = obj.GetComponent<Renderer>();
        if (renderer)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader)
            {
                var mat = new Material(shader);
                mat.SetColor("_BaseColor", color * .55f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 2f);
                renderer.sharedMaterial = mat;
                // Projector materials are only temporary scene decorations; persist if scene is saved.
                mat.hideFlags = HideFlags.DontSaveInEditor;
            }
        }
    }

    void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Edit Mode", "Stop Play Mode before installing lasers.", "OK"); return; }
        var club = FindClub();
        if (!club)
        { EditorUtility.DisplayDialog("Club missing", "Open the scene containing FAH_NeonDisco_Building.", "OK"); return; }
        var floor = club.Find("Solid Walkable Floor");
        var stage = club.Find("DJ Stage");
        if (!floor || !stage)
        { EditorUtility.DisplayDialog("Club geometry missing", "Expected Solid Walkable Floor and DJ Stage under the nightclub.", "OK"); return; }
        var material = LaserMaterial();
        if (!material)
        { EditorUtility.DisplayDialog("Shader missing", "Could not create a transparent laser material.", "OK"); return; }
        if (!EditorUtility.DisplayDialog("Install DJ laser show?",
            "Adds two synchronized laser fans and crossing accent lasers. " +
            "Only the previous FAH_Disco_LaserShow group is replaced. Existing dancers and lights stay intact.",
            "Install", "Cancel")) return;
        Clear(club);
        var group = new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(group, "Install DJ lasers");
        group.transform.SetParent(club, false);
        var controller = Undo.AddComponent<FAHDiscoLaserShow>(group);
        controller.ShowEnabled = showEnabled;
        controller.Speed = speed;
        controller.Spread = spread;
        controller.Brightness = brightness;
        controller.BeamWidth = width;
        controller.FloorHalfWidth = floor.localScale.x * .5f;
        controller.FloorHalfDepth = floor.localScale.z * .5f;
        controller.StageDepth = stage.localPosition.z;
        controller.ProjectorHeight = 4.6f;
        Color green = new Color(.1f, 1f, .25f, .9f);
        Color cyan = new Color(.05f, .95f, 1f, .9f);
        Color red = new Color(1f, .08f, .2f, .8f);
        Color violet = new Color(.72f, .15f, 1f, .8f);
        Projector(group.transform, "DJ Left Laser Projector", new Vector3(-5f, 4.6f, stage.localPosition.z), green);
        Projector(group.transform, "DJ Right Laser Projector", new Vector3(5f, 4.6f, stage.localPosition.z), cyan);
        for (int i = 0; i < raysPerProjector; i++)
        {
            AddRay(group.transform, material, 0, i, raysPerProjector, green);
            AddRay(group.transform, material, 1, i, raysPerProjector, cyan);
        }
        for (int i = 0; i < 3; i++)
        {
            AddRay(group.transform, material, 2, i, 3, red);
            AddRay(group.transform, material, 3, i, 3, violet);
        }
        Selection.activeGameObject = group;
        EditorSceneManager.MarkSceneDirty(club.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[FAH Disco] DJ lasers installed. Press Play to preview. Select FAH_Disco_LaserShow to adjust controls in Inspector. Save scene after review.", group);
    }
}
#endif
