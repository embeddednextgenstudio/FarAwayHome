using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.FPS.Gameplay;
using System.Collections.Generic;

namespace FAH.Racing
{
 public sealed class HyperRace : MonoBehaviour
 {
  public GameObject hovercraftVisual;
  public GameObject[] pilotVisuals;
  public GameObject receptionistVisual;
  public Vector3 center = new Vector3(110, 100, -155);
  public Vector3 buildingOffset;
  public float entryRadius=3f;
  const int N=128, Laps=3, Gates=8;
  const float Width=18;
  readonly List<Mesh> meshes=new();
  readonly List<Material> materials=new();
  readonly List<Racer> racers=new();
  readonly Circuit[] tracks=new Circuit[2];
  GameObject world, vehicles;
  Transform desk;
  Camera raceCamera, previousCamera;
  PlayerCharacterController player;
  CursorLockMode oldLock;
  bool oldCursor, dialogue, choosing, racing, results, ready;
  int selected;
  float startTime;
  string notice="";
  class Circuit { public string name; public Vector3[] p=new Vector3[N]; public float[] d=new float[N+1]; }
  class Racer { public Transform craft; public string name; public float distance,speed,lane,finish=-1; public int gates; }
  public static bool CapturesInput {get;private set;}
  [SerializeField] GameObject bakedWorld;
  [SerializeField] Transform bakedDesk;
  void Start()
  {
   if(bakedWorld && bakedDesk){world=bakedWorld;desk=bakedDesk;for(int i=0;i<2;i++) InitializeCircuit(i);ready=true;return;}
   Debug.LogWarning("Hyper Racing: use the World Builder to bake infrastructure before playing.");
  }
  public void BuildWorld()
  {
   if(gameObject.scene.name!="Main_Scene") return;
   if(FindObjectsByType<HyperRace>(FindObjectsSortMode.None).Length>1){Debug.LogWarning("Use one HyperRace component in Main_Scene.");return;}
   var shader=Shader.Find("Universal Render Pipeline/Lit");
   if(!shader){Debug.LogError("Hyper Racing: URP Lit unavailable.");return;}
   Vector3 origin=transform.position+buildingOffset;
   // Placement is deliberately opt-in; reject occupied footprint before building.
   if(!Physics.Raycast(origin+Vector3.up*3,Vector3.down,out var ground,8,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
   {Debug.LogWarning("Hyper Racing: place entrance on clear ground.");return;}
   origin.y=ground.point.y;
   if(Physics.CheckBox(origin+new Vector3(0,2.6f,4),new Vector3(6,2.4f,5.8f),Quaternion.identity,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
   {Debug.LogWarning("Hyper Racing: building footprint occupied.");return;}
   world=new GameObject("HYPER RACING | City infrastructure");
   SceneManager.MoveGameObjectToScene(world,gameObject.scene);
   var dark=Mat(shader,new Color(.12f,.16f,.22f));
   var metal=Mat(shader,new Color(.34f,.39f,.46f));
   var cyan=Mat(shader,new Color(.12f,.85f,1));
   var amber=Mat(shader,new Color(1,.55f,.12f));
   Box("Floor",origin+new Vector3(0,-.12f,4),new Vector3(12,.24f,12),dark);
   Box("Roof",origin+new Vector3(0,5,4),new Vector3(12,.4f,12),metal);
   Box("Back wall",origin+new Vector3(0,2.5f,10),new Vector3(12,5,.35f),metal);
   foreach(int side in new[]{-1,1})
   {
    Box("Side wall",origin+new Vector3(side*6,2.5f,4),new Vector3(.35f,5,12),metal);
    Box("Entrance wing",origin+new Vector3(side*4,2.5f,-2),new Vector3(4,5,.35f),metal);
    Box("Entrance light",origin+new Vector3(side*2,2.5f,-2.25f),new Vector3(.18f,5,.2f),cyan);
   }
   Box("Reception counter",origin+new Vector3(0,.55f,6),new Vector3(4,1.1f,1),dark);
   Label("HYPER RACING",origin+new Vector3(0,4.4f,-2.3f),.42f);
   Label("RACE REGISTRATION • FREE ENTRY",origin+new Vector3(0,2.7f,7),.16f);
   desk=new GameObject("Race registrar").transform;desk.SetParent(world.transform);desk.position=origin+new Vector3(0,0,7.2f);
   if(SafeVisual(receptionistVisual)) Instantiate(receptionistVisual,desk,false);
   else {Box("Registrar body",desk.position+Vector3.up*.85f,new Vector3(.55f,1.2f,.4f),cyan);Box("Registrar head",desk.position+Vector3.up*1.65f,new Vector3(.35f,.35f,.35f),metal);}
   for(int i=0;i<2;i++) BuildCircuit(i,dark,cyan,amber);
   bakedWorld=world;bakedDesk=desk;
   ready=true;
  }
  Material Mat(Shader shader,Color color){var m=new Material(shader){color=color};materials.Add(m);return m;}
  void Box(string name,Vector3 pos,Vector3 size,Material mat)
  {
   var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=name;o.transform.SetParent(world.transform);o.transform.position=pos;o.transform.localScale=size;o.GetComponent<Renderer>().sharedMaterial=mat;
  }
  void Label(string value,Vector3 pos,float size)
  {
   var o=new GameObject(value);o.transform.SetParent(world.transform);o.transform.position=pos;
   var t=o.AddComponent<TextMesh>();t.text=value;t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;t.characterSize=size;t.fontSize=64;t.color=Color.cyan;
  }
  void InitializeCircuit(int index)
  {
   var c=new Circuit{name=index==0?"Helix Skyline":"Mars Apex"};tracks[index]=c;
   for(int i=0;i<N;i++)
   {
    float a=i*2*Mathf.PI/N;
    float r=(index==0?105:155)+(index==0?12:23)*Mathf.Cos(3*a);
    c.p[i]=center+new Vector3(Mathf.Cos(a)*r, index*35+7*Mathf.Sin(2*a),Mathf.Sin(a)*r*.75f);
   }
   for(int i=0;i<N;i++)c.d[i+1]=c.d[i]+Vector3.Distance(c.p[i],c.p[(i+1)%N]);
  }
  void BuildCircuit(int index,Material road,Material rail,Material mark)
  {
   InitializeCircuit(index);var c=tracks[index];
   var batches=new List<CombineInstance>[3]{new(),new(),new()};
   var cube=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
   for(int i=0;i<N;i++)
   {
    Vector3 a=c.p[i],b=c.p[(i+1)%N],f=(b-a).normalized,right=Vector3.Cross(Vector3.up,f).normalized;
    var rot=Quaternion.LookRotation(f);float len=Vector3.Distance(a,b);Vector3 mid=(a+b)*.5f;
    Add(batches[0],cube,mid-rot*Vector3.up*.5f,rot,new Vector3(Width+1,1,len+1));
    foreach(int side in new[]{-1,1})Add(batches[1],cube,mid+right*side*Width*.5f+Vector3.up*.65f,rot,new Vector3(.5f,1.5f,len+1));
    if(i%(N/Gates)==0)Add(batches[2],cube,mid+Vector3.up*.08f,rot,new Vector3(Width-1,.08f,1.5f));
   }
   Material[] mats={road,rail,mark};
   for(int i=0;i<3;i++)
   {
    var mesh=new Mesh{name=c.name+" "+i};mesh.CombineMeshes(batches[i].ToArray(),true,true);meshes.Add(mesh);
    var o=new GameObject(mesh.name);o.transform.SetParent(world.transform,false);o.AddComponent<MeshFilter>().sharedMesh=mesh;o.AddComponent<MeshRenderer>().sharedMaterial=mats[i];
    if(i<2)o.AddComponent<MeshCollider>().sharedMesh=mesh;
   }
  }
  static void Add(List<CombineInstance> list,Mesh mesh,Vector3 p,Quaternion q,Vector3 s)=>list.Add(new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(p,q,s)});
  static bool SafeVisual(GameObject o)=>o && o.GetComponentsInChildren<MonoBehaviour>(true).Length==0 && o.GetComponentsInChildren<Camera>(true).Length==0 && o.GetComponentsInChildren<Rigidbody>(true).Length==0 && o.GetComponentsInChildren<AudioListener>(true).Length==0;
  bool Nearby(out PlayerCharacterController actor)
  {
   actor=null;var cam=Camera.main;if(!ready || !cam || !desk)return false;
   actor=cam.GetComponentInParent<PlayerCharacterController>();
   return actor && !actor.IsDead && !actor.IsSwimming && Vector3.Distance(actor.transform.position,desk.position-Vector3.forward*2)<=entryRadius;
  }
  void OpenDialogue(PlayerCharacterController actor)
  {
   var input=actor.GetComponent<PlayerInputHandler>();
   if(!input || !input.CanProcessInput() || input.ActivityCapturesInput)return;
   player=actor;oldLock=Cursor.lockState;oldCursor=Cursor.visible;dialogue=true;CapturesInput=true;
   Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
  }
  void CloseDialogue(){dialogue=false;choosing=false;CapturesInput=false;Cursor.lockState=oldLock;Cursor.visible=oldCursor;player=null;}
  void Begin()
  {
   if(!player || !Camera.main)return;
   var visual=hovercraftVisual?hovercraftVisual:Resources.Load<GameObject>("WorldAdditions/free-cyberpunk-hovercar");
   if(!SafeVisual(visual)){notice="Assign a mesh-only hovercraft visual in Inspector.";return;}
   if(pilotVisuals!=null)foreach(var p in pilotVisuals)if(p && !SafeVisual(p)){notice="Pilot models must be visual-only.";return;}
   previousCamera=Camera.main;vehicles=new GameObject("Hyper Racing | Active grid");vehicles.transform.SetParent(world.transform);
   string[] names={"Player","Main Ally","Asuna","Helix rival"};
   for(int i=0;i<4;i++)
   {
    var root=new GameObject(names[i]);root.transform.SetParent(vehicles.transform);
    var model=Instantiate(visual,root.transform,false);model.transform.localRotation=Quaternion.Euler(0,180,0);
    foreach(var col in model.GetComponentsInChildren<Collider>(true))col.enabled=false;
    if(pilotVisuals!=null && i<pilotVisuals.Length && pilotVisuals[i])
    {var p=Instantiate(pilotVisuals[i],root.transform,false);p.transform.localPosition=Vector3.up*.9f;foreach(var col in p.GetComponentsInChildren<Collider>(true))col.enabled=false;}
    var r=new Racer{craft=root.transform,name=names[i],lane=(i-1.5f)*4};racers.Add(r);Place(r);
   }
   var cameraObject=new GameObject("Hyper Racing camera");cameraObject.transform.SetParent(vehicles.transform);raceCamera=cameraObject.AddComponent<Camera>();raceCamera.fieldOfView=75;
   dialogue=false;choosing=false;racing=true;results=false;player.gameObject.SetActive(false);
   Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;startTime=Time.time+3;
  }
  int Segment(Circuit c,float distance)
  {float d=Mathf.Repeat(distance,c.d[N]);int i=0;while(i<N-1 && c.d[i+1]<=d)i++;return i;}
  void Place(Racer r)
  {
   var c=tracks[selected];int i=Segment(c,r.distance);float d=Mathf.Repeat(r.distance,c.d[N]);
   float t=(d-c.d[i])/(c.d[i+1]-c.d[i]);Vector3 f=(c.p[(i+1)%N]-c.p[i]).normalized;
   Vector3 right=Vector3.Cross(Vector3.up,f).normalized;
   r.craft.SetPositionAndRotation(Vector3.Lerp(c.p[i],c.p[(i+1)%N],t)+right*r.lane+Vector3.up*.85f,Quaternion.LookRotation(f));
  }
  void Update()
  {
   if(!ready)return;var k=Keyboard.current;if(k==null)return;
   if(dialogue){if(k.escapeKey.wasPressedThisFrame)CloseDialogue();return;}
   if(!racing){if(k.rKey.wasPressedThisFrame && Nearby(out var actor))OpenDialogue(actor);return;}
   if(k.escapeKey.wasPressedThisFrame){Return();return;}
   if(results || Time.time<startTime || Time.timeScale<=0)return;
   var c=tracks[selected];float dt=Time.deltaTime;
   for(int i=0;i<racers.Count;i++)
   {
    var r=racers[i];if(r.finish>=0)continue;
    float throttle=i==0?(k.wKey.isPressed&&!k.spaceKey.isPressed?1:0):1;
    if(i==0)r.lane=Mathf.Clamp(r.lane+((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0))*9*dt,-7,7);
    else r.lane=Mathf.MoveTowards(r.lane,(i-1.5f)*4+Mathf.Sin(Time.time*.7f+i),dt*2);
    float max=i==0?72:59+i*2+Mathf.Sin(Time.time+i)*5;
    r.speed=Mathf.MoveTowards(r.speed,max*throttle,dt*(throttle>0?25:38));
    r.distance=Mathf.Min(c.d[N]*Laps,r.distance+r.speed*dt);
    while(r.gates<Gates*Laps && r.distance>=c.d[(r.gates+1)*(N/Gates)%N]+((r.gates+1)/Gates)*c.d[N])r.gates++;
    if(r.gates==Gates*Laps){r.finish=Time.time-startTime;r.speed=0;}
    Place(r);
   }
   if(racers.TrueForAll(r=>r.finish>=0)){results=true;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
  }
  void LateUpdate(){if(!raceCamera || racers.Count==0)return;var t=racers[0].craft;raceCamera.transform.position=t.position-t.forward*12+Vector3.up*5;raceCamera.transform.LookAt(t.position+t.forward*8);}
  int Rank(Racer p){int rank=1;foreach(var r in racers)if(r!=p && (p.finish>=0?r.finish>=0 && r.finish<p.finish:r.finish>=0 || r.distance>p.distance))rank++;return rank;}
  void OnGUI()
  {
   if(!ready)return;
   if(dialogue)
   {
    GUILayout.BeginArea(new Rect(Screen.width*.5f-200,Screen.height*.5f-150,400,300),GUI.skin.box);
    GUILayout.Label("HYPER RACING — Registrar");GUILayout.Label("Welcome, pilot. All races are free.");
    if(choosing){for(int i=0;i<tracks.Length;i++)if(GUILayout.Button(tracks[i].name)){selected=i;choosing=false;}}
    else {GUILayout.Label("Selected: "+tracks[selected].name);if(GUILayout.Button("I want to race"))Begin();if(GUILayout.Button("Choose a race track"))choosing=true;}
    if(GUILayout.Button("Not right now"))CloseDialogue();GUILayout.Label(notice);GUILayout.EndArea();return;
   }
   if(!racing){if(Nearby(out _))GUI.Box(new Rect(20,Screen.height-115,350,35),"R · Talk to Hyper Racing registrar");return;}
   if(racers.Count==0)return;var p=racers[0];
   GUILayout.BeginArea(new Rect(20,20,360,results?280:150),GUI.skin.box);
   GUILayout.Label(tracks[selected].name+" | HYPER RACING");
   GUILayout.Label(Time.time<startTime?"START IN "+Mathf.CeilToInt(startTime-Time.time):$"P{Rank(p)}/4 | Lap {Mathf.Min(Laps,p.gates/Gates+1)}/{Laps} | Checkpoint {p.gates}/{Gates*Laps}");
   GUILayout.Label($"{p.speed*3.6f:F0} km/h | {(p.finish>=0?p.finish:Mathf.Max(0,Time.time-startTime)):F1}s");
   if(results){foreach(var r in racers)GUILayout.Label($"P{Rank(r)} {r.name} — {r.finish:F1}s");if(GUILayout.Button("Race again"))Restart();if(GUILayout.Button("Return to Hyper Racing"))Return();}
   else {GUILayout.Label("W accelerate • A/D steer • Space brake • Esc return");if(p.finish>=0)GUILayout.Label("Finished — waiting for opponents");}
   GUILayout.EndArea();
  }
  void Restart(){foreach(var r in racers){r.distance=r.speed=0;r.gates=0;r.finish=-1;Place(r);}results=false;startTime=Time.time+3;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
  void Return()
  {
   if(!racing)return;racing=false;results=false;
   if(raceCamera)raceCamera.enabled=false;if(vehicles)Destroy(vehicles);racers.Clear();
   if(player)player.gameObject.SetActive(true);
   if(previousCamera)previousCamera.enabled=true;
   player=null;raceCamera=null;previousCamera=null;CapturesInput=false;Cursor.lockState=oldLock;Cursor.visible=oldCursor;
  }
  void OnDisable(){if(dialogue)CloseDialogue();Return();}
  void OnDestroy(){if(world && world!=bakedWorld)Destroy(world);foreach(var m in meshes)if(m)Destroy(m);foreach(var m in materials)if(m)Destroy(m);}
 }
}
