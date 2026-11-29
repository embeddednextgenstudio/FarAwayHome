using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.FPS.Gameplay;
using FarAwayHome.Gameplay;
using System.Collections.Generic;

namespace FAH.Racing
{
 [DefaultExecutionOrder(-100)]
 public sealed partial class HyperRace : MonoBehaviour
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
  bool oldCursor, dialogue, racing, results, ready;
  int selected, menuFocus, pendingSelection = -1;
  const int StartRow = 2, CloseRow = 3;
  GUIStyle menuButton, focusedMenuButton;
  float startTime;
  bool introPlaying, watchedIntro;
  string notice="";
  class Circuit { public string name; public Vector3[] p=new Vector3[N]; public float[] d=new float[N+1]; }
  class Racer { public Transform craft; public string name; public float distance,speed,lane,finish=-1; public int gates; public float bank, energy=1f, splitAt, lastSplit, bestSplit; public bool boosting; }
  public static bool CapturesInput {get;private set;}
  [SerializeField] GameObject bakedWorld;
  [SerializeField] Transform bakedDesk;
  void Start()
  {
   registrar=FindRegistrar(gameObject.scene);
   if(registrar && bakedWorld && bakedDesk){world=bakedWorld;desk=registrar;for(int i=0;i<2;i++) InitializeCircuit(i);ready=true;}
   else if(bakedWorld && bakedDesk){world=bakedWorld;desk=bakedDesk;for(int i=0;i<2;i++) InitializeCircuit(i);ready=true;}
   else if (!BuildAtRegistrar())
   {
    Debug.LogWarning("Hyper Racing: no venue registrar or baked infrastructure was found.", this);
    return;
   }
   UpgradeRacePresentation();
   SetCircuitVisibility(false);
   CreateEntranceMarker();
   RegisterMapLocation();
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
   return actor && !actor.IsDead && !actor.IsSwimming &&
    Vector3.Distance(actor.transform.position, entryMarker ? entryMarker.position : desk.position-Vector3.forward*2f)<=entryRadius;
  }
  void OpenDialogue(PlayerCharacterController actor)
  {
   var input=actor.GetComponent<PlayerInputHandler>();
   if(!input || !input.CanProcessInput() || input.ActivityCapturesInput)return;
   player=actor;oldLock=Cursor.lockState;oldCursor=Cursor.visible;dialogue=true;CapturesInput=true;
   menuFocus=StartRow;pendingSelection=-1;notice="";
   Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
  }
  void CloseDialogue(){dialogue=false;pendingSelection=-1;CapturesInput=false;Cursor.lockState=oldLock;Cursor.visible=oldCursor;player=null;}
  void Begin(PlayerCharacterController actor)
  {
   var view = actor ? actor.PlayerCamera : null;
   if (!actor || !actor.isActiveAndEnabled || !view || !view.isActiveAndEnabled)
   {
    notice="The race could not take control of the player camera. Close registration and try again.";
    return;
   }
   if (!world || tracks[selected] == null)
   {
    notice="This track is unavailable. Select the other track or return to the city.";
    return;
   }
   var visual=hovercraftVisual?hovercraftVisual:Resources.Load<GameObject>("WorldAdditions/free-cyberpunk-hovercar");
   if(!SafeVisual(visual)){notice="The racing hovercraft could not be loaded.";return;}
   if(pilotVisuals!=null)foreach(var p in pilotVisuals)if(p && !SafeVisual(p)){notice="Pilot models must be visual-only.";return;}
   // Free registration until the ticket economy is ready.
   cockpit=false;notice="";
   if(!world.activeSelf)world.SetActive(true);
   SetCircuitVisibility(true);
   player=actor;previousCamera=view;vehicles=new GameObject("Hyper Racing | Active grid");vehicles.transform.SetParent(world.transform);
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
   cameraObject.tag="MainCamera";
   cameraObject.AddComponent<AudioListener>();
   dialogue=false;racing=true;results=false;player.gameObject.SetActive(false);
   Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
   UpdateRaceCamera(racers[0]);
   if (!watchedIntro)
   {
    introPlaying = AnimeStoryPlayback.TryPlay(gameObject.scene, "HyperRacingIntro", StartCountdown);
    watchedIntro = introPlaying;
   }
   if (!introPlaying) StartCountdown();
  }

