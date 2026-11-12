#if UNITY_EDITOR
using System;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Optional, repeat-safe alien ecosystem on suitable Mars mountain-ring ground.</summary>
public static class FarAwayHomeAlienEcosystemInstaller
{
    const string TerrainName = "FAH Mars Planetary Surroundings";
    const string RootName = "FAH Alien Ecosystem";
    const string MaterialFolder = "Assets/FarAwayHomeGenerated/AlienEcosystem";

    [MenuItem("Tools/Far Away Home/World/Add Living Alien Ecosystem")]
    static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Alien ecosystem", "Exit Play Mode first.", "OK");
            return;
        }
        GameObject terrain = GameObject.Find(TerrainName);
        MeshCollider ground = terrain != null ? terrain.GetComponentInChildren<MeshCollider>(true) : null;
        if (ground == null || ground.sharedMesh == null)
        {
            EditorUtility.DisplayDialog("Alien ecosystem",
                "Build Mars Planetary Surroundings first. Its terrain MeshCollider is needed for grounded placement.", "OK");
            return;
        }
        Transform old = terrain.transform.Find(RootName);
        if (old != null)
        {
            Selection.activeGameObject = old.gameObject;
            EditorUtility.DisplayDialog("Alien ecosystem",
                "Already installed. Remove the existing ecosystem before regenerating it.", "OK");
            return;
        }
        if (!AssetDatabase.IsValidFolder("Assets/FarAwayHomeGenerated"))
            AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/FarAwayHomeGenerated", "AlienEcosystem");

        Material stem = MakeMaterial("Obsidian Teal", new Color(.07f,.18f,.19f), false);
        Material leaf = MakeMaterial("Copper Violet Foliage", new Color(.35f,.15f,.30f), false);
        Material bloom = MakeMaterial("Bioluminescent Cyan", new Color(.05f,.78f,.90f), true);
        Material amber = MakeMaterial("Bioluminescent Amber", new Color(1f,.38f,.10f), true);
        Material wing = MakeMaterial("Wildlife Wings", new Color(.38f,.60f,.63f), false);
        Material body = MakeMaterial("Wildlife Body", new Color(.20f,.25f,.31f), false);

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create alien ecosystem");
        root.transform.SetParent(terrain.transform, false);
        var rng = new System.Random(71329);
        int habitats = 0, bees = 0, birds = 0;
        // Habitat patches on gentle slopes, away from central city and main roads.
        for (int i = 0; i < 190 && habitats < 32; i++)
        {
            float angle = Next(rng, 0f, Mathf.PI * 2f);
            float radius = Next(rng, 235f, 475f);
            Vector3 local = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Vector3 world = terrain.transform.TransformPoint(local);
            Ray ray = new Ray(new Vector3(world.x, ground.bounds.max.y + 30f, world.z), Vector3.down);
            if (!ground.Raycast(ray, out RaycastHit hit, ground.bounds.size.y + 100f) || hit.normal.y < 0.80f)
                continue;

            GameObject patch = new GameObject("Alien Habitat " + habitats.ToString("00"));
            patch.transform.SetParent(root.transform, false);
            patch.transform.position = hit.point;
            int plantCount = rng.Next(4, 9);
            for (int p = 0; p < plantCount; p++)
            {
                Vector3 offset = new Vector3(Next(rng,-5f,5f), 0f, Next(rng,-5f,5f));
                Vector3 candidate = hit.point + offset;
                Ray plantRay = new Ray(new Vector3(candidate.x, ground.bounds.max.y + 30f, candidate.z), Vector3.down);
                if (!ground.Raycast(plantRay, out RaycastHit plantHit, ground.bounds.size.y + 100f) ||
                    plantHit.normal.y < .76f) continue;
                float height = Next(rng, .65f, 2.4f);
                GameObject plant = new GameObject(p % 3 == 0 ? "Luminous Flower" : "Crystal Frond");
                plant.transform.SetParent(patch.transform, false);
                plant.transform.position = plantHit.point;
                plant.transform.rotation = Quaternion.Euler(0f, Next(rng,0f,360f), 0f);
                AddPrimitive(plant.transform, PrimitiveType.Cylinder, "Stalk", new Vector3(0f,height*.42f,0f),
                    new Vector3(.055f,height*.42f,.055f), stem);
                for (int j=0;j<5;j++)
                {
                    float a = j * Mathf.PI * 2f / 5f;
                    GameObject frond = AddPrimitive(plant.transform, PrimitiveType.Capsule, "Curved Frond",
                        new Vector3(Mathf.Sin(a)*.28f,height*.46f,Mathf.Cos(a)*.28f),
                        new Vector3(.12f,height*.40f,.08f), leaf);
                    frond.transform.localRotation = Quaternion.Euler(Mathf.Cos(a)*35f,0f,-Mathf.Sin(a)*35f);
                }
                AddPrimitive(plant.transform, PrimitiveType.Sphere, "Glowing Nectar",
                    new Vector3(0f,height*.92f,0f), Vector3.one * (p%3==0?.32f:.22f),
                    p%2==0 ? bloom : amber);
                for (int j=0;j<4;j++)
                {
                    float a = j*Mathf.PI*.5f;
                    AddPrimitive(plant.transform, PrimitiveType.Sphere, "Petal",
                        new Vector3(Mathf.Cos(a)*.23f,height*.88f,Mathf.Sin(a)*.23f),
                        new Vector3(.30f,.07f,.16f), p%2==0?bloom:amber);
                }
            }

            if (habitats % 2 == 0)
            {
                GameObject insect = new GameObject("Hovering Alien Pollinator");
                insect.transform.SetParent(patch.transform, false);
                insect.transform.position = hit.point + Vector3.up * 1.7f;
                AddPrimitive(insect.transform, PrimitiveType.Sphere, "Body", Vector3.zero,
                    new Vector3(.12f,.10f,.22f), amber);
                Transform left = AddPrimitive(insect.transform, PrimitiveType.Capsule, "Left Wing",
                    new Vector3(-.16f,.08f,0f),new Vector3(.18f,.018f,.07f),wing).transform;
                Transform right = AddPrimitive(insect.transform, PrimitiveType.Capsule, "Right Wing",
                    new Vector3(.16f,.08f,0f),new Vector3(.18f,.018f,.07f),wing).transform;
                MarsAlienWildlife motion = insect.AddComponent<MarsAlienWildlife>();
                motion.Type = MarsAlienWildlife.Species.Pollinator;
                motion.LeftWing = left; motion.RightWing = right;
                motion.Speed = Next(rng,.7f,1.3f); motion.Radius = Next(rng,.6f,1.6f);
                motion.Phase = Next(rng,0f,6f);
                bees++;
            }
            if (habitats % 5 == 0)
            {
                GameObject bird = new GameObject("Gliding Dino Bird");
                bird.transform.SetParent(patch.transform, false);
                bird.transform.position = hit.point + Vector3.up * Next(rng,7f,11f);
                AddPrimitive(bird.transform, PrimitiveType.Capsule, "Torso", Vector3.zero,
                    new Vector3(.28f,.22f,.65f),body);
                AddPrimitive(bird.transform, PrimitiveType.Sphere, "Crested Head",
                    new Vector3(0f,.20f,.55f),new Vector3(.23f,.23f,.25f),body);
                AddPrimitive(bird.transform, PrimitiveType.Capsule, "Beak",
                    new Vector3(0f,.13f,.80f),new Vector3(.08f,.06f,.28f),amber);
                AddPrimitive(bird.transform, PrimitiveType.Capsule, "Tail",
                    new Vector3(0f,.06f,-.65f),new Vector3(.12f,.06f,.5f),leaf);
                Transform left = AddPrimitive(bird.transform, PrimitiveType.Cube, "Left Wing",
                    new Vector3(-.65f,.06f,0f),new Vector3(1.1f,.045f,.4f),wing).transform;
                Transform right = AddPrimitive(bird.transform, PrimitiveType.Cube, "Right Wing",
                    new Vector3(.65f,.06f,0f),new Vector3(1.1f,.045f,.4f),wing).transform;
                MarsAlienWildlife motion = bird.AddComponent<MarsAlienWildlife>();
                motion.Type = MarsAlienWildlife.Species.DinoBird;
                motion.LeftWing = left; motion.RightWing = right;
                motion.Radius = Next(rng,8f,16f);
                motion.Speed = Next(rng,.65f,1.05f);
                motion.Phase = Next(rng,0f,6f);
                motion.VisibilityDistance = 175f;
                birds++;
            }
            habitats++;
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Alien ecosystem installed",
            "Created " + habitats + " habitat patches, " + bees + " pollinators and " + birds +
            " dino birds. No colliders or dynamic lights. Save the scene. The ecosystem is placed on the outer Mars terrain, not inside the city.", "OK");
    }

    [MenuItem("Tools/Far Away Home/World/Remove Living Alien Ecosystem")]
    static void Remove()
    {
        GameObject terrain = GameObject.Find(TerrainName);
        Transform existing = terrain != null ? terrain.transform.Find(RootName) : null;
        if (existing == null) return;
        Undo.DestroyObjectImmediate(existing.gameObject);
        EditorSceneManager.MarkSceneDirty(terrain.scene);
    }

    static GameObject AddPrimitive(Transform parent, PrimitiveType type, string name,
        Vector3 position, Vector3 scale, Material material)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        obj.transform.localScale = scale;
        Collider collider = obj.GetComponent<Collider>();
        if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
        MeshRenderer renderer = obj.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return obj;
    }

    static Material MakeMaterial(string name, Color color, bool emissive)
    {
        string path = MaterialFolder + "/" + name.Replace(' ','_') + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) throw new InvalidOperationException("No compatible Lit shader found.");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",color);
        if (emissive)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 2.8f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static float Next(System.Random rng, float min, float max)
    {
        return min + (float)rng.NextDouble() * (max-min);
    }
}
#endif
