using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Unity.FPS.Game;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(12500)]
    public sealed class ImportedFPSWorldGun : MonoBehaviour
    {
        ImportedFPSLibrary library;
        GameObject owner, model;
        Animator body;
        Transform main, left, right;
        WeaponController weapon;
        MainHubGuard guard;
        CompanionRinseMotion.Limb leftArm, rightArm;
        readonly List<(CompanionRinseMotion.Joint joint, Transform child, Transform source, Transform sourceChild)> fingers = new();
        Quaternion leftWristOffset, rightWristOffset;
        readonly List<Renderer> oldRenderers = new();
        WeaponAnimationBlend animation;
        float end;
        bool lastVisible;
        bool duty, raised;
        Vector3 aim;
        float recoilAt=-1;
        internal Vector3 DutyMuzzle => main ? main.TransformPoint(0,-.015f,.51f) : transform.position+Vector3.up*1.35f;
        internal void SetDuty(bool value,Vector3 target=default)
        {
            duty=true;raised=value;aim=target;
            if(!value && model) model.SetActive(false);
        }
        internal float ReloadDuty()
        {
            Play(library.Reload);
            return library.Reload ? library.Reload.length : 2f;
        }
        public GameObject ImportedModel => model;
        public string CurrentMotion { get; private set; }
        internal void Initialize(ImportedFPSLibrary config, GameObject actor, Animator skeleton,
            WeaponController controller, MainHubGuard officer)
        {
            library=config;owner=actor;body=skeleton;weapon=controller;guard=officer;
            if(!body || !body.isHuman){enabled=false;return;}
            if(!body.GetBoneTransform(HumanBodyBones.RightHand))
                AnimatorUtility.DeoptimizeTransformHierarchy(body.gameObject);
            // Hide only the embedded rifle, never the character's arms/body.
            if(weapon && weapon.WeaponRoot)
                oldRenderers.AddRange(weapon.WeaponRoot.GetComponentsInChildren<Renderer>(true));
            else foreach(var renderer in body.GetComponentsInChildren<Renderer>(true))
            {
                for(var t=renderer.transform;t&&t!=body.transform;t=t.parent)
                    if(t.name=="Weapon_R" || t.name.StartsWith("Weapon_Rifle"))
                    {oldRenderers.Add(renderer);break;}
            }
            foreach(var renderer in oldRenderers)renderer.enabled=false;
            // A second Spine under a UMA hierarchy breaks AvatarBuilder on a wardrobe refresh.
            bool patrol=actor.GetComponent<PoliceResponder>();
            model=Instantiate(config.Model,patrol?null:body.transform);
            if(patrol && model.scene!=actor.scene)UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(model,actor.scene);
            ImportedFPSLibrary.RemoveAuthoringCameras(model);
            model.name="BarcodeGames · world M4";
            foreach(var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))r.enabled=false;
            foreach(var t in model.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer=0;
                if(t.name=="Main_j")main=t;
                if(t.name=="LeftHand")left=t;
                if(t.name=="RightHand")right=t;
                if(t.name=="Mag2_j")t.gameObject.SetActive(false);
            }
            var a=model.GetComponent<Animator>();if(!a)a=model.AddComponent<Animator>();
            a.applyRootMotion=false;a.fireEvents=false;a.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
            animation = new WeaponAnimationBlend(a);
            Play(config.Idle);
            leftArm=new CompanionRinseMotion.Limb(body,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand);
            rightArm=new CompanionRinseMotion.Limb(body,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand);
            leftWristOffset=WristOffset(true);
            rightWristOffset=WristOffset(false);
            ConfigureFingers();
            if(weapon)weapon.OnShootProcessed+=Fire;
            if(guard)guard.WeaponFired+=Fire;
            CurrentMotion="Idle";
            lastVisible=true;
        }
        public void Fire()
        {
            recoilAt=Time.time;
            if (library.Fire && CurrentMotion == library.Fire.name && Time.time < end) return;
            Play(library.Fire);
        }
        void Play(AnimationClip clip)
        {
            if (!clip || animation == null) return;
            animation.Play(clip);
            CurrentMotion = clip.name;
            end = clip == library.Idle ? float.PositiveInfinity : Time.time + clip.length;
        }
        void Update()
        {
            if(!model || !owner || animation == null)return;
            foreach(var f in fingers)f.joint.Restore();
            leftArm?.Restore();rightArm?.Restore();
            if(!model)return;
            var camera=Camera.main;
            bool visible=(!duty || raised) && (!guard || guard.WeaponVisible) && (!weapon || weapon.WeaponRoot.activeInHierarchy) &&
                (!camera || (camera.transform.position-owner.transform.position).sqrMagnitude<14400);
            model.SetActive(visible);
            if(visible!=lastVisible){if(visible)animation.Resume();else animation.Pause();lastVisible=visible;}
            if (visible) animation.UpdateBlend();
            if(visible && Time.time>=end)Play(library.Idle);
        }
        void LateUpdate()
        {
            if(!model || !model.activeInHierarchy || !main || !body || !body.avatar || !body.isHuman)return;
            foreach(var renderer in oldRenderers)if(renderer)renderer.enabled=false;
            var direction=guard?guard.WeaponDirection:owner.transform.forward;
            if(direction.sqrMagnitude<.01f)direction=owner.transform.forward;
            var rotation=Quaternion.LookRotation(direction,Vector3.up);
            var anchor=owner.transform.position+Vector3.up*1.31f+owner.transform.right*.12f+owner.transform.forward*.30f;
            if(duty)
            {
                var shoulder=body.GetBoneTransform(HumanBodyBones.RightUpperArm);
                if(shoulder)anchor=shoulder.position-owner.transform.right*.07f+owner.transform.forward*.31f;
                var delta=aim-anchor;
                if(delta.sqrMagnitude>.01f)rotation=Quaternion.LookRotation(delta,Vector3.up);
                float kick=Mathf.Clamp01(1-(Time.time-recoilAt)*8);
                rotation*=Quaternion.Euler(-3f*kick,0,0);
                anchor-=rotation*Vector3.forward*(kick*.045f);
            }
            model.transform.SetPositionAndRotation(anchor-rotation*new Vector3(.06f,1.45f,.12f),rotation);
            model.transform.localScale=Vector3.one;
            var s=model.transform.lossyScale;
            model.transform.localScale=new Vector3(1/Mathf.Max(.001f,Mathf.Abs(s.x)),1/Mathf.Max(.001f,Mathf.Abs(s.y)),1/Mathf.Max(.001f,Mathf.Abs(s.z)));
            if(duty)model.transform.position+=anchor-main.position;
            // Both hands use the authored animation's wrist positions. Preserve each character's wrist axes.
            if(left&&leftArm!=null)leftArm.Reach(left.position,owner.transform.right*-1-Vector3.up,true,HandFrame(left)*leftWristOffset);
            if(right&&rightArm!=null)rightArm.Reach(right.position,owner.transform.right-Vector3.up,true,HandFrame(right)*rightWristOffset);
            foreach(var f in fingers)
            {
                Vector3 a=f.child.position-f.joint.Bone.position,b=f.sourceChild.position-f.source.position;
                if(a.sqrMagnitude>.000001f && b.sqrMagnitude>.000001f)
                    f.joint.SetWorldRotation(Quaternion.FromToRotation(a,b)*f.joint.Bone.rotation);
            }
            if(weapon && weapon.WeaponMuzzle)
                weapon.WeaponMuzzle.SetPositionAndRotation(main.TransformPoint(0,-.015f,.51f),rotation);
        }
        Quaternion HandFrame(Transform source)
        {
            if(!source)return Quaternion.identity;
            var mid=Find(source,source.name+"Middle1");
            var index=Find(source,source.name+"Index1");
            if(!mid||!index)return source.rotation;
            return Quaternion.LookRotation(mid.position-source.position,Vector3.Cross(mid.position-source.position,index.position-mid.position));
        }
        Quaternion WristOffset(bool isLeft)
        {
            var hand=body.GetBoneTransform(isLeft?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
            var middle=body.GetBoneTransform(isLeft?HumanBodyBones.LeftMiddleProximal:HumanBodyBones.RightMiddleProximal);
            var index=body.GetBoneTransform(isLeft?HumanBodyBones.LeftIndexProximal:HumanBodyBones.RightIndexProximal);
            if(!hand||!middle||!index)return Quaternion.identity;
            var frame=Quaternion.LookRotation(middle.position-hand.position,Vector3.Cross(middle.position-hand.position,index.position-middle.position));
            return Quaternion.Inverse(frame)*hand.rotation;
        }
        static Transform Find(Transform root,string name)
        {
            foreach(var t in root.GetComponentsInChildren<Transform>())if(t.name==name)return t;
            return null;
        }
        void ConfigureFingers()
        {
            foreach(bool isLeft in new[]{true,false})foreach(string finger in new[]{"Thumb","Index","Middle","Ring","Little"})
            {
                string side=isLeft?"Left":"Right";
                string sourceName=side+"Hand"+(finger=="Little"?"Pinky":finger);
                for(int n=1;n<=3;n++)
                {
                    string suffix=n==1?"Proximal":n==2?"Intermediate":"Distal";
                    if(!System.Enum.TryParse<HumanBodyBones>(side+finger+suffix,out var id))continue;
                    var target=body.GetBoneTransform(id);
                    var src=Find(isLeft?left:right,sourceName+n);
                    var next=Find(isLeft?left:right,sourceName+(n+1));
                    if(target&&target.childCount>0&&src&&next)
                        fingers.Add((new CompanionRinseMotion.Joint(target),target.GetChild(0),src,next));
                }
            }
        }
        void OnEnable(){animation?.Resume();lastVisible=true;}
        void OnDisable(){if(model)model.SetActive(false);leftArm?.Restore();rightArm?.Restore();animation?.Pause();}
        void OnDestroy()
        {
            if(weapon)weapon.OnShootProcessed-=Fire;
            if(guard)guard.WeaponFired-=Fire;
            animation?.Dispose();
            if(model)Destroy(model);
        }
    }
}
