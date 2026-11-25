using UnityEngine;
namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(350)]
    public sealed class ResortHumanMotion : MonoBehaviour
    {
        public bool Seated,Exercise=true;
        public float Phase;
        Animator animator;
        bool wasEnabled,ready,nearby=true;
        HumanPoseHandler handler;
        HumanPose original,pose;
        Transform leftFoot,rightFoot,hips;
        CompanionRinseMotion.Limb leftLeg,rightLeg;
        Vector3 basePosition;
        Quaternion baseRotation;
        float nextDistance,next;
        public float GroundingError {get;private set;}
        public static void PrepareVisual(GameObject visual)
        {
            HeroCelLighting.Attach(visual);
            ImportedFPSLibrary.RemoveAuthoringCameras(visual);
            foreach(var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
            {
                string ns=behaviour.GetType().Namespace??"";
                if(!ns.StartsWith("UMA")&&!(behaviour is ResortHumanMotion) && !(behaviour is HeroCelLighting))behaviour.enabled=false;
            }
            foreach(var collider in visual.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            foreach(var audio in visual.GetComponentsInChildren<AudioSource>(true))audio.enabled=false;
        }
        void LateUpdate()
        {
            if(!ready)
            {
                if(Time.time<next)return;
                next=Time.time+.5f;
                animator=GetComponentInChildren<Animator>();
                if(!animator||!animator.isHuman||!animator.avatar||!animator.avatar.isValid)return;
                wasEnabled=animator.enabled;animator.Rebind();animator.Update(0);
                handler=new HumanPoseHandler(animator.avatar,animator.transform);
                handler.GetHumanPose(ref original);
                pose=original;pose.muscles=(float[])original.muscles.Clone();
                // Imported rider clips can leave a large root translation in the
                // sampled pose. Activities supply their own grounded body origin.
                pose.bodyPosition=new Vector3(0,1,0);
                pose.bodyRotation=Quaternion.identity;
                leftFoot=animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                rightFoot=animator.GetBoneTransform(HumanBodyBones.RightFoot);
                hips=animator.GetBoneTransform(HumanBodyBones.Hips);
                leftLeg=new CompanionRinseMotion.Limb(animator,HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot);
                rightLeg=new CompanionRinseMotion.Limb(animator,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot);
                basePosition=transform.position;baseRotation=transform.rotation;
                if(!Seated&&Physics.Raycast(basePosition+Vector3.up*.45f,Vector3.down,out var floor,1.2f,~0,QueryTriggerInteraction.Ignore))basePosition.y=floor.point.y;
                animator.enabled=false;ready=true;
            }
            if(Time.unscaledTime>=nextDistance)
            {
                nextDistance=Time.unscaledTime+.5f;
                var camera=Camera.main;nearby=!camera||(camera.transform.position-basePosition).sqrMagnitude<75*75;
            }
            if(!nearby)return;
            float cycle=(1-Mathf.Cos((Time.time+Phase)*1.7f))*.5f;
            float bend=Seated?.68f:0;
            for(int i=0;i<pose.muscles.Length;i++)
            {
                string name=HumanTrait.MuscleName[i];float v=0;
                if(name.Contains("Upper Leg Front-Back"))v=bend;
                if(name.Contains("Lower Leg Stretch"))v=-bend*.9f;
                if(name.Contains("Arm Down-Up"))v=-.7f;
                if(name.Contains("Arm Front-Back"))v=Exercise?.35f:0;
                if(name.Contains("Forearm Stretch"))v=Exercise?-.45f:-.15f;
                pose.muscles[i]=v;
            }
            // HumanPose body positions depend on the imported avatar. Ground the
            // evaluated feet (or seat the pelvis) at the activity's world anchor.
            transform.SetPositionAndRotation(basePosition,baseRotation);
            handler.SetHumanPose(ref pose);
            if(animator.transform!=transform)animator.transform.localPosition=Vector3.zero;
            if(Seated&&hips)transform.position+=basePosition+Vector3.up*.08f-hips.position;
            else if(leftFoot&&rightFoot)
            {
                Vector3 feet=(leftFoot.position+rightFoot.position)*.5f;
                feet.y=Mathf.Min(leftFoot.position.y,rightFoot.position.y)-.065f;
                transform.position+=basePosition-feet;
                if(Exercise&&hips)
                {
                    Vector3 plantedLeft=leftFoot.position,plantedRight=rightFoot.position;
                    var leftRotation=leftFoot.rotation;var rightRotation=rightFoot.rotation;
                    hips.position-=Vector3.up*(cycle*.28f)+transform.forward*(cycle*.08f);
                    leftLeg.Reach(plantedLeft,transform.forward,true,leftRotation);
                    rightLeg.Reach(plantedRight,transform.forward,true,rightRotation);
                }
                GroundingError=Mathf.Abs(Mathf.Min(leftFoot.position.y,rightFoot.position.y)-.065f-basePosition.y);
            }
        }
        public void Restore()
        {
            if(!ready)return;
            handler.SetHumanPose(ref original);transform.SetPositionAndRotation(basePosition,baseRotation);
            if(animator)animator.enabled=wasEnabled;
            handler.Dispose();handler=null;ready=false;
        }
        void OnDestroy()
        {
            // The skeleton may already be destroyed. Only release the handler on teardown.
            if(handler!=null){handler.Dispose();handler=null;}
            ready=false;
        }
    }
}
