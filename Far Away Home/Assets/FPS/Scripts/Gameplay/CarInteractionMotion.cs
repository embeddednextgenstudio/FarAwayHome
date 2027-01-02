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
        internal void SetDuration(float seconds)
        {
            if(graph.IsValid())graph.GetRootPlayable(0).SetSpeed(Duration/seconds);
            Duration=seconds;
        }
        internal static bool IsPlaying(GameObject actor) => actor && actor.GetComponent<CarInteractionMotion>();
        internal static CarInteractionMotion Play(GameObject actor,string name)
        {
            if(!actor || IsPlaying(actor)) return null;
            var clip=Resources.Load<AnimationClip>("CarInteraction/"+name);
            return PlayClip(actor,clip);
        }
        internal static CarInteractionMotion PlayClip(GameObject actor,AnimationClip clip)
        {
            string name=clip?clip.name:"";
            if(!actor)return null;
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
        internal static void HitPedestrian(Collider collider, float speed)
        {
            if (!collider || speed < 3f) return;
            MonoBehaviour civilian=collider.GetComponentInParent<MarsUmaCivilian>();
            if (!civilian) civilian=collider.GetComponentInParent<MeridianStreetWalker>();
            if (!civilian) civilian=collider.GetComponentInParent<Social.SocialResidentActor>();
            if (!civilian || !civilian.enabled || IsPlaying(civilian.gameObject)) return;
            var motion=Play(civilian.gameObject,"Hit By Car");
            if (!motion) return;
            motion.StartCoroutine(motion.React(civilian));
        }
        System.Collections.IEnumerator React(MonoBehaviour civilian)
        {
            var agent=civilian.GetComponent<UnityEngine.AI.NavMeshAgent>();
            bool wasEnabled=agent && agent.enabled;
            var locomotion=civilian.GetComponent<PenalColonyActor>();
            bool wasMoving=locomotion && locomotion.enabled;
            civilian.enabled=false;
            if(wasEnabled)agent.enabled=false;
            if(wasMoving)locomotion.enabled=false;
            yield return new WaitForSeconds(Duration);
            if(graph.IsValid())graph.Stop();
            yield return new WaitForSeconds(2f);
            Restore();
            if(wasMoving && locomotion)locomotion.enabled=true;
            if(wasEnabled && agent)agent.enabled=true;
            if(civilian)civilian.enabled=true;
            Destroy(this);
        }
        internal void Dispose(){Restore();Destroy(this);}
        void Restore(){if(graph.IsValid())graph.Destroy();if(animator){animator.applyRootMotion=oldRoot;animator.cullingMode=oldCulling;animator.enabled=oldEnabled;animator=null;}}
        void OnDestroy(){Restore();}
        void OnDisable(){Restore();}
    }
}
