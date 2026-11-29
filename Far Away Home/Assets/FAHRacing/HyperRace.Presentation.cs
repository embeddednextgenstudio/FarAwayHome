using UnityEngine;
using System.Collections.Generic;
namespace FAH.Racing
{
 public sealed partial class HyperRace
 {
  const int TicketPrice=10;
  bool cockpit;
  GameObject presentation;
  Material Glow(Shader shader,Color color)
  {
   var m=Mat(shader,color);m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*2.5f);return m;
  }
  void UpgradeRacePresentation()
  {
   if(presentation)return;
   var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)return;
   presentation=new GameObject("Hyper Racing | Neon architecture");presentation.transform.SetParent(world.transform,false);
   var dark=Mat(shader,new Color(.075f,.09f,.12f));dark.SetFloat("_Metallic",.65f);dark.SetFloat("_Smoothness",.72f);
   var gold=Glow(shader,new Color(1,.48f,.075f));var blue=Glow(shader,new Color(.08f,.65f,1));
   var cube=Resources.GetBuiltinResource<Mesh>("Cube.fbx");if(!cube)return;
   var batches=new List<CombineInstance>[] {new(),new(),new(),new()};
   var white=Glow(shader,new Color(.65f,.73f,.8f));
   for(int track=0;track<2;track++)
   {
    var c=tracks[track];if(c==null)continue;
    int accent=track==0?1:2;
    for(int i=0;i<N;i++)
    {
     var a=c.p[i];var b=c.p[(i+1)%N];var f=(b-a).normalized;var q=Quaternion.LookRotation(f);var right=q*Vector3.right;var mid=(a+b)*.5f;float len=Vector3.Distance(a,b);
     Add(batches[3],cube,mid+Vector3.up*.065f,q,new Vector3(.13f,.035f,len*.48f));
     foreach(int side in new[]{-1,1})
     {
      Add(batches[accent],cube,mid+right*side*(Width*.5f-.3f)+Vector3.up*1.43f,q,new Vector3(.18f,.15f,len+.15f));
      Add(batches[accent],cube,mid+right*side*6.8f+Vector3.up*.055f,q,new Vector3(.12f,.04f,len*.7f));
      if(i%8==0)
      {
       var p=mid+right*side*13;
       Add(batches[0],cube,p+Vector3.up*3,q,new Vector3(1.2f,8,1.2f));
       Add(batches[accent],cube,p+Vector3.up*6,q,new Vector3(1.4f,.3f,1.4f));
      }
     }
     if(i%16==0)
     {
      Add(batches[0],cube,mid+Vector3.up*8,q,new Vector3(27,1.8f,3));
      Add(batches[accent],cube,mid+Vector3.up*7.1f,q,new Vector3(24,.18f,2.8f));
     }
     if(i%4==0)
     {
      var radial=Vector3.ProjectOnPlane(mid-center,Vector3.up).normalized;
      var p=mid+radial*(25+8*Mathf.Sin(i*2.3f));float h=18+18*(.5f+.5f*Mathf.Sin(i*1.7f));
      float bottom=mid.y-100f;
      if(Physics.Raycast(p+Vector3.up*2,Vector3.down,out var ground,250,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))bottom=ground.point.y;
      float top=p.y+h*.5f;
      Add(batches[0],cube,new Vector3(p.x,(bottom+top)*.5f,p.z),q,new Vector3(8,Mathf.Max(8,top-bottom),8));
      for(int j=0;j<5;j++)Add(batches[accent],cube,p+Vector3.up*(j*3-5)-radial*4.1f,q,new Vector3(6,.25f,.25f));
     }
    }
   }
   Material[] mats={dark,gold,blue,white};
   for(int i=0;i<4;i++)
   {
    var mesh=new Mesh{name="Racing scenery "+i,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.CombineMeshes(batches[i].ToArray(),true,true);meshes.Add(mesh);
    var o=new GameObject(mesh.name);o.transform.SetParent(presentation.transform,false);o.AddComponent<MeshFilter>().sharedMesh=mesh;o.AddComponent<MeshRenderer>().sharedMaterial=mats[i];
   }
   if(registrar)BuildTicketPavilion(dark,gold);
  }
  void SetCircuitVisibility(bool visible)
  {
   if(presentation)presentation.SetActive(visible);
   if(!world)return;
   foreach(Transform child in world.transform)
    if(child.name.StartsWith("Helix Skyline ") || child.name.StartsWith("Mars Apex "))child.gameObject.SetActive(visible);
  }
  void BuildTicketPavilion(Material dark,Material gold)
  {
   var forward=Vector3.ProjectOnPlane(registrar.forward,Vector3.up).normalized;if(forward.sqrMagnitude<.01f)forward=Vector3.back;
   var q=Quaternion.LookRotation(forward);var p=registrar.position;
   if(Physics.Raycast(p+Vector3.up*2,Vector3.down,out var hit,5,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))p.y=hit.point.y;
   // Avoid enclosing an existing indoor registrar or obstructing a populated footprint.
   if(Physics.Raycast(p+Vector3.up*2,Vector3.up,5,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return;
   var root=new GameObject("Hyper Racing ticket pavilion");root.transform.SetParent(world.transform,false);root.transform.SetPositionAndRotation(p,q);
   void Part(string n,Vector3 pos,Vector3 size,Material mat)
   {
    var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.transform.SetParent(root.transform,false);o.transform.localPosition=pos;o.transform.localScale=size;o.GetComponent<Renderer>().sharedMaterial=mat;Destroy(o.GetComponent<Collider>());
   }
   Part("Canopy",new Vector3(0,4.2f,1),new Vector3(8,.35f,7),dark);
   foreach(int side in new[]{-1,1})
   {
    Part("Side facade",new Vector3(side*3.9f,2,1),new Vector3(.25f,4,7),dark);
    Part("Entrance neon",new Vector3(side*3.9f,2,4.55f),new Vector3(.18f,4,.18f),gold);
   }
   Part("Header",new Vector3(0,3.8f,4.55f),new Vector3(8,.65f,.3f),dark);
   var sign=new GameObject("Ticket sign").AddComponent<TextMesh>();sign.transform.SetParent(root.transform,false);sign.transform.localPosition=new Vector3(0,3.8f,4.75f);sign.transform.localRotation=Quaternion.Euler(0,180,0);sign.anchor=TextAnchor.MiddleCenter;sign.alignment=TextAlignment.Center;sign.fontSize=64;sign.characterSize=.12f;sign.color=new Color(1,.65f,.2f);sign.text="HYPER RACING | TICKETS";
  }
 }
}
