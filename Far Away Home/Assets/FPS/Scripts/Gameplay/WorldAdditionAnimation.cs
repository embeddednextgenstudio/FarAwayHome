using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Animations;
namespace FarAwayHome.Gameplay
{
    public sealed class WorldAdditionAnimation:MonoBehaviour
    {
        public AnimationClip Clip;
        public float SpinDegrees,OrbitRadius;
        PlayableGraph graph;
        Vector3 center;
        float phase;
        void Awake(){center=transform.position;phase=(transform.position.x+transform.position.z)*.17f;}
        void OnEnable()
        {
            if(!Clip)return;var animator=GetComponentInChildren<Animator>();if(!animator)return;
            animator.runtimeAnimatorController=null;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.CullCompletely;
            graph=PlayableGraph.Create("Nearby world asset animation");var motion=AnimationClipPlayable.Create(graph,Clip);
            var output=AnimationPlayableOutput.Create(graph,"Source animation",animator);output.SetSourcePlayable(motion);output.SetWeight(1);graph.Play();
        }
        void Update()
        {
            if(OrbitRadius>0){float a=Time.time*.13f+phase;transform.position=center+new Vector3(Mathf.Cos(a)*OrbitRadius,Mathf.Sin(a*2)*.5f,Mathf.Sin(a)*OrbitRadius);transform.rotation=Quaternion.LookRotation(new Vector3(-Mathf.Sin(a),0,Mathf.Cos(a)));}
            else if(SpinDegrees!=0)transform.Rotate(Vector3.up,SpinDegrees*Time.deltaTime,Space.Self);
        }
        void OnDisable(){if(graph.IsValid())graph.Destroy();}
        void OnDestroy(){if(graph.IsValid())graph.Destroy();}
    }
}
