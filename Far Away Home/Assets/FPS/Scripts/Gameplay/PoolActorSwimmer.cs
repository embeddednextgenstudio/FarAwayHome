using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;
using Unity.FPS.Game;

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
        float started, routeAngle, exitAt, exitDuration;
        bool approachingEdge, returnToDeck;
        Vector3 exitStart, exitTarget;
        Transform head;
        ActivityClipPlayback swimming;
        static AnimationClip swimClip, treadClip, edgeClip;
        WaterActivityWardrobe clothing;
        GameObject stowedWeapon;
        bool restoreWeaponVisibility;
        readonly Dictionary<Renderer, bool> poolWeaponRenderers = new();
        readonly Dictionary<ImportedFPSWorldGun, bool> poolWeaponDrivers = new();
        float nextPoolWeaponScan;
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
            clothing=WaterActivityWardrobe.Acquire(transform, carrierPool: Pool && Pool.WeaponRack);
            if (!follower) follower = GetComponent<MainHubFemaleSoldierCompanion>();
            StowWeapon();
            if(!initialized)Bind();
        }
        void Bind()
        {
            animator=GetComponentInChildren<Animator>();
            if(!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid || !Pool) return;
            animatorEnabled = animator.enabled;
            swimClip ??= ActivityClipPlayback.Load("NpcSwimming/Swimming");
            treadClip ??= ActivityClipPlayback.Load("NpcSwimming/Treading Water");
            edgeClip ??= ActivityClipPlayback.Load("NpcSwimming/Swimming To Edge");
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (swimClip && head)
            {
                swimming = new ActivityClipPlayback(animator, swimClip, treadClip, edgeClip);
                started = Time.time;
                routeAngle = Phase;
                initialized = true;
                return;
            }
            animator.enabled = false;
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
            started = Time.time; routeAngle = Phase; initialized = true;
        }
        void LateUpdate()
        {
            if(!Pool)return;
            StowWeapon();
            if (!initialized) Bind();
            if (!initialized) return;
            float seconds = Time.time - started;
            float rest = Mathf.Repeat(seconds + Phase * 7f, 20f);
            float tread = swimming != null && treadClip && !approachingEdge
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(15f, 15.6f, rest)) *
                  Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18.8f, 18.2f, rest))
                : 0f;
            routeAngle += Time.deltaTime * .15f * (1f - tread);
            float t = routeAngle;
            Vector2 radius = ShorelineRoute ? ShoreRadius : new Vector2(Pool.WaterSize.x * .30f, Pool.WaterSize.y * .23f);
            Vector2 center = ShorelineRoute ? ShoreCenter : Vector2.zero;
            var local=new Vector3(center.x + Mathf.Cos(t)*radius.x,Pool.Surface-.06f+Mathf.Sin(t*7)*.035f,center.y + Mathf.Sin(t)*radius.y);
            var direction=Pool.transform.TransformDirection(new Vector3(-Mathf.Sin(t)*radius.x,0,Mathf.Cos(t)*radius.y));
            var position=Pool.transform.TransformPoint(local);
            float edgeTime = Time.time - exitAt;
            if (approachingEdge)
            {
                position = Vector3.Lerp(exitStart, exitTarget, Mathf.Clamp01(edgeTime / exitDuration));
                position.y = Pool.transform.TransformPoint(Vector3.up * Pool.Surface).y - .06f;
                Vector3 edgeDirection = Vector3.ProjectOnPlane(exitTarget - exitStart, Vector3.up);
                if (edgeDirection.sqrMagnitude > .001f) direction = edgeDirection;
            }
            var rotation = Quaternion.LookRotation(direction, Vector3.up);
            if (swimming == null) rotation *= Quaternion.Euler(90, 0, 0);
            if (Pool.Waves)
            {
                position.y = Pool.Waves.HeightAt(position) - .06f;
                rotation = Quaternion.FromToRotation(Vector3.up, Pool.Waves.NormalAt(position)) * rotation;
            }
            transform.SetPositionAndRotation(position, rotation);
            if (swimming != null)
            {
                if (approachingEdge && edgeClip)
                    swimming.Sample(2, edgeTime / exitDuration * edgeClip.length, loop: false);
                else swimming.Sample(0, seconds + Phase, 1, tread);
                if (head) transform.position += Vector3.up * (position.y + .14f - head.position.y);
            }
            if (returnToDeck && edgeTime >= exitDuration)
            {
                EndSwim();
                return;
            }
            if (swimming != null) return;
            float stroke=(Time.time-started)*3.2f+Phase;
            leftArm.localRotation=la*Quaternion.Euler(Mathf.Sin(stroke)*42,0,-28);
            rightArm.localRotation=ra*Quaternion.Euler(Mathf.Sin(stroke+Mathf.PI)*42,0,28);
            leftForearm.localRotation=lf*Quaternion.Euler(0,0,-35-Mathf.Max(0,Mathf.Sin(stroke))*25);
            rightForearm.localRotation=rf*Quaternion.Euler(0,0,35+Mathf.Max(0,Mathf.Sin(stroke+Mathf.PI))*25);
            leftLeg.localRotation=ll*Quaternion.Euler(Mathf.Sin(stroke*2)*11,0,0);
            rightLeg.localRotation=rl*Quaternion.Euler(-Mathf.Sin(stroke*2)*11,0,0);
        }
        internal void ApproachEdge(Vector3 target, float duration)
        {
            if (!initialized || approachingEdge) return;
            approachingEdge = true;
            exitStart = transform.position;
            exitTarget = target;
            exitAt = Time.time;
            exitDuration = Mathf.Max(.1f, duration);
        }

        internal void SwimToDeck()
        {
            if (!Pool || !Pool.ExitPoint || !initialized)
            {
                EndSwim();
                return;
            }
            float distance = Vector3.ProjectOnPlane(Pool.ExitPoint.position - transform.position, Vector3.up).magnitude;
            ApproachEdge(Pool.ExitPoint.position, Mathf.Clamp(distance / 2f, 1.5f, 5f));
            returnToDeck = true;
        }

        internal void FinishAmbientSwim() => enabled = false;

        void StowWeapon()
        {
            var weapon = follower ? follower.VisibleWeapon : null;
            if (Pool && Pool.WeaponRack)
            {
                foreach (var entry in poolWeaponRenderers) if (entry.Key) entry.Key.enabled = false;
                if (Time.unscaledTime >= nextPoolWeaponScan)
                {
                    nextPoolWeaponScan = Time.unscaledTime + .25f;
                    if (weapon) Pool.WeaponRack.Store(transform, weapon);
                    foreach (var controller in GetComponentsInChildren<WeaponController>(true))
                    {
                        var root = controller.WeaponRoot ? controller.WeaponRoot : controller.gameObject;
                        Pool.WeaponRack.Store(transform, root);
                        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true)) HidePoolWeapon(renderer);
                    }
                    foreach (var imported in GetComponentsInChildren<ImportedFPSWorldGun>(true))
                    {
                        if (!poolWeaponDrivers.ContainsKey(imported)) poolWeaponDrivers.Add(imported, imported.enabled);
                        imported.enabled = false;
                        if (!imported.ImportedModel) continue;
                        Pool.WeaponRack.Store(transform, imported.ImportedModel);
                        foreach (var renderer in imported.ImportedModel.GetComponentsInChildren<Renderer>(true)) HidePoolWeapon(renderer);
                    }
                    // Some authored character rigs have a rifle or pistol as part of the hierarchy.
                    foreach (var renderer in GetComponentsInChildren<Renderer>(true))
                        for (var branch = renderer.transform; branch && branch != transform; branch = branch.parent)
                        {
                            string name = branch.name.ToLowerInvariant();
                            if (!name.StartsWith("weapon_") && !name.Contains("rifle") && !name.Contains("pistol") && !name.Contains("gun")) continue;
                            Pool.WeaponRack.Store(transform, branch.gameObject);
                            HidePoolWeapon(renderer);
                            break;
                        }
                }
            }
            if (stowedWeapon != weapon)
            {
                RestoreWeapon();
                stowedWeapon = weapon;
                restoreWeaponVisibility = weapon && weapon.activeSelf;
            }
            if (stowedWeapon && stowedWeapon.activeSelf) stowedWeapon.SetActive(false);
        }

        void HidePoolWeapon(Renderer renderer)
        {
            if (!renderer) return;
            if (!poolWeaponRenderers.ContainsKey(renderer)) poolWeaponRenderers.Add(renderer, renderer.enabled);
            renderer.enabled = false;
        }

        void RestoreWeapon()
        {
            if (stowedWeapon && restoreWeaponVisibility) stowedWeapon.SetActive(true);
            stowedWeapon = null;
            restoreWeaponVisibility = false;
        }

        void OnDisable()
        {
            RestoreWeapon();
            foreach (var entry in poolWeaponRenderers) if (entry.Key) entry.Key.enabled = entry.Value;
            foreach (var entry in poolWeaponDrivers) if (entry.Key) entry.Key.enabled = entry.Value;
            poolWeaponRenderers.Clear();
            poolWeaponDrivers.Clear();
            nextPoolWeaponScan = 0;
            if (Pool && Pool.WeaponRack)
            {
                Pool.WeaponRack.Retrieve(transform);
                clothing?.Dispose();
                clothing = null;
            }
            swimming?.Dispose();
            swimming = null;
            if (initialized && animator) animator.enabled = animatorEnabled;
            initialized = approachingEdge = returnToDeck = false;
        }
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
            if(nav){if(NavMesh.SamplePosition(transform.position,out var h,2,NavMesh.AllAreas)){transform.position=h.position;nav.enabled=navEnabled;}}
            if(follower)follower.enabled=followerEnabled;
            if(driver)driver.enabled=driverEnabled;
            companion.enabled=companionEnabled;
            Destroy(this);
        }
    }
}
