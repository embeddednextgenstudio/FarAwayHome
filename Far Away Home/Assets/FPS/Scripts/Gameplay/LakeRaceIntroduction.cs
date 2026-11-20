using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(300)]
    public sealed class LakeRaceIntroduction : MonoBehaviour
    {
        public static bool IsActive => active;
        public string LastResult { get; private set; }
        static LakeRaceIntroduction active;
        LakeRaceCourse course;
        LakeRaceIntroProfile profile;
        PlayerCharacterController player;
        Camera cinema;
        AudioSource voice;
        CompanionBedSleep rosey, ally;
        readonly Vector3[] startGrid = new Vector3[3];
        readonly Quaternion[] startRotation = new Quaternion[3];
        Vector3 forward, right, playerOriginal;
        Quaternion playerRotation;
        float elapsed, messageUntil;
        string message, subtitle;
        bool boarded, playerEnabled, cameraEnabled, invitationPlayed, onPlayed, keepPlayed;
        Canvas[] hud; bool[] hudStates;
        AudioListener[] listeners; bool[] listenerStates;
        Light sun; Quaternion sunRotation; Color sunColor; float sunIntensity;
        Color ambient;
        ActorState first, second;
        sealed class ActorState
        {
            internal CompanionBedSleep Actor;
            internal MainHubFemaleSoldierCompanion Follow;
            internal NavMeshAgent Agent;
            internal Vector3 Position;
            internal Quaternion Rotation;
            internal bool FollowEnabled, AgentEnabled;
            internal ActorState(CompanionBedSleep actor)
            {
                Actor=actor; Position=actor.transform.position; Rotation=actor.transform.rotation;
                Follow=actor.GetComponent<MainHubFemaleSoldierCompanion>(); FollowEnabled=Follow&&Follow.enabled;
                Agent=actor.GetComponent<NavMeshAgent>(); AgentEnabled=Agent&&Agent.enabled;
                if(Follow)Follow.enabled=false;if(Agent)Agent.enabled=false;
            }
            internal void Restore(bool position)
            {
                if(!Actor)return;
                if(position)Actor.transform.SetPositionAndRotation(Position,Rotation);
                if(Agent)Agent.enabled=AgentEnabled;if(Follow)Follow.enabled=FollowEnabled;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()=>active=null;
        void Awake(){course=GetComponent<LakeRaceCourse>();profile=Resources.Load<LakeRaceIntroProfile>("LakeRaceIntro");}
        bool NearDock=>course&&course.Dock&&player&&(player.transform.position-course.Dock.position).sqrMagnitude<64;
        void Update()
        {
            if(!player)player=FindAnyObjectByType<PlayerCharacterController>();
            if(active!=this)
            {
                if(!IsActive&&NearDock&&!PhotoMode.CapturesInput&&
                    (Keyboard.current?.cKey.wasPressedThisFrame==true||Gamepad.current?.buttonNorth.wasPressedThisFrame==true))Begin();
                return;
            }
            if(!player||player.IsDead||!rosey||!ally){LastResult="Participant unavailable or player incapacitated";Close(false);return;}
            if(Keyboard.current?.escapeKey.wasPressedThisFrame==true||Gamepad.current?.buttonEast.wasPressedThisFrame==true)
            {if(!boarded)Board();if(active==this)Close(boarded);return;}
            if(Time.timeScale<=0)return;
            elapsed+=Time.deltaTime;
            if(elapsed>=30){Close(true);return;}
            if(elapsed>=4&&elapsed<8)MoveActor(rosey,course.Dock.position+right*.85f,3.4f);
            if(elapsed>=8&&elapsed<12)MoveActor(ally,course.Dock.position-right*.85f,1.6f);
            if(elapsed>=5&&!invitationPlayed){invitationPlayed=true;Say(profile.Invitation,"Come on, let's go jet skiing!");}
            if(elapsed>=12&&!boarded){Board();if(active!=this)return;}
            if(elapsed>=12.6f&&!onPlayed){onPlayed=true;Say(profile.YoureOn,"You're on!");Ignition();}
            if(elapsed>=20&&!keepPlayed){keepPlayed=true;Say(profile.KeepUp,"Keep up, you two!");}
            if(boarded)AnimateSkis();
        }

        public bool Begin()
        {
            if(IsActive||!profile||!course||course.Racing||course.CountingDown||course.Racers.Length<3||
                !player||player.IsSwimming||player.IsDead||!NearDock||RoseyKissCutscene.IsActive||
                LeisureVenue.IsActive||HomeArcade.IsActive||PlayerCompanionActivities.IsActive||
                !player.GetComponent<PlayerInputHandler>().CanProcessInput())return false;
            rosey=ally=null;
            foreach(var candidate in FindObjectsByType<CompanionBedSleep>())
            {
                if(candidate.VehicleSeated||candidate.IsSeparated||
                    (candidate.transform.position-course.Dock.position).sqrMagnitude>80*80)continue;
                if(RoseyKissCutscene.IsRosey(candidate))rosey=candidate;
                else if(!ally)ally=candidate;
            }
            if(!rosey||!ally){message="Invite dressed Rosey and another ally to the dock first.";messageUntil=Time.unscaledTime+6;return false;}
            course.LimitIntroRacers();
            active=this;LastResult=null;elapsed=0;boarded=invitationPlayed=onPlayed=keepPlayed=false;
            subtitle=null;first=new ActorState(rosey);second=new ActorState(ally);
            playerOriginal=player.transform.position;playerRotation=player.transform.rotation;
            playerEnabled=player.enabled;player.enabled=false;
            forward=Vector3.ProjectOnPlane(course.Gates[0].position-course.Dock.position,Vector3.up).normalized;
            right=Vector3.Cross(Vector3.up,forward);
            rosey.transform.SetPositionAndRotation(course.Dock.position-forward*3.2f+right*1.3f,Quaternion.LookRotation(forward));
            ally.transform.SetPositionAndRotation(course.Dock.position-forward*3.4f-right*1.3f,Quaternion.LookRotation(forward));
            cameraEnabled=player.PlayerCamera.enabled;player.PlayerCamera.enabled=false;
            listeners=FindObjectsByType<AudioListener>();listenerStates=new bool[listeners.Length];
            for(int i=0;i<listeners.Length;i++){listenerStates[i]=listeners[i].enabled;listeners[i].enabled=false;}
            var go=new GameObject("Lake Helix cinematic camera");cinema=go.AddComponent<Camera>();
            cinema.CopyFrom(player.PlayerCamera);cinema.enabled=true;cinema.tag="MainCamera";go.AddComponent<AudioListener>();
            voice=go.AddComponent<AudioSource>();voice.spatialBlend=0;voice.volume=.85f;voice.playOnAwake=false;
            hud=FindObjectsByType<Canvas>();hudStates=new bool[hud.Length];
            for(int i=0;i<hud.Length;i++){hudStates[i]=hud[i].enabled;if(hud[i].renderMode!=RenderMode.WorldSpace)hud[i].enabled=false;}
            sun=RenderSettings.sun;ambient=RenderSettings.ambientLight;
            if(sun){sunRotation=sun.transform.rotation;sunColor=sun.color;sunIntensity=sun.intensity;}
            for(int i=0;i<3;i++)course.Racers[i].CinematicControl=true;
            return true;
        }

        void MoveActor(CompanionBedSleep actor,Vector3 point,float speed)
        {
            var direction=point-actor.transform.position;direction.y=0;
            if(direction.sqrMagnitude<.02f)return;
            actor.transform.position=Vector3.MoveTowards(actor.transform.position,point,speed*Time.deltaTime);
            actor.transform.rotation=Quaternion.RotateTowards(actor.transform.rotation,Quaternion.LookRotation(direction),360*Time.deltaTime);
        }
        void Say(AudioClip clip,string text)
        {
            subtitle="Rosey: "+text;messageUntil=Time.unscaledTime+Mathf.Max(2.5f,clip?clip.length+.5f:3);
            if(!clip)return;voice.clip=clip;voice.Play();
            rosey.GetComponent<CompanionAudioLipSync>()?.NotifyVoiceStarted(voice,clip);
        }
        void Board()
        {
            first.Restore(false);second.Restore(false);
            course.Racers[1].InvitedRider=rosey;course.Racers[2].InvitedRider=ally;
            course.Racers[0].Enter(player.GetComponent<CharacterController>());
            if(!course.Racers[0].IsDriving||!course.StartRace()){Close(false);return;}
            boarded=true;
            course.Racers[0].ChaseCamera.enabled=false;
            var listener=course.Racers[0].ChaseCamera.GetComponent<AudioListener>();if(listener)listener.enabled=false;
            for(int i=0;i<3;i++){startGrid[i]=course.Racers[i].transform.position;startRotation[i]=course.Racers[i].transform.rotation;}
        }
        void AnimateSkis()
        {
            float launch=Mathf.Max(0,elapsed-16);
            Vector3 direction=Vector3.ProjectOnPlane(course.Gates[1].position-course.Gates[0].position,Vector3.up).normalized;
            float travel=Mathf.SmoothStep(0,1,Mathf.Clamp01(launch/10))*32;
            for(int i=0;i<3;i++)
            {
                var ski=course.Racers[i];var point=startGrid[i]+direction*(travel+(i==1?launch*.7f:0));
                point=course.Lake.ClampToWater(point);point.y=course.Lake.HeightAt(point)+.03f;
                ski.ResetRacer(point,Quaternion.LookRotation(direction));
                if(ski.Engine){ski.Engine.volume=elapsed>=12?.10f+Mathf.Clamp01(launch/3)*.14f:0;ski.Engine.pitch=1+Mathf.Clamp01(launch/3)*.6f;}
                if(ski.Spray){var e=ski.Spray.emission;e.rateOverTime=launch>0?65:0;}
            }
        }
        void Ignition()
        {
            var go=new GameObject("Jet-ski ignition flash");go.transform.position=course.Racers[0].transform.position;
            var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var m=ps.main;m.playOnAwake=false;m.loop=false;m.duration=.18f;m.startLifetime=.22f;
            m.startSpeed=1.5f;m.startSize=.10f;m.startColor=new Color(.3f,.85f,1);m.maxParticles=24;
            var e=ps.emission;e.rateOverTime=0;e.SetBursts(new[]{new ParticleSystem.Burst(0,18)});
            var sh=ps.shape;sh.shapeType=ParticleSystemShapeType.Sphere;sh.radius=.15f;
            var r=ps.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=course.Racers[0].Spray.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            ps.Play();Destroy(go,1);
        }

        void LateUpdate()
        {
            if(active!=this||!cinema)return;
            if(sun){sun.transform.rotation=Quaternion.Euler(12,-65,0);sun.color=new Color(1,.50f,.28f);sun.intensity=.95f;}
            RenderSettings.ambientLight=new Color(.32f,.22f,.20f);
            Vector3 focus,position;float lens;
            if(elapsed<4){focus=course.Dock.position+Vector3.up;position=focus-forward*10+right*12+Vector3.up*5;lens=52;}
            else if(elapsed<12){focus=Vector3.Lerp(rosey.transform.position,course.Dock.position,.3f)+Vector3.up*1.35f;position=focus-forward*1.4f+right*2.6f+Vector3.up*.35f;lens=46;}
            else if(elapsed<16){focus=course.Racers[1].transform.position+Vector3.up*.9f;position=focus+right*3-forward*2+Vector3.up*.7f;lens=48;}
            else if(elapsed<20){focus=course.Racers[0].transform.position+Vector3.up*.55f;position=focus+right*4+forward*3-Vector3.up*.25f;lens=62;}
            else if(elapsed<26){focus=course.Racers[1].transform.position+Vector3.up*.9f;float side=elapsed<23?1:-1;position=focus+right*side*4-forward*2+Vector3.up*.7f;lens=48;}
            else{focus=course.Racers[0].transform.position;float pull=Mathf.Lerp(10,25,(elapsed-26)/4);position=focus-right*pull-forward*pull*.7f+Vector3.up*pull*.5f;lens=55;}
            cinema.transform.SetPositionAndRotation(position,Quaternion.LookRotation(focus-position));cinema.fieldOfView=lens;
        }

        public void Close(bool handoff)
        {
            if(active!=this)return;active=null;
            if(voice)voice.Stop();rosey?.GetComponent<CompanionAudioLipSync>()?.StopVoice();
            if(boarded&&handoff)
            {
                LastResult="Controls handed to player";
                for(int i=0;i<3;i++)course.Racers[i].ResetRacer(startGrid[i],startRotation[i]);
            }
            else
            {
                if(string.IsNullOrEmpty(LastResult))LastResult="Introduction cancelled";
                if(course.Racers[0].IsDriving)course.Racers[0].Exit();else course.CancelRace();
                first?.Restore(true);second?.Restore(true);
                if(player){var c=player.GetComponent<CharacterController>();bool enabled=c.enabled;c.enabled=false;player.transform.SetPositionAndRotation(playerOriginal,playerRotation);c.enabled=enabled;}
            }
            for(int i=0;i<3;i++){course.Racers[i].CinematicControl=false;course.Racers[i].InvitedRider=null;}
            if(hud!=null)for(int i=0;i<hud.Length;i++)if(hud[i])hud[i].enabled=hudStates[i];
            if(listeners!=null)for(int i=0;i<listeners.Length;i++)if(listeners[i])listeners[i].enabled=listenerStates[i];
            if(player){player.enabled=playerEnabled;player.PlayerCamera.enabled=cameraEnabled;}
            if(boarded&&handoff){var cam=course.Racers[0].ChaseCamera;cam.enabled=true;var l=cam.GetComponent<AudioListener>();if(l)l.enabled=true;}
            if(cinema)Destroy(cinema.gameObject);
            if(sun){sun.transform.rotation=sunRotation;sun.color=sunColor;sun.intensity=sunIntensity;}
            RenderSettings.ambientLight=ambient;
            boarded=false;
        }
        void OnDisable()=>Close(false);
        void OnGUI()
        {
            if(active==this)
            {
                if(elapsed>=26){var s=new GUIStyle(GUI.skin.label){fontSize=Mathf.RoundToInt(Screen.height*.055f),alignment=TextAnchor.MiddleCenter};GUI.Label(new Rect(0,Screen.height*.65f,Screen.width,80),"TAKE THE CONTROLS",s);}
                if(!string.IsNullOrEmpty(subtitle)&&Time.unscaledTime<messageUntil)
                    GUI.Box(new Rect(Screen.width*.2f,Screen.height*.83f,Screen.width*.6f,40),subtitle);
                GUI.Label(new Rect(24,Screen.height-40,360,28),"Esc / B · Skip to the race");
                if(elapsed>29){var c=GUI.color;GUI.color=new Color(0,0,0,Mathf.Clamp01(elapsed-29));GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);GUI.color=c;}
            }
            else if(NearDock&&!IsActive&&!PhotoMode.IsActive&&!RoseyKissCutscene.IsActive&&!LeisureVenue.IsActive)
                GUI.Box(new Rect((Screen.width-620)*.5f,Screen.height-122,620,36),Time.unscaledTime<messageUntil?message:"C / Y · Sunset jet-ski introduction · Bring Rosey and an ally");
        }
    }
}
