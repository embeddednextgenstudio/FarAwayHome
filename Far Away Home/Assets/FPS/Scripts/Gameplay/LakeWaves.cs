using UnityEngine;
using UnityEngine.Rendering.Universal;
namespace FarAwayHome.Gameplay {
public sealed class LakeWaves:MonoBehaviour {
 public Vector2 Radius=new(105,75);public Material Water;public LakeJetSki[] Craft;public float Amplitude=1;
 readonly System.Collections.Generic.Dictionary<UniversalAdditionalCameraData,Vector2Int> touched=new();
 Camera view;float nextCamera;
 void OnDisable(){foreach(var item in touched)if(item.Key){item.Key.requiresColorTexture=item.Value.x!=0;item.Key.requiresDepthTexture=item.Value.y!=0;}touched.Clear();}

 public float HeightAt(Vector3 p){var q=p-transform.position;float r=new Vector2(q.x/Radius.x,q.z/Radius.y).magnitude;float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,1,r));float t=Time.time;return transform.position.y+fade*Amplitude*(Mathf.Sin((p.x*.94f+p.z*.342f)*.314159f-t*1.080f)*.28f+Mathf.Sin((p.x*-.6f+p.z*.8f)*.571199f-t*1.456f)*.16f+Mathf.Sin((p.x*.242f+p.z*.9703f)*1.256637f-t*2.159f)*.08f);}
 public Vector3 NormalAt(Vector3 p){float e=.2f;return new Vector3(HeightAt(p-Vector3.right*e)-HeightAt(p+Vector3.right*e),2*e,HeightAt(p-Vector3.forward*e)-HeightAt(p+Vector3.forward*e)).normalized;}
 public Vector3 ClampToWater(Vector3 p,float limit=.92f){var q=p-transform.position;float r=new Vector2(q.x/Radius.x,q.z/Radius.y).magnitude;if(r>limit){q.x*=limit/r;q.z*=limit/r;}return transform.position+q;}
 void LateUpdate(){if(Water){Water.SetVector("_Lake",new Vector4(transform.position.x,transform.position.z,Radius.x,Radius.y));Water.SetFloat("_Amplitude",Amplitude);for(int i=0;i<4;i++){var ski=Craft!=null&&i<Craft.Length?Craft[i]:null;Water.SetVector("_Wake"+i,ski?new Vector4(ski.transform.position.x,ski.transform.position.z,ski.transform.eulerAngles.y*Mathf.Deg2Rad,Mathf.Clamp01(Mathf.Abs(ski.CurrentSpeed)/12)):new Vector4(0,0,0,0));}}if(Time.unscaledTime<nextCamera)return;nextCamera=Time.unscaledTime+.5f;foreach(var data in new System.Collections.Generic.List<UniversalAdditionalCameraData>(touched.Keys)){if(!data){touched.Remove(data);continue;}if((data.transform.position-transform.position).sqrMagnitude>300*300){var old=touched[data];data.requiresColorTexture=old.x!=0;data.requiresDepthTexture=old.y!=0;touched.Remove(data);}}view=Camera.main;if(view&&(view.transform.position-transform.position).sqrMagnitude<300*300){var data=view.GetUniversalAdditionalCameraData();if(!touched.ContainsKey(data))touched[data]=new Vector2Int(data.requiresColorTexture?1:0,data.requiresDepthTexture?1:0);data.requiresColorTexture=true;data.requiresDepthTexture=true;}}
}
}
