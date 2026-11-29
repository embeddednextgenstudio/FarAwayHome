using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.AI;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay {
public sealed class GenesisLabMission : MonoBehaviour {
 public static bool Active {get;private set;}
 PlayerCharacterController player; FreeRoamSession session; MainHubFemaleSoldierCompanion ally;
 Vector3 origin,allyOrigin,camPos; Quaternion facing,allyFacing,camRot;
 Camera cam; GameObject weaponCamera; bool weaponVisible,allyEnabled,agentEnabled;
 NavMeshAgent agent; Transform scientist,gate; Animator scientistAnimator;
 readonly List<Health> enemies=new(); readonly List<Material> materials=new();
 readonly List<Transform> creatures=new(); readonly List<float> attacks=new();
 Light alarm; float start; int phase;
 int sector; Transform[] doors=new Transform[3], panels=new Transform[3];
 GameObject raptorPrefab; PenalColonyActor scientistMotion; float nextBind;
 static readonly string[] objectives={"Restore emergency power","Recover genetic research data","Override containment security","Clear final laboratory and rescue Dr. Voss"};
 float SectorCenter(int n)=>-132f+n*44f;
 Vector3 lab=new Vector3(1800,850,1800);
 static void LaunchFailure(FreeRoamSession session,string reason){
  Debug.LogWarning("[Genesis] "+reason);
  if(session)session.Notify(reason);
  var notice=new GameObject("Genesis launch notice").AddComponent<GenesisLabMission>();
  notice.launchError=reason;notice.errorUntil=Time.unscaledTime+12f;
 }
 string launchError;float errorUntil;
 public static void Launch(PlayerCharacterController p){
  var s=FindAnyObjectByType<FreeRoamSession>();
  if(Active){Debug.LogWarning("[Genesis] Mission already active.");return;}
  if(!s||!p||p.IsDead||!p.enabled||p.IsSwimming||p.PickupSeat||MarsInvasion.PresentationOwnsInput){LaunchFailure(s,"Genesis: return to normal on-foot free roam first.");return;}
  var prefab=Resources.Load<GameObject>("Genesis/Raptor");
  if(!Resources.Load<GameObject>("Genesis/Scientist")){LaunchFailure(s,"Genesis: scientist prefab missing. Select Dr. Voss and run Assign Genesis Scientist.");return;}
  if(!prefab){LaunchFailure(s,"Genesis: raptor prefab missing. Run Install Genesis Assets.");return;}
  MainHubFemaleSoldierCompanion companion=null;
  var owner=CompanionBedSleep.CommandOwner;
  if(owner)companion=owner.GetComponent<MainHubFemaleSoldierCompanion>();
  if(!EligibleAlly(companion)){
   companion=null;float nearest=float.PositiveInfinity;
   foreach(var candidate in FindObjectsByType<MainHubFemaleSoldierCompanion>(FindObjectsSortMode.None)){
    if(!EligibleAlly(candidate)||!candidate.enabled)continue;
    float distance=(candidate.transform.position-p.transform.position).sqrMagnitude;
    if(distance<nearest){nearest=distance;companion=candidate;}
   }
  }
  if(!EligibleAlly(companion)){LaunchFailure(s,"Genesis: select a living companion and command Follow.");return;}
  Debug.Log("[Genesis] Selected ally: "+companion.name+" (AI enabled: "+companion.enabled+")");
  if(!s.CanManageSaves){LaunchFailure(s,"Genesis: free roam session is not ready or save management is restricted.");return;}
  var m=new GameObject("Project Genesis laboratory").AddComponent<GenesisLabMission>();
  try{m.Begin(p,s,companion,prefab);Debug.Log("[Genesis] Laboratory initialized.");}
  catch(System.Exception ex){Debug.LogException(ex);m.Finish(false);LaunchFailure(s,"Genesis initialization failed: "+ex.Message);}
 }
 static bool EligibleAlly(MainHubFemaleSoldierCompanion candidate){
  if(!candidate||!candidate.gameObject.activeInHierarchy)return false;
  var health=candidate.GetComponent<Health>();return health&&health.CurrentHealth>0;
 }
 Material Mat(Color c,bool glow=false){var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.color=c;if(glow){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*3);}materials.Add(m);return m;}
 Transform Box(string name,Vector3 p,Vector3 size,Material m,bool solid=true){
  var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(transform,false);g.transform.localPosition=p;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=m;if(!solid)g.GetComponent<Collider>().enabled=false;return g.transform;
 }
 void Begin(PlayerCharacterController p,FreeRoamSession s,MainHubFemaleSoldierCompanion a,GameObject prefab){
  raptorPrefab=prefab;Active=true;player=p;session=s;ally=a;origin=p.transform.position;facing=p.transform.rotation;allyOrigin=a.transform.position;allyFacing=a.transform.rotation;
  transform.position=lab;
  var floor=Mat(new Color(.22f,.25f,.28f));var wall=Mat(new Color(.12f,.16f,.19f));var red=Mat(new Color(.9f,.04f,.02f),true);var cyan=Mat(new Color(.04f,.65f,.7f),true);
  Box("Lab floor",new Vector3(0,-.25f,0),new Vector3(24,.5f,44),floor);
  Box("Ceiling",new Vector3(0,6,0),new Vector3(24,.5f,44),wall);
  foreach(int side in new[]{-1,1}){
   Box("Containment wall",new Vector3(side*12,3,0),new Vector3(.5f,6,44),wall);
   if(side==1)Box("End wall",new Vector3(0,3,22),new Vector3(24,6,.5f),wall);
   for(int i=0;i<5;i++){
    float z=-16+i*8;
    Box("Research console",new Vector3(side*9,.65f,z),new Vector3(2,1.3f,2),floor);
    Box("Diagnostic display",new Vector3(side*9,1.45f,z),new Vector3(1.6f,.45f,.12f),cyan);
    Box("Emergency strip",new Vector3(side*11.6f,4.8f,z),new Vector3(.1f,.2f,3),red,false);
    var l=new GameObject("Lab overhead light").AddComponent<Light>();l.transform.SetParent(transform,false);l.transform.localPosition=new Vector3(side*5,5,z);l.type=LightType.Point;l.range=12;l.intensity=2;l.color=new Color(.65f,.82f,1);
   }
  }
  // Protected refuge at the far end, bars are physical until rescue.
  Box("Refuge back",new Vector3(0,2,21),new Vector3(8,4,.3f),wall);
  foreach(int side in new[]{-1,1})Box("Refuge side",new Vector3(side*4,2,18.5f),new Vector3(.3f,4,5),wall);
  gate=new GameObject("Locked refuge bars").transform;gate.SetParent(transform,false);
  for(int i=-8;i<=8;i++){var bar=Box("Steel bar",new Vector3(i*.47f,2,16),new Vector3(.13f,4,.13f),floor);bar.SetParent(gate,true);}
  gate.gameObject.SetActive(false);
  alarm=new GameObject("Containment alarm").AddComponent<Light>();alarm.transform.SetParent(transform,false);alarm.transform.localPosition=new Vector3(0,4,12);alarm.type=LightType.Point;alarm.color=Color.red;alarm.range=18;alarm.intensity=5;
  BuildWings(floor,wall,red,cyan);
  var model=Resources.Load<GameObject>("Genesis/Scientist");
  scientist=Instantiate(model,transform).transform;
  ResortHumanMotion.PrepareVisual(scientist.gameObject);
  foreach(var behaviour in scientist.GetComponentsInChildren<MonoBehaviour>(true)){
   if(behaviour is MarsUmaCivilian || behaviour is ResortHumanMotion || behaviour is PenalColonyActor){behaviour.enabled=false;Destroy(behaviour);}
  }
  scientistAnimator=scientist.GetComponentInChildren<Animator>();
  scientist.name="Dr. Elias Voss";scientist.localPosition=new Vector3(0,0,2);
  SpawnWave(1,0);
  cam=p.PlayerCamera;camPos=cam.transform.localPosition;camRot=cam.transform.localRotation;
  var wm=p.GetComponent<PlayerWeaponsManager>();weaponCamera=wm&&wm.WeaponCamera?wm.WeaponCamera.gameObject:null;weaponVisible=weaponCamera&&weaponCamera.activeSelf;if(weaponCamera)weaponCamera.SetActive(false);
  allyEnabled=a.enabled;a.enabled=false;agent=a.GetComponent<NavMeshAgent>();agentEnabled=agent&&agent.enabled;if(agent)agent.enabled=false;
  s.TravelOnMars(lab+new Vector3(0,.15f,-18),Quaternion.identity);a.transform.position=lab+new Vector3(2,.1f,-18);p.enabled=false;
  start=Time.time;phase=0;
 }
 void BuildWings(Material floor,Material wall,Material red,Material cyan){
  var glass=Mat(new Color(.12f,.32f,.35f));var steel=Mat(new Color(.32f,.36f,.39f));
  for(int n=0;n<3;n++){
   float z=SectorCenter(n);
   Box("Wing floor",new Vector3(0,-.25f,z),new Vector3(24,.5f,44),floor);
   Box("Wing ceiling",new Vector3(0,6,z),new Vector3(24,.5f,44),wall);
   foreach(int side in new[]{-1,1}){
    Box("Wing wall",new Vector3(side*12,3,z),new Vector3(.5f,6,44),wall);
    for(int j=0;j<4;j++){
     float at=z-16+j*10;
     Box("Structural rib",new Vector3(side*11.4f,3,at),new Vector3(.6f,6,.5f),steel);
     Box("Service conduit",new Vector3(side*11.2f,4.4f,at),new Vector3(.4f,.4f,9),steel,false);
     Box("Equipment cabinet",new Vector3(side*9,1.3f,at),new Vector3(2,2.6f,2),wall);
     Box("Status display",new Vector3(side*7.95f,1.7f,at),new Vector3(.1f,.45f,.8f),cyan,false);
     var l=new GameObject("Wing emergency light").AddComponent<Light>();l.transform.SetParent(transform,false);l.transform.localPosition=new Vector3(side*5,5,at);l.type=LightType.Point;l.range=13;l.intensity=2;l.color=n==0?new Color(1,.35f,.2f):new Color(.5f,.8f,1);
     if(n==1){Box("Incubation tank base",new Vector3(side*7,.3f,at+3),new Vector3(2,.6f,2),steel);Box("Genetic specimen chamber",new Vector3(side*7,1.8f,at+3),new Vector3(1.6f,2.5f,1.6f),glass);}
    }
    Box("Bulkhead",new Vector3(side*7.5f,3,z+22),new Vector3(9,6,.6f),wall);
   }
   doors[n]=Box("Locked security bulkhead "+(n+1),new Vector3(0,3,z+22),new Vector3(6,6,.55f),steel);
   panels[n]=Box(objectives[n],new Vector3(4,1.05f,z+16),new Vector3(1.2f,2.1f,.65f),red);
   Box("Terminal screen",new Vector3(4,1.7f,z+15.6f),new Vector3(.85f,.55f,.08f),cyan,false);
  }
  Box("Entry bulkhead",new Vector3(0,3,-154),new Vector3(24,6,.6f),wall);
 }
 void SpawnWave(int count,float center){
  for(int i=0;i<count;i++){
   var root=new GameObject("Escaped raptor "+(i+1));root.transform.SetParent(transform,false);root.transform.localPosition=new Vector3(count==1?0:(i%2==0?5:-5),0,center-7+(i/2)*6+(i%2)*2);
   var visual=Instantiate(raptorPrefab,root.transform);foreach(var b in visual.GetComponentsInChildren<MonoBehaviour>(true))b.enabled=false;
   foreach(var c in visual.GetComponentsInChildren<Collider>(true))c.enabled=false;
   foreach(var rb in visual.GetComponentsInChildren<Rigidbody>(true)){rb.isKinematic=true;rb.useGravity=false;}
   foreach(var anim in visual.GetComponentsInChildren<Animator>(true))anim.applyRootMotion=false;
   var col=root.AddComponent<CapsuleCollider>();col.height=2.2f;col.radius=.65f;col.center=Vector3.up*1.1f;
   var h=root.AddComponent<Health>();h.MaxHealth=100+sector*25;h.Restore(h.MaxHealth);root.AddComponent<Damageable>();
   var actor=root.AddComponent<Actor>();var pa=player.GetComponent<Actor>();actor.Affiliation=pa&&pa.Affiliation==1?2:1;
   var aim=new GameObject("Aim point").transform;aim.SetParent(root.transform,false);aim.localPosition=Vector3.up*1.2f;actor.AimPoint=aim;
   h.OnDie+=()=>{col.enabled=false;root.transform.rotation*=Quaternion.Euler(0,0,80);foreach(var anim in root.GetComponentsInChildren<Animator>())anim.enabled=false;};
   enemies.Add(h);creatures.Add(root.transform);attacks.Add(0);
  }
 }
 bool Interact()=>Keyboard.current?.eKey.wasPressedThisFrame==true||Gamepad.current?.buttonWest.wasPressedThisFrame==true;
 void UpdateScientist(){
  if(!scientistMotion&&Time.time>=nextBind){
   nextBind=Time.time+.5f;scientistAnimator=scientist.GetComponentInChildren<Animator>();
   var profile=Resources.Load<CityLocomotionProfile>("CityLocomotion");
   if(scientistAnimator&&scientistAnimator.avatar&&scientistAnimator.avatar.isValid&&profile&&profile.Idle&&profile.Walk){
    scientistMotion=scientist.gameObject.AddComponent<PenalColonyActor>();scientistMotion.Bind(scientistAnimator,profile.Idle,profile.Walk,null,true);
   }
  }
  if(scientistMotion)scientistMotion.SetLocomotion(phase==0&&Time.time-start<5?4.2f:0);
 }
 void Update(){
  if(launchError!=null){if(Time.unscaledTime>=errorUntil)Destroy(gameObject);return;}
  if(!player||player.IsDead){Finish(false);return;}
  if(Keyboard.current?.f8Key.wasPressedThisFrame==true){Finish(false);return;}
  if(Time.timeScale<=0)return;
  UpdateScientist();
  alarm.intensity=2+Mathf.PingPong(Time.time*5,5);
  if(phase==0){
   float t=Time.time-start;scientist.localPosition=new Vector3(0,0,Mathf.Lerp(2,19,Mathf.Clamp01(t/5)));
   scientist.rotation=Quaternion.identity;
   creatures[0].localPosition=new Vector3(0,0,Mathf.Lerp(-5,13,Mathf.Clamp01(t/5)));
   cam.transform.position=lab+new Vector3(5,2.4f,Mathf.Lerp(-2,14,Mathf.Clamp01(t/5)));
   cam.transform.rotation=Quaternion.LookRotation(scientist.position+Vector3.up-cam.transform.position);
   if(t>=5)gate.gameObject.SetActive(true);
   if(t>=8){phase=1;session.TravelOnMars(lab+new Vector3(0,.15f,-150),Quaternion.identity);ally.transform.position=lab+new Vector3(2,.1f,-150);SpawnWave(4,SectorCenter(0));cam.transform.SetLocalPositionAndRotation(camPos,camRot);if(weaponCamera)weaponCamera.SetActive(weaponVisible);player.enabled=true;ally.enabled=true;}
   return;
  }
  int remaining=0;
  for(int i=0;i<enemies.Count;i++){
   if(!enemies[i]||enemies[i].CurrentHealth<=0)continue;
   if(i==0&&sector<3)continue;
   if(Mathf.Abs(creatures[i].position.z-lab.z-SectorCenter(sector))>24)continue;remaining++;
   if(Mathf.Abs(player.transform.position.z-lab.z-SectorCenter(sector))>24)continue;
   var d=creatures[i];Vector3 target=player.transform.position;target.y=lab.y;
   Vector3 delta=target-d.position;delta.y=0;
   if(delta.sqrMagnitude>2.6f){d.rotation=Quaternion.RotateTowards(d.rotation,Quaternion.LookRotation(delta),180*Time.deltaTime);Vector3 next=Vector3.MoveTowards(d.position,target,2.5f*Time.deltaTime);Vector3 local=next-lab;local.x=Mathf.Clamp(local.x,-7,7);local.z=Mathf.Clamp(local.z,SectorCenter(sector)-20,SectorCenter(sector)+(sector==3?14:20));d.position=lab+local;}
   else if(Time.time>attacks[i]){attacks[i]=Time.time+1.3f;player.GetComponent<Health>()?.TakeDamage(18,d.gameObject);}
  }
  if(phase==1&&remaining==0){
   if(sector<3){
    if(Vector3.Distance(player.transform.position,panels[sector].position)<3.5f&&Interact()){
     doors[sector].gameObject.SetActive(false);panels[sector].GetComponent<Renderer>().sharedMaterial=Mat(new Color(.1f,.8f,.3f),true);
     sector++;SpawnWave(sector==3?5:4+sector,SectorCenter(sector));
    }
   }else phase=2;
  }
  if(phase==2&&(player.transform.position-(lab+new Vector3(0,0,15))).sqrMagnitude<16&&
   (Keyboard.current?.eKey.wasPressedThisFrame==true||Gamepad.current?.buttonWest.wasPressedThisFrame==true)){gate.gameObject.SetActive(false);phase=3;start=Time.time;}
  if(phase==3&&Time.time-start>4)Finish(true);
 }
 void OnGUI(){
  if(launchError!=null){var style=new GUIStyle(GUI.skin.box){wordWrap=true,alignment=TextAnchor.MiddleCenter,fontSize=18};GUI.Box(new Rect(Screen.width*.15f,Screen.height*.35f,Screen.width*.7f,100),launchError,style);return;}
  if(!Active)return;string line=phase==0?(Time.time-start<5?"DR. VOSS: The containment system has failed!":"DR. VOSS: I'm trapped! Clear the lab and get me out!"):phase==1?"PROJECT GENESIS · Wing "+(sector+1)+"/4 · "+objectives[sector]+" · Clear hostiles, then use terminal (E / X)":phase==2?"All dinosaurs eliminated · Approach refuge and press E / X to release scientist":"DR. VOSS: Thank you. I thought I was finished. · MISSION COMPLETE";
  GUI.Box(new Rect(Screen.width*.15f,Screen.height*.82f,Screen.width*.7f,54),line);
 }
 void Finish(bool success){
  if(!Active)return;
  if(cam)cam.transform.SetLocalPositionAndRotation(camPos,camRot);
  if(weaponCamera)weaponCamera.SetActive(weaponVisible);
  if(player){player.enabled=true;if(session&&!player.IsDead)session.TravelOnMars(origin,facing);}
  if(ally){ally.enabled=false;ally.transform.SetPositionAndRotation(allyOrigin,allyFacing);if(agent&&agentEnabled&&NavMesh.SamplePosition(allyOrigin,out var hit,3,agent.areaMask)){ally.transform.position=hit.position;agent.enabled=true;}ally.enabled=allyEnabled;}
  Active=false;if(session)session.Notify(success?"Project Genesis complete. Scientist rescued.":"Project Genesis ended.");
  Destroy(gameObject);
 }
 void OnDestroy(){if(launchError!=null)return;Active=false;foreach(var m in materials)if(m)Destroy(m);}
}
}
