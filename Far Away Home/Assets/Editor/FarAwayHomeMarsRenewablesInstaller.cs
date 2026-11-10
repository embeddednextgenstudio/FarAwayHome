#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Builds lightweight renewable-energy props on the Mars terrain.</summary>
public static class FarAwayHomeMarsRenewablesInstaller
{
    const string RootName = "FAH Mars Renewable Energy Farm";
    const string TerrainName = "FAH Mars Planetary Surroundings";

    [MenuItem("Tools/Far Away Home/World/Add Mars Wind Turbines and Solar Panels")]
    static void Install()
    {
        GameObject old = GameObject.Find(RootName);
        if (old != null)
        {
            Selection.activeGameObject = old;
            EditorUtility.DisplayDialog("Mars renewables",
                "Renewable energy farm already exists. Select it to reposition or customize the equipment.","OK");
            return;
        }
        GameObject terrain = GameObject.Find(TerrainName);
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("Mars renewables","Build the Mars planetary surroundings first.","OK");
            return;
        }
        MeshCollider ground = null;
        float largestArea = 0f;
        foreach (MeshCollider candidate in terrain.GetComponentsInChildren<MeshCollider>(true))
        {
            if (candidate.sharedMesh == null) continue;
            float area = candidate.bounds.size.x * candidate.bounds.size.z;
            if (area > largestArea) { largestArea = area; ground = candidate; }
        }
        if (ground == null || ground.sharedMesh == null)
        {
            EditorUtility.DisplayDialog("Mars renewables",
                "A Mars terrain MeshCollider is required to place the equipment. No changes made.","OK");
            return;
        }
        Bounds bounds = ground.bounds;
        Vector3 center = bounds.center;
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root,"Add Mars renewable energy farm");

        Material metal = MakeMaterial("FAH Renewables - Titanium",new Color(.45f,.52f,.56f),.62f);
        Material dark = MakeMaterial("FAH Renewables - Graphite",new Color(.10f,.15f,.19f),.4f);
        Material solar = MakeMaterial("FAH Renewables - Solar Blue",new Color(.035f,.13f,.26f),.65f);
        Material trim = MakeMaterial("FAH Renewables - Cyan",new Color(.05f,.72f,.85f),.4f);

        // Sample a compact group of sites near the central colony, but not inside it.
        // Terrain mesh raycasts, not flat-plane assumptions, determine the ground height.
        Vector2[] turbineOffsets = {
            new Vector2(-125f,80f),new Vector2(-155f,110f),
            new Vector2(-185f,65f),new Vector2(-145f,145f)
        };
        Vector2[] solarOffsets = {
            new Vector2(115f,85f),new Vector2(135f,85f),new Vector2(155f,85f),
            new Vector2(115f,108f),new Vector2(135f,108f),new Vector2(155f,108f)
        };
        int created = 0;
        foreach (Vector2 offset in turbineOffsets)
        {
            Vector3 site;
            if (!GroundPoint(ground,center,offset,out site)) continue;
            CreateTurbine(root.transform,site,metal,dark,trim);
            created++;
        }
        foreach (Vector2 offset in solarOffsets)
        {
            Vector3 site;
            if (!GroundPoint(ground,center,offset,out site)) continue;
            CreateSolar(root.transform,site,metal,dark,solar,trim);
            created++;
        }
        if (created == 0)
        {
            Object.DestroyImmediate(root);
            EditorUtility.DisplayDialog("Mars renewables",
                "No suitable terrain positions were found. The terrain may be offset or the sampled sites outside the mesh. No changes made.","OK");
            return;
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Mars renewables",
            "Created "+created+" energy structures. Check alignment with buildings and terrain, move individual roots if needed, then save. " +
            "Rotors spin and solar panels optionally track the sun in Play Mode.","OK");
    }

    static bool GroundPoint(MeshCollider ground,Vector3 center,Vector2 offset,out Vector3 result)
    {
        Vector3 target = new Vector3(center.x+offset.x,ground.bounds.max.y+500f,center.z+offset.y);
        RaycastHit hit;
        if (ground.Raycast(new Ray(target,Vector3.down),out hit,1500f))
        {
            result = hit.point;
            return true;
        }
        result = Vector3.zero;
        return false;
    }

    static Material MakeMaterial(string name,Color color,float smooth)
    {
        string folder = "Assets/FarAwayHomeGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets","FarAwayHomeGenerated");
        string path = folder+"/"+name+".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material m = new Material(shader);
        m.name = name;
        m.color = color;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness",smooth);
        AssetDatabase.CreateAsset(m,path);
        return m;
    }

    static GameObject Part(Transform parent,string name,PrimitiveType type,
        Vector3 localPosition,Vector3 scale,Material material)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition = localPosition;
        obj.transform.localScale = scale;
        obj.GetComponent<MeshRenderer>().sharedMaterial = material;
        // Decorative primitives don't need physics colliders; avoid navigation issues.
        Object.DestroyImmediate(obj.GetComponent<Collider>());
        return obj;
    }

    static void CreateTurbine(Transform parent,Vector3 position,
        Material metal,Material dark,Material trim)
    {
        GameObject root = new GameObject("Mars wind turbine");
        root.transform.SetParent(parent,false);
        root.transform.position = position;
        MarsRenewableEnergy behavior = root.AddComponent<MarsRenewableEnergy>();
        Part(root.transform,"Foundation",PrimitiveType.Cylinder,
            new Vector3(0f,.3f,0f),new Vector3(2.8f,.3f,2.8f),dark);
        Part(root.transform,"Titanium mast",PrimitiveType.Cylinder,
            new Vector3(0f,11f,0f),new Vector3(.65f,11f,.65f),metal);
        Part(root.transform,"Nacelle",PrimitiveType.Cube,
            new Vector3(0f,22.3f,0f),new Vector3(2.1f,1.5f,4f),dark);
        GameObject rotor = new GameObject("Rotor - animated");
        rotor.transform.SetParent(root.transform,false);
        rotor.transform.localPosition = new Vector3(0f,22.3f,-2.3f);
        behavior.Rotor = rotor.transform;
        Part(rotor.transform,"Hub",PrimitiveType.Sphere,Vector3.zero,
            new Vector3(1.1f,1.1f,1.1f),trim);
        for (int i=0;i<3;i++)
        {
            GameObject blade = Part(rotor.transform,"Blade "+(i+1),PrimitiveType.Cube,
                new Vector3(0f,5.4f,0f),new Vector3(.85f,10f,.18f),metal);
            // Rotate a separate blade pivot to preserve three-fold symmetry.
            GameObject pivot = new GameObject("Blade pivot "+(i+1));
            pivot.transform.SetParent(rotor.transform,false);
            pivot.transform.localRotation = Quaternion.Euler(0f,0f,i*120f);
            blade.transform.SetParent(pivot.transform,false);
        }
    }

    static void CreateSolar(Transform parent,Vector3 position,
        Material metal,Material dark,Material solar,Material trim)
    {
        GameObject root = new GameObject("Mars solar array");
        root.transform.SetParent(parent,false);
        root.transform.position = position;
        MarsRenewableEnergy behavior = root.AddComponent<MarsRenewableEnergy>();
        Part(root.transform,"Footing",PrimitiveType.Cylinder,
            new Vector3(0f,.15f,0f),new Vector3(1.6f,.15f,1.6f),dark);
        Part(root.transform,"Support",PrimitiveType.Cylinder,
            new Vector3(0f,1.4f,0f),new Vector3(.22f,1.4f,.22f),metal);
        GameObject pivot = new GameObject("Solar tracking pivot");
        pivot.transform.SetParent(root.transform,false);
        pivot.transform.localPosition = new Vector3(0f,2.8f,0f);
        behavior.SolarPivot = pivot.transform;
        Part(pivot.transform,"Panel frame",PrimitiveType.Cube,
            Vector3.zero,new Vector3(10f,.24f,5f),metal);
        for (int x=0;x<6;x++)
            for (int z=0;z<3;z++)
                Part(pivot.transform,"Photovoltaic cell",PrimitiveType.Cube,
                    new Vector3(-4.13f+x*1.65f,.145f,-1.62f+z*1.62f),
                    new Vector3(1.5f,.045f,1.44f),solar);
        Part(pivot.transform,"Power conduit",PrimitiveType.Cube,
            new Vector3(0f,-.2f,0f),new Vector3(9.8f,.08f,.08f),trim);
    }
}
#endif
