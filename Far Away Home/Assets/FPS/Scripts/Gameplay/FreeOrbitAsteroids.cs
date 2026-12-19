using UnityEngine;
using System.Collections.Generic;
namespace FarAwayHome.Gameplay
{
 public sealed class FreeOrbitAsteroids : MonoBehaviour
 {
  public static readonly Vector3 Center=new Vector3(.84f,.07f,-.54f).normalized*610f;
  readonly List<Rock> rocks=new();
  readonly List<Mesh> meshes=new();
  Material stone,beam;
  AudioSource cannonAudio;
  readonly List<Material> rockMaterials=new();
  readonly List<Mesh> shapes=new();
  int destroyed;
  float shield=100, lastCollision=-100;
  Texture2D surface,normal;
  public float Shields=>shield;
  bool carrierServicingShields;
  internal bool BeginCarrierShieldService()
  {
   carrierServicingShields = shield < 99.5f;
   return carrierServicingShields;
  }
  internal void EndCarrierShieldService(bool repaired)
  {
   if(repaired && carrierServicingShields) shield=100f;
   carrierServicingShields=false;
  }
  public Vector3 AvoidCollision(Vector3 from,Vector3 to){
   foreach(var rock in rocks){if(!rock.body)continue;Vector3 d=to-rock.body.position;float radius=rock.radius+3;if(d.sqrMagnitude>=radius*radius)continue;
    if(Time.time-lastCollision>1){shield=Mathf.Max(0,shield-18);lastCollision=Time.time;FAHRealisticSound.Play("impact",to,.55f,false);}
    Vector3 outward=(from-rock.body.position).normalized;if(outward.sqrMagnitude<.01f)outward=Vector3.up;return rock.body.position+outward*(radius+.5f);
   }return to;
  }
  float nextShot;
  class Rock {public Transform body;public float radius,hp;public Vector3 spin;}
  public void Build() => BuildField(false, Quaternion.identity);

  internal void BuildMissionBackdrop(Quaternion heading) => BuildField(true, heading);

