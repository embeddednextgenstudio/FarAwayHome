using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;
namespace FarAwayHome.Gameplay {
public sealed class HomePoolGame:MonoBehaviour {
 public Rigidbody[] Balls;public Transform Cue,PlayerSpot,AllySpot;public GameObject PlayerAvatar;public AudioClip ImpactSound,PocketSound;public AudioSource TableAudio;
 public static HomePoolGame Active{get;private set;}public static bool IsAnyActive=>Active;public bool IsPlaying=>Active==this;public bool Rolling{get;private set;}public bool AllyTurn{get;private set;}public bool BallInHand{get;private set;}public string Status{get;private set;}public int FirstContact{get;private set;}public int Shots{get;private set;}
 public float Aim,Power=.65f;public readonly bool[] Pocketed=new bool[16];
 readonly List<int> sunk=new();readonly MountedVehicleCrew crew=new();PlayerCharacterController player;Camera view;GameObject weapon,hud;bool hudEnabled;bool weaponEnabled,playerEnabled;Vector3 cameraPos;Quaternion cameraRot;float cameraFov;VehicleSeatPose playerPose,allyPose;LineRenderer guide;GUIStyle style;float shotAt,quietSince,nextAI,lastSound,strokeAt=-9;bool scratch,rail,winner,overhead=true,isBreak,eightEligible;int playerGroup=-1;string opponent="Practice";const float Radius=.028575f,Surface=.80f;Vector3 startPlayer;Quaternion startFacing;
 AudioClip cueStrike, cushionImpact, fallbackImpact, fallbackPocket;

 void Start()
 {
     cueStrike = ImpactClip("Cue strike", 1130f, 92f, .32f);
     cushionImpact = ImpactClip("Cushion rebound", 260f, 82f, .16f);
     if (!HasSamples(ImpactSound)) fallbackImpact = ImpactClip("Pool ball contact", 1820f, 96f, .24f);
     if (!HasSamples(PocketSound)) fallbackPocket = ImpactClip("Pocket drop", 155f, 33f, .36f);

     if (!TableAudio)
     {
         TableAudio = gameObject.AddComponent<AudioSource>();
         TableAudio.playOnAwake = false;
         TableAudio.spatialBlend = 1f;
         TableAudio.minDistance = 3f;
         TableAudio.maxDistance = 18f;
     }
     TableAudio.dopplerLevel = 0f;
     Rerack();
 }

 static bool HasSamples(AudioClip clip)
 {
     if (!clip || clip.samples == 0) return false;
     var samples = new float[Mathf.Min(1024, clip.samples) * clip.channels];
     if (!clip.GetData(samples, 0)) return false;
     foreach (float sample in samples)
         if (Mathf.Abs(sample) > .001f) return true;
     return false;
 }

