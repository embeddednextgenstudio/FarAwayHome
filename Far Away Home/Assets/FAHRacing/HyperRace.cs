using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

namespace FAH.Racing
{
 // Standalone prototype: no changes to RPG actors, saves, or existing vehicle controllers.
 public sealed class HyperRace : MonoBehaviour
 {
  public GameObject hovercraftVisual;
  public GameObject[] pilotVisuals;
  public Vector3 center = new Vector3(0, 120, 0);
  const int N=120, Laps=3;
  const float Width=18f;
  readonly Vector3[] path=new Vector3[N];
  readonly float[] distances=new float[N+1];
  readonly List<Racer> racers=new List<Racer>();
  GameObject arena;
  Camera raceCamera;
  Camera previousCamera;
  Unity.FPS.Gameplay.PlayerCharacterController player;
  bool racing;
  public float entryRadius=5f;
  public Vector3 entryOffset=new Vector3(0,0,0);
  GameObject raceVehicles;
  bool previousCameraEnabled;
  float startTime;
  Material road, edge, boost;
  class Racer { public Transform craft; public string label; public float distance, speed, lane; public float finish=-1; }
  readonly List<Mesh> meshes=new List<Mesh>();
  bool attempted;
  void BuildTrack()
  {
   attempted=true;
   if(!hovercraftVisual) { Debug.LogWarning("Hyper Race: assign a visual-only hovercraft prefab."); return; }
   arena=new GameObject("Mars Hyper Racing Arena");
   for(int i=0;i<N;i++)
   {
    float a=i*Mathf.PI*2/N;
    float r=105+16*Mathf.Sin(3*a);
    path[i]=center+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);
   }
   for(int i=0;i<N;i++) distances[i+1]=distances[i]+Vector3.Distance(path[i],path[(i+1)%N]);
   var shader=Shader.Find("Universal Render Pipeline/Lit");
   if(!shader) { enabled=false; return; }
   road=new Material(shader){color=new Color(.12f,.16f,.22f)};
   edge=new Material(shader){color=new Color(.15f,.8f,1f)};
   boost=new Material(shader){color=new Color(1f,.48f,.08f)};
   var batches=new Dictionary<Material, List<CombineInstance>>();
   for(int i=0;i<N;i++)
   {
    Vector3 a=path[i], b=path[(i+1)%N], f=(b-a).normalized, right=Vector3.Cross(Vector3.up,f);
    float len=Vector3.Distance(a,b);
    Tile(batches,(a+b)*.5f-Vector3.up*.5f,new Vector3(Width+1,1,len+2),f,road);
    foreach(float side in new[]{-1f,1f})
     Tile(batches,(a+b)*.5f+right*side*Width*.5f,new Vector3(.45f,.7f,len+2),f,edge);
    if(IsBoost(i)) Tile(batches,(a+b)*.5f+Vector3.up*.03f,new Vector3(Width-2,.08f,len),f,boost);
   }
   foreach(var batch in batches)
   {
    var mesh=new Mesh { name="Hyperway combined geometry" };
    mesh.CombineMeshes(batch.Value.ToArray(),true,true);
    meshes.Add(mesh);
    var obj=new GameObject(batch.Key.name);
    obj.transform.SetParent(arena.transform,false);
    obj.AddComponent<MeshFilter>().sharedMesh=mesh;
    obj.AddComponent<MeshRenderer>().sharedMaterial=batch.Key;
   }
   }
  void BeginRace(Unity.FPS.Gameplay.PlayerCharacterController actor)
  {
   if(racing || !arena || !actor || !Camera.main) return;
   if(!SafeVisual(hovercraftVisual)) { Debug.LogWarning("Hyper Race requires a mesh-only hovercraft without scripts or cameras."); return; }
   if(pilotVisuals!=null) foreach(var visual in pilotVisuals) if(visual && !SafeVisual(visual)) { Debug.LogWarning("Hyper Race requires visual-only pilots."); return; }
   player=actor;
   previousCamera=Camera.main;
   previousCameraEnabled=previousCamera.enabled;
   raceVehicles=new GameObject("Race vehicles");
   raceVehicles.transform.SetParent(arena.transform);
   racing=true;
   string[] names={"Player","Main Ally","Asuna","Colony rival"};
   for(int i=0;i<names.Length;i++)
   {
    var craft=new GameObject(names[i]); craft.transform.SetParent(raceVehicles.transform);
    var visual=Instantiate(hovercraftVisual,craft.transform,false);
    // Visual-only prefab is required; disable colliders to avoid affecting the RPG world.
    foreach(var c in visual.GetComponentsInChildren<Collider>(true)) c.enabled=false;
    if(pilotVisuals!=null && i<pilotVisuals.Length && pilotVisuals[i])
    {
     var seat=Instantiate(pilotVisuals[i],craft.transform,false);
     seat.transform.localPosition=new Vector3(0,.8f,0);
     foreach(var c in seat.GetComponentsInChildren<Collider>(true)) c.enabled=false;
    }
    var racer=new Racer{craft=craft.transform,label=names[i],lane=(i-1.5f)*4f};
    racers.Add(racer); Place(racer);
   }
   player.gameObject.SetActive(false);
   var cam=new GameObject("Race Camera");cam.transform.SetParent(raceVehicles.transform);
   raceCamera=cam.AddComponent<Camera>();raceCamera.fieldOfView=75;
   startTime=Time.time+3;
  }
  static bool SafeVisual(GameObject obj) => obj && obj.GetComponentsInChildren<MonoBehaviour>(true).Length==0 && obj.GetComponentsInChildren<Camera>(true).Length==0 && obj.GetComponentsInChildren<AudioListener>(true).Length==0 && obj.GetComponentsInChildren<Rigidbody>(true).Length==0;
  bool IsBoost(int i)=>i%30>=8 && i%30<=10;
  void Tile(Dictionary<Material,List<CombineInstance>> batches,Vector3 pos,Vector3 scale,Vector3 forward,Material material)
  {
   if(!batches.TryGetValue(material,out var list)) batches[material]=list=new List<CombineInstance>();
   list.Add(new CombineInstance{mesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx"),transform=Matrix4x4.TRS(pos,Quaternion.LookRotation(forward),scale)});
  }
  int Segment(float distance)
  {
   float d=Mathf.Repeat(distance,distances[N]);int i=0;
   while(i<N-1 && distances[i+1]<=d)i++;return i;
  }
  void Place(Racer r)
  {
   float d=Mathf.Repeat(r.distance,distances[N]);int i=Segment(d);
   float t=(d-distances[i])/(distances[i+1]-distances[i]);
   Vector3 f=(path[(i+1)%N]-path[i]).normalized;
   Vector3 next=(path[(i+2)%N]-path[(i+1)%N]).normalized;
   Vector3 heading=Vector3.Slerp(f,next,t);
   r.craft.SetPositionAndRotation(Vector3.Lerp(path[i],path[(i+1)%N],t)+Vector3.Cross(Vector3.up,heading)*r.lane+Vector3.up*.8f,Quaternion.LookRotation(heading));
  }
  void Update()
  {
   var k=Keyboard.current;
   if(!racing)
   {
    if(!attempted && TryEntry(out _)) BuildTrack();
    if(k!=null && k.rKey.wasPressedThisFrame && TryEntry(out var actor)) BeginRace(actor);
    return;
   }
   if(racers.Count==0)return;
   if(k!=null && k.escapeKey.wasPressedThisFrame){EndRace();return;}
   if(Time.time<startTime)return;
   float dt=Time.deltaTime;
   for(int i=0;i<racers.Count;i++)
   {
    var r=racers[i];if(r.finish>=0)continue;
    bool player=i==0;
    float throttle=player?(k!=null && k.wKey.isPressed?1f:0f):1f;
    float steer=player && k!=null?(k.dKey.isPressed?1f:0f)-(k.aKey.isPressed?1f:0f):0;
    if(player)r.lane=Mathf.Clamp(r.lane+steer*9*dt,-Width*.43f,Width*.43f);
    else r.lane=Mathf.MoveTowards(r.lane,(i-1.5f)*4f+Mathf.Sin(Time.time*.6f+i)*1.3f,dt*2);
    float max=player?72:58+i*2+Mathf.Sin(Time.time*.8f+i)*5;
    if(IsBoost(Segment(r.distance)))max+=22;
    if(player && k!=null && k.spaceKey.isPressed)throttle=0;
    r.speed=Mathf.MoveTowards(r.speed,max*throttle,(throttle>0?25:38)*dt);
    r.distance+=r.speed*dt;
    if(r.distance>=distances[N]*Laps){r.distance=distances[N]*Laps;r.finish=Time.time-startTime;}
    Place(r);
   }
  }
  void LateUpdate()
  {
   if(!raceCamera || racers.Count==0)return;
   var t=racers[0].craft;
   raceCamera.transform.position=t.position-t.forward*11+Vector3.up*5;
   raceCamera.transform.LookAt(t.position+t.forward*8);
  }
  bool TryEntry(out Unity.FPS.Gameplay.PlayerCharacterController actor)
  {
   actor=null;
   var cam=Camera.main;
   if(!cam) return false;
   actor=cam.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>();
   return actor && actor.isActiveAndEnabled && Vector3.Distance(actor.transform.position,transform.position+entryOffset)<=entryRadius;
  }
  void OnGUI()
  {
   if(!racing)
   {
    if(arena && TryEntry(out _)) GUI.Box(new Rect(20,Screen.height-115,340,35),"R · Enter Mars Hyper Racing");
    return;
   }
   if(racers.Count==0)return;
   var p=racers[0];int rank=1;
   foreach(var r in racers)if(r!=p && (p.finish>=0?r.finish>=0 && r.finish<p.finish:r.distance>p.distance || r.finish>=0))rank++;
   string status=Time.time<startTime?Mathf.CeilToInt(startTime-Time.time).ToString():p.finish>=0?$"FINISH · {p.finish:F1}s":$"Lap {Mathf.Min(Laps,1+(int)(p.distance/distances[N]))}/{Laps} · {p.speed*3.6f:F0} km/h";
   GUI.Box(new Rect(20,20,360,100),$"MARS HYPER RACING\n{status} · P{rank}/{racers.Count}\nW accelerate · A/D lane · Space brake · Esc exit");
  }
  void EndRace()
  {
   if(!racing)return;
   racing=false;
   if(raceCamera)raceCamera.enabled=false;
   if(player)player.gameObject.SetActive(true);
   if(previousCamera)previousCamera.enabled=previousCameraEnabled;
   if(raceVehicles)Destroy(raceVehicles);
   racers.Clear();
   player=null; previousCamera=null; raceCamera=null;
  }
  void OnDisable()
  {
   EndRace();
   if(arena)Destroy(arena);
   foreach(var mesh in meshes) if(mesh) Destroy(mesh);
   meshes.Clear(); attempted=false; arena=null;
   if(road)Destroy(road);if(edge)Destroy(edge);if(boost)Destroy(boost);
   racers.Clear();
  }
 }
}
