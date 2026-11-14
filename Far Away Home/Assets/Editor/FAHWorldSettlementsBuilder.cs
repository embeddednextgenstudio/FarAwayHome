#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Non-destructive, editable prototype districts for Main_Scene.</summary>
public static class FAHWorldSettlementsBuilder
{
    const string RootName = "FAH WORLD EXPANSION - Prototype Settlements";
    static Material wall, dark, window, beacon, sand;

    [MenuItem("Tools/Far Away Home/World/Create Cities and Settlements (Prototype)")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before creating world locations.", "OK");
            return;
        }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "Main_Scene")
        {
            EditorUtility.DisplayDialog("Main_Scene required", "Open Main_Scene and make it active first.", "OK");
            return;
        }
        foreach (var existing in scene.GetRootGameObjects())
        {
            if (existing.name == RootName)
            {
                Selection.activeGameObject = existing;
                EditorUtility.DisplayDialog("Already created",
                    "World expansion already exists. Move or edit its child locations in the Hierarchy; this command won't duplicate them.", "OK");
                return;
            }
        }
        if (!EditorUtility.DisplayDialog("Create prototype settlements?",
            "Creates two small cities, three settlements and a research outpost using editable Unity geometry. " +
            "They are NOT final art. All objects will be grouped under one removable root. " +
            "Place the group on suitable terrain before Play Mode.", "Create", "Cancel")) return;

        // Build near Scene view focus rather than the FPS player.
        Vector3 anchor = SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create world settlements");
        root.transform.position = anchor;
        SetupMaterials();
        MakeDistrict(root.transform, "AURORA CITY - Trade and Transit", new Vector3(-260,0,180), 5, 4, 22, 14, 1);
        MakeDistrict(root.transform, "HELIX CITY - Industrial Quarter", new Vector3(260,0,180), 4, 4, 26, 17, 2);
        MakeDistrict(root.transform, "DUSTHAVEN - Frontier Settlement", new Vector3(-180,0,-160), 3, 2, 18, 8, 3);
        MakeDistrict(root.transform, "REDSTONE - Mining Settlement", new Vector3(160,0,-180), 3, 2, 18, 8, 4);
        MakeDistrict(root.transform, "OASIS - Greenhouse Settlement", new Vector3(0,0,280), 2, 3, 18, 9, 5);
        MakeDistrict(root.transform, "ECHO STATION - Remote Research", new Vector3(0,0,-320), 2, 2, 17, 11, 6);
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorUtility.DisplayDialog("Prototype locations created",
            "Created 6 editable locations near the Scene view focus, spaced apart. " +
            "Their heights are approximate. Inspect terrain intersections, adjust each district's Transform, " +
            "and save Main_Scene before testing. Nothing was added to the player or existing NPCs.", "OK");
    }

    static void MakeDistrict(Transform parent, string name, Vector3 offset,
        int cols, int rows, float spacing, float baseHeight, int seed)
    {
        var district = new GameObject(name);
        district.transform.SetParent(parent, false);
        district.transform.localPosition = offset;
        // Find the terrain/floor at each district center; editable after generation.
        RaycastHit ground;
        Vector3 probe = district.transform.position + Vector3.up * 500f;
        if (Physics.Raycast(probe, Vector3.down, out ground, 1000f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            district.transform.position = ground.point;
        var rng = new System.Random(seed * 997);
        float width = cols * spacing + 16f;
        float depth = rows * spacing + 16f;
        Part(district.transform, "Central plaza - foundation", PrimitiveType.Cube,
            new Vector3(0,-.24f,0), new Vector3(width,.45f,depth), sand, false);
        Part(district.transform, "North-south street", PrimitiveType.Cube,
            new Vector3(0,.005f,0), new Vector3(6,.06f,depth), dark, false);
        Part(district.transform, "East-west street", PrimitiveType.Cube,
            new Vector3(0,.01f,0), new Vector3(width,.07f,6), dark, false);
        for (int x=0; x<cols; x++)
        for (int z=0; z<rows; z++)
        {
            float px = (x-(cols-1)*.5f)*spacing;
            float pz = (z-(rows-1)*.5f)*spacing;
            if (Mathf.Abs(px)<5f || Mathf.Abs(pz)<5f) continue;
            float h = baseHeight * (.7f + (float)rng.NextDouble()*.85f);
            if (name.Contains("CITY")) h *= 1.4f;
            var building = new GameObject("Modular habitat " + x + "-" + z);
            building.transform.SetParent(district.transform, false);
            building.transform.localPosition = new Vector3(px,0,pz);
            Part(building.transform, "Structure", PrimitiveType.Cube,
                new Vector3(0,h*.5f,0), new Vector3(spacing*.55f,h,spacing*.55f), wall, true);
            Part(building.transform, "Roof cap", PrimitiveType.Cube,
                new Vector3(0,h+.3f,0), new Vector3(spacing*.6f,.6f,spacing*.6f), dark, false);
            Part(building.transform, "Entrance", PrimitiveType.Cube,
                new Vector3(0,1.6f,spacing*.275f+.03f), new Vector3(2.1f,3.2f,.12f), dark, false);
            for (int level=0; level<Mathf.Min(5,(int)(h/3f)); level++)
            {
                Part(building.transform, "Illuminated window "+level, PrimitiveType.Cube,
                    new Vector3(0,2.4f+level*3f,spacing*.275f+.08f),
                    new Vector3(spacing*.30f,.55f,.12f), window, false);
            }
        }
        Part(district.transform, "Landmark tower", PrimitiveType.Cylinder,
            new Vector3(0,baseHeight*.6f,0), new Vector3(2.5f,baseHeight*.6f,2.5f), wall, true);
        Part(district.transform, "Landmark beacon", PrimitiveType.Sphere,
            new Vector3(0,baseHeight*1.25f,0), new Vector3(2.5f,2.5f,2.5f), beacon, false);
        var marker = new GameObject("LOCATION LABEL - " + name);
        marker.transform.SetParent(district.transform, false);
        marker.transform.localPosition = new Vector3(0,baseHeight*1.6f,0);
        // Scene-view label only; no UI or player references.
        marker.AddComponent<FAHSettlementSceneMarker>().LocationName = name;
    }

    static GameObject Part(Transform parent, string name, PrimitiveType type,
        Vector3 pos, Vector3 scale, Material material, bool solid)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        var col = go.GetComponent<Collider>();
        if (col && !solid) Object.DestroyImmediate(col);
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }

    static void SetupMaterials()
    {
        wall = Mat("Settlement_Armor", new Color(.32f,.36f,.42f), 0);
        dark = Mat("Settlement_Road", new Color(.08f,.11f,.14f), 0);
        window = Mat("Settlement_Window", new Color(.1f,.75f,1f), 1.2f);
        beacon = Mat("Settlement_Beacon", new Color(1f,.3f,.06f), 1.5f);
        sand = Mat("Settlement_Plaza", new Color(.32f,.23f,.21f), 0);
    }

    static Material Mat(string name, Color color, float emission)
    {
        const string folder = "Assets/FPS/WorldExpansion";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/FPS", "WorldExpansion");
        string path = folder+"/"+name+".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        material = new Material(shader);
        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (emission > 0)
        {
            material.EnableKeyword("_EMISSION");
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color * emission);
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
#endif
