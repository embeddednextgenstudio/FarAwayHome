using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Animations;
namespace FarAwayHome.Gameplay
{
    // Scanned figures retain their authored pose and use a subtle breathing shape.
    // They are stationary visitors until a real locomotion rig is supplied.
    public sealed class PoseAwareResident : MonoBehaviour
    {
        public bool Seated;
        public string CharacterName;
        public AnimationClip IdleAnimation;
        PlayableGraph idleGraph;
        bool idleRunning;
        public float SeatSupportHeight;
        BoxCollider bed;
        Renderer[] geometry;
        public void PlaceOnBed(BoxCollider mattress)
        {
            bed=mattress;
            AlignWithBed();
        }
        void AlignWithBed()
        {
            if(!bed)return;
            transform.rotation=Quaternion.LookRotation(bed.transform.forward,Vector3.up);
            if(geometry==null)geometry=GetComponentsInChildren<Renderer>();
            Bounds bounds=new Bounds();bool found=false;
            foreach(var renderer in geometry)
            {
                if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy||renderer is ParticleSystemRenderer)continue;
                if(!found){bounds=renderer.bounds;found=true;}else bounds.Encapsulate(renderer.bounds);
            }
            if(!found)return;
            Vector3 center=bed.bounds.center;
            transform.position+=new Vector3(center.x-bounds.center.x,
                bed.bounds.max.y+.025f-(bounds.min.y+SeatSupportHeight),center.z-bounds.center.z);
        }
        SkinnedMeshRenderer[] skins;
        float nextDistance;
        bool nearby=true;
        void Awake()=>skins=GetComponentsInChildren<SkinnedMeshRenderer>();
        void OnEnable()
        {
            skins=GetComponentsInChildren<SkinnedMeshRenderer>();
            var animator=GetComponent<Animator>();
            if(enabled&&IdleAnimation&&animator)
            {
                idleGraph=PlayableGraph.Create("Pose-preserving companion idle");
                var clip=AnimationClipPlayable.Create(idleGraph,IdleAnimation);
                var output=AnimationPlayableOutput.Create(idleGraph,"Pose idle",animator);
                output.SetSourcePlayable(clip);output.SetWeight(1);
                idleGraph.Play();idleRunning=true;
            }
        }
        void OnDisable(){if(idleGraph.IsValid())idleGraph.Destroy();idleRunning=false;}
        void OnDestroy(){if(idleGraph.IsValid())idleGraph.Destroy();}
        void LateUpdate()
        {
            if(bed)AlignWithBed();
            if(Time.unscaledTime>=nextDistance)
            {nextDistance=Time.unscaledTime+1;var camera=Camera.main;nearby=!camera||(camera.transform.position-transform.position).sqrMagnitude<60*60;}
            if(idleGraph.IsValid()&&nearby!=idleRunning)
            {if(nearby)idleGraph.Play();else idleGraph.Stop();idleRunning=nearby;}
            if(!nearby)return;
            float value=(.5f+.5f*Mathf.Sin(Time.time*1.25f))*55;
            foreach(var skin in skins)
            {
                if(!skin||!skin.sharedMesh)continue;
                int index=skin.sharedMesh.GetBlendShapeIndex("QuietBreathing");
                if(index<0)for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)
                    if(skin.sharedMesh.GetBlendShapeName(i).EndsWith("QuietBreathing")){index=i;break;}
                if(index>=0)skin.SetBlendShapeWeight(index,value);
            }
        }
    }
}
