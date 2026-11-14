#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Installs a selectable imported PHOENIX GT model as a drivable car near the habitat.</summary>
public sealed class FAHPhoenixGTInstaller : EditorWindow
{
    const string CarName = "FAH PHOENIX GT - Playable";
    GameObject carPrefab;
    float wheelBase = 2.65f;
    float trackWidth = 1.65f;
    float wheelRadius = .36f;
    float wheelY = .38f;
    Vector3 modelOffset = Vector3.zero;
    Vector3 modelRotation = Vector3.zero;
    Vector3 modelScale = Vector3.one;

    [MenuItem("Tools/Far Away Home/Vehicles/Install PHOENIX GT Supercar")]
    static void Open() => GetWindow<FAHPhoenixGTInstaller>("PHOENIX GT");
    void OnGUI()
    {
        EditorGUILayout.HelpBox("Assign the imported PHOENIX GT prefab from the Project window. The car is placed beside the prototype habitat. Adjust wheel geometry and model orientation to fit the imported mesh. Save Main_Scene after inspecting.",MessageType.Info);
        carPrefab=(GameObject)EditorGUILayout.ObjectField("PHOENIX GT prefab",carPrefab,typeof(GameObject),false);
        wheelBase=EditorGUILayout.FloatField("Wheelbase (metres)",wheelBase);
        trackWidth=EditorGUILayout.FloatField("Track width (metres)",trackWidth);
        wheelRadius=EditorGUILayout.FloatField("Wheel radius",wheelRadius);
        wheelY=EditorGUILayout.FloatField("Wheel axle height",wheelY);
        modelOffset=EditorGUILayout.Vector3Field("Visual model offset",modelOffset);
        modelRotation=EditorGUILayout.Vector3Field("Visual model rotation",modelRotation);
        modelScale=EditorGUILayout.Vector3Field("Visual model scale",modelScale);
        using(new EditorGUI.DisabledScope(!carPrefab))
            if(GUILayout.Button("Create Playable PHOENIX GT")) Install();
    }
    void Install()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene=SceneManager.GetActiveScene();
        if(!scene.IsValid() || scene.name!="Main_Scene")
        { EditorUtility.DisplayDialog("Open Main_Scene","The car installer only runs in Main_Scene.","OK"); return; }
        if(!PrefabUtility.IsPartOfPrefabAsset(carPrefab))
        { EditorUtility.DisplayDialog("Select a prefab","Assign the complete imported car prefab asset, not a scene instance.","OK"); return; }
        foreach(var go in scene.GetRootGameObjects())
            if(go.name==CarName)
            {
                Selection.activeGameObject=go;
                EditorUtility.DisplayDialog("Already installed","Select and adjust the existing PHOENIX GT. No duplicate created.","OK");
                return;
            }
        if(wheelBase<1f || trackWidth<.8f || wheelRadius<.15f)
        { EditorUtility.DisplayDialog("Wheel dimensions","Enter reasonable wheelbase, track and radius values.","OK"); return; }
        var root=new GameObject(CarName);
        Undo.RegisterCreatedObjectUndo(root,"Create PHOENIX GT");
        var habitat=GameObject.Find("FAH PLAYABLE HABITAT - Prototype");
        root.transform.position=habitat ? habitat.transform.TransformPoint(new Vector3(15f,.1f,-5f)) :
            (SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView.pivot + Vector3.up*.1f : Vector3.up*.1f);
        root.transform.rotation=habitat ? habitat.transform.rotation : Quaternion.identity;
        // Sample ground colliders near the intended parking spot when available.
        Vector3 sampleOrigin=root.transform.position + Vector3.up*30f;
        if(Physics.Raycast(sampleOrigin,Vector3.down,out RaycastHit hit,100f,~0,QueryTriggerInteraction.Ignore))
            root.transform.position=new Vector3(root.transform.position.x,hit.point.y+.1f,root.transform.position.z);

