using UnityEngine;
namespace FarAwayHome.Gameplay {
 public sealed class FreeJetThrusters:MonoBehaviour {
 Material core,halo; Mesh plume; Transform[] jets=new Transform[2]; public float Throttle=.5f;
 void Start(){
 var shader=Shader.Find("Universal Render Pipeline/Unlit");if(!shader)return;
 core=new Material(shader);core.SetColor("_BaseColor",new Color(2,4,7));halo=new Material(shader);halo.SetColor("_BaseColor",new Color(.12f,1.1f,4));core.SetFloat("_Cull",0);halo.SetFloat("_Cull",0);
 Bounds b=new Bounds();bool first=true;
 foreach(var r in GetComponentsInChildren<MeshRenderer>()){var f=r.GetComponent<MeshFilter>();if(!f||!f.sharedMesh)continue;var bb=f.sharedMesh.bounds;for(int i=0;i<8;i++){var p=transform.InverseTransformPoint(r.transform.TransformPoint(bb.center+Vector3.Scale(bb.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));if(first){b=new Bounds(p,Vector3.zero);first=false;}else b.Encapsulate(p);}}
 if(first)return;
 var nozzles=new System.Collections.Generic.List<Transform>();foreach(var t in GetComponentsInChildren<Transform>(true)){var n=t.name.ToLowerInvariant();if(n.Contains("nozzle")||n.Contains("exhaust_socket")||n.Contains("thruster_socket"))nozzles.Add(t);}
 nozzles.Sort((a,b)=>transform.InverseTransformPoint(a.position).x.CompareTo(transform.InverseTransformPoint(b.position).x));
 plume=new Mesh();var v=new Vector3[34];var tris=new int[96];v[0]=Vector3.zero;v[33]=Vector3.back;
 for(int i=0;i<32;i++){float a=i*Mathf.PI/16;v[i+1]=new Vector3(Mathf.Cos(a),Mathf.Sin(a),-.08f);int j=(i+1)%32;tris[i*3]=i+1;tris[i*3+1]=j+1;tris[i*3+2]=33;}
 plume.vertices=v;plume.triangles=tris;plume.RecalculateNormals();plume.RecalculateBounds();
 for(int i=0;i<2;i++){var anchor=new GameObject("Ion nozzle");anchor.transform.SetParent(transform,false);anchor.layer=gameObject.layer;anchor.transform.localPosition=new Vector3(b.center.x+b.size.x*.095f*(i==0?-1:1),b.center.y,b.min.z+b.size.z*.065f);jets[i]=anchor.transform;
 if(nozzles.Count>=2)anchor.transform.localPosition=transform.InverseTransformPoint(nozzles[i==0?0:nozzles.Count-1].position);
 float radius=Mathf.Max(.01f,b.size.x*.04f);anchor.transform.localScale=new Vector3(radius,radius,b.size.z*.10f);
 var glow=GameObject.CreatePrimitive(PrimitiveType.Sphere);glow.name="Engine luminous core";glow.layer=gameObject.layer;glow.transform.SetParent(anchor.transform,false);glow.transform.localPosition=new Vector3(0,0,-.08f);glow.transform.localScale=new Vector3(1.3f,1.3f,.28f);glow.GetComponent<Renderer>().sharedMaterial=core;Destroy(glow.GetComponent<Collider>());
 for(int j=0;j<2;j++){var o=new GameObject(j==0?"Blue plasma":"White hot core");o.layer=gameObject.layer;o.transform.SetParent(anchor.transform,false);o.transform.localScale=j==0?Vector3.one:new Vector3(.55f,.55f,.45f);o.AddComponent<MeshFilter>().sharedMesh=plume;o.AddComponent<MeshRenderer>().sharedMaterial=j==0?halo:core;}
 }
 }
 void Update(){foreach(var j in jets)if(j){var s=j.localScale;foreach(Transform c in j){if(c.name=="Engine luminous core")continue;var q=c.localScale;q.z=(c.name=="Blue plasma"?1:.45f)*(.45f+Throttle*1.6f+Mathf.Sin(Time.time*32)*.07f);c.localScale=q;} }}
 void OnDestroy(){foreach(var j in jets)if(j)Destroy(j.gameObject);if(core)Destroy(core);if(halo)Destroy(halo);if(plume)Destroy(plume);}
 }
}
