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
  Material metal,red,green;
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
   Apply();
  }
  Material Glow(Material source,Color c){var m=new Material(source);m.color=c;m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*2);return m;}
  GameObject Part(string n,Vector3 p,Vector3 size,Material m,bool solid=true){var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.transform.SetParent(transform,false);o.transform.localPosition=p;o.transform.localScale=size;o.GetComponent<Renderer>().sharedMaterial=m;o.GetComponent<Collider>().enabled=solid;return o;}
  TextMeshPro Sign(Vector3 p,float yaw){var t=new GameObject("Airlock status").AddComponent<TextMeshPro>();t.transform.SetParent(transform,false);t.transform.localPosition=p;t.transform.localRotation=Quaternion.Euler(0,yaw,0);t.rectTransform.sizeDelta=new Vector2(4,.65f);t.fontSize=2;t.alignment=TextAlignmentOptions.Center;return t;}
  void Apply()
  {
   for(int i=0;i<2;i++){var p=doors[i].localPosition;p.y=1.65f+lift[i]*3.5f;doors[i].localPosition=p;signs[i].text=cycle>=0?"SEALED / CYCLING":open==i?"ACCESS OPEN":"PRESSURE LOCKED";signs[i].color=open==i&&cycle<0?Color.green:Color.red;}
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
   target=1-open;cycle=Time.time;failureUntil=0;Debug.Log("[Airlock] Departure pressure cycle started.");if(mist)mist.Play();
  }
  void OnGUI()
  {
   if(!player||!player.isActiveAndEnabled)return;
   var p=transform.InverseTransformPoint(player.transform.position);
   if(Mathf.Abs(p.x)>4||p.y<-.5f||p.y>4||p.z<9||p.z>28)return;
   GUI.Box(new Rect(Screen.width*.25f,Screen.height*.78f,Screen.width*.5f,38),cycle>=0?"AIRLOCK · PRESSURE EQUALIZATION":Time.unscaledTime<failureUntil?"DEPARTURE UNAVAILABLE · INNER DOOR REOPENED":Inside(p)?"AIRLOCK · E / A : depart in fighter":"AIRLOCK · STEP INSIDE THE CHAMBER");
  }
  void OnDestroy(){foreach(var m in new[]{metal,red,green,vapor})if(m)Destroy(m);}
 }
}
