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
            Upgrade(existing);
            Selection.activeGameObject = existing;
            EditorUtility.DisplayDialog("Mars rover","Existing rover upgraded with cockpit, Xbox A / PC F and terrain-following driving. Save scene.","OK");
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
        rover.TerrainCollider=ground;
        Rigidbody body=root.AddComponent<Rigidbody>();
        body.mass=1500f;
        body.useGravity=false;
        body.isKinematic=true;
        body.interpolation=RigidbodyInterpolation.Interpolate;
        body.constraints=RigidbodyConstraints.FreezeRotationX|RigidbodyConstraints.FreezeRotationZ;
        BoxCollider collider=root.AddComponent<BoxCollider>();
        collider.center=new Vector3(0f,-.25f,0f);
        collider.size=new Vector3(3.2f,1.8f,5.2f);
        Upgrade(root);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject=root;
        EditorUtility.DisplayDialog("Mars rover",
            "Six-wheel two-seat rover created. Check terrain clearance and seat alignment. " +
            "Press F (Xbox A) near rover to board, WASD/left stick to drive, F/A to exit, L for lights. " +
            "Save the scene and test on flat ground first.","OK");
    }
    static void Upgrade(GameObject root)
    {
        MarsTwoSeatRover rover=root.GetComponent<MarsTwoSeatRover>();
        if (rover==null) return;
        Rigidbody body=root.GetComponent<Rigidbody>();
        if (body!=null) { body.useGravity=false; body.isKinematic=true; }
        GameObject terrain=GameObject.Find("FAH Mars Planetary Surroundings");
        if (terrain!=null)
        {
            float largest=0f;
            foreach (MeshCollider c in terrain.GetComponentsInChildren<MeshCollider>(true))
            {
                if (c.sharedMesh==null) continue;
                float area=c.bounds.size.x*c.bounds.size.z;
                if (area>largest) { largest=area; rover.TerrainCollider=c; }
            }
        }
        Transform cockpit=root.transform.Find("Cockpit Interior");
        if (cockpit==null)
        {
            GameObject interior=new GameObject("Cockpit Interior");
            interior.transform.SetParent(root.transform,false);
            cockpit=interior.transform;
            Material graphite=Material("Rover Dark Graphite",new Color(.11f,.16f,.19f));
            Material accent=Material("Rover Cyan Accents",new Color(.05f,.75f,.87f));
            Material glass=Material("Rover Blue Glass",new Color(.045f,.22f,.35f));
            Part(cockpit,"Dashboard",PrimitiveType.Cube,new Vector3(0f,.96f,1.27f),
                new Vector3(2.8f,.32f,.65f),graphite,false);
            Part(cockpit,"Driver instrument display",PrimitiveType.Cube,new Vector3(-.78f,1.16f,1.05f),
                new Vector3(.85f,.13f,.35f),accent,false);
            Part(cockpit,"Passenger instrument display",PrimitiveType.Cube,new Vector3(.75f,1.16f,1.05f),
                new Vector3(.8f,.13f,.35f),glass,false);
            GameObject steering=Part(cockpit,"Steering wheel",PrimitiveType.Cylinder,
                new Vector3(-.75f,1.31f,.88f),new Vector3(.4f,.045f,.4f),graphite,false);
            steering.transform.localRotation=Quaternion.Euler(65f,0f,0f);
            Part(cockpit,"Center console",PrimitiveType.Cube,new Vector3(0f,.95f,.25f),
                new Vector3(.4f,.42f,1.25f),graphite,false);
            Part(cockpit,"Driver seat base",PrimitiveType.Cube,new Vector3(-.75f,.56f,.1f),
                new Vector3(.78f,.22f,.8f),graphite,false);
            Part(cockpit,"Passenger seat base",PrimitiveType.Cube,new Vector3(.75f,.56f,.1f),
                new Vector3(.78f,.22f,.8f),graphite,false);
            Part(cockpit,"Front windshield top frame",PrimitiveType.Cube,new Vector3(0f,1.93f,1.82f),
                new Vector3(3.1f,.12f,.16f),graphite,false);
            Part(cockpit,"Left windshield pillar",PrimitiveType.Cube,new Vector3(-1.48f,1.4f,1.83f),
                new Vector3(.12f,1.15f,.12f),graphite,false);
            Part(cockpit,"Right windshield pillar",PrimitiveType.Cube,new Vector3(1.48f,1.4f,1.83f),
                new Vector3(.12f,1.15f,.12f),graphite,false);
        }
        Transform cameraMarker=root.transform.Find("Cockpit Driver Camera");
        if (cameraMarker==null)
        {
            GameObject cameraObject=new GameObject("Cockpit Driver Camera");
            cameraObject.transform.SetParent(root.transform,false);
            cameraObject.transform.localPosition=new Vector3(-.75f,1.68f,.45f);
            Camera cam=cameraObject.AddComponent<Camera>();
            cam.fieldOfView=78f;
            cam.nearClipPlane=.06f;
            cam.enabled=false;
            cameraObject.AddComponent<AudioListener>().enabled=false;
            rover.CockpitCamera=cam;
        }
        else rover.CockpitCamera=cameraMarker.GetComponent<Camera>();
        // The original solid cabin hid the passenger. Keep the structural
        // roof and pillars, but replace the opaque cabin box with visible openings.
        Transform oldCabin=root.transform.Find("Cabin");
        if (oldCabin!=null) oldCabin.gameObject.SetActive(false);
        Transform oldWindshield=root.transform.Find("Panoramic windshield");
        if (oldWindshield!=null) oldWindshield.gameObject.SetActive(false);
        Transform windows=root.transform.Find("Transparent Rover Windows");
        if (windows==null)
        {
            GameObject windowRoot=new GameObject("Transparent Rover Windows");
            windowRoot.transform.SetParent(root.transform,false);
            windows=windowRoot.transform;
            Material frame=Material("Rover Ceramic White",new Color(.64f,.72f,.73f));
            Material glass=TransparentGlass();
            // Four posts, slim roof rails and large clear side panes.
            for (int side=-1;side<=1;side+=2)
            {
                float x=side*1.52f;
                Part(windows,"Side lower door",PrimitiveType.Cube,new Vector3(x,.8f,.2f),
                    new Vector3(.13f,.62f,3.15f),frame,false);
                Part(windows,"Side roof rail",PrimitiveType.Cube,new Vector3(x,1.99f,.2f),
                    new Vector3(.16f,.14f,3.25f),frame,false);
                foreach (float z in new float[]{-1.4f,1.75f})
                    Part(windows,"Cabin upright",PrimitiveType.Cube,new Vector3(x,1.42f,z),
                        new Vector3(.15f,1.12f,.15f),frame,false);
                Part(windows,"Clear side window",PrimitiveType.Cube,new Vector3(x,1.52f,.15f),
                    new Vector3(.045f,.87f,2.92f),glass,false);
            }
            Part(windows,"Front lower fascia",PrimitiveType.Cube,new Vector3(0f,.75f,1.82f),
                new Vector3(3.1f,.58f,.13f),frame,false);
            Part(windows,"Front clear windshield",PrimitiveType.Cube,new Vector3(0f,1.5f,1.82f),
                new Vector3(2.92f,.94f,.045f),glass,false);
            Part(windows,"Rear clear window",PrimitiveType.Cube,new Vector3(0f,1.52f,-1.47f),
                new Vector3(2.9f,.85f,.045f),glass,false);
            Part(windows,"Roof shell",PrimitiveType.Cube,new Vector3(0f,2.06f,.2f),
                new Vector3(3.12f,.16f,3.35f),frame,false);
        }
        Transform cameraRoot=root.transform.Find("Rover Third Person Camera");
        if (cameraRoot==null)
        {
            GameObject chase=new GameObject("Rover Third Person Camera");
            chase.transform.SetParent(root.transform,false);
            Camera cam=chase.AddComponent<Camera>();
            cam.enabled=false;
            cam.fieldOfView=70f;
            cam.nearClipPlane=.15f;
            chase.AddComponent<AudioListener>().enabled=false;
            MarsRoverOrbitCamera orbit=chase.AddComponent<MarsRoverOrbitCamera>();
            orbit.Target=root.transform;
            cameraRoot=chase.transform;
        }
        rover.CockpitCamera=cameraRoot.GetComponent<Camera>();
        rover.CompanionSeatOffset=new Vector3(0f,-1.05f,0f);
        EditorUtility.SetDirty(rover);
        EditorSceneManager.MarkSceneDirty(root.scene);
    }
    static Material TransparentGlass()
    {
        string folder="Assets/FarAwayHomeGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets","FarAwayHomeGenerated");
        string path=folder+"/Rover Transparent Window Glass.mat";
        Material existing=AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing!=null) return existing;
        Shader shader=Shader.Find("Universal Render Pipeline/Lit");
        if (shader==null) shader=Shader.Find("Standard");
        Material mat=new Material(shader);
        mat.name="Rover Transparent Window Glass";
        Color tint=new Color(.26f,.65f,.79f,.22f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",tint);
        else mat.color=tint;
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface",1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend",0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite",0f);
        mat.SetOverrideTag("RenderType","Transparent");
        mat.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Transparent;
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        AssetDatabase.CreateAsset(mat,path);
        return mat;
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
        Object.DestroyImmediate(go.GetComponent<Collider>()); // Rover uses one root collider; avoid self-collisions.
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