  void BuildField(bool backdrop, Quaternion heading)
  {
   var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)return;
   stone=new Material(shader);stone.color=new Color(.32f,.27f,.23f);
   foreach(var color in new[]{new Color(.16f,.18f,.20f),new Color(.23f,.25f,.27f),new Color(.11f,.13f,.16f),new Color(.28f,.27f,.25f),new Color(.19f,.23f,.27f)}){
    var m=new Material(stone);m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.24f);m.SetFloat("_Metallic",.08f);rockMaterials.Add(m);
   }
   int textureSize = backdrop ? 128 : 512;
   surface=new Texture2D(textureSize,textureSize);normal=new Texture2D(textureSize,textureSize,TextureFormat.RGBA32,true,true);
   float Height(float x,float y)=>Mathf.PerlinNoise(x*.035f,y*.035f)*.65f+Mathf.PerlinNoise(x*.21f,y*.21f)*.35f;
   for(int y=0;y<textureSize;y++)for(int x=0;x<textureSize;x++){
    float h=Height(x,y);float vein=Mathf.Pow(1-Mathf.Abs(Mathf.Sin(x*.07f+y*.04f+h*9)),16);
    surface.SetPixel(x,y,Color.Lerp(Color.gray,Color.white,h)+new Color(.025f,.045f,.065f)*vein);
    Vector3 n=new Vector3((h-Height(x+1,y))*3,(h-Height(x,y+1))*3,1).normalized;
    normal.SetPixel(x,y,new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1));
   }surface.Apply();normal.Apply();
   foreach(var m in rockMaterials){m.SetTexture("_BaseMap",surface);m.SetTexture("_BumpMap",normal);m.EnableKeyword("_NORMALMAP");m.SetFloat("_BumpScale",1.8f);}
   if (!backdrop)
   {
    beam=new Material(Shader.Find("Universal Render Pipeline/Unlit")??shader);
    beam.color=new Color(.2f,.9f,1);
   }
   var rng=new System.Random(8124);
   Vector3 radial=Center.normalized,tangent=Vector3.Cross(Vector3.up,radial).normalized;
   int rockCount = backdrop ? 48 : 230;
   int shapeCount = backdrop ? 8 : 24;
   for(int i=0;i<rockCount;i++){
    float a=(float)(rng.NextDouble()-.5)*1.9f;
    float distance=470+(float)rng.NextDouble()*290;
    var p=(radial*Mathf.Cos(a)+tangent*Mathf.Sin(a))*distance+Vector3.up*((float)rng.NextDouble()-.5f)*230;
    float radius=i<8?24+(float)rng.NextDouble()*22:2+Mathf.Pow((float)rng.NextDouble(),2)*15;
    if (backdrop)
    {
     float side = i % 2 == 0 ? -1f : 1f;
     float angle = side * Mathf.Lerp(.44f, 1.65f, (float)rng.NextDouble());
     float depth = Mathf.Lerp(375f, 640f, (float)rng.NextDouble());
     float height = Mathf.Lerp(-125f, 98f, (float)rng.NextDouble());
     p = heading * new Vector3(Mathf.Sin(angle) * depth, height, Mathf.Cos(angle) * depth);
     radius = i < 8 ? Mathf.Lerp(19f, 34f, (float)rng.NextDouble()) :
         Mathf.Lerp(3f, 17f, (float)rng.NextDouble());
    }
    var obj=GameObject.CreatePrimitive(PrimitiveType.Sphere);obj.name="Belt asteroid";obj.transform.SetParent(transform,false);obj.transform.localPosition=p;
    obj.transform.localScale=Vector3.one*radius*2;
    if(i<shapeCount){
     var mesh=backdrop ? DetailedSphere(16, 24) : DetailedSphere(48, 64);meshes.Add(mesh);shapes.Add(mesh);
     var v=mesh.vertices;
     for(int j=0;j<v.Length;j++){
      var q=v[j];var n=q.normalized;
      float broad=Mathf.PerlinNoise(n.x*2.7f+i,n.y*2.7f+n.z*1.9f);
      float detail=Mathf.PerlinNoise(n.z*11+i,n.x*9+n.y*7);
      float crater=Mathf.Max(0,Vector3.Dot(n,new Vector3(.4f,.7f,.5f).normalized)-.78f)*1.65f;
      v[j]=Vector3.Scale(q,new Vector3(1,.75f+i%4*.08f,.8f+i%3*.12f))*(.67f+broad*.62f+detail*.19f-crater);
     }
     mesh.vertices=v;mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
    }
    obj.GetComponent<MeshFilter>().sharedMesh=shapes[i%shapes.Count];
    obj.GetComponent<Renderer>().sharedMaterial=rockMaterials[i%rockMaterials.Count];obj.GetComponent<Collider>().enabled=false;
    obj.transform.localRotation=Quaternion.Euler(i*37,i*71,i*19);
    rocks.Add(new Rock{body=obj.transform,radius=radius,hp=radius>9?3:2,spin=new Vector3(1+i%4,2+i%5,1)});
   }
  }
  static Mesh DetailedSphere(int rings, int sectors){var v=new Vector3[(rings+1)*(sectors+1)];var uv=new Vector2[v.Length];var tris=new int[rings*sectors*6];int k=0;
   for(int y=0;y<=rings;y++)for(int x=0;x<=sectors;x++){float a=Mathf.PI*y/rings,b=2*Mathf.PI*x/sectors;int i=y*(sectors+1)+x;v[i]=.5f*new Vector3(Mathf.Sin(a)*Mathf.Cos(b),Mathf.Cos(a),Mathf.Sin(a)*Mathf.Sin(b));uv[i]=new Vector2((float)x/sectors,1f-(float)y/rings);if(y<rings&&x<sectors){int j=i+sectors+1;tris[k++]=i;tris[k++]=i+1;tris[k++]=j;tris[k++]=i+1;tris[k++]=j+1;tris[k++]=j;}}
   var m=new Mesh();m.vertices=v;m.uv=uv;m.triangles=tris;return m;
  }
  void Update(){if(!carrierServicingShields&&Time.time-lastCollision>5)shield=Mathf.MoveTowards(shield,100,Time.deltaTime*6);foreach(var r in rocks)if(r.body)r.body.Rotate(r.spin*Time.deltaTime);}
  public void Fire(Vector3 origin,Vector3 direction,bool carrier = false)
  {
   if(!beam||Time.unscaledTime<nextShot)return;nextShot=Time.unscaledTime+(carrier ? .36f : .18f);
   if (!cannonAudio)
   {
    cannonAudio = SciFiSoundBank.Emitter(gameObject, 1f, 35f);
    cannonAudio.spatialBlend = 0f;
    cannonAudio.outputAudioMixerGroup = FAHRealisticSound.OutputGroup;
    cannonAudio.clip = SciFiSoundBank.Get(SciFiSoundBank.Cue.Cannon, FAHRealisticSound.Clip("laser"));
   }
   if (cannonAudio.clip)
   {
    cannonAudio.pitch = Random.Range(.88f, .98f);
    cannonAudio.PlayOneShot(cannonAudio.clip,carrier ? .58f : .40f);
   }
   Rock hit=null;float best=220;
   foreach(var r in rocks){if(!r.body)continue;Vector3 d=r.body.position-origin;float t=Vector3.Dot(d,direction);if(t>0&&t<best&&(d-direction*t).sqrMagnitude<r.radius*r.radius){hit=r;best=t;}}
   var line=new GameObject("Fighter laser").AddComponent<LineRenderer>();line.transform.SetParent(transform,false);line.gameObject.layer=gameObject.layer;line.sharedMaterial=beam;line.startWidth=.25f;line.endWidth=.08f;line.positionCount=2;line.SetPosition(0,origin);line.SetPosition(1,origin+direction*best);Destroy(line.gameObject,.09f);
   if(hit==null)return;
   var flash=new GameObject("Asteroid impact flash").AddComponent<Light>();flash.transform.SetParent(transform,false);flash.gameObject.layer=gameObject.layer;flash.transform.position=origin+direction*best;flash.color=new Color(.4f,.8f,1);flash.intensity=8;flash.range=hit.radius*2;flash.cullingMask=1<<gameObject.layer;Destroy(flash.gameObject,.12f);
   if(--hit.hp>0){FAHRealisticSound.Play("impact",origin,.2f,false);return;}
   Vector3 p=hit.body.position;destroyed++;
   for(int i=0;i<15;i++){var chunk=GameObject.CreatePrimitive(PrimitiveType.Sphere);chunk.transform.SetParent(transform,true);chunk.layer=gameObject.layer;chunk.transform.position=p+Random.insideUnitSphere*hit.radius*.6f;chunk.transform.localScale=Vector3.one*Random.Range(.7f,hit.radius*.45f);chunk.GetComponent<MeshFilter>().sharedMesh=shapes[Random.Range(0,shapes.Count)];chunk.GetComponent<Renderer>().sharedMaterial=hit.body.GetComponent<Renderer>().sharedMaterial;chunk.GetComponent<Collider>().enabled=false;var rb=chunk.AddComponent<Rigidbody>();rb.useGravity=false;rb.linearVelocity=Random.onUnitSphere*Random.Range(8f,25f);Destroy(chunk,3f);}
   Destroy(hit.body.gameObject);rocks.Remove(hit);FAHRealisticSound.Play("explosion",origin,.3f,false);
  }
  public void Draw(Camera cam,Vector3 player)
  {
   var style=new GUIStyle(GUI.skin.box){fontSize=Mathf.Clamp(Screen.height/42,14,24),alignment=TextAnchor.MiddleCenter};
   Vector3 p=transform.TransformPoint(Center);var screen=cam.WorldToScreenPoint(p);
   if(screen.z>0&&screen.x>0&&screen.x<Screen.width&&screen.y>0&&screen.y<Screen.height)GUI.Box(new Rect(Mathf.Clamp(screen.x-130,0,Mathf.Max(0,Screen.width-260)),Mathf.Clamp(Screen.height-screen.y-35,85,Screen.height-100),260,36),"ASTEROID BELT · "+Vector3.Distance(player,p).ToString("0")+" m",style);
   GUI.Box(new Rect(20,Screen.height*.72f,230,38),"FIGHTER SHIELDS · "+shield.ToString("0")+"%",style);
   GUI.Box(new Rect(Screen.width*.25f,Screen.height-115,Screen.width*.5f,40),"LMB / RT: laser · Asteroids destroyed: "+destroyed,style);
  }
  void OnDestroy(){foreach(var m in meshes)if(m)Destroy(m);foreach(var m in rockMaterials)if(m)Destroy(m);if(surface)Destroy(surface);if(normal)Destroy(normal);if(stone)Destroy(stone);if(beam)Destroy(beam);}
 }
}
