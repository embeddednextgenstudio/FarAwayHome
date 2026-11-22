using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed class BotTrainingRange : MonoBehaviour
    {
        public GameObject TargetPrefab;
        public WeaponController PracticeWeapon;
        public Transform Console;
        public Transform[] Lanes;
        public NavMeshData Navigation;
        public float RoundSeconds=90;
        public enum PracticePattern { Tracking, Precision }
        public PracticePattern Pattern;
        public bool PresentationEnabled=true;
        public bool Running {get;private set;}
        public int PersonalBest => PlayerPrefs.GetInt("FarAwayHome.TrainingBest.v1."+Pattern,0);
        public string PatternName => Pattern==PracticePattern.Precision?"PRECISION / SOLO":"TRACKING / TEAM";
        TrainingRangePresentation presentation;
        public int Hits {get;private set;}
        public int DestroyedBots {get;private set;}
        public float Remaining => Mathf.Max(0, ends-Time.time);
        readonly List<TrainingBotTarget> targets=new();
        readonly List<MainHubFemaleSoldierCompanion> loaned=new();
        PlayerCharacterController player;
        NavMeshDataInstance navigationInstance;
        float ends, nextSpawn, nextPlayerSearch, resultUntil;
        string result;
        void Start(){if(PresentationEnabled&&!GetComponent<TrainingRangePresentation>())gameObject.AddComponent<TrainingRangePresentation>();}
        void OnEnable(){if(Navigation)navigationInstance=NavMesh.AddNavMeshData(Navigation);}
        void Update()
        {
            if(!player && Time.time>=nextPlayerSearch){nextPlayerSearch=Time.time+2;player=FindAnyObjectByType<PlayerCharacterController>();}
            if(!player)return;
            if(Running)
            {
                if(Time.time>=ends || Vector3.Distance(player.transform.position,transform.position)>85){StopRound();return;}
                if(Time.time>=nextSpawn){nextSpawn=Time.time+2;SpawnMissing();}
            }
            if(NearConsole && !Running && !FieldTerminal.CapturesInput && !PhotoMode.IsActive &&
                (Keyboard.current?.oKey.wasPressedThisFrame==true || Gamepad.current?.rightShoulder.wasPressedThisFrame==true))Pattern=Pattern==PracticePattern.Tracking?PracticePattern.Precision:PracticePattern.Tracking;
            if(NearConsole && !PhotoMode.IsActive && !FieldTerminal.CapturesInput && !DialogueCloseUp.IsActive &&
               (Keyboard.current?.tKey.wasPressedThisFrame==true || Gamepad.current?.buttonNorth.wasPressedThisFrame==true))
            {if(Running)StopRound();else StartRound();}
        }
        bool NearConsole=>player && Console && Vector3.Distance(player.transform.position,Console.position)<4;
        public void StartRound()
        {
            if(Running||!TargetPrefab||Lanes==null||Lanes.Length==0)return;
            Hits=DestroyedBots=0;result=null;Running=true;ends=Time.time+RoundSeconds;nextSpawn=Time.time+2;SpawnMissing();
            presentation=GetComponent<TrainingRangePresentation>();if(presentation)presentation.Ready();
            if(Pattern==PracticePattern.Tracking)foreach(var ally in FindObjectsByType<MainHubFemaleSoldierCompanion>())
                if(ally.isActiveAndEnabled && Vector3.Distance(ally.transform.position,transform.position)<38 && ally.BeginTrainingLoan(PracticeWeapon))loaned.Add(ally);
        }
        void SpawnMissing()
        {
            targets.RemoveAll(t=>!t);
            for(int i=0;i<Lanes.Length;i++)
            {
                bool occupied=false;foreach(var t in targets)if(t.Lane==i)occupied=true;if(occupied)continue;
                var target=Instantiate(TargetPrefab,Lanes[i].position,transform.rotation,transform);
                target.name="Training drone "+(i+1);
                // Retain the existing bot's meshes, collision and damage receivers. No live enemy weapons or world-objective events.
                foreach(var script in target.GetComponentsInChildren<MonoBehaviour>(true))
                    if(!(script is Health) && !(script is Actor) && !(script is Damageable))script.enabled=false;
                foreach(var audio in target.GetComponentsInChildren<AudioSource>(true)){audio.Stop();audio.playOnAwake=false;}
                foreach(var effect in target.GetComponentsInChildren<ParticleSystem>(true))effect.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                foreach(var light in target.GetComponentsInChildren<Light>(true))light.enabled=false;
                foreach(var agent in target.GetComponentsInChildren<NavMeshAgent>(true))agent.enabled=false;
                var actor=target.GetComponent<Actor>();actor.Affiliation=99;
                var health=target.GetComponent<Health>();health.MaxHealth=Pattern==PracticePattern.Precision?25:80;health.CurrentHealth=health.MaxHealth;
                var movement=target.AddComponent<TrainingBotTarget>();movement.Range=this;movement.Lane=i;targets.Add(movement);
            }
        }
        internal void RegisterHit(){Hits++;if(presentation)presentation.Contact(false);}
        internal void RegisterKill(){DestroyedBots++;if(presentation)presentation.Contact(true);}
        public void StopRound()
        {
            if(!Running)return;Running=false;
            foreach(var t in targets)if(t)Destroy(t.gameObject);targets.Clear();
            foreach(var ally in loaned)if(ally)ally.EndTrainingLoan();loaned.Clear();
            bool record=DestroyedBots>PersonalBest;if(record){PlayerPrefs.SetInt("FarAwayHome.TrainingBest.v1."+Pattern,DestroyedBots);PlayerPrefs.Save();}
            result=PatternName+" · "+DestroyedBots+" drones · "+Hits+" hits"+(record?" · NEW BEST":" · BEST "+PersonalBest);resultUntil=Time.time+15;
        }
        void OnDisable(){StopRound();if(navigationInstance.valid)navigationInstance.Remove();}
        void OnGUI()
        {
            if(PhotoMode.IsActive||!player)return;
            var style=new GUIStyle(GUI.skin.box){fontSize=Mathf.Max(18,Mathf.RoundToInt(Screen.height/48f)),wordWrap=true};
            float w=Mathf.Min(Screen.width-32,780);
            if(Running && !PresentationEnabled)GUI.Box(new Rect((Screen.width-w)/2,Screen.height*.20f,w,58),"BOT TRAINING · "+Remaining.ToString("0")+" s · "+DestroyedBots+" drones · "+Hits+" hits",style);
            else if(result!=null&&Time.time<resultUntil)GUI.Box(new Rect((Screen.width-w)/2,Screen.height*.20f,w,58),result,style);
            if(NearConsole)GUI.Box(new Rect((Screen.width-w)/2,Screen.height-105,w,60),"T / Y · "+(Running?"End practice":"Start "+PatternName)+"\nO / RB: Change pattern · Best "+PersonalBest+" · Drones cannot shoot back",style);
        }
    }

    public sealed class TrainingBotTarget : MonoBehaviour
    {
        public BotTrainingRange Range;
        public int Lane;
        Health health;
        Vector3 origin;
        void Start(){origin=transform.position;health=GetComponent<Health>();health.OnDamaged+=Hit;health.OnDie+=Die;}
        void Hit(float damage,GameObject source){if(Range)Range.RegisterHit();}
        void Die(){if(Range)Range.RegisterKill();Destroy(gameObject);}
        void Update(){float speed=Range.Pattern==BotTrainingRange.PracticePattern.Precision?.3f:.9f;float width=Range.Pattern==BotTrainingRange.PracticePattern.Precision?.25f:1.8f;transform.position=origin+Range.transform.right*Mathf.Sin(Time.time*speed+Lane*2)*width+Vector3.up*Mathf.Sin(Time.time*1.8f+Lane)*.12f;}
        void OnDestroy(){if(health){health.OnDamaged-=Hit;health.OnDie-=Die;}}
    }
}
