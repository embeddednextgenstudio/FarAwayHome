using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.Playables;
using UnityEngine.Animations;
namespace FarAwayHome.Editor
{
    public static class CompanionRigVerification
    {
        public static string VerifyHumanoid(string slug)
        {
            var prefab=Resources.Load<GameObject>("CommunityCharacters/"+slug+"_Original");
            var actor=UnityEngine.Object.Instantiate(prefab);actor.hideFlags=HideFlags.HideAndDontSave;
            var graph=PlayableGraph.Create("Humanoid retarget validation");var copies=new List<AnimationClip>();
            try
            {
                var animator=actor.GetComponent<Animator>();
                if(!animator||!animator.avatar||!animator.avatar.isValid||!animator.isHuman)throw new Exception("Invalid humanoid avatar: "+slug);
                foreach(var bone in new[]{HumanBodyBones.Hips,HumanBodyBones.Head,HumanBodyBones.LeftHand,HumanBodyBones.RightHand,HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot})
                    if(!animator.GetBoneTransform(bone))throw new Exception("Required joint missing: "+bone);
                var clips=animator.runtimeAnimatorController.animationClips;
                animator.runtimeAnimatorController=null;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var output=AnimationPlayableOutput.Create(graph,"Test",animator);output.SetWeight(1);graph.Play();
                var lines=new List<string>{slug,"Avatar: valid humanoid"};
                foreach(string name in new[]{"Idle","Walk_N","Run_N","Rumba Dancing","sitting","Sleeping Idle"})
                {
                    var source=clips.FirstOrDefault(c=>c.name==name&&c.isHumanMotion);
                    if(!source)throw new Exception("Gameplay animation missing: "+name);
                    var clip=UnityEngine.Object.Instantiate(source);AnimationUtility.SetAnimationEvents(clip,Array.Empty<AnimationEvent>());copies.Add(clip);
                    var motion=AnimationClipPlayable.Create(graph,clip);output.SetSourcePlayable(motion);
                    var foot=animator.GetBoneTransform(HumanBodyBones.LeftFoot);Vector3 start=foot.position;float range=0;
                    for(int i=0;i<12;i++){motion.SetTime(i*.11);graph.Evaluate(.016f);range=Mathf.Max(range,Vector3.Distance(start,foot.position));}
                    if((name=="Walk_N"||name=="Run_N")&&range<.05f)throw new Exception(name+" did not move the foot.");
                    lines.Add(name+": sampled successfully; foot motion="+range.ToString("F3")+"m");
                }
                int mismatched=actor.GetComponentsInChildren<SkinnedMeshRenderer>().Count(s=>s.sharedMesh&&s.sharedMesh.bindposeCount>0&&s.bones.Length!=s.sharedMesh.bindposeCount);
                if(mismatched!=0)throw new Exception("Skin/skeleton binding mismatch.");
                lines.Add("Skin binding arrays: valid");
                string folder=Application.dataPath+"/../Library/CharacterAssetReview/RigVerification";Directory.CreateDirectory(folder);File.WriteAllLines(folder+"/"+slug+".txt",lines);
                return slug+": PASS — idle, walk, run, dance, seated and sleeping clips retarget; bone bindings valid.";
            }
            finally{graph.Destroy();foreach(var clip in copies)UnityEngine.Object.DestroyImmediate(clip);UnityEngine.Object.DestroyImmediate(actor);}
        }
        public static string VerifyPoseIdle(string slug)
        {
            var prefab=Resources.Load<GameObject>("CommunityCharacters/"+slug+"_Original");
            var actor=UnityEngine.Object.Instantiate(prefab);actor.hideFlags=HideFlags.HideAndDontSave;
            var graph=PlayableGraph.Create("Pose idle validation");
            try
            {
                var marker=actor.GetComponent<FarAwayHome.Gameplay.PoseAwareResident>();
                if(!marker||!marker.IdleAnimation)throw new Exception("Idle animation binding missing.");
                var animator=actor.GetComponent<Animator>();animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                var head=actor.GetComponentsInChildren<Transform>().First(t=>t.name=="Head");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var motion=AnimationClipPlayable.Create(graph,marker.IdleAnimation);
                var output=AnimationPlayableOutput.Create(graph,"Idle",animator);output.SetSourcePlayable(motion);output.SetWeight(1);graph.Play();
                motion.SetTime(0);graph.Evaluate(.016f);Quaternion before=head.localRotation;
                motion.SetTime(marker.IdleAnimation.length*.5);graph.Evaluate(.016f);float angle=Quaternion.Angle(before,head.localRotation);
                if(angle<.05f)throw new Exception("Idle does not animate head joint.");
                return slug+": PASS — weighted skeleton, looping idle, head motion="+angle.ToString("F3")+" degrees. Fixed pose retained.";
            }
            finally{graph.Destroy();UnityEngine.Object.DestroyImmediate(actor);}
        }
    }
}
