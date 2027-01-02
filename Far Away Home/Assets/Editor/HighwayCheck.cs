using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
[InitializeOnLoad]
public static class HighwayCheck
{
    const string SessionKey="HighwayCheck";
    const string Log="Logs/highway-qa.txt";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static double start;
    static int stage;
    static int frame;
    static float next;
    static Keyboard keyboard;
    static MonoBehaviour highway;
    static object Get(object obj,string key) => obj.GetType().GetField(key,Flags).GetValue(obj);
    static void Say(string s) => File.AppendAllText(Log,s+"\n");
    static HighwayCheck()
    {
        if (SessionState.GetBool(SessionKey,false)) EditorApplication.update+=Tick;
    }
    [MenuItem("Tools/Highway Playtest")]
    public static void Begin()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorSceneManager.GetActiveScene().isDirty) return;
        SessionState.SetString(SessionKey+"Scene",EditorSceneManager.GetActiveScene().path);
        File.WriteAllText(Log,"Opening Main_Scene\n");
        SessionState.SetBool(SessionKey,true);
        if (!Application.isBatchMode) { stage=0; start=0;frame=-1;next=0;EditorApplication.update+=Tick; }
        EditorSceneManager.OpenScene("Assets/Main_Scene.unity");
        EditorApplication.isPlaying=true;
    }
    static void Stop()
    {
        SessionState.SetBool(SessionKey,false);
        EditorApplication.update-=Tick;
        EditorApplication.isPlaying=false;
        if(Application.isBatchMode) EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
        else EditorApplication.playModeStateChanged+=Restore;
    }
    static void Restore(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredEditMode)return;
        EditorApplication.playModeStateChanged-=Restore;
        var scene=SessionState.GetString(SessionKey+"Scene","");
        if (!string.IsNullOrEmpty(scene)) EditorSceneManager.OpenScene(scene);
    }
    static void Press(Key key) => InputSystem.QueueStateEvent(keyboard,key==Key.None ? new KeyboardState() : new KeyboardState(key));
    static void Tick()
    {
        if(!EditorApplication.isPlaying) return;
        try {
            if(start==0) start=EditorApplication.timeSinceStartup;
            if(EditorApplication.timeSinceStartup-start>150){Say("Timeout "+stage);Stop();return;}
            if(frame==Time.frameCount || Time.time<next)return;
            frame=Time.frameCount;
            if(stage==0)
            {
                var session=UnityEngine.Object.FindObjectsByType<MonoBehaviour>().FirstOrDefault(c=>c.GetType().Name=="FreeRoamSession");
                if(!session)return;
                session.GetType().GetField("saveReadOnly",Flags).SetValue(session,true);
                highway=session.GetComponentsInChildren<MonoBehaviour>().FirstOrDefault(c=>c.GetType().Name=="FAHMegaHighway");
                if(!highway)return;
                keyboard=Keyboard.current??InputSystem.AddDevice<Keyboard>();
                Say("Highway active "+SystemInfo.graphicsDeviceName);
                stage++;
            }
            if (stage==1)
            {
                var routes=(System.Collections.IList)Get(highway,"routes");
                if(routes.Count<9 || ((System.Collections.IList)Get(highway,"serviceBays")).Count<3)return;
                var viewer=(Transform)Get(highway,"viewer");
                var ring=routes[0];
                var pts=(System.Collections.Generic.List<Vector3>)Get(ring,"points");
                Say("Routes "+routes.Count+" ring "+pts.Count+" traffic parts "+((System.Collections.IList)Get(highway,"parts")).Count);
                var fail=0;var free=0;var tunnels=0;var reported=0;
                foreach(var route in routes)
                {
                    var path=(System.Collections.Generic.List<Vector3>)Get(route,"points");
                    Say("Route "+routes.IndexOf(route)+" "+path[0]+" to "+path.Last()+" flight "+Get(route,"flightStart")+".."+Get(route,"flightEnd")+" / "+path.Count);
                    var lanes=(int)Get(route,"lanes");
                    for(int i=1;i<path.Count-1;i++)
                    {
                        if(i>=(int)Get(route,"flightStart")&&i<(int)Get(route,"flightEnd"))continue;
                        var p=path[i];
                        var side=Vector3.Cross(Vector3.up,path[i+1]-path[i-1]).normalized;
                        foreach(int lane in new[]{-1,1})
                        {
                            var at=p+side*(lanes-.5f)*3.65f*lane;
                            var hits=Physics.OverlapBox(at+Vector3.up*2.35f,new Vector3(.65f,1.8f,.65f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
                            var obstacle=hits.FirstOrDefault(c=>!c.attachedRigidbody && c.name!="Expressway · deck");
                            if(obstacle){fail++;if(reported++<15)Say("Blocked "+routes.IndexOf(route)+" "+at+" "+obstacle.name);}
                            else free++;
                            if(Physics.Raycast(at+Vector3.up*2f,Vector3.up,out var ceiling,14f,~0,QueryTriggerInteraction.Ignore)&&ceiling.distance>3f)tunnels++;
                        }
                    }
                }
                Say("Lane samples clear "+free+" blocked "+fail+" under roof "+tunnels);
                var point=pts.First(p=>p.x>278 && p.x<290);
                var cc=viewer.GetComponent<CharacterController>();cc.enabled=false;
                viewer.SetPositionAndRotation(point+Vector3.up*.15f,Quaternion.LookRotation(Vector3.right));cc.enabled=true;
                Physics.SyncTransforms();
                Say("Player "+viewer.position+" active "+viewer.gameObject.activeInHierarchy);
                stage++;return;
            }
            if(stage==2){Press(Key.F5);stage++;return;}
            if(stage==3){Press(Key.None);Say("Called car "+Get(highway,"personalCar")+" F5 "+keyboard.f5Key.wasPressedThisFrame+" at "+Time.time);stage++;next=Time.time+1.4f;return;}
            if(stage==4){Press(Key.F10);stage++;return;}
            if(stage==5){Press(Key.None);Say("Called hover "+Get(highway,"personalCraft")+" F10 "+keyboard.f10Key.wasPressedThisFrame);stage++;next=Time.time+1f;return;}
            if(stage==6)
            {
                Say("Proxies "+((System.Collections.IList)Get(highway,"nearby")).Count);
                Say("Player "+((Transform)Get(highway,"viewer")).position);
                var car=Get(highway,"personalCar") as MonoBehaviour;
                if(car)
                {
                    var viewer=(Transform)Get(highway,"viewer");
                    var cc=viewer.GetComponent<CharacterController>();cc.enabled=false;
                    viewer.SetPositionAndRotation(car.transform.position-car.transform.right*2.35f,Quaternion.LookRotation(car.transform.right));cc.enabled=true;
                    Physics.SyncTransforms();
                    next=Time.time+.35f;
                    stage++;return;
                }
                Stop();
            }
            if(stage==7)
            {
                var car=Get(highway,"personalCar") as MonoBehaviour;
                var args=new object[]{null};
                var can=car.GetType().GetMethod("CanTakeCar",Flags).Invoke(car,args);
                var viewer=(Transform)Get(highway,"viewer");
                Say("Boarding allowed "+can+" input "+Cursor.lockState+" player "+viewer.position+" car "+car.transform.position);
                Say("NPC drivers "+UnityEngine.Object.FindObjectsByType<MonoBehaviour>().Count(c=>c.GetType().Name=="TrafficDriver"));
                Press(Key.E);stage++;return;
            }
            if(stage==8){Press(Key.None);stage++;next=Time.time+1.5f;return;}
            if(stage==9)
            {
                var car=Get(highway,"personalCar") as MonoBehaviour;
                Say("Driver "+Get(car,"controllingPlayer")+" takeover "+Get(car,"takeover"));
                Press(Key.PageUp);stage++;next=Time.time+1.2f;return;
            }
            if(stage==10)
            {
                Press(Key.None);Say("Car in flight "+((MonoBehaviour)Get(highway,"personalCar")).transform.position);
                var fleet=(Mesh[])Get(highway,"fleet");
                Say("Bus triangles "+fleet[0].triangles.Length/3+" ambulance "+fleet[2].triangles.Length/3);
                Stop();
            }
        }catch(Exception e){Say(e.ToString());Stop();}
    }
}

