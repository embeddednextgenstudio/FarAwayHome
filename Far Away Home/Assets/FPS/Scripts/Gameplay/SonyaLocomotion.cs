using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
namespace FarAwayHome.Gameplay {
 public sealed class SonyaLocomotion:MonoBehaviour {
 PlayableGraph graph; AnimationMixerPlayable mixer; AnimationClipPlayable[] clips;
 float speed,blend;
 public void SetSpeed(float value){speed=value;}
 void OnEnable(){
 var a=GetComponentInChildren<Animator>(true);var p=Resources.Load<CityLocomotionProfile>("CityLocomotion");
 if(!a||!a.avatar||!a.avatar.isValid||!a.isHuman||!p||!p.Idle||!p.Walk){Debug.LogWarning("Sonya: valid humanoid rig and CityLocomotion idle/walk required. Reinstall Sonya.");return;}
 a.applyRootMotion=false;a.runtimeAnimatorController=null;a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
 graph=PlayableGraph.Create("Sonya locomotion");graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
 mixer=AnimationMixerPlayable.Create(graph,3);clips=new AnimationClipPlayable[3];var source=new[]{p.Idle,p.Walk,p.Run?p.Run:p.Walk};
 for(int i=0;i<3;i++){clips[i]=AnimationClipPlayable.Create(graph,source[i]);clips[i].SetApplyFootIK(true);graph.Connect(clips[i],0,mixer,i);mixer.SetInputWeight(i,i==0?1:0);}
 var output=AnimationPlayableOutput.Create(graph,"Sonya",a);output.SetSourcePlayable(mixer);graph.Play();
 }
 void Update(){if(!graph.IsValid())return;blend=Mathf.MoveTowards(blend,speed,Time.deltaTime*8);float walk=Mathf.Clamp01(blend/2.8f),run=Mathf.Clamp01((blend-2.8f)/2.2f);mixer.SetInputWeight(0,1-walk);mixer.SetInputWeight(1,walk*(1-run));mixer.SetInputWeight(2,walk*run);foreach(var c in clips){if(c.GetTime()>=c.GetAnimationClip().length)c.SetTime(c.GetTime()%Mathf.Max(.01f,c.GetAnimationClip().length));}}
 void OnDisable(){if(graph.IsValid())graph.Destroy();blend=0;speed=0;}
 }
}
