using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    public sealed class PoolActorSwimmer : MonoBehaviour
    {
        public CommunalPool Pool;
        public float Phase;
        internal bool ShorelineRoute;
        internal Vector2 ShoreCenter;
        internal Vector2 ShoreRadius = new Vector2(2.8f, 2.1f);
        Animator animator;
        Transform leftArm,rightArm,leftForearm,rightForearm,leftLeg,rightLeg;
        Quaternion la,ra,lf,rf,ll,rl;
        MainHubFemaleSoldierCompanion follower;
        MainHubCompanionAnimatorDriver driver;
        CompanionBedSleep companion;
        NavMeshAgent nav;
        bool followerEnabled,driverEnabled,companionEnabled,navEnabled,animatorEnabled;
        bool initialized;
        float started;
        WaterActivityWardrobe clothing;
        GameObject stowedWeapon;
        bool restoreWeaponVisibility;
        public void BeginCompanion(CompanionBedSleep ally)
        {
            companion=ally;
            ally.WakeUp();
            companionEnabled=ally.enabled;ally.enabled=false;
            follower=GetComponent<MainHubFemaleSoldierCompanion>();
            if (follower)
            {
                followerEnabled = follower.enabled;
                StowWeapon();
                follower.enabled = false;
            }
            driver=GetComponent<MainHubCompanionAnimatorDriver>();
            if(driver){driverEnabled=driver.enabled;driver.enabled=false;}
            nav=GetComponent<NavMeshAgent>();
            if(nav){navEnabled=nav.enabled;nav.enabled=false;}
            Bind();
        }
        void Start()
        {
            clothing=WaterActivityWardrobe.Acquire(transform);
            if (!follower) follower = GetComponent<MainHubFemaleSoldierCompanion>();
            StowWeapon();
            if(!initialized)Bind();
        }
        void Bind()
        {
            animator=GetComponentInChildren<Animator>();
            if(!animator||!animator.isHuman||!Pool)return;
            animatorEnabled=animator.enabled;animator.enabled=false;
            leftArm=animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightArm=animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            leftForearm=animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            rightForearm=animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            leftLeg=animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            rightLeg=animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            if(!leftArm||!rightArm||!leftForearm||!rightForearm||!leftLeg||!rightLeg){animator.enabled=animatorEnabled;return;}
            la=leftArm.localRotation;ra=rightArm.localRotation;
            lf=leftForearm.localRotation;rf=rightForearm.localRotation;
            ll=leftLeg.localRotation;rl=rightLeg.localRotation;
            started=Time.time;initialized=true;
        }
        void LateUpdate()
        {
            if(!Pool)return;
            StowWeapon();
            if(!leftArm||!rightArm||!leftLeg||!rightLeg){Bind();if(!leftArm||!rightArm||!leftLeg||!rightLeg)return;}
            if(!initialized)return;
            float t=(Time.time-started)*.15f+Phase;
            Vector2 radius = ShorelineRoute ? ShoreRadius : new Vector2(Pool.WaterSize.x * .30f, Pool.WaterSize.y * .23f);
            Vector2 center = ShorelineRoute ? ShoreCenter : Vector2.zero;
            var local=new Vector3(center.x + Mathf.Cos(t)*radius.x,Pool.Surface-.06f+Mathf.Sin(t*7)*.035f,center.y + Mathf.Sin(t)*radius.y);
            var direction=Pool.transform.TransformDirection(new Vector3(-Mathf.Sin(t)*radius.x,0,Mathf.Cos(t)*radius.y));
            var position=Pool.transform.TransformPoint(local);
            var rotation=Quaternion.LookRotation(direction,Vector3.up)*Quaternion.Euler(90,0,0);
            if(Pool.Waves){position.y=Pool.Waves.HeightAt(position)-.06f;rotation=Quaternion.FromToRotation(Vector3.up,Pool.Waves.NormalAt(position))*rotation;}
            transform.SetPositionAndRotation(position,rotation);
            float stroke=(Time.time-started)*3.2f+Phase;
            leftArm.localRotation=la*Quaternion.Euler(Mathf.Sin(stroke)*42,0,-28);
            rightArm.localRotation=ra*Quaternion.Euler(Mathf.Sin(stroke+Mathf.PI)*42,0,28);
            leftForearm.localRotation=lf*Quaternion.Euler(0,0,-35-Mathf.Max(0,Mathf.Sin(stroke))*25);
            rightForearm.localRotation=rf*Quaternion.Euler(0,0,35+Mathf.Max(0,Mathf.Sin(stroke+Mathf.PI))*25);
            leftLeg.localRotation=ll*Quaternion.Euler(Mathf.Sin(stroke*2)*11,0,0);
            rightLeg.localRotation=rl*Quaternion.Euler(-Mathf.Sin(stroke*2)*11,0,0);
        }
        internal void FinishAmbientSwim()
        {
            if (animator) animator.enabled = animatorEnabled;
            enabled = false;
            initialized = false;
            leftArm = rightArm = leftLeg = rightLeg = null;
        }

        void StowWeapon()
        {
            var weapon = follower ? follower.VisibleWeapon : null;
            if (stowedWeapon != weapon)
            {
                RestoreWeapon();
                stowedWeapon = weapon;
                restoreWeaponVisibility = weapon && weapon.activeSelf;
            }
            if (stowedWeapon && stowedWeapon.activeSelf) stowedWeapon.SetActive(false);
        }

        void RestoreWeapon()
        {
            if (stowedWeapon && restoreWeaponVisibility) stowedWeapon.SetActive(true);
            stowedWeapon = null;
            restoreWeaponVisibility = false;
        }

        void OnDisable() => RestoreWeapon();
        void OnDestroy()
        {
            RestoreWeapon();
            clothing?.Dispose();
        }
        public void EndSwim()
        {
            if(!companion)return;
            enabled=false;
            if(Pool&&Pool.ExitPoint)
            {
                transform.SetPositionAndRotation(Pool.ExitPoint.position+Vector3.right*Mathf.Sin(Phase)*2,
                    Pool.ExitPoint.rotation);
            }
            if(animator)animator.enabled=animatorEnabled;
            if(nav){if(NavMesh.SamplePosition(transform.position,out var h,2,NavMesh.AllAreas)){transform.position=h.position;nav.enabled=navEnabled;}}
            if(follower)follower.enabled=followerEnabled;
            if(driver)driver.enabled=driverEnabled;
            companion.enabled=companionEnabled;
            Destroy(this);
        }
    }
}
