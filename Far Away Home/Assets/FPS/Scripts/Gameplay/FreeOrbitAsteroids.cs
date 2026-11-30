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
  int destroyed;
  float nextShot;
  class Rock {public Transform body;public float radius,hp;public Vector3 spin;}
  public void Build()
  {
   var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)return;
   stone=new Material(shader);stone.color=new Color(.32f,.27f,.23f);
   beam=new Material(Shader.Find("Universal Render Pipeline/Unlit")??shader);beam.color=new Color(.2f,.9f,1);
   var rng=new System.Random(8124);
   for(int i=0;i<65;i++){
    var p=Center+new Vector3((float)(rng.NextDouble()-.5)*270,(float)(rng.NextDouble()-.5)*130,(float)(rng.NextDouble()-.5)*270);
    float radius=3+(float)rng.NextDouble()*12;
    var obj=GameObject.CreatePrimitive(PrimitiveType.Sphere);obj.name="Belt asteroid";obj.transform.SetParent(transform,false);obj.transform.localPosition=p;obj.transform.localScale=Vector3.one*radius*2;
    var mesh=Instantiate(obj.GetComponent<MeshFilter>().sharedMesh);meshes.Add(mesh);
    var v=mesh.vertices;for(int j=0;j<v.Length;j++){var q=v[j];float n=Mathf.PerlinNoise(q.x*5+ i,q.y*5+q.z*3);v[j]=q*(.72f+n*.55f);}mesh.vertices=v;mesh.RecalculateNormals();mesh.RecalculateBounds();obj.GetComponent<MeshFilter>().sharedMesh=mesh;
    obj.GetComponent<Renderer>().sharedMaterial=stone;obj.GetComponent<Collider>().enabled=false;
    rocks.Add(new Rock{body=obj.transform,radius=radius,hp=radius>9?3:2,spin=new Vector3(3+i%7,5+i%11,2)});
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
   for(int i=0;i<7;i++){var chunk=GameObject.CreatePrimitive(PrimitiveType.Sphere);chunk.transform.SetParent(transform,true);chunk.layer=gameObject.layer;chunk.transform.position=p+Random.insideUnitSphere*hit.radius*.6f;chunk.transform.localScale=Vector3.one*Random.Range(.7f,hit.radius*.45f);chunk.GetComponent<Renderer>().sharedMaterial=stone;chunk.GetComponent<Collider>().enabled=false;var rb=chunk.AddComponent<Rigidbody>();rb.useGravity=false;rb.linearVelocity=Random.onUnitSphere*Random.Range(8f,25f);Destroy(chunk,3f);}
   Destroy(hit.body.gameObject);rocks.Remove(hit);FAHRealisticSound.Play("explosion",origin,.3f,false);
  }
  public void Draw(Camera cam,Vector3 player)
  {
   Vector3 p=transform.TransformPoint(Center);var screen=cam.WorldToScreenPoint(p);
   if(screen.z>0&&screen.x>0&&screen.x<Screen.width&&screen.y>0&&screen.y<Screen.height)GUI.Box(new Rect(Mathf.Clamp(screen.x-130,0,Mathf.Max(0,Screen.width-260)),Mathf.Clamp(Screen.height-screen.y-35,85,Screen.height-100),260,36),"ASTEROID BELT · "+Vector3.Distance(player,p).ToString("0")+" m");
   GUI.Box(new Rect(Screen.width*.35f,Screen.height-110,Screen.width*.3f,35),"LMB / RT: laser · Asteroids destroyed: "+destroyed);
  }
  void OnDestroy(){foreach(var m in meshes)if(m)Destroy(m);if(stone)Destroy(stone);if(beam)Destroy(beam);}
 }
}
