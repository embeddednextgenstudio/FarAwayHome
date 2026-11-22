using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
namespace FarAwayHome.Gameplay {
// Decorative schools stay in the deep basin, outside the race gate corridor.
public sealed class LakeResortWildlife : MonoBehaviour {
 public LakeWaves Lake; public bool Dolphin; public float Phase; public AnimationClip SwimClip;
 bool running;Animator animator;Renderer[] surfaces;
 PlayableGraph graph;AnimationClipPlayable swim; float next; Transform viewer;
 void Start(){surfaces=GetComponentsInChildren<Renderer>();var a=GetComponentInChildren<Animator>();if(!a)a=transform.GetChild(0).gameObject.AddComponent<Animator>();animator=a;if(SwimClip){graph=PlayableGraph.Create("Lake wildlife swim");var output=AnimationPlayableOutput.Create(graph,"Swim",a);swim=AnimationClipPlayable.Create(graph,SwimClip);swim.SetTime(Phase);output.SetSourcePlayable(swim);graph.Play();running=true;}}
 void Update(){if(!Lake)return;if(Time.unscaledTime>=next){next=Time.unscaledTime+1;viewer=Camera.main?Camera.main.transform:null;}
 float range=Dolphin?180:100;bool near=!viewer||(viewer.position-transform.position).sqrMagnitude<range*range;
 if(near!=running&&graph.IsValid()){if(near){animator.enabled=true;graph.Play();}else{graph.Stop();animator.enabled=false;}running=near;foreach(var surface in surfaces)if(surface)surface.forceRenderingOff=!near;}
 if(graph.IsValid()){graph.GetRootPlayable(0).SetSpeed(near?1:0);if(near)swim.SetTime(Mathf.Repeat(Time.time+Phase,Mathf.Max(.01f,SwimClip.length)));}if(!near)return;
 float t=Time.time*(Dolphin?.085f:.14f)+Phase;float r=Dolphin?1:.52f;
 var p=Lake.transform.position+new Vector3(Mathf.Cos(t)*44*r,0,Mathf.Sin(t)*25*r);
 float depth=Dolphin?.75f+Mathf.Sin(t*2)*.22f:1.25f+Mathf.Sin(t*1.7f+Phase)*.4f;
 p.y=Lake.HeightAt(p)-depth;transform.position=p;transform.rotation=Quaternion.LookRotation(new Vector3(-Mathf.Sin(t)*44,0,Mathf.Cos(t)*25));}
 void OnDestroy(){if(graph.IsValid())graph.Destroy();}
}
}
