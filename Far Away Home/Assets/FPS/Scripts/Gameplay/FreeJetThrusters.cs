using UnityEngine;
namespace FarAwayHome.Gameplay {
 public sealed class FreeJetThrusters:MonoBehaviour {
 Material glow; Transform[] jets=new Transform[2];
 void Start(){
 var shader=Shader.Find("Universal Render Pipeline/Unlit");if(!shader)return;
 glow=new Material(shader);glow.color=new Color(.15f,.7f,1);
 Bounds b=new Bounds(transform.position,Vector3.zero);foreach(var r in GetComponentsInChildren<Renderer>())b.Encapsulate(r.bounds);
 float width=Mathf.Max(.3f,b.size.x*.13f),length=Mathf.Max(1,b.size.z*.45f);
 for(int i=0;i<2;i++){var o=GameObject.CreatePrimitive(PrimitiveType.Sphere);o.name="Ion exhaust";o.transform.SetParent(transform,false);o.layer=gameObject.layer;o.transform.position=transform.position+transform.right*width*(i==0?-1:1)-transform.forward*length;o.transform.localScale=Vector3.one*.3f;o.GetComponent<Collider>().enabled=false;o.GetComponent<Renderer>().sharedMaterial=glow;jets[i]=o.transform;}
 }
 void Update(){for(int i=0;i<2;i++)if(jets[i])jets[i].localScale=new Vector3(.3f,.3f,1.3f+Mathf.Sin(Time.time*24+i)*.3f);}
 void OnDestroy(){if(glow)Destroy(glow);}
 }
}
