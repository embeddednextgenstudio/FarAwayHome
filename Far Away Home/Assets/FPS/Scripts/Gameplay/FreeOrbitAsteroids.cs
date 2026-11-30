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
  readonly List<Material> rockMaterials=new();
  readonly List<Mesh> shapes=new();
  int destroyed;
  float nextShot;
  class Rock {public Transform body;public float radius,hp;public Vector3 spin;}
  public void Build()
  {
   var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)return;
   stone=new Material(shader);stone.color=new Color(.32f,.27f,.23f);
   foreach(var color in new[]{new Color(.19f,.18f,.17f),new Color(.27f,.25f,.23f),new Color(.12f,.13f,.15f),new Color(.35f,.29f,.24f),new Color(.24f,.27f,.29f)}){
    var m=new Material(stone);m.color=color;m.SetFloat("_Smoothness",.12f);rockMaterials.Add(m);
   }
   beam=new Material(Shader.Find("Universal Render Pipeline/Unlit")??shader);beam.color=new Color(.2f,.9f,1);
   var rng=new System.Random(8124);
   Vector3 radial=Center.normalized,tangent=Vector3.Cross(Vector3.up,radial).normalized;
   for(int i=0;i<230;i++){
    float a=(float)(rng.NextDouble()-.5)*1.9f;
    float distance=470+(float)rng.NextDouble()*290;
    var p=(radial*Mathf.Cos(a)+tangent*Mathf.Sin(a))*distance+Vector3.up*((float)rng.NextDouble()-.5f)*230;
    float radius=i<8?24+(float)rng.NextDouble()*22:2+Mathf.Pow((float)rng.NextDouble(),2)*15;
    var obj=GameObject.CreatePrimitive(PrimitiveType.Sphere);obj.name="Belt asteroid";obj.transform.SetParent(transform,false);obj.transform.localPosition=p;
    obj.transform.localScale=Vector3.one*radius*2;
    if(i<24){
     var mesh=Instantiate(obj.GetComponent<MeshFilter>().sharedMesh);meshes.Add(mesh);shapes.Add(mesh);
     var v=mesh.vertices;
     for(int j=0;j<v.Length;j++){
      var q=v[j];var n=q.normalized;
      float broad=Mathf.PerlinNoise(n.x*2.7f+i,n.y*2.7f+n.z*1.9f);
      float detail=Mathf.PerlinNoise(n.z*11+i,n.x*9+n.y*7);
      float crater=Mathf.Max(0,Vector3.Dot(n,new Vector3(.4f,.7f,.5f).normalized)-.86f)*1.4f;
      v[j]=Vector3.Scale(q,new Vector3(1,.75f+i%4*.08f,.8f+i%3*.12f))*(.75f+broad*.48f+detail*.14f-crater);
     }
     mesh.vertices=v;mesh.RecalculateNormals();mesh.RecalculateBounds();
    }
    obj.GetComponent<MeshFilter>().sharedMesh=shapes[i%shapes.Count];
    obj.GetComponent<Renderer>().sharedMaterial=rockMaterials[i%rockMaterials.Count];obj.GetComponent<Collider>().enabled=false;
    obj.transform.localRotation=Quaternion.Euler(i*37,i*71,i*19);
    rocks.Add(new Rock{body=obj.transform,radius=radius,hp=radius>9?3:2,spin=new Vector3(1+i%4,2+i%5,1)});
   }
  }
  void Update(){foreach(var r in rocks)if(r.body)r.body.Rotate(r.spin*Time.deltaTime);}
  public void Fire(Vector3 origin,Vector3 direction)
  {
   if(!beam||Time.unscaledTime<nextShot)return;nextShot=Time.unscaledTime+.18f;
   Rock hit=null;float best=220;
   foreach(var r in rocks){if(!r.body)continue;Vector3 d=r.body.position-origin;float t=Vector3.Dot(d,direction);if(t>0&&t<best&&(d-direction*t).sqrMagnitude<r.radius*r.radius){hit=r;best=t;}}
   var line=new GameObject("Fighter laser").AddComponent<LineRenderer>();line.transform.SetParent(transform,false);line.gameObject.layer=gameObject.layer;line.sharedMaterial=beam;line.startWidth=.25f;line.endWidth=.08f;line.positionCount=2;line.SetPosition(0,origin);line.SetPosition(1,origin+direction*best);Destroy(line.gameObject,.09f);
   if(hit==null)return;
   if(--hit.hp>0){FAHRealisticSound.Play("impact",origin,.2f,false);return;}
   Vector3 p=hit.body.position;destroyed++;
   for(int i=0;i<7;i++){var chunk=GameObject.CreatePrimitive(PrimitiveType.Sphere);chunk.transform.SetParent(transform,true);chunk.layer=gameObject.layer;chunk.transform.position=p+Random.insideUnitSphere*hit.radius*.6f;chunk.transform.localScale=Vector3.one*Random.Range(.7f,hit.radius*.45f);chunk.GetComponent<MeshFilter>().sharedMesh=shapes[Random.Range(0,shapes.Count)];chunk.GetComponent<Renderer>().sharedMaterial=hit.body.GetComponent<Renderer>().sharedMaterial;chunk.GetComponent<Collider>().enabled=false;var rb=chunk.AddComponent<Rigidbody>();rb.useGravity=false;rb.linearVelocity=Random.onUnitSphere*Random.Range(8f,25f);Destroy(chunk,3f);}
   Destroy(hit.body.gameObject);rocks.Remove(hit);FAHRealisticSound.Play("explosion",origin,.3f,false);
  }
  public void Draw(Camera cam,Vector3 player)
  {
   var style=new GUIStyle(GUI.skin.box){fontSize=Mathf.Clamp(Screen.height/42,14,24),alignment=TextAnchor.MiddleCenter};
   Vector3 p=transform.TransformPoint(Center);var screen=cam.WorldToScreenPoint(p);
   if(screen.z>0&&screen.x>0&&screen.x<Screen.width&&screen.y>0&&screen.y<Screen.height)GUI.Box(new Rect(Mathf.Clamp(screen.x-130,0,Mathf.Max(0,Screen.width-260)),Mathf.Clamp(Screen.height-screen.y-35,85,Screen.height-100),260,36),"ASTEROID BELT · "+Vector3.Distance(player,p).ToString("0")+" m",style);
   GUI.Box(new Rect(Screen.width*.25f,Screen.height-115,Screen.width*.5f,40),"LMB / RT: laser · Asteroids destroyed: "+destroyed,style);
  }
  void OnDestroy(){foreach(var m in meshes)if(m)Destroy(m);foreach(var m in rockMaterials)if(m)Destroy(m);if(stone)Destroy(stone);if(beam)Destroy(beam);}
 }
}
