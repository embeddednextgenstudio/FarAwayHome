using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
namespace FarAwayHome.Gameplay {
public sealed class CityBillboardAdvertisements:MonoBehaviour {
 public Texture2D[] Atlases;public float[] Durations;
 Material[] materials;float next;Transform viewer;Renderer[] faces;
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Register(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
 static void Loaded(Scene s,LoadSceneMode mode){if(s.name!="Main_Scene"||FindAnyObjectByType<CityBillboardAdvertisements>())return;var p=Resources.Load<CityBillboardAdvertisements>("SecondCityAdvertisements");if(p)Instantiate(p);}
 void Start(){name="Glass Meridian · Supplied animated advertisements";materials=new Material[Atlases.Length];for(int i=0;i<materials.Length;i++){var m=new Material(Shader.Find("Universal Render Pipeline/Unlit"));m.name="Shared city ad "+i;m.SetTexture("_BaseMap",Atlases[i]);m.SetTextureScale("_BaseMap",new Vector2(1/8f,1/6f));materials[i]=m;}
 var city=GameObject.Find("Glass Meridian Integration");if(!city)return;Transform anchor=null;foreach(var t in city.GetComponentsInChildren<Transform>())if(t.name.Contains("Glass Meridian")&&t.position.x>400){anchor=t;break;}Vector3 center=anchor?anchor.position:new Vector3(900,0,-300);
 // Match existing authored billboard faces instead of obstructing roads with new supports.
 var list=new System.Collections.Generic.List<Renderer>();foreach(var renderer in city.GetComponentsInChildren<MeshRenderer>()){string n=renderer.name.ToLowerInvariant();if((n.Contains("billboard")||n.Contains("advert")||n.Contains("ad panel"))&&!n.Contains("frame")&&!n.Contains("support")&&!n.Contains("pole")){list.Add(renderer);if(list.Count==12)break;}}
 if(list.Count==0){for(int i=0;i<3;i++){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name="Second city ad wall "+i;g.transform.SetParent(transform,false);g.transform.position=center+new Vector3(-20+i*20,8,10);g.transform.localScale=new Vector3(12,6.75f,.12f);Destroy(g.GetComponent<Collider>());list.Add(g.GetComponent<Renderer>());}}
 var screens=new System.Collections.Generic.List<Renderer>();for(int i=0;i<list.Count;i++){var mount=list[i];float width=Mathf.Min(12,Mathf.Max(mount.bounds.size.x,mount.bounds.size.z));float height=width*9/16;Vector3 at=mount.bounds.center+Vector3.up*(height*.5f+1);Quaternion rotation=mount.bounds.size.x>mount.bounds.size.z?Quaternion.identity:Quaternion.Euler(0,90,0);for(int side=0;side<2;side++){var screen=GameObject.CreatePrimitive(PrimitiveType.Quad);screen.name="Animated ad · "+(i%materials.Length)+" / "+side;screen.transform.SetParent(transform,false);screen.transform.SetPositionAndRotation(at+(rotation*Vector3.forward)*(.18f*(side==0?1:-1)),rotation*Quaternion.Euler(0,side*180,0));screen.transform.localScale=new Vector3(width,height,1);Destroy(screen.GetComponent<Collider>());var face=screen.GetComponent<Renderer>();face.sharedMaterial=materials[i%materials.Length];face.shadowCastingMode=ShadowCastingMode.Off;screens.Add(face);}}faces=screens.ToArray();}
 void Update(){if(Time.unscaledTime<next||materials==null)return;next=Time.unscaledTime+.08f;viewer=Camera.main?Camera.main.transform:null;bool nearby=false;if(faces!=null)foreach(var face in faces)if(face&&viewer&&(face.bounds.center-viewer.position).sqrMagnitude<220*220){nearby=true;break;}if(!nearby)return;for(int i=0;i<materials.Length;i++){float duration=Durations!=null&&i<Durations.Length?Durations[i]:4.8f;int frame=Mathf.FloorToInt(Mathf.Repeat(Time.unscaledTime,Mathf.Max(.1f,duration))/duration*48)%48;materials[i].SetTextureOffset("_BaseMap",new Vector2(frame%8/8f,1-(frame/8+1)/6f));}}
 void OnDestroy(){if(materials!=null)foreach(var m in materials)if(m)Destroy(m);}
}
}
