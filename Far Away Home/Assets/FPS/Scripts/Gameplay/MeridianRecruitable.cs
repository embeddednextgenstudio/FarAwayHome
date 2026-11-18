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
        bool prompt;
        bool recruited;
        void Start()
        {
            if(PlayerPrefs.GetInt("FarAwayHome.Recruit."+ResidentId,0)==1)Recruit();
        }

        void Update()
        {
            if(!Female||recruited)return;
            if(Time.timeScale<=0||HomeCompanionComputer.CapturesInput||PhotoMode.CapturesInput)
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
            if(recruited||!Female||!HomeTemplate||!CompanionController)return null;
            var source=GetComponentInChildren<Animator>();
            var player=FindAnyObjectByType<PlayerCharacterController>();
            if(!source||!source.avatar||!source.avatar.isHuman||!player)return null;
            var staging=new GameObject("Recruitment setup");
            staging.SetActive(false);
            var go=Instantiate(source.gameObject,staging.transform,false);
            go.name="Resident ally "+ResidentId;
            var animator=go.GetComponent<Animator>();
            animator.runtimeAnimatorController=CompanionController;animator.applyRootMotion=false;animator.fireEvents=false;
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
            if(NavMesh.SamplePosition(go.transform.position,out var point,1f,NavMesh.AllAreas))
            {
                go.transform.position=point.position;agent.enabled=true;
            }
            recruited=true;
            gameObject.SetActive(false);
            Destroy(staging);
            return home;
        }

        void OnGUI()
        {
            if(prompt&&!recruited&&Female)GUI.Box(new Rect((Screen.width-360)*.5f,Screen.height*.68f,360,32),
                "E / X    Invite "+ResidentId+" to join you");
        }
    }
}
