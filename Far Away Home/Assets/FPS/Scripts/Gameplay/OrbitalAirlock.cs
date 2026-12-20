using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using Unity.FPS.Gameplay;
namespace FarAwayHome.Gameplay
{
 public sealed class OrbitalAirlock : MonoBehaviour
 {
  Transform[] doors=new Transform[2];
  TextMeshPro[] signs=new TextMeshPro[3];
  Material metal,red,green, graphite, steel, whiteLight, amber;
  readonly System.Collections.Generic.List<Renderer> statusLamps=new();
  TextMeshPro pressureDisplay;
  Light lamp;
  PlayerCharacterController player;
  int open=1,target=1;
  float cycle=-1;
  float failureUntil;
  bool Inside(Vector3 p)=>Mathf.Abs(p.x)<=4 && p.y>=-.5f && p.y<=4 && p.z>=12.1f && p.z<=23.9f;
  float[] lift={0,1};
  ParticleSystem mist;
  Material vapor;
  public void Build(Material deck,Material hull)
  {
   metal=new Material(hull);metal.color=new Color(.24f,.31f,.37f);metal.SetFloat("_Metallic",.65f);
   red=Glow(hull,new Color(1,.12f,.04f));green=Glow(hull,new Color(.08f,1,.45f));
   Part("Pressure chamber floor",new Vector3(0,-.25f,13),new Vector3(9,.5f,6),deck);
   Part("Pressure chamber ceiling",new Vector3(0,4.4f,19),new Vector3(9,.4f,18),hull);
   foreach(int side in new[]{-1,1})
   {
    Part("Sealed hull",new Vector3(side*4.5f,2.2f,19),new Vector3(.35f,4.4f,18),hull);
    for(int i=0;i<5;i++)Part("Reinforced rib",new Vector3(side*4.2f,2.2f,12+i*3),new Vector3(.3f,4.4f,.35f),metal);
    Part("Floor guide",new Vector3(side*2.7f,.025f,19),new Vector3(.12f,.05f,17),green,false);
   }
   for(int i=0;i<2;i++)
   {
    float z= i==0?11:25;
    foreach(int side in new[]{-1,1})Part("Bulkhead jamb",new Vector3(side*3.35f,2.2f,z),new Vector3(2.3f,4.4f,.65f),metal);
    Part("Bulkhead header",new Vector3(0,3.85f,z),new Vector3(4.5f,1.1f,.65f),metal);
    var door=Part("Pressure blast door",new Vector3(0,1.65f,z),new Vector3(4.45f,3.3f,.48f),metal);
    doors[i]=door.transform;
    signs[i]=Sign(new Vector3(0,3.55f,z+(i==0?-.4f:.4f)),i==0?0:180);
   }
   signs[2]=Sign(new Vector3(0,3.7f,19),0);
   lamp=new GameObject("Pressure status light").AddComponent<Light>();lamp.transform.SetParent(transform,false);lamp.transform.localPosition=new Vector3(0,3.8f,19);lamp.type=LightType.Point;lamp.range=12;lamp.intensity=2;
   var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");
   if(shader)
   {
    vapor=new Material(shader);vapor.SetFloat("_Surface",1);vapor.SetFloat("_SrcBlend",5);vapor.SetFloat("_DstBlend",10);vapor.SetFloat("_ZWrite",0);vapor.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");vapor.renderQueue=3000;
    mist=new GameObject("Equalization vapor").AddComponent<ParticleSystem>();mist.transform.SetParent(transform,false);mist.transform.localPosition=new Vector3(0,.35f,19);mist.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
    var main=mist.main;main.loop=false;main.duration=2;main.startLifetime=1.3f;main.startSpeed=1.1f;main.startSize=.3f;main.startColor=new Color(.8f,.9f,1,.25f);main.maxParticles=100;
    var emission=mist.emission;emission.rateOverTime=35;var shape=mist.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(7,.2f,9);
    mist.GetComponent<ParticleSystemRenderer>().sharedMaterial=vapor;
   }
   DressChamber(hull);
   InstallVisualShell();
   Apply();
  }
  bool FitVisual(string asset,Vector3 position,Vector3 size,Quaternion rotation,Transform parent=null) =>
   FitVisual(transform,asset,position,size,rotation,parent);