  void StartCountdown()
  {
   introPlaying = false;
   if (!racing || !isActiveAndEnabled) return;
   startTime = Time.time+3f;
   StartRaceAudio();
  }
  int Segment(Circuit c,float distance)
  {float d=Mathf.Repeat(distance,c.d[N]);int i=0;while(i<N-1 && c.d[i+1]<=d)i++;return i;}
  void Place(Racer r)
  {
   var c=tracks[selected];int i=Segment(c,r.distance);float d=Mathf.Repeat(r.distance,c.d[N]);
   float t=(d-c.d[i])/(c.d[i+1]-c.d[i]);Vector3 f=(c.p[(i+1)%N]-c.p[i]).normalized;
   Vector3 right=Vector3.Cross(Vector3.up,f).normalized;
   r.craft.SetPositionAndRotation(Vector3.Lerp(c.p[i],c.p[(i+1)%N],t)+right*r.lane+Vector3.up*.85f,Quaternion.LookRotation(f)*Quaternion.Euler(0f,0f,r.bank));
  }
  void Update()
  {
   if(!ready)return;
   if (Time.unscaledTime >= nextMapCheck) { nextMapCheck = Time.unscaledTime + 2f; RegisterMapLocation(); }
   var k=Keyboard.current;var pad=Gamepad.current;
   bool cancel=k?.escapeKey.wasPressedThisFrame==true||pad?.buttonEast.wasPressedThisFrame==true;
   if (dialogue)
   {
    if (cancel) CloseDialogue();
    else UpdateRegistrarMenu(k, pad);
    return;
   }
   if(!racing){if((k?.rKey.wasPressedThisFrame==true||pad?.buttonNorth.wasPressedThisFrame==true) && Nearby(out var actor))OpenDialogue(actor);return;}
   if (introPlaying) return;
   if(k?.vKey.wasPressedThisFrame==true || pad?.rightStickButton.wasPressedThisFrame==true){cockpit=!cockpit;cameraReady=false;}
   if(cancel){Return();return;}
   if (results)
   {
    UpdateResultsMenu(k, pad);
    return;
   }
   if(Time.time<startTime || Time.timeScale<=0)return;
   var c=tracks[selected];float dt=Mathf.Min(.05f,Time.deltaTime);
   for(int i=0;i<racers.Count;i++)
   {
    var r=racers[i];if(r.finish>=0)continue;
    int previousLap = r.gates / Gates;
    if (i == 0) StepPlayerRace(r, c, k, pad, dt);
    else StepRival(r, i, dt);
    r.distance=Mathf.Min(c.d[N]*Laps,r.distance+r.speed*dt);
    while(r.gates<Gates*Laps && r.distance>=c.d[(r.gates+1)*(N/Gates)%N]+((r.gates+1)/Gates)*c.d[N])r.gates++;
    if(r.gates / Gates > previousLap) RecordSplit(r);
    if(r.gates==Gates*Laps){r.finish=Time.time-startTime;r.speed=0;r.boosting=false;}
    Place(r);
   }
   if(racers[0].finish>=0){results=true;menuFocus=0;pendingSelection=-1;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
  }
  void LateUpdate()
  {
   if(!raceCamera || racers.Count==0)return;
   UpdateRaceCamera(racers[0]);
  }
  int Rank(Racer p){int rank=1;foreach(var r in racers)if(r!=p && (p.finish>=0?r.finish>=0 && r.finish<p.finish:r.finish>=0 || r.distance>p.distance))rank++;return rank;}
  void OnGUI()
  {
   if(!ready || introPlaying)return;
   if(dialogue)
   {
    DrawRegistrarMenu();
    return;
   }
   if(!racing)
   {
    if(!FieldTerminal.CapturesInput && Nearby(out _))
     GUI.Box(new Rect(20,Screen.height-115,390,35),"R / Y · Hyper Racing electronic tickets");
    return;
   }
   if(racers.Count==0)return;var p=racers[0];
   GUILayout.BeginArea(new Rect(20,20,360,results?340:150),GUI.skin.box);
   GUILayout.Label(tracks[selected].name+" | HYPER RACING");
   GUILayout.Label(Time.time<startTime?"START IN "+Mathf.CeilToInt(startTime-Time.time):$"P{Rank(p)}/4 | Lap {Mathf.Min(Laps,p.gates/Gates+1)}/{Laps} | Checkpoint {p.gates}/{Gates*Laps}");
   GUILayout.Label($"{p.speed*3.6f:F0} km/h | {(p.finish>=0?p.finish:Mathf.Max(0,Time.time-startTime)):F1}s");
   if(results){foreach(var r in racers)GUILayout.Label($"P{Rank(r)} {r.name} — {(r.finish>=0?r.finish.ToString("F1")+"s":"DNF")}");if(GUILayout.Button("Race again",menuFocus==0?FocusedMenuButton:MenuButton))pendingSelection=0;if(GUILayout.Button("Return to city",menuFocus==1?FocusedMenuButton:MenuButton))pendingSelection=1;}
   else {GUILayout.Label("W / RT accelerate · A/D / stick steer · Shift / RB boost\nSpace / LT brake · Esc / B return\nV / R3 camera");if(p.finish>=0)GUILayout.Label("Finished — waiting for opponents");}
   GUILayout.EndArea();
   if(!results && Event.current.type==EventType.Repaint)DrawRaceInstrumentation(tracks[selected],p);
  }
  GUIStyle MenuButton => menuButton ??= new GUIStyle(GUI.skin.button) {fontSize=16};
  GUIStyle FocusedMenuButton
  {
   get
   {
    if (focusedMenuButton != null) return focusedMenuButton;
    focusedMenuButton = new GUIStyle(MenuButton) {fontStyle=FontStyle.Bold};
    Color highlight = new(.32f,.95f,1f);
    focusedMenuButton.normal.textColor = highlight;
    focusedMenuButton.hover.textColor = highlight;
    focusedMenuButton.active.textColor = highlight;
    return focusedMenuButton;
   }
  }

  void DrawRegistrarMenu()
  {
   int depth = GUI.depth;
   GUI.depth = -50;
   float width = Mathf.Min(420f, Screen.width - 24f);
   var panel = new Rect((Screen.width-width)*.5f, (Screen.height-306f)*.5f, width, 306f);
   GUI.Box(panel, "HYPER RACING");
   float x = panel.x+18f;
   float w = panel.width-36f;
   GUI.Label(new Rect(x,panel.y+31f,w,24f), "Choose a circuit · Free entry");
   for (int i = 0; i < tracks.Length; i++)
    DrawMenuButton(new Rect(x,panel.y+60f+43f*i,w,37f), i, tracks[i].name + (i==selected?"  ✓":""));
   DrawMenuButton(new Rect(x,panel.y+155f,w,43f), StartRow, "Start race");
   DrawMenuButton(new Rect(x,panel.y+204f,w,34f), CloseRow, "Close");
   GUI.Label(new Rect(x,panel.y+243f,w,22f), "D-pad / stick to move   ·   A to select   ·   B to close");
   GUI.Label(new Rect(x,panel.y+266f,w,38f), notice);
   GUI.depth = depth;
  }

  void DrawMenuButton(Rect rect, int row, string label)
  {
   if (GUI.Button(rect, (row==menuFocus?"›  ":"")+label, row==menuFocus?FocusedMenuButton:MenuButton))
    pendingSelection=row;
  }

  int ReadMenuSelection(Keyboard keys, Gamepad pad, int rows)
  {
   bool up = keys?.upArrowKey.wasPressedThisFrame==true ||
    (pad != null && (pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame));
   bool down = keys?.downArrowKey.wasPressedThisFrame==true ||
    (pad != null && (pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame));
   if (up != down)
   {
    menuFocus=(menuFocus+(up?rows-1:1))%rows;
    InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
   }
   int choice = pendingSelection;
   pendingSelection=-1;
   if (choice>=0) return choice;
   return pad?.buttonSouth.wasPressedThisFrame==true || keys?.enterKey.wasPressedThisFrame==true ? menuFocus : -1;
  }

  void UpdateRegistrarMenu(Keyboard keys, Gamepad pad)
  {
   int choice=ReadMenuSelection(keys,pad,4);
   if (choice<0) return;
   if (choice==CloseRow) { InterfaceAudio.Play(InterfaceAudio.Cue.Close);CloseDialogue();return; }
   InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
   if (choice==StartRow) Begin(player);
   else if(choice>=0 && choice<tracks.Length) { selected=choice;menuFocus=StartRow;notice=""; }
  }

  void UpdateResultsMenu(Keyboard keys, Gamepad pad)
  {
   int choice=pendingSelection;
   pendingSelection=-1;
   if(choice<0)
   {
    if(keys?.upArrowKey.wasPressedThisFrame==true || keys?.downArrowKey.wasPressedThisFrame==true || pad?.dpad.up.wasPressedThisFrame==true || pad?.dpad.down.wasPressedThisFrame==true || pad?.leftStick.up.wasPressedThisFrame==true || pad?.leftStick.down.wasPressedThisFrame==true)menuFocus=1-menuFocus;
    if(keys?.enterKey.wasPressedThisFrame==true || keys?.numpadEnterKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true)choice=menuFocus;
   }
   if (choice<0) return;
   InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
   if (choice==0) Restart();
   else Return();
  }

  void Restart(){foreach(var r in racers){r.distance=r.speed=0;r.gates=0;r.finish=-1;r.energy=1f;r.bank=r.splitAt=r.lastSplit=r.bestSplit=0f;r.boosting=false;Place(r);}results=false;pendingSelection=-1;cameraReady=false;startTime=Time.time+3;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
  void Return()
  {
   if(!racing)return;racing=false;results=false;SetCircuitVisibility(false);
   if (introPlaying)
   {
    introPlaying = false;
    AnimeStoryPlayback.Cancel(StartCountdown);
   }
   if(raceCamera)
   {
    raceCamera.enabled=false;
    if(raceCamera.TryGetComponent<AudioListener>(out var listener))listener.enabled=false;
   }
   if(vehicles)Destroy(vehicles);racers.Clear();
   if(player)player.gameObject.SetActive(true);
   if(previousCamera)previousCamera.enabled=true;
   player=null;raceCamera=null;previousCamera=null;raceMotor=null;cameraReady=false;CapturesInput=false;Cursor.lockState=oldLock;Cursor.visible=oldCursor;
  }
  void OnDisable(){if(dialogue)CloseDialogue();Return();}
  void OnDestroy(){RemoveMapLocation();if(entryMarker)Destroy(entryMarker.gameObject);if(world && world!=bakedWorld)Destroy(world);foreach(var m in meshes)if(m)Destroy(m);foreach(var m in materials)if(m)Destroy(m);}
 }
}