 static AudioClip ImpactClip(string label, float frequency, float decay, float texture)
 {
     const int rate = 24000;
     var samples = new float[rate / 6];
     var noise = new System.Random(37);
     for (int i = 0; i < samples.Length; i++)
     {
         float time = i / (float)rate;
         float ring = Mathf.Sin(2f * Mathf.PI * frequency * time) * .59f;
         float transient = ((float)noise.NextDouble() * 2f - 1f) * texture * Mathf.Exp(-time * 150f);
         samples[i] = (ring + transient) * Mathf.Exp(-time * decay) * Mathf.Min(1f, i / 8f);
     }
     var clip = AudioClip.Create(label, samples.Length, 1, rate, false);
     clip.SetData(samples, 0);
     return clip;
 }
 void Update(){if(!player)player=FindAnyObjectByType<PlayerCharacterController>();var k=Keyboard.current;var g=Gamepad.current;if(!IsPlaying){if(Active||!player||PhotoMode.IsActive||DialogueCloseUp.IsActive)return;var cam=player.PlayerCamera;if(!cam||!cam.isActiveAndEnabled)return;if((cam.transform.position-transform.position).sqrMagnitude<16&&(k?.eKey.wasPressedThisFrame==true||g?.buttonWest.wasPressedThisFrame==true))Begin();return;}
  if(!player||player.IsDead||k?.escapeKey.wasPressedThisFrame==true||g?.buttonEast.wasPressedThisFrame==true){End();return;}if(PhotoMode.CapturesInput||Time.timeScale<=0)return;
  if(k?.cKey.wasPressedThisFrame==true||g?.rightShoulder.wasPressedThisFrame==true)overhead=!overhead;
  if(winner){if(k?.rKey.wasPressedThisFrame==true||g?.buttonNorth.wasPressedThisFrame==true)Rerack();return;}if(Rolling){CheckSettled();return;}
  float h=(k?.dKey.isPressed==true?1:0)-(k?.aKey.isPressed==true?1:0),v=(k?.wKey.isPressed==true?1:0)-(k?.sKey.isPressed==true?1:0);if(g!=null){h+=g.leftStick.x.ReadValue();v+=g.leftStick.y.ReadValue();}bool shoot=k?.spaceKey.wasPressedThisFrame==true||g?.buttonSouth.wasPressedThisFrame==true;
  if(AllyTurn){if(Time.time>=nextAI){if(BallInHand){PlaceCue(new Vector2(-.8f,0));BallInHand=false;}ChooseAIShot();TakeShot(Aim,Power);}return;}
  if(BallInHand){var p=transform.InverseTransformPoint(Balls[0].position);p.x=Mathf.Clamp(p.x+h*Time.deltaTime*.5f,-1.20f,1.20f);p.z=Mathf.Clamp(p.z+v*Time.deltaTime*.5f,-.56f,.56f);if(ClearSpot(new Vector2(p.x,p.z)))PlaceCue(new Vector2(p.x,p.z));if(shoot)BallInHand=false;return;}
  Aim=Mathf.Repeat(Aim+h*Time.deltaTime*1.1f,Mathf.PI*2);Power=Mathf.Clamp(Power+v*Time.deltaTime*.45f,.08f,1);if(shoot)TakeShot(Aim,Power);
 }
 public bool Begin(){if(!player)player=FindAnyObjectByType<PlayerCharacterController>();if(LeisureVenue.IsActive||PlayerCompanionActivities.IsActive||HomeArcade.IsActive)return false;if(Active||!player||!PlayerAvatar||!PlayerSpot||!AllySpot||DialogueCloseUp.IsActive)return false;view=player.PlayerCamera;if(!view||!view.isActiveAndEnabled)return false;Active=this;hud=GameObject.Find("GameHUD");hudEnabled=hud&&hud.activeSelf;if(hud)hud.SetActive(false);startPlayer=player.transform.position;startFacing=player.transform.rotation;cameraPos=view.transform.localPosition;cameraRot=view.transform.localRotation;cameraFov=view.fieldOfView;playerEnabled=player.enabled;player.enabled=false;PhotoMode.BeginMounted(view,player);var guns=player.GetComponent<PlayerWeaponsManager>();weapon=guns&&guns.WeaponCamera?guns.WeaponCamera.gameObject:null;weaponEnabled=weapon&&weapon.activeSelf;if(weapon)weapon.SetActive(false);
  playerPose=Pose(PlayerSpot);allyPose=Pose(AllySpot);crew.Board(PlayerAvatar,playerPose,allyPose,player.transform.position,15);opponent=crew.Passenger?crew.Passenger.GetComponent<CompanionBedSleep>()?.CompanionName??crew.Passenger.name:"Practice";Rerack();return true;}
 VehicleSeatPose Pose(Transform seat)=>new VehicleSeatPose{Seat=seat,LeftHand=new Vector3(-.02f,-.08f,.72f),RightHand=new Vector3(.12f,-.04f,.05f),LeftFoot=new Vector3(-.18f,-.95f,0),RightFoot=new Vector3(.20f,-.95f,-.25f),Lean=48};
 public void End(){if(!IsPlaying)return;Active=null;Rolling=false;StopAllCoroutines();PhotoMode.EndMounted(view);foreach(var ball in Balls)if(ball){StopBody(ball);}crew.Exit(transform,transform.TransformPoint(new Vector3(-2.1f,.04f,0)));if(view){view.transform.SetLocalPositionAndRotation(cameraPos,cameraRot);view.fieldOfView=cameraFov;}if(weapon)weapon.SetActive(weaponEnabled);if(hud)hud.SetActive(hudEnabled);if(player){player.enabled=playerEnabled;player.CharacterVelocity=Vector3.zero;}if(guide)guide.enabled=false;if(Cue)Cue.gameObject.SetActive(false);}
 void OnDisable(){End();}void OnDestroy(){if(guide)Destroy(guide.gameObject);Destroy(cueStrike);Destroy(cushionImpact);Destroy(fallbackImpact);Destroy(fallbackPocket);}
 public void Rerack(){Rolling=AllyTurn=BallInHand=winner=false;Shots=0;playerGroup=-1;Status="Eight-ball · Open table · Your break";Aim=0;Power=.78f;if(Balls==null||Balls.Length!=16)return;for(int i=0;i<16;i++){Pocketed[i]=false;Balls[i].gameObject.SetActive(true);StopBody(Balls[i]);}
  SetBall(0,new Vector2(-.635f,0));int[] rack={1,9,2,10,8,3,4,11,12,5,13,6,14,7,15};int n=0;for(int row=0;row<5;row++)for(int i=0;i<=row;i++)SetBall(rack[n++],new Vector2(.45f+row*.0506f,(i-row*.5f)*.0585f));if(Cue)Cue.gameObject.SetActive(IsPlaying);}
 void StopBody(Rigidbody b){if(!b.isKinematic){b.linearVelocity=Vector3.zero;b.angularVelocity=Vector3.zero;}b.collisionDetectionMode=CollisionDetectionMode.Discrete;b.isKinematic=true;}
 void SetBall(int i,Vector2 p){Balls[i].position=transform.TransformPoint(new Vector3(p.x,Surface+Radius+.001f,p.y));Balls[i].rotation=Quaternion.identity;}
 bool ClearSpot(Vector2 p){for(int i=1;i<16;i++)if(!Pocketed[i]){var q=transform.InverseTransformPoint(Balls[i].position);if((new Vector2(q.x,q.z)-p).sqrMagnitude<.0041f)return false;}return true;}
 void PlaceCue(Vector2 p){Balls[0].gameObject.SetActive(true);Pocketed[0]=false;Balls[0].isKinematic=true;SetBall(0,p);}
 public bool TakeShot(float angle,float power){if(!IsPlaying||Rolling||winner||BallInHand)return false;Aim=angle;Power=Mathf.Clamp01(power);FirstContact=-1;scratch=rail=false;sunk.Clear();int groupBefore=playerGroup<0?-1:AllyTurn?1-playerGroup:playerGroup;eightEligible=groupBefore>=0&&Cleared(groupBefore);isBreak=Shots++==0;Rolling=true;shotAt=Time.time;quietSince=-1;strokeAt=Time.time;for(int i=0;i<16;i++)if(!Pocketed[i]){Balls[i].isKinematic=false;Balls[i].collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;Balls[i].WakeUp();}var direction=transform.TransformDirection(new Vector3(Mathf.Cos(Aim),0,Mathf.Sin(Aim)));var speed=Mathf.Lerp(.65f,4.8f,Power);StartCoroutine(LaunchAfterStroke(direction,speed));return true;}
 System.Collections.IEnumerator LaunchAfterStroke(Vector3 direction,float speed){yield return new WaitForSeconds(.16f);if(!IsPlaying||!Rolling)yield break;Balls[0].linearVelocity=direction*speed;Balls[0].angularVelocity=Vector3.Cross(Vector3.up,direction)*speed/Radius;Play(cueStrike,Mathf.Lerp(.48f,.9f,Power));}
 public void Contact(int a,int b,float speed){if(!Rolling)return;if(a==0&&b>0&&FirstContact<0)FirstContact=b;if(b==0&&a>0&&FirstContact<0)FirstContact=a;if(b==-1&&FirstContact>=0)rail=true;if(b>=-1&&speed>.10f&&Time.time-lastSound>.016f){lastSound=Time.time;Play(b==-1?cushionImpact:fallbackImpact?fallbackImpact:ImpactSound,Mathf.Clamp(speed*.32f,.14f,.9f));}}
 public void Pocket(int id){if(!Rolling||id<0||id>15||Pocketed[id])return;Pocketed[id]=true;sunk.Add(id);if(id==0)scratch=true;Balls[id].linearVelocity=Balls[id].angularVelocity=Vector3.zero;Balls[id].isKinematic=true;Balls[id].gameObject.SetActive(false);Play(fallbackPocket?fallbackPocket:PocketSound,.72f);}
 void Play(AudioClip clip,float volume){if(TableAudio&&clip)TableAudio.PlayOneShot(clip,volume);}
 void FixedUpdate(){if(!IsPlaying||!Rolling)return;for(int i=0;i<16;i++){if(Pocketed[i])continue;var b=Balls[i];var vel=b.linearVelocity;var horizontal=new Vector3(vel.x,0,vel.z);float next=Mathf.Max(0,horizontal.magnitude-.11f*Time.fixedDeltaTime);if(horizontal.sqrMagnitude>.0001f)b.linearVelocity=horizontal.normalized*next+Vector3.up*vel.y;if(next<.025f&&Mathf.Abs(vel.y)<.08f){b.linearVelocity=Vector3.zero;b.angularVelocity=Vector3.zero;b.Sleep();}if(transform.InverseTransformPoint(b.position).y<.2f)Pocket(i);}}
 void CheckSettled(){bool moving=false;for(int i=0;i<16;i++)if(!Pocketed[i]&&Balls[i].linearVelocity.sqrMagnitude>.0012f)moving=true;if(moving&&Time.time-shotAt<22){quietSince=-1;return;}if(quietSince<0){quietSince=Time.time;return;}if(Time.time-quietSince<.45f)return;ResolveShot();}
 int Group(int ball)=>ball==8?-1:ball<8?0:1;bool Cleared(int group){for(int i=1;i<16;i++)if(i!=8&&Group(i)==group&&!Pocketed[i])return false;return true;}
 void ResolveShot(){Rolling=false;foreach(var b in Balls){StopBody(b);}int group=playerGroup<0?-1:AllyTurn?1-playerGroup:playerGroup;
  bool correct=FirstContact>0&&(group<0?FirstContact!=8:eightEligible?FirstContact==8:Group(FirstContact)==group&&FirstContact!=8);bool foul=scratch||!correct||(!rail&&sunk.Count==0);
  if(sunk.Contains(8)&&!isBreak){bool win=!foul&&group>=0&&eightEligible&&Cleared(group);string who=(AllyTurn==win)?opponent:"You";Status=who+" won the rack"+(win?"":" · Early eight-ball / foul");winner=true;return;}
  if(sunk.Contains(8)){Pocketed[8]=false;Balls[8].gameObject.SetActive(true);SetBall(8,new Vector2(.85f,0));}
  if(!isBreak&&!foul&&playerGroup<0){int p=sunk.Find(n=>n>0&&n!=8);if(p>0){int taken=Group(p);playerGroup=AllyTurn?1-taken:taken;group=taken;}}
  bool keep=!foul&&sunk.Exists(n=>n>0&&n!=8&&(group<0||Group(n)==group));if(!keep&&crew.Passenger)AllyTurn=!AllyTurn;
  if(scratch||foul){var spot=new Vector2(-.8f,0);for(int i=0;i<12&&!ClearSpot(spot);i++)spot.y=-.45f+i*.08f;PlaceCue(spot);BallInHand=true;}
  Status=(foul?"Foul · Ball in hand · ":"")+(AllyTurn?opponent+" to play":"Your turn");nextAI=Time.time+1.5f;
 }
 void ChooseAIShot(){var cue=transform.InverseTransformPoint(Balls[0].position);var cp=new Vector2(cue.x,cue.z);int group=playerGroup<0?-1:1-playerGroup;float best=float.MaxValue;Vector2 aim=Vector2.right;float power=.5f;Vector2[] pockets={new(-1.27f,-.635f),new(0,-.65f),new(1.27f,-.635f),new(-1.27f,.635f),new(0,.65f),new(1.27f,.635f)};
  for(int i=1;i<16;i++){if(Pocketed[i]||(i==8?!Cleared(group)||group<0:group>=0&&Group(i)!=group))continue;var wp=transform.InverseTransformPoint(Balls[i].position);var target=new Vector2(wp.x,wp.z);foreach(var pocket in pockets){var into=(pocket-target).normalized;var ghost=target-into*(Radius*2);var dir=ghost-cp;if(Vector2.Dot(dir.normalized,into)<.25f||!PathClear(cp,ghost,i)||!PathClear(target,pocket,i))continue;float cost=dir.magnitude+Vector2.Distance(target,pocket)+2*(1-Vector2.Dot(dir.normalized,into));if(cost<best){best=cost;aim=dir;power=Mathf.Clamp(.2f+cost*.17f,.25f,.78f);}}if(best==float.MaxValue){aim=target-cp;power=.45f;}}
  Aim=Mathf.Atan2(aim.y,aim.x)+Random.Range(-.012f,.012f);Power=power;
 }
 bool PathClear(Vector2 a,Vector2 b,int target){for(int i=1;i<16;i++){if(i==target||Pocketed[i])continue;var p=transform.InverseTransformPoint(Balls[i].position);var q=new Vector2(p.x,p.z);var d=b-a;float t=Mathf.Clamp01(Vector2.Dot(q-a,d)/Mathf.Max(.00001f,d.sqrMagnitude));if((a+d*t-q).sqrMagnitude<.0038f)return false;}return true;}
 void LateUpdate(){if(!IsPlaying||PhotoMode.IsActive||!view)return;var cue=Pocketed[0]?transform.TransformPoint(new Vector3(-.8f,Surface,0)):Balls[0].position;var direction=transform.TransformDirection(new Vector3(Mathf.Cos(Aim),0,Mathf.Sin(Aim)));var local=transform.InverseTransformPoint(cue);var d=transform.InverseTransformDirection(direction);float tx=Mathf.Abs(d.x)<.001f?99:(1.27f+Mathf.Sign(d.x)*local.x)/Mathf.Abs(d.x),tz=Mathf.Abs(d.z)<.001f?99:(.635f+Mathf.Sign(d.z)*local.z)/Mathf.Abs(d.z);float dist=Mathf.Min(tx,tz)+.40f;var hips=cue-direction*dist;hips.y=transform.position.y+.95f;var shooter=AllyTurn?AllySpot:PlayerSpot;var watcher=AllyTurn?PlayerSpot:AllySpot;shooter.SetPositionAndRotation(hips,Quaternion.LookRotation(direction));watcher.SetPositionAndRotation(transform.TransformPoint(new Vector3(0,.95f,1.25f)),transform.rotation*Quaternion.Euler(0,180,0));crew.UpdateSeating();
  void ActorPose(Transform actor,Transform spot,bool shooting){if(!actor)return;var animator=actor.GetComponentInChildren<Animator>();if(!animator)return;var pose=Pose(spot);if(!shooting){pose.Lean=0;pose.LeftHand=new Vector3(-.26f,-.42f,.06f);pose.RightHand=new Vector3(.26f,-.42f,.06f);}else{pose.LeftHand=new Vector3(-.02f,-.08f,Mathf.Clamp(dist-.22f,.45f,.9f));pose.RightHand=new Vector3(.12f,-.04f,Mathf.Clamp(dist-.88f,-.18f,.25f)-(Time.time-strokeAt<.18f?Mathf.Lerp(.18f,0,(Time.time-strokeAt)/.18f):Power*.12f));}crew.ApplyPose(animator,actor,pose);}
  ActorPose(crew.Driver?crew.Driver.transform:null,PlayerSpot,!AllyTurn);ActorPose(crew.Passenger,AllySpot,AllyTurn);
  if(Cue){Cue.gameObject.SetActive(!Rolling&&!winner&&!BallInHand||Time.time-strokeAt<.18f);float pull=Time.time-strokeAt<.18f?Mathf.Lerp(.18f,0,(Time.time-strokeAt)/.18f):Power*.12f;Cue.SetPositionAndRotation(cue-direction*(.76f+pull),Quaternion.FromToRotation(Vector3.up,direction));}
  if(!guide){var go=new GameObject("Pool aim guide");guide=go.AddComponent<LineRenderer>();guide.positionCount=2;guide.startWidth=.006f;guide.endWidth=.003f;guide.material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));guide.material.color=new Color(.5f,.9f,1);guide.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}
  guide.enabled=!Rolling&&!AllyTurn&&!winner&&!BallInHand;if(guide.enabled){float length=1.5f;if(Physics.SphereCast(cue+direction*(Radius*2.1f),Radius*.9f,direction,out var hit,1.5f,~0,QueryTriggerInteraction.Ignore))length=hit.distance+Radius*2.1f;guide.SetPosition(0,cue);guide.SetPosition(1,cue+direction*length);}
  var position=overhead?transform.TransformPoint(new Vector3(-.25f,3.1f,-2)):cue-direction*1.8f+Vector3.up*.85f;var focus=overhead?transform.TransformPoint(new Vector3(0,Surface,0)):cue+direction*.5f;view.transform.SetPositionAndRotation(position,Quaternion.LookRotation(focus-position));view.fieldOfView=overhead?49:55;
 }
 void OnGUI(){if(PhotoMode.IsActive)return;if(!IsPlaying){if(!Active&&player&&player.PlayerCamera&&(player.PlayerCamera.transform.position-transform.position).sqrMagnitude<16)GUI.Box(new Rect((Screen.width-430)*.5f,Screen.height-130,430,36),"E / X · Play eight-ball with a nearby companion");return;}float uiScale=Mathf.Clamp(Screen.height/900f,.7f,1.8f);style??=new GUIStyle(GUI.skin.box){fontSize=19,alignment=TextAnchor.MiddleCenter,wordWrap=true};style.fontSize=Mathf.RoundToInt(22*uiScale);string groups=playerGroup<0?"Open table":playerGroup==0?"You: solids · "+opponent+": stripes":"You: stripes · "+opponent+": solids";GUI.Box(new Rect((Screen.width-760*uiScale)*.5f,24*uiScale,760*uiScale,68*uiScale),"HELIOS EIGHT-BALL · "+groups+"\n"+Status,style);string hint=winner?"R / Y · New rack     Esc / B · Leave":BallInHand&&!AllyTurn?"BALL IN HAND · WASD / left stick to move · Space / A to place":"A/D / left stick · Aim    W/S · Power "+Mathf.RoundToInt(Power*100)+"%    Space / A · Shoot\nC / RB · Camera     Esc / B · Leave";GUI.Box(new Rect((Screen.width-850*uiScale)*.5f,Screen.height-100*uiScale,850*uiScale,75*uiScale),hint,style);}
}
}