  internal static bool FitVisual(Transform anchor,string asset,Vector3 position,Vector3 size,Quaternion rotation,Transform parent=null)
  {
   var prefab=Resources.Load<GameObject>("WorldAdditions/AirlockVisuals/"+asset);
   if(!prefab)return false;
   var holder=new GameObject("Imported airlock "+asset);holder.transform.SetParent(anchor,false);
   var model=Instantiate(prefab,holder.transform,false);model.transform.localRotation=rotation;
   foreach(var c in model.GetComponentsInChildren<Collider>(true))c.enabled=false;
   foreach(var l in model.GetComponentsInChildren<Light>(true))l.enabled=false;
   var renderers=model.GetComponentsInChildren<MeshRenderer>();
   if(renderers.Length==0){Destroy(holder);return false;}
   Bounds bounds=new Bounds();bool first=true;
   foreach(var renderer in renderers){var b=renderer.bounds;if(first){bounds=b;first=false;}else bounds.Encapsulate(b);}
   if(bounds.size.x<.001f||bounds.size.y<.001f||bounds.size.z<.001f){Destroy(holder);return false;}
   model.transform.position-=bounds.center-holder.transform.position;
   holder.transform.localScale=new Vector3(size.x/bounds.size.x,size.y/bounds.size.y,size.z/bounds.size.z);
   holder.transform.localPosition=position;
   if(parent)holder.transform.SetParent(parent,true);
   return true;
  }
  void InstallVisualShell()
  {
   // Existing collision geometry and animated door roots remain authoritative.
   for(int i=0;i<6;i++){
    float z=12.7f+i*2.05f;
    FitVisual("Floor1",new Vector3(0,.045f,z),new Vector3(4.1f,.07f,1.96f),Quaternion.identity);
    foreach(int side in new[]{-1,1})FitVisual("Wall12",new Vector3(side*3.93f,1.55f,z),new Vector3(.28f,2.7f,1.98f),Quaternion.Euler(0,side*90,0));
    FitVisual("TopWall4",new Vector3(0,4.24f,z),new Vector3(5.5f,.12f,1.98f),Quaternion.identity);
   }
   for(int i=0;i<2;i++){
    float z=i==0?11:25;
    FitVisual("Door",new Vector3(0,1.65f,z+(i==0?.4f:-.4f)),new Vector3(4.3f,3.2f,.16f),Quaternion.Euler(0,i==0?0:180,0),doors[i]);
   }
  }
  void DressChamber(Material hull)
  {
   graphite=new Material(hull);graphite.color=new Color(.035f,.055f,.075f);graphite.SetFloat("_Metallic",.35f);graphite.SetFloat("_Smoothness",.42f);
   steel=new Material(metal);steel.color=new Color(.32f,.39f,.46f);steel.SetFloat("_Smoothness",.58f);
   whiteLight=Glow(hull,new Color(.58f,.79f,1));amber=new Material(hull);amber.color=new Color(.85f,.49f,.08f);
   foreach(int side in new[]{-1,1})
   {
    for(int i=0;i<6;i++)
    {
     float z=12.5f+i*2.15f;
     Part("Recessed equipment bay",new Vector3(side*4.19f,1.35f,z),new Vector3(.18f,2.1f,1.94f),graphite,false);
     Part("Machined access panel",new Vector3(side*4.05f,1.4f,z),new Vector3(.15f,1.7f,1.45f),steel,false);
     for(int j=0;j<5;j++)Part("Vent grille",new Vector3(side*3.94f,.7f+j*.14f,z+.46f),new Vector3(.07f,.055f,.38f),graphite,false);
     var angle=Part("Angled overhead bulkhead",new Vector3(side*3.7f,3.55f,z),new Vector3(.26f,1.65f,2.05f),metal,false);
     angle.transform.localRotation=Quaternion.Euler(0,0,side*38f);
     Part("Bulkhead luminous strip",new Vector3(side*3.25f,3.98f,z),new Vector3(.09f,.07f,1.55f),whiteLight,false);
     for(int j=0;j<2;j++)Part("Panel fastener",new Vector3(side*3.94f,2.05f,z+(j==0?-.59f:.59f)),new Vector3(.06f,.09f,.09f),graphite,false);
    }
    for(int j=0;j<3;j++)
    {
     var pipe=GameObject.CreatePrimitive(PrimitiveType.Cylinder);pipe.name="Pressure manifold pipe";pipe.transform.SetParent(transform,false);pipe.transform.localPosition=new Vector3(side*(3.25f+j*.23f),4.03f,18);pipe.transform.localRotation=Quaternion.Euler(90,0,0);pipe.transform.localScale=new Vector3(.14f,6.6f,.14f);pipe.GetComponent<Renderer>().sharedMaterial=j==0?amber:steel;pipe.GetComponent<Collider>().enabled=false;
    }
    for(int i=0;i<12;i++)Part("Hazard stripe",new Vector3(side*2.35f,.036f,12+i*1.05f),new Vector3(.18f,.025f,.48f),amber,false).transform.localRotation=Quaternion.Euler(0,side*35,0);
   }
   for(int i=0;i<6;i++)
   {
    float z=12.7f+i*2.05f;
    Part("Deck plating",new Vector3(0,.012f,z),new Vector3(4.1f,.024f,1.96f),steel,false);
    Part("Deck expansion seam",new Vector3(0,.028f,z+.99f),new Vector3(4.1f,.012f,.055f),graphite,false);
    Part("Recessed ceiling luminaire",new Vector3(0,4.14f,z),new Vector3(1.35f,.12f,.62f),graphite,false);
    Part("Ceiling diffuser",new Vector3(0,4.06f,z),new Vector3(1.12f,.045f,.43f),whiteLight,false);
    if(i%2==0){var l=new GameObject("Cool overhead light").AddComponent<Light>();l.transform.SetParent(transform,false);l.transform.localPosition=new Vector3(0,3.95f,z);l.type=LightType.Point;l.color=new Color(.65f,.8f,1);l.range=7;l.intensity=1.35f;}
   }
   for(int i=0;i<2;i++)
   {
    float z=i==0?11:25;
    foreach(int side in new[]{-1,1})
    {
     Part("Door frame seal",new Vector3(side*2.27f,1.7f,z),new Vector3(.13f,3.4f,.82f),graphite,false);
     statusLamps.Add(Part("Door clearance indicator",new Vector3(side*2.65f,3.55f,z+(i==0?.4f:-.4f)),new Vector3(.38f,.16f,.12f),red,false).GetComponent<Renderer>());
     var detail=Part("Moving blast door armor",new Vector3(side*1.08f,1.65f,z+(i==0?.27f:-.27f)),new Vector3(2.04f,2.85f,.08f),steel,false);detail.transform.SetParent(doors[i],true);
     var seam=Part("Moving door reinforcement",new Vector3(side*1.08f,1.4f,z+(i==0?.33f:-.33f)),new Vector3(1.9f,.16f,.08f),graphite,false);seam.transform.SetParent(doors[i],true);
    }
   }
   Part("Pressure console housing",new Vector3(3.83f,1.7f,19),new Vector3(.35f,1.1f,1.85f),graphite,false);
   Part("Pressure console screen",new Vector3(3.62f,1.7f,19),new Vector3(.035f,.84f,1.58f),metal,false);
   pressureDisplay=Sign(new Vector3(3.58f,1.7f,19),90);pressureDisplay.rectTransform.sizeDelta=new Vector2(1.55f,.8f);pressureDisplay.fontSize=1.25f;pressureDisplay.color=new Color(.45f,.85f,1);
  }
  Material Glow(Material source,Color c){var m=new Material(source);m.color=c;m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*2);return m;}
  GameObject Part(string n,Vector3 p,Vector3 size,Material m,bool solid=true){var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.transform.SetParent(transform,false);o.transform.localPosition=p;o.transform.localScale=size;o.GetComponent<Renderer>().sharedMaterial=m;o.GetComponent<Collider>().enabled=solid;return o;}
  TextMeshPro Sign(Vector3 p,float yaw){var t=new GameObject("Airlock status").AddComponent<TextMeshPro>();t.transform.SetParent(transform,false);t.transform.localPosition=p;t.transform.localRotation=Quaternion.Euler(0,yaw,0);t.rectTransform.sizeDelta=new Vector2(4,.65f);t.fontSize=2;t.alignment=TextAlignmentOptions.Center;return t;}
  internal static string PressureReadout(float elapsed) => elapsed >= 0f
      ? "PRESSURE CYCLE\n" + Mathf.Clamp01(elapsed / 6f).ToString("P0")
      : "AIRLOCK 01\nSYSTEM READY";

