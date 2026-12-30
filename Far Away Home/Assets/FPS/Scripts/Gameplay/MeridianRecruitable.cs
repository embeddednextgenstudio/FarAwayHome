using System.Linq;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed class MeridianRecruitable : MonoBehaviour
    {
        public CompanionBedSleep HomeTemplate;
        public RuntimeAnimatorController CompanionController;
        public string ResidentId;
        public bool Female=true;
        public enum RecruitmentRole { Civilian, Performer, EventAudience, OnDuty }
        public RecruitmentRole Role;
        string response;
        float responseUntil;
        bool prompt;
        bool recruited;
        bool restoring;
        internal bool ManagedByCarrier;
        internal System.Action ReturnedToCarrier;

        internal CompanionBedSleep RestoreCarrierRecruit()
        {
            restoring = true;
            try { return Recruit(); }
            finally { restoring = false; }
        }
        void Start()
        {
            // Preserve old save flags, but event roles stay at their venue and
            // excess legacy contacts remain civilians instead of spawning an unlimited squad.
            if(!ManagedByCarrier && PlayerPrefs.GetInt("FarAwayHome.Recruit."+ResidentId,0)==1){restoring=true;try{Recruit();}finally{restoring=false;}}
        }

        void Update()
        {
            if(ManagedByCarrier||!Female||recruited)return;
            if(CivilianMedicalResponse.IsDowned(transform)){prompt=false;return;}
            if(Time.timeScale<=0||HomeCompanionComputer.CapturesInput||PhotoMode.CapturesInput||
                FieldTerminal.CapturesInput||Social.SocialWorld.CapturesInput)
            {
                prompt=false;return;
            }

            var camera=Camera.main;
            prompt=camera && (camera.transform.position-transform.position).sqrMagnitude<12 &&
                Physics.Raycast(camera.transform.position,camera.transform.forward,out var hit,3.2f,~0,QueryTriggerInteraction.Ignore)&&hit.transform.IsChildOf(transform);
            if(prompt&&(Keyboard.current?.eKey.wasPressedThisFrame==true||Gamepad.current?.buttonWest.wasPressedThisFrame==true))
            {
                if(Recruit())
                {
                    PlayerPrefs.SetInt("FarAwayHome.Recruit."+ResidentId,1);
                    PlayerPrefs.Save();
                }
            }
        }

        public CompanionBedSleep Recruit()
        {
            if(recruited||!Female||!HomeTemplate||!CompanionController||CivilianMedicalResponse.IsDowned(transform))return null;
            if(!CompanionRecruitmentRules.CanJoin(this,restoring,out var refusal))
            {
                if(!restoring){response=ResidentId+": "+refusal;responseUntil=Time.unscaledTime+6;Social.SocialWorld.Instance?.Subtitle(response,6);}
                return null;
            }
            var social=Social.SocialWorld.Instance;
            if(!restoring&&social&&social.HasBoundary(Social.SocialWorld.FemaleId(ResidentId)))
            {social.Subtitle(ResidentId+": I need some space. Please respect my decision.",5);return null;}
            var source=GetComponentInChildren<Animator>();
            var player=FindAnyObjectByType<PlayerCharacterController>();
            if(!source||!source.avatar||!source.avatar.isHuman||!player)return null;
            var staging=new GameObject("Recruitment setup");
            staging.SetActive(false);
            var go=Instantiate(source.gameObject,staging.transform,false);
            go.name="Resident ally "+ResidentId;
            var identity=go.GetComponent<Social.SocialIdentity>();if(!identity)identity=go.AddComponent<Social.SocialIdentity>();
            identity.Id=Social.SocialWorld.FemaleId(ResidentId);identity.DisplayName=ResidentId;identity.Female=true;
            var animator=go.GetComponent<Animator>();
            if (ManagedByCarrier && ResidentId == "Naomi")
                CarrierCrewContact.ConfigureNaomi(go, Resources.Load<HomeUmaCompanionSettings>("CompanionDesigner/UMA Options"), CompanionController);
            animator.runtimeAnimatorController=CompanionController;animator.applyRootMotion=false;animator.fireEvents=false;
            // A source may currently be dancing or exercising. Do not clone that
            // evaluated pose into the companion's initial locomotion state.
            var agent=go.GetComponent<NavMeshAgent>();
            if(!agent)agent=go.AddComponent<NavMeshAgent>();
            agent.enabled=false;agent.radius=.28f;agent.height=1.8f;agent.speed=3.8f;agent.acceleration=12;
            var actor=go.GetComponent<Actor>();
            if(!actor)actor=go.AddComponent<Actor>();
            actor.Affiliation=player.GetComponent<Actor>().Affiliation;
            actor.AimPoint=animator.GetBoneTransform(HumanBodyBones.Chest);
            var health=go.GetComponent<Health>();
            if(!health)health=go.AddComponent<Health>();
            health.MaxHealth=100;health.CurrentHealth=100;
            if(!go.GetComponent<CapsuleCollider>())
            {
                var body=go.AddComponent<CapsuleCollider>();body.center=Vector3.up*.9f;body.height=1.8f;body.radius=.27f;
            }
            var follower=go.AddComponent<MainHubFemaleSoldierCompanion>();follower.AllowUnarmed=true;
            go.AddComponent<MainHubCompanionAnimatorDriver>();
            var home=go.AddComponent<CompanionBedSleep>();home.CopyHomeSetup(HomeTemplate);
            home.CompanionName=ResidentId;home.AlternateCompanion=HomeTemplate;
            go.SetActive(false);
            go.transform.SetParent(null,true);
            go.transform.SetPositionAndRotation(transform.position,transform.rotation);
            go.SetActive(true);
            animator.Rebind();animator.Update(0);
            var origin=go.AddComponent<RecruitedCompanionOrigin>();origin.Source=this;
            if(!ManagedByCarrier && NavMesh.SamplePosition(go.transform.position,out var point,1f,NavMesh.AllAreas))
            {
                go.transform.position=point.position;agent.enabled=true;
            }
            recruited=true;
            gameObject.SetActive(false);
            Destroy(staging);
            return home;
        }

        public void ReturnToCivilianLife()
        {
            recruited=false;prompt=false;
            PlayerPrefs.SetInt("FarAwayHome.Recruit."+ResidentId,0);PlayerPrefs.Save();
            gameObject.SetActive(true);
            ReturnedToCarrier?.Invoke();
        }

        void OnGUI()
        {
            if (ManagedByCarrier) return;
            if(response!=null&&!Social.SocialWorld.Instance&&Time.unscaledTime<responseUntil&&!PhotoMode.CapturesInput)
                GUI.Box(new Rect((Screen.width-650)*.5f,Screen.height*.76f,650,56),response);
            if(prompt&&!recruited&&Female)GUI.Box(new Rect((Screen.width-360)*.5f,Screen.height*.68f,360,32),
                CompanionRecruitmentRules.IsEventRole(this)?"E / X    Ask "+ResidentId+" · attending the show":
                "E / X    Ask "+ResidentId+" to join · G to talk");
        }
    }
}
