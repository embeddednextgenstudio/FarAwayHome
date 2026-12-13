using System;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class OrbitalPrisonBlockoutBuilder
{
    const string Folder = "Assets/OrbitalPrison";
    const string ScenePath = Folder + "/OrbitalPrison.unity";
    Material deck, hull, frame, trim, amber, red, blue;
    Transform mains, emergency;

    [MenuItem("Far Away Home/Create Orbital Prison Blockout")]
    public static void Build()
    {
        var existing = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        if (existing)
        {
            EditorGUIUtility.PingObject(existing);
            Selection.activeObject = existing;
            return;
        }
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "OrbitalPrison");

        var previous = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            new OrbitalPrisonBlockoutBuilder().Populate();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save " + ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("Created " + ScenePath);
        }
        finally
        {
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            if (Application.isBatchMode) EditorSceneManager.CloseScene(scene, true);
        }
    }

    [MenuItem("Assets/Create Orbital Prison Blockout", false, 2050)]
    static void BuildFromAssetsMenu() => Build();

    void Populate()
    {
        deck = Surface("Deck plates", new Color(.21f, .24f, .29f));
        hull = Surface("Hull panels", new Color(.14f, .17f, .22f));
        frame = Surface("Steel frames", new Color(.31f, .35f, .40f));
        trim = Surface("Isolation doors and rails", new Color(.25f, .14f, .10f));
        amber = Surface("Amber fixture", new Color(1f, .49f, .12f), true);
        red = Surface("Emergency fixture", new Color(1f, .10f, .065f), true);
        blue = Surface("Blue fixture", new Color(.20f, .55f, 1f), true);

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.044f, .038f, .031f);
        var prison = Group("Orbital Prison | Mission 2");
        mains = Group("Main power lights", prison);
        emergency = Group("Emergency lights", prison);

        var dock = Group("01 Docking bay", prison);
        Room(dock, 0, 0, -18, 24, 28, 10);
        Bulkhead(dock, -32, 24, 0, 10, 0, 14, 8);
        var baySeal = Box(dock, "Docking aperture safety plane", 0, 4, -32, 14, 8, .26f, frame);
        baySeal.GetComponent<MeshRenderer>().enabled = false;
        var earth = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        earth.name = "Earth beyond the docking aperture";
        earth.transform.SetParent(dock, false);
        earth.transform.localPosition = new Vector3(11, -25, -160);
        earth.transform.localScale = Vector3.one * 115;
        UnityEngine.Object.DestroyImmediate(earth.GetComponent<Collider>());
        var earthMaterial = Surface("Earth orbital view", Color.white, true);
        earthMaterial.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Assets/Planet Earth Free/Materials/Earth4kTexture.png"));
        earthMaterial.SetColor("_EmissionColor", new Color(.56f, .68f, .88f));
        earth.GetComponent<MeshRenderer>().sharedMaterial = earthMaterial;
        EditorUtility.SetDirty(earthMaterial);
        Bulkhead(dock, -4, 24, 0, 10, 0, 4, 3.1f);
        Label(dock, "INTAKE / 01", new Vector3(0, 3.75f, -4.35f), 0);
        for (int i = 0; i < 4; i++)
        {
            float z = -29 + i * 7;
            Box(dock, "Bay overhead rib", 0, 9.35f, z, 23.6f, .45f, .55f, frame);
            LightAt("Bay overhead", new Vector3(0, 8.8f, z), new Color(.38f, .64f, 1f), 21, 17);
            foreach (int side in new[] { -1, 1 })
                Box(dock, "Landing guide", 4.7f * side, .013f, z, .13f, .026f, 4.3f, amber, false);
        }
        Box(dock, "Raised loading platform", -8.8f, .38f, -18, 4.2f, .76f, 12, frame);
        Box(dock, "Cargo cover", -8.8f, 1.4f, -20.6f, 2.8f, 1.3f, 3, hull);
        Box(dock, "Cargo cover", 9.5f, .8f, -12, 3.2f, 1.6f, 4, hull);

        var shuttle = Group("Boarding shuttle | size and camera staging", dock);
        shuttle.localPosition = new Vector3(0, 0, -16);
        Box(shuttle, "Hull", 0, 1.12f, 0, 6.1f, 1.65f, 9.5f, hull);
        Box(shuttle, "Bridge block", 0, 2.26f, 2.4f, 3.8f, .78f, 2.9f, frame);
        Box(shuttle, "Forward canopy", 0, 2.24f, 3.88f, 3.45f, .36f, .18f, blue, false);
        foreach (int side in new[] { -1, 1 })
        {
            Box(shuttle, "Engine nacelle", 3.6f * side, 1.16f, -1.4f, 1.15f, 1.04f, 5.3f, frame);
            Box(shuttle, "Engine light", 3.6f * side, 1.16f, -4.1f, .79f, .73f, .14f, blue, false);
        }

        var intake = Group("02 Intake and power control", prison);
        Room(intake, 0, 0, 2, 10, 12, 4);
        Bulkhead(intake, 8, 24, 0, 11, 0, 4, 3.1f);
        Box(intake, "Blackout console placeholder", -3.4f, .58f, 3, 1.2f, 1.16f, 2.7f, frame);
        Box(intake, "Console indicator", -3.4f, 1.18f, 3, .92f, .05f, 1.25f, amber, false);
        Label(intake, "POWER CONTROL", new Vector3(-3.3f, 2.15f, 5), 0);
        Label(intake, "DETENTION", new Vector3(0, 3.55f, 7.65f), 0);
        LightAt("Intake amber", new Vector3(0, 3.5f, 1.5f), new Color(1f, 0.69f, 0.36f), 20, 7, shadowed: true);
        LightAt("Power console standby", new Vector3(-3, 2.3f, 3), new Color(1f, .31f, .12f), 2, 5, true);

        var block = Group("03 Detention atrium | three levels", prison);
        Box(block, "Atrium roof", 0, 11.15f, 22, 24, .3f, 28, hull);
        foreach (int side in new[] { -1, 1 })
        {
            Box(block, "Atrium hull", 12 * side, 3.5f, 22, .45f, 15, 28, hull);
            Box(block, "Main level gallery", 7.8f * side, -.18f, 24.5f, 8.4f, .36f, 23, deck);
            Box(block, "Upper gallery", 8.5f * side, 3.82f, 25.5f, 7, .36f, 21, deck);
            Rail(block, 3.65f * side, 0, 27, 16);
            if (side < 0) Rail(block, -5.05f, 4, 23.825f, 17.65f);
            else
            {
                Rail(block, 5.05f, 4, 17.65f, 5.3f);
                Rail(block, 5.05f, 4, 28.025f, 9.25f);
            }

            for (int i = 0; i < 4; i++)
            {
                Cell(block, side, 0, 16.8f + i * 4.25f, "General population");
                Cell(block, side, 4, 16.8f + i * 4.25f, "Observation cell");
            }

            LightAt("Cell gallery amber", new Vector3(7.5f * side, 2.85f, 21), new Color(1f, 0.66f, 0.31f), 23, 8, shadowed: true);
            LightAt("Upper gallery cool", new Vector3(7.5f * side, 7.1f, 26), new Color(0.57f, 0.79f, 0.77f), 15, 8);
            LightAt("Gallery emergency", new Vector3(5.4f * side, 2.25f, 29), new Color(1f, 0.25f, 0.09f), 6, 6, true);
        }
        Box(block, "Entry landing", 0, -.18f, 13.5f, 24, .36f, 11, deck);
        Box(block, "Upper crossbridge", 0, 3.82f, 34.3f, 10.1f, .36f, 3.4f, frame);
        Box(block, "Crossbridge handrail", 0, 4.93f, 32.65f, 10.1f, .09f, .10f, trim);
        Box(block, "Crossbridge kick plate", 0, 4.14f, 32.65f, 10.1f, .2f, .10f, trim);

        Ramp(block, "Ramp to observation gallery", new Vector3(3.75f, 0, 10.5f),
            new Vector3(3.75f, 4, 20.5f), 2.4f);
        Box(block, "Observation ramp landing", 3.8f, 3.82f, 21.95f, 2.6f, .36f, 3.1f, deck);
        Rail(block, 2.55f, 4, 21.95f, 3.1f);
        Box(block, "Landing end guard", 3.8f, 4.5f, 23.48f, 2.6f, 1, .10f, trim);
        Ramp(block, "Ramp to lower detention", new Vector3(0, 0, 19), new Vector3(0, -4, 32.2f), 7.2f);
        Box(block, "Lower detention deck", 0, -4.18f, 29, 24, .36f, 14, deck);
        Box(block, "Lower bulkhead west", -7.35f, -2.05f, 36, 9.3f, 3.9f, .36f, hull);
        Box(block, "Lower bulkhead east", 7.35f, -2.05f, 36, 9.3f, 3.9f, .36f, hull);
        Box(block, "Rear wall above lower access", 0, 3.7f, 36, 24, 7.8f, .35f, hull);
        Label(block, "D.B. / ISOLATION", new Vector3(0, -1.05f, 35.72f), 0);
        LightAt("Lower emergency", new Vector3(.0439453125f, -.141f, 35.74f), new Color(1f, 0.27f, 0.09f), 15, 10, true, shadowed: true);

        var isolation = Group("04 Isolation and Kai", prison);
        Room(isolation, 0, -4, 44, 13, 16, 4.2f);
        Bulkhead(isolation, 52, 13, -4, 4.2f, 0, 0, 0);
        Bulkhead(isolation, 47.8f, 13, -4, 4.2f, 0, 2.2f, 2.7f);
        DoorFrame(isolation, 0, -4, 47.65f, 2.2f, 2.7f);
        Box(isolation, "Biometric reader placeholder", 1.55f, -2.55f, 47.53f, .34f, .52f, .22f, amber, false);
        Box(isolation, "Kai bunk", -3.1f, -3.56f, 50.1f, 2.4f, .88f, .9f, frame);
        Label(isolation, "K-07 / ISOLATION", new Vector3(0, -.65f, 47.52f), 0);
        LightAt("Isolation observation", new Vector3(0, -.45f, 42), new Color(0.64f, 0.81f, 0.76f), 12, 7);
        LightAt("Kai cell practical", new Vector3(0, -.75f, 50), new Color(1f, 0.54f, 0.22f), 10, 6, true);

        var marks = Group("Cinematic and mission marks (editor only)", prison);
        Mark(marks, "Ship entry camera", new Vector3(-8, 6, -29), new Vector3(0, 2, -15));
        Mark(marks, "Ship dock final", new Vector3(0, 1, -16), new Vector3(0, 1, -4));
        Mark(marks, "Blackout cutaway", new Vector3(2.7f, 2.4f, .1f), new Vector3(-3.4f, 1.2f, 3));
        Mark(marks, "Atrium reveal", new Vector3(3.9f, 5.55f, 28), new Vector3(0, -3, 32));
        Mark(marks, "Prisoner hint 1", new Vector3(-9.2f, 0, 16.8f), new Vector3(-5, 0, 16.8f));
        Mark(marks, "Prisoner hint 2", new Vector3(9.2f, 0, 25.3f), new Vector3(5, 0, 25.3f));
        Mark(marks, "Kai release two-shot", new Vector3(2.6f, -2.35f, 48.8f), new Vector3(-1, -2.5f, 50.7f));
        Mark(marks, "Kai", new Vector3(-1, -4, 50.7f), new Vector3(0, -4, 47.8f));

        var player = Group("Layout walkthrough");
        player.position = new Vector3(0, .08f, -27);
        var controller = player.gameObject.AddComponent<CharacterController>();
        controller.center = new Vector3(0, .92f, 0);
        controller.height = 1.84f;
        controller.radius = .29f;
        controller.stepOffset = .27f;
        var view = Group("Walkthrough camera", player);
        view.localPosition = new Vector3(0, 1.64f, 0);
        view.tag = "MainCamera";
        var camera = view.gameObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.01f, .014f, .027f);
        camera.fieldOfView = 72;
        view.gameObject.AddComponent<AudioListener>();
        var review = view.gameObject.AddComponent<Light>();
        review.type = LightType.Spot;
        review.range = 16;
        review.spotAngle = 92;
        review.intensity = 4;
        review.color = new Color(.66f, .85f, 1f);
        review.enabled = false;
        var walkthrough = player.gameObject.AddComponent<OrbitalPrisonWalkthrough>();
        walkthrough.View = camera;
        walkthrough.MainPower = mains.gameObject;
        walkthrough.ReviewLight = review;
        walkthrough.PlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FPS/Prefabs/Player.prefab");
        walkthrough.GameManagerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FPS/Prefabs/GameManager.prefab");
        walkthrough.HudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FPS/Prefabs/UI/GameHUD.prefab");
        walkthrough.Carbine = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/FPS/Prefabs/Weapons/Weapon_LatticeCarbine.prefab").GetComponent<Unity.FPS.Game.WeaponController>();
        walkthrough.PrisonScore = AssetDatabase.LoadAssetAtPath<AudioClip>(
            "Assets/Far Away Home Soundtrack/Far Away Home Tension.mp3");
        walkthrough.PrisonCoverPose = System.Array.Find(
            AssetDatabase.LoadAllAssetsAtPath("Assets/Animations Database/Stand To Cover.fbx"),
            item => item is AnimationClip clip && clip.isHumanMotion) as AnimationClip;
        walkthrough.PrisonHandsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/AlexMakes3D/Characters/Futuristic girl/Prefabs/Futuristic_Girl Blue.prefab");
        walkthrough.Sidearm = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/FPS/Prefabs/Weapons/Weapon_ThreadSidearm.prefab").GetComponent<Unity.FPS.Game.WeaponController>();
    }

    void Room(Transform root, float x, float y, float z, float w, float d, float h)
    {
        Box(root, "Floor", x, y - .18f, z, w, .36f, d, deck);
        Box(root, "Ceiling", x, y + h + .15f, z, w, .3f, d, hull);
        Box(root, "Port hull", x - w / 2, y + h / 2, z, .36f, h, d, hull);
        Box(root, "Starboard hull", x + w / 2, y + h / 2, z, .36f, h, d, hull);
    }

    void Bulkhead(Transform root, float z, float width, float y, float h, float x, float gap, float head)
    {
        if (gap <= 0)
        {
            Box(root, "Solid bulkhead", x, y + h / 2, z, width, h, .36f, hull);
            return;
        }
        float wing = (width - gap) / 2;
        foreach (int side in new[] { -1, 1 })
            Box(root, "Bulkhead wing", x + (gap + wing) * .5f * side, y + h / 2, z, wing, h, .36f, hull);
        Box(root, "Bulkhead header", x, y + (h + head) / 2, z, gap, h - head, .36f, hull);
        DoorFrame(root, x, y, z - .17f, gap, head);
    }

    void DoorFrame(Transform root, float x, float y, float z, float width, float height)
    {
        foreach (int side in new[] { -1, 1 })
            Box(root, "Door jamb", x + width * .5f * side, y + height * .5f, z, .22f, height, .35f, frame);
        Box(root, "Door lintel", x, y + height, z, width + .22f, .2f, .35f, frame);
    }

    void Cell(Transform root, int side, float y, float z, string name)
    {
        var cell = Group(name + " | " + (side < 0 ? "Port" : "Starboard") + " " + z, root);
        float front = 8.8f * side;
        Box(cell, "Cell divider", 10.45f * side, y + 1.4f, z - 1.98f, 3.1f, 2.8f, .18f, hull);
        Box(cell, "Cell divider", 10.45f * side, y + 1.4f, z + 1.98f, 3.1f, 2.8f, .18f, hull);
        Box(cell, "Cell lintel", front, y + 2.74f, z, .19f, .22f, 4, frame);
        for (int i = -4; i <= 4; i++)
            if (i < -1 || i > 1)
                Box(cell, "Cell bar", front, y + 1.3f, z + i * .43f, .10f, 2.6f, .10f, frame);
        Box(cell, "Bunk", 11.15f * side, y + .44f, z, .85f, .88f, 2.25f, deck);
        Box(cell, "Cell status lamp", front - .15f * side, y + 2.67f, z, .11f, .085f, .45f, blue, false);
    }

    void Rail(Transform root, float x, float y, float z, float span)
    {
        Box(root, "Handrail", x, y + 1.03f, z, .11f, .10f, span, trim);
        Box(root, "Knee rail", x, y + .53f, z, .09f, .10f, span, trim);
        for (float offset = -span / 2 + .1f; offset < span / 2; offset += 2.4f)
            Box(root, "Rail post", x, y + .50f, z + offset, .10f, 1, .10f, frame);
    }

    void Ramp(Transform root, string title, Vector3 start, Vector3 end, float width)
    {
        var ramp = Group(title, root);
        ramp.SetPositionAndRotation((start + end) / 2, Quaternion.LookRotation(end - start));
        float length = Vector3.Distance(start, end);
        Box(ramp, "Ramp tread", 0, -.14f, 0, width, .28f, length, deck);
        foreach (int side in new[] { -1, 1 })
            Rail(ramp, (width / 2 - .06f) * side, 0, 0, length);
    }

    void LightAt(string title, Vector3 position, Color color, float intensity, float range, bool backup = false, bool shadowed = false)
    {
        var group = backup ? emergency : mains;
        var point = Group(title, group);
        point.position = position;
        var lamp = point.gameObject.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = color;
        lamp.intensity = intensity;
        lamp.range = range;
        if (shadowed) lamp.shadows = LightShadows.Soft;
        Box(point, "Practical light strip", 0, .16f, 0, .9f, .10f, .24f, backup ? red : blue, false);
    }

    static Transform Group(string name, Transform parent = null)
    {
        var result = new GameObject(name).transform;
        if (parent) result.SetParent(parent, false);
        return result;
    }

    static void Label(Transform root, string text, Vector3 position, float yaw)
    {
        var sign = Group(text, root);
        sign.localPosition = position;
        sign.localRotation = Quaternion.Euler(0, yaw, 0);
        var label = sign.gameObject.AddComponent<TextMesh>();
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.fontSize = 64;
        label.characterSize = .095f;
        label.color = new Color(.67f, .78f, .88f);
        label.text = text;
    }

    static void Mark(Transform root, string title, Vector3 position, Vector3 target)
    {
        var mark = Group(title, root);
        mark.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
    }

    static ProBuilderMesh Box(Transform root, string name, float x, float y, float z, float w, float h, float d,
        Material material, bool collision = true)
    {
        var size = new Vector3(w, h, d);
        var brush = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
        brush.name = name;
        brush.transform.SetParent(root, false);
        brush.transform.localPosition = new Vector3(x, y, z);
        brush.ToMesh();
        brush.Refresh();
        brush.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (collision) brush.gameObject.AddComponent<BoxCollider>().size = size;
        return brush;
    }

    static Material Surface(string name, Color color, bool emissive = false)
    {
        string path = Folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) throw new InvalidOperationException("The orbital prison requires the project's URP Lit shader.");
        material = new Material(shader) { name = name, color = color };
        material.SetFloat("_Metallic", emissive ? 0f : .45f);
        material.SetFloat("_Smoothness", emissive ? .2f : .36f);
        if (emissive)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.65f);
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