  void Apply()
  {
   for(int i=0;i<2;i++){var p=doors[i].localPosition;p.y=1.65f+lift[i]*3.5f;doors[i].localPosition=p;signs[i].text=cycle>=0?"SEALED / CYCLING":open==i?"ACCESS OPEN":"PRESSURE LOCKED";signs[i].color=open==i&&cycle<0?Color.green:Color.red;}
   for(int i=0;i<statusLamps.Count;i++)statusLamps[i].sharedMaterial=cycle<0&&open==i/2?green:red;
   if(pressureDisplay)pressureDisplay.text=cycle>=0?"PRESSURE CYCLE\\n"+Mathf.Clamp01((Time.time-cycle)/6f).ToString("P0"):"AIRLOCK 01\\nSYSTEM READY";
   signs[2].text=cycle>=0?"EQUALIZING PRESSURE":"AIRLOCK 01";lamp.color=cycle>=0?Color.red:Color.green;
  }
  void Update()
  {
   if(!doors[0])return;
   if(cycle>=0)
   {
    float t=Time.time-cycle;
    if(t<1.5f)lift[open]=Mathf.MoveTowards(lift[open],0,Time.deltaTime/1.2f);
    else {lift[open]=0;if(t>=4.5f&&target==1)lift[target]=Mathf.MoveTowards(lift[target],1,Time.deltaTime/1.2f);}
    if(t>=6f){
     if(target==0){
      if(MarsInvasion.DepartOrbitalStation()){open=1;lift[1]=1;cycle=-1;}
      else {failureUntil=Time.unscaledTime+8;open=1;lift[1]=1;cycle=-1;Debug.LogWarning("[Airlock] Departure unavailable; inner door reopened.");}
     }else{open=target;lift[open]=1;cycle=-1;}
    }
    Apply();return;
   }
   if(!player)player=FindAnyObjectByType<PlayerCharacterController>();
   if(!player||player.IsDead||!player.isActiveAndEnabled||FieldTerminal.CapturesInput||Time.timeScale<=0)return;
   var p=transform.InverseTransformPoint(player.transform.position);
   if(Mathf.Abs(p.x)>4||p.y<-.5f||p.y>4||p.z<9||p.z>28)return;
   if(Keyboard.current?.eKey.wasPressedThisFrame!=true&&Gamepad.current?.buttonSouth.wasPressedThisFrame!=true)return;
   // Do not close a door while the player occupies either threshold.
   if(Mathf.Abs(p.z-11)<1.1f||Mathf.Abs(p.z-25)<1.1f)return;
   if(p.z<12.1f||p.z>23.9f)return;
   FAHRealisticSound.Play("door",transform.TransformPoint(new Vector3(0,1.5f,25)),.65f);
   target=1-open;cycle=Time.time;failureUntil=0;Debug.Log("[Airlock] Departure pressure cycle started.");if(mist)mist.Play();
  }
  void OnGUI()
  {
   if(!player||!player.isActiveAndEnabled)return;
   var p=transform.InverseTransformPoint(player.transform.position);
   if(Mathf.Abs(p.x)>4||p.y<-.5f||p.y>4||p.z<9||p.z>28)return;
   GUI.Box(new Rect(Screen.width*.25f,Screen.height*.78f,Screen.width*.5f,38),cycle>=0?"AIRLOCK · PRESSURE EQUALIZATION":Time.unscaledTime<failureUntil?"DEPARTURE UNAVAILABLE · INNER DOOR REOPENED":Inside(p)?"AIRLOCK · E / A : depart in fighter":"AIRLOCK · STEP INSIDE THE CHAMBER");
  }
  void OnDestroy(){foreach(var m in new[]{metal,red,green,vapor,graphite,steel,whiteLight,amber})if(m)Destroy(m);}
 }
}
