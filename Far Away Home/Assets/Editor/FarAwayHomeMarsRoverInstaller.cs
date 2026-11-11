#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FarAwayHomeMarsRoverInstaller
{
    const string RootName = "FAH Mars Exploration Rover";
    [MenuItem("Tools/Far Away Home/World/Add Two Seat Mars Rover")]
    static void Install()
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing != null)
        {
            Selection.activeGameObject = existing;
            EditorUtility.DisplayDialog("Mars rover","Rover already exists. Select it to inspect or reposition.","OK");
            return;
        }
        GameObject terrain = GameObject.Find("FAH Mars Planetary Surroundings");
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("Mars rover","Generate Mars surroundings first.","OK");
            return;
        }
        MeshCollider ground = null;
        float largest = 0f;
        foreach (MeshCollider c in terrain.GetComponentsInChildren<MeshCollider>(true))
        {
            if (c.sharedMesh == null) continue;
            float area = c.bounds.size.x * c.bounds.size.z;
            if (area > largest) { largest = area; ground = c; }
        }
        if (ground == null)
        {
            EditorUtility.DisplayDialog("Mars rover","No Mars ground MeshCollider found.","OK");
            return;
        }
        Vector3 spawn = ground.bounds.center + new Vector3(30f,ground.bounds.extents.y+100f,35f);
        RaycastHit hit;
        if (!ground.Raycast(new Ray(spawn,Vector3.down),out hit,ground.bounds.size.y+500f))
        {
            EditorUtility.DisplayDialog("Mars rover","Could not find a safe terrain spawn point. No rover created.","OK");
            return;
        }
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root,"Add Mars rover");
        root.transform.position = hit.point + Vector3.up * 1.45f;
        Material hull = Material("Rover Ceramic White",new Color(.64f,.72f,.73f));
        Material graphite = Material("Rover Dark Graphite",new Color(.11f,.16f,.19f));
        Material glass = Material("Rover Blue Glass",new Color(.045f,.22f,.35f));
        Material accent = Material("Rover Cyan Accents",new Color(.05f,.75f,.87f));

        Part(root.transform,"Armored chassis",PrimitiveType.Cube,new Vector3(0f,.25f,0f),new Vector3(3.5f,.65f,5.5f),hull,true);
        Part(root.transform,"Cabin",PrimitiveType.Cube,new Vector3(0f,1.25f,.2f),new Vector3(3.1f,1.55f,3.3f),hull,true);
        Part(root.transform,"Panoramic windshield",PrimitiveType.Cube,new Vector3(0f,1.4f,1.88f),new Vector3(2.8f,1.0f,.1f),glass,false);
        Part(root.transform,"Rear cargo module",PrimitiveType.Cube,new Vector3(0f,.85f,-2f),new Vector3(2.9f,.8f,1.5f),graphite,true);
        Part(root.transform,"Roof solar strip",PrimitiveType.Cube,new Vector3(0f,2.08f,-.1f),new Vector3(2.65f,.07f,2.6f),glass,false);
        for (int i=0;i<3;i++)
            Part(root.transform,"Roof power rib",PrimitiveType.Cube,new Vector3(-.85f+i*.85f,2.14f,-.1f),new Vector3(.05f,.06f,2.4f),accent,false);

        Transform[] wheels = new Transform[6];
        int index = 0;
        foreach (float x in new float[]{-1.88f,1.88f})
            foreach (float z in new float[]{-1.9f,0f,1.9f})
            {
                GameObject wheel = Part(root.transform,"Wheel "+(++index),PrimitiveType.Cylinder,
                    new Vector3(x,-.38f,z),new Vector3(.75f,.24f,.75f),graphite,true);
                wheel.transform.localRotation = Quaternion.Euler(0f,0f,90f);
                wheels[index-1] = wheel.transform;
                Part(root.transform,"Suspension arm",PrimitiveType.Cube,
                    new Vector3(x*.78f,-.25f,z),new Vector3(.65f,.16f,.16f),hull,false);
            }

        Transform driver = Marker(root.transform,"Driver Seat",new Vector3(-.73f,1.35f,.45f));
        Transform passenger = Marker(root.transform,"Companion Passenger Seat",new Vector3(.73f,1.35f,.45f));
        Transform exit = Marker(root.transform,"Safe Exit Point",new Vector3(-3.5f,-.35f,.1f));
        MarsTwoSeatRover rover = root.AddComponent<MarsTwoSeatRover>();
        rover.DriverSeat=driver;
        rover.PassengerSeat=passenger;
        rover.ExitPoint=exit;
        rover.Wheels=wheels;
        rover.Companion=Object.FindFirstObjectByType<MainHubFemaleSoldierCompanion>();
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) rover.Player=player.transform;

        Light[] lights=new Light[2];
        for (int i=0;i<2;i++)
        {
            float x=i==0?-1.15f:1.15f;
            Part(root.transform,"Front light lens",PrimitiveType.Cube,
                new Vector3(x,.4f,2.82f),new Vector3(.65f,.24f,.09f),accent,false);
            GameObject lamp = new GameObject("Headlight "+(i+1));
            lamp.transform.SetParent(root.transform,false);
            lamp.transform.localPosition=new Vector3(x,.4f,2.9f);
            Light light=lamp.AddComponent<Light>();
            light.type=LightType.Spot;
            light.range=35f;
            light.spotAngle=55f;
            light.intensity=5f;
            light.color=new Color(.75f,.9f,1f);
            lights[i]=light;
        }
        rover.Headlights=lights;
        Rigidbody body=root.AddComponent<Rigidbody>();
        body.mass=1500f;
        body.interpolation=RigidbodyInterpolation.Interpolate;
        body.constraints=RigidbodyConstraints.FreezeRotationX|RigidbodyConstraints.FreezeRotationZ;
        BoxCollider collider=root.AddComponent<BoxCollider>();
        collider.center=new Vector3(0f,.4f,0f);
        collider.size=new Vector3(3.2f,1.8f,5.2f);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject=root;
        EditorUtility.DisplayDialog("Mars rover",
            "Six-wheel two-seat rover created. Check terrain clearance and seat alignment. " +
            "Press E (gamepad X) near rover to board, WASD/left stick to drive, E to exit, L for lights. " +
            "Save the scene and test on flat ground first.","OK");
    }
    static Transform Marker(Transform parent,string name,Vector3 local)
    {
        GameObject obj=new GameObject(name);
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition=local;
        return obj.transform;
    }
    static GameObject Part(Transform parent,string name,PrimitiveType type,Vector3 local,Vector3 scale,Material material,bool collision)
    {
        GameObject go=GameObject.CreatePrimitive(type);
        go.name=name;
        go.transform.SetParent(parent,false);
        go.transform.localPosition=local;
        go.transform.localScale=scale;
        go.GetComponent<Renderer>().sharedMaterial=material;
        if (!collision) Object.DestroyImmediate(go.GetComponent<Collider>());
        else Object.DestroyImmediate(go.GetComponent<Collider>()); // Rover uses one root collider; avoid self-collisions.
        return go;
    }
    static Material Material(string name,Color color)
    {
        string folder="Assets/FarAwayHomeGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets","FarAwayHomeGenerated");
        string path=folder+"/"+name+".mat";
        Material existing=AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing!=null) return existing;
        Shader shader=Shader.Find("Universal Render Pipeline/Lit");
        if (shader==null) shader=Shader.Find("Standard");
        Material mat=new Material(shader) { name=name };
        mat.color=color;
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness",.58f);
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }
}
#endif
