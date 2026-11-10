#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Retrofits four exterior doors into the existing generated ship without rebuilding it.</summary>
public static class SpaceshipExteriorAirlocks
{
    const string ShipName = "FAH Giant Spaceship - Generated";
    const string Marker = "Exterior Airlock Entrance";
    const float WallThickness = .6f;
    static Material steel, glow, deck;

    [MenuItem("Tools/Far Away Home/Add Exterior Airlock Entrances")]
    public static void Add()
    {
        GameObject ship = GameObject.Find(ShipName);
        if (ship == null) { Debug.LogError("Cannot find " + ShipName); return; }
        steel = Material("Exterior Airlock Steel", new Color(.28f,.38f,.48f), false);
        glow = Material("Exterior Airlock Cyan", new Color(.05f,.8f,1f), true);
        deck = Material("Exterior Airlock Deck", new Color(.13f,.2f,.28f), false);
        int made = 0;
        // Each entry is a perimeter room. Local wall positions are relative to that room.
        made += Entrance(ship.transform.Find("Engineering"), "West", new Vector3(-12,0,0), 90) ? 1 : 0;
        made += Entrance(ship.transform.Find("Cargo Bay"), "East", new Vector3(12,0,0), 270) ? 1 : 0;
        made += Entrance(ship.transform.Find("Armory"), "South", new Vector3(0,0,-12), 0) ? 1 : 0;
        made += Entrance(ship.transform.Find("Hangar"), "North", new Vector3(0,0,12), 180) ? 1 : 0;
        EditorSceneManager.MarkSceneDirty(ship.scene);
        Debug.Log("Added " + made + " exterior entrances (4 total intended). Existing entrances are skipped. Save the scene and rebuild NavMesh.",ship);
    }

    static bool Entrance(Transform room, string side, Vector3 wallCenter, float yaw)
    {
        if (room == null) { Debug.LogWarning("Missing perimeter room for " + side); return false; }
        if (room.Find(Marker + " - " + side) != null) return false;
        // Find the generated solid outer wall on this face; do not alter any other room geometry.
        Transform wall = null;
        foreach (Transform child in room)
        {
            if (child.name != "Sealed Outer Bulkhead") continue;
            if (Vector3.Distance(child.localPosition, wallCenter + Vector3.up * 4f) < .2f)
            { wall = child; break; }
        }
        if (wall == null)
        {
            Debug.LogWarning("Could not locate exterior wall in " + room.name + " (" + side + "). Skipping to avoid overlapping a solid wall.");
            return false;
        }
        // Undo-friendly: disable original wall, replace with two solid sections and a header.
        Undo.RecordObject(wall.gameObject, "Open exterior bulkhead");
        wall.gameObject.SetActive(false);
        GameObject root = new GameObject(Marker + " - " + side);
        Undo.RegisterCreatedObjectUndo(root, "Add exterior airlock");
        root.transform.SetParent(room,false);
        root.transform.localPosition = wallCenter;
        root.transform.localRotation = Quaternion.Euler(0,yaw,0);
        // Opening 6m wide, 6.5m high; solid remainder of the original 24m wall.
        Solid("Left Exterior Bulkhead",root.transform,new Vector3(-7.5f,4f,0),new Vector3(9f,8f,WallThickness),steel);
        Solid("Right Exterior Bulkhead",root.transform,new Vector3(7.5f,4f,0),new Vector3(9f,8f,WallThickness),steel);
        Solid("Exterior Door Header",root.transform,new Vector3(0,7.25f,0),new Vector3(6f,1.5f,WallThickness),steel);
        Visual("Left Frame Light",root.transform,new Vector3(-2.95f,3.25f,-.38f),new Vector3(.14f,6.5f,.14f),glow);
        Visual("Right Frame Light",root.transform,new Vector3(2.95f,3.25f,-.38f),new Vector3(.14f,6.5f,.14f),glow);
        Visual("Upper Frame Light",root.transform,new Vector3(0,6.48f,-.38f),new Vector3(5.9f,.14f,.14f),glow);
        // Decorative sliding panels have no collision so players and NavMesh agents cannot be trapped.
        Transform left = Visual("Left Sliding Panel",root.transform,new Vector3(-1.45f,3.2f,0),new Vector3(2.9f,6.4f,.2f),steel).transform;
        Transform right = Visual("Right Sliding Panel",root.transform,new Vector3(1.45f,3.2f,0),new Vector3(2.9f,6.4f,.2f),steel).transform;
        SpaceshipSlidingDoor door = root.AddComponent<SpaceshipSlidingDoor>();
        door.LeftPanel = left; door.RightPanel = right;
        door.ActivationRadius = 7f;
        door.OpenDistance = 3f;
        door.HoldOpenSeconds = 2.5f;
        // Short exterior approach deck connects to the room floor. Collider supports walking.
        Solid("Exterior Boarding Platform",root.transform,new Vector3(0,-.25f,-4.3f),new Vector3(6f,.5f,8f),deck);
        for (int i = -1; i <= 1; i += 2)
            Visual("Boarding Guide Light",root.transform,new Vector3(i * 2.75f,.05f,-4.3f),new Vector3(.12f,.1f,7.6f),glow);
        return true;
    }

    static GameObject Solid(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    { return Cube(name,parent,pos,size,mat,true); }
    static GameObject Visual(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    { return Cube(name,parent,pos,size,mat,false); }
    static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool solid)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition = pos;
        obj.transform.localScale = size;
        obj.GetComponent<Renderer>().sharedMaterial = mat;
        if (!solid) Object.DestroyImmediate(obj.GetComponent<Collider>());
        return obj;
    }
    static Material Material(string name, Color color, bool emissive)
    {
        const string folder = "Assets/FarAwayHomeGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets","FarAwayHomeGenerated");
        string path = folder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        mat = new Material(shader) { name = name, color = color };
        if (emissive) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor",color * 2f); }
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }
}
#endif
