using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Animations;
namespace FarAwayHome.Gameplay
{
    internal sealed class CarInteractionMotion : MonoBehaviour
    {
        PlayableGraph graph;
        Animator animator;
        bool oldEnabled, oldRoot;
        AnimatorCullingMode oldCulling;
        internal float Duration {get; private set;}
        internal static bool IsPlaying(GameObject actor) => actor && actor.GetComponent<CarInteractionMotion>();
        internal static CarInteractionMotion Play(GameObject actor,string name)
        {
            if(!actor || IsPlaying(actor)) return null;
            var clip=Resources.Load<AnimationClip>("CarInteraction/"+name);
            var anim=actor.GetComponentInChildren<Animator>();
            if(!clip || !anim || !anim.avatar || !anim.avatar.isValid || !anim.isHuman)return null;
            var motion=actor.AddComponent<CarInteractionMotion>();
            motion.animator=anim;motion.oldEnabled=anim.enabled;motion.oldRoot=anim.applyRootMotion;motion.oldCulling=anim.cullingMode;
            anim.enabled=true;anim.applyRootMotion=false;anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            motion.Duration=Mathf.Max(.1f,clip.length);
            motion.graph=PlayableGraph.Create(name);
            motion.graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var playable=AnimationClipPlayable.Create(motion.graph,clip);
            AnimationPlayableOutput.Create(motion.graph,name,anim).SetSourcePlayable(playable);
            motion.graph.Play();
            return motion;
        }
        internal void Dispose(){Restore();Destroy(this);}
        void Restore(){if(graph.IsValid())graph.Destroy();if(animator){animator.applyRootMotion=oldRoot;animator.cullingMode=oldCulling;animator.enabled=oldEnabled;animator=null;}}
        void OnDestroy(){Restore();}
        void OnDisable(){Restore();}
    }
}