        var visual=(GameObject)PrefabUtility.InstantiatePrefab(carPrefab,scene);
        Undo.RegisterCreatedObjectUndo(visual,"Place PHOENIX GT model");
        visual.name="PHOENIX GT - Imported Visual";
        visual.transform.SetParent(root.transform,false);
        visual.transform.localPosition=modelOffset;
        visual.transform.localRotation=Quaternion.Euler(modelRotation);
        visual.transform.localScale=modelScale;
        // The imported asset can have wheel/body mesh colliders incompatible with WheelCollider.
        // Disable only colliders on this instance, never on the original prefab asset.
        foreach(var col in visual.GetComponentsInChildren<Collider>(true))
        { Undo.RecordObject(col,"Disable imported visual collider"); col.enabled=false; }
        foreach(var rb in visual.GetComponentsInChildren<Rigidbody>(true))
        { Undo.RecordObject(rb,"Disable imported visual rigidbody"); rb.isKinematic=true; rb.detectCollisions=false; }
        var bodyCollider=Undo.AddComponent<BoxCollider>(root);
        bodyCollider.center=new Vector3(0,.9f,0);
        bodyCollider.size=new Vector3(trackWidth+ .35f,1.2f,wheelBase+1f);
        var body=Undo.AddComponent<Rigidbody>(root);
        body.mass=1450f;
        body.interpolation=RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        var drive=Undo.AddComponent<FAHPhoenixGTController>(root);
        drive.FrontLeft=Wheel(root.transform,"Front Left",new Vector3(-trackWidth*.5f,wheelY,wheelBase*.5f),wheelRadius);
        drive.FrontRight=Wheel(root.transform,"Front Right",new Vector3(trackWidth*.5f,wheelY,wheelBase*.5f),wheelRadius);
        drive.RearLeft=Wheel(root.transform,"Rear Left",new Vector3(-trackWidth*.5f,wheelY,-wheelBase*.5f),wheelRadius);
        drive.RearRight=Wheel(root.transform,"Rear Right",new Vector3(trackWidth*.5f,wheelY,-wheelBase*.5f),wheelRadius);
        var exit=new GameObject("Driver Exit Point");
        Undo.RegisterCreatedObjectUndo(exit,"Create car exit point");
        exit.transform.SetParent(root.transform,false);
        exit.transform.localPosition=new Vector3(-2.5f,.6f,0);
        drive.ExitPoint=exit.transform;
        var cameraObj=new GameObject("PHOENIX GT Chase Camera");
        Undo.RegisterCreatedObjectUndo(cameraObj,"Create car chase camera");
        cameraObj.transform.SetParent(root.transform,false);
        cameraObj.transform.localPosition=new Vector3(0,2.8f,-7.5f);
        var cam=cameraObj.AddComponent<Camera>();
        cam.enabled=false;
        cam.fieldOfView=70f;
        drive.ChaseCamera=cam;
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject=root;
        EditorUtility.DisplayDialog("PHOENIX GT installed",
            "Car placed beside the habitat. Before driving, inspect the wheel collider positions, " +
            "model scale/orientation, car body collider and ground clearance. " +
            "Ensure ground has a Collider. Controls: E enter/exit when stopped, WASD steer/drive, Left Shift brake, Space handbrake. " +
            "This prototype uses keyboard controls and a chase camera. Save Main_Scene.","OK");
    }
    static WheelCollider Wheel(Transform parent,string name,Vector3 position,float radius)
    {
        var obj=new GameObject(name+" Wheel Physics");
        Undo.RegisterCreatedObjectUndo(obj,"Create wheel physics");
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition=position;
        var wheel=obj.AddComponent<WheelCollider>();
        wheel.radius=radius;
        wheel.mass=30f;
        wheel.suspensionDistance=.22f;
        var spring=wheel.suspensionSpring;
        spring.spring=38000f;
        spring.damper=4800f;
        spring.targetPosition=.5f;
        wheel.suspensionSpring=spring;
        return wheel;
    }
}
#endif
