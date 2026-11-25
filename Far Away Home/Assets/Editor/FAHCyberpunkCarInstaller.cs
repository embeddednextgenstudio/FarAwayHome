#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class FAHCyberpunkCarInstaller : EditorWindow
{
    GameObject model;
    float yaw, wheelbase=2.65f, track=1.65f, radius=.36f;
    [MenuItem("Tools/Far Away Home/Vehicles/Make Cyberpunk Car Drivable")]
    static void Open()
    {
        var window=GetWindow<FAHCyberpunkCarInstaller>("Cyberpunk Car");
        window.model=Selection.activeGameObject;
    }
    void OnGUI()
    {
        EditorGUILayout.HelpBox("Select the Cyberpunk_Car scene instance. The existing model stays in place under a new physics root. Adjust heading and wheel dimensions to match the model.",MessageType.Info);
        model=(GameObject)EditorGUILayout.ObjectField("Scene car",model,typeof(GameObject),true);
        yaw=EditorGUILayout.FloatField("Model heading correction",yaw);
        wheelbase=EditorGUILayout.FloatField("Wheelbase",wheelbase);
        track=EditorGUILayout.FloatField("Track width",track);
        radius=EditorGUILayout.FloatField("Wheel radius",radius);
        if(GUILayout.Button("Convert selected car")) Install();
    }
    void Install()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || !model || !model.scene.IsValid() || !model.scene.isLoaded ||
            EditorUtility.IsPersistent(model) || wheelbase<1 || track<.8f || radius<.15f) return;
        if(model.GetComponentInParent<FAHPhoenixGTController>() || model.GetComponentInChildren<Rigidbody>(true))
        { EditorUtility.DisplayDialog("Already configured","Select an unconfigured visual-only car.","OK"); return; }
        var renderers=model.GetComponentsInChildren<Renderer>(true);
        if(renderers.Length==0) return;
        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Make Cyberpunk Car Drivable");
        var root=new GameObject("FAH Cyberpunk Car - Playable");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,model.scene);
        Undo.RegisterCreatedObjectUndo(root,"Create vehicle root");
        root.transform.SetPositionAndRotation(model.transform.position,model.transform.rotation*Quaternion.Euler(0,yaw,0));
        Undo.SetTransformParent(model.transform,root.transform,"Preserve imported car model");
        var bounds=new Bounds(root.transform.InverseTransformPoint(renderers[0].bounds.center),Vector3.zero);
        foreach(var renderer in renderers)
        {
            var b=renderer.bounds;
            for(int i=0;i<8;i++)
                bounds.Encapsulate(root.transform.InverseTransformPoint(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
        }
        foreach(var col in model.GetComponentsInChildren<Collider>(true))
        { Undo.RecordObject(col,"Disable visual collider"); col.enabled=false; }
        var chassis=Undo.AddComponent<BoxCollider>(root);
        chassis.center=new Vector3(bounds.center.x,bounds.min.y+bounds.size.y*.62f,bounds.center.z);
        chassis.size=new Vector3(bounds.size.x*.88f,bounds.size.y*.65f,bounds.size.z*.88f);
        var body=Undo.AddComponent<Rigidbody>(root);
        body.mass=1450; body.interpolation=RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        var drive=Undo.AddComponent<FAHPhoenixGTController>(root);
        float y=bounds.min.y+radius+.11f;
        float z=bounds.center.z;
        float x=bounds.center.x;
        drive.FrontLeft=Wheel(root.transform,"Front left",new Vector3(x-track/2,y,z+wheelbase/2));
        drive.FrontRight=Wheel(root.transform,"Front right",new Vector3(x+track/2,y,z+wheelbase/2));
        drive.RearLeft=Wheel(root.transform,"Rear left",new Vector3(x-track/2,y,z-wheelbase/2));
        drive.RearRight=Wheel(root.transform,"Rear right",new Vector3(x+track/2,y,z-wheelbase/2));
        drive.ExitPoint=Point(root.transform,"Driver exit",new Vector3(bounds.min.x-1f,bounds.min.y+.5f,z));
        drive.EnterDistance=Mathf.Max(3.5f,bounds.size.z*.7f);
        var cameraPoint=Point(root.transform,"Cyberpunk chase camera",new Vector3(0,bounds.max.y+1.4f,-7.5f));
        var camera=Undo.AddComponent<Camera>(cameraPoint.gameObject);
        camera.enabled=false; camera.fieldOfView=70;
        var listener=Undo.AddComponent<AudioListener>(cameraPoint.gameObject); listener.enabled=false;
        drive.ChaseCamera=camera;
        var orbit=Undo.AddComponent<MarsRoverOrbitCamera>(cameraPoint.gameObject);
        orbit.Target=root.transform; orbit.Distance=7.5f; orbit.Height=1.4f; orbit.FollowVehicleHeading=true; orbit.enabled=false;
        EditorSceneManager.MarkSceneDirty(root.scene);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject=root;
        EditorUtility.DisplayDialog("Car converted","Inspect wheel collider alignment and ground clearance, then save the scene. E enters/exits, WASD drives, Shift brakes and Space handbrakes. The imported model has combined body/wheel meshes, so wheel visuals are static.","OK");
    }
    static Transform Point(Transform parent,string name,Vector3 position)
    {
        var go=new GameObject(name); Undo.RegisterCreatedObjectUndo(go,"Create vehicle point");
        go.transform.SetParent(parent,false); go.transform.localPosition=position; return go.transform;
    }
    WheelCollider Wheel(Transform parent,string name,Vector3 position)
    {
        var wheel=Undo.AddComponent<WheelCollider>(Point(parent,name,position).gameObject);
        wheel.radius=radius; wheel.mass=30; wheel.suspensionDistance=.22f;
        var spring=wheel.suspensionSpring; spring.spring=38000; spring.damper=4800; spring.targetPosition=.5f;
        wheel.suspensionSpring=spring; return wheel;
    }
}
#endif
