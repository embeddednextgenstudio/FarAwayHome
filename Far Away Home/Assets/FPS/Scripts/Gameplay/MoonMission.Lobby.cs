using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MoonMission
    {
        bool InSpaceport => checkpoint != null && checkpoint.phase == Phase.Surface && checkpoint.spaceportCleared;
        Transform lobbyExit, lobbyDoor;
        readonly TitleAssault.Actor[] lobbyCast = new TitleAssault.Actor[2];
        readonly MoonHostile[] lobbyGuards = new MoonHostile[4];
        readonly SpaceportPillar[] lobbyPillars = new SpaceportPillar[6];
        float lobbySpeed = 1f, lobbyStep;
        int lobbyImpacts;
        TitleAssault lobbyAssets;
        AudioSource lobbyAudio;
        float lobbyWait;
        int lobbyCue;
        const float LobbyDuration = 22f;
        const float LobbyFlight = .32f;
        // Negative shooter indices mark incoming fire against the two cover panels.
        static readonly (float time, int shooter, int target)[] lobbyShots =
        {
            (2.1f,-1,0), (2.8f,-2,1), (4.4f,1,0), (5.7f,0,1),
            (7.5f,-1,2), (8.4f,1,2), (10.7f,0,2), (13.5f,-2,3),
            (15.4f,1,3), (16.6f,0,3)
        };

        void BuildSpaceportLobby()
        {
            var trim = new Fittings(this, Vector3.zero);
            var floor = MakeMaterial("Spaceport · polished basalt", new Color(.075f,.105f,.125f));
            var soot = MakeMaterial("Spaceport · scorched ceramic",new Color(.024f,.026f,.029f));
            var vapor=Resources.Load<Material>("LunarVapor");
            var brass = MakeMaterial("Spaceport · spent casings",new Color(.55f,.34f,.13f));
            brass.SetFloat("_Metallic",.8f);
            var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            if (cast) ApplySurface(floor, cast.SteelAlbedo, cast.SteelNormal, 3f);
            Block("Spaceport concourse", new Vector3(0,-.08f,145), new Vector3(10,.2f,30), floor);
            lobbyDoor=PressureDoor("Market bulkhead",new Vector3(0,0,159.65f),10,7);
            PressureDoor("Pressure partition",new Vector3(0,0,130),10,7);
            for (int i=0; i<2; i++)
            {
                int side = i==0 ? -1 : 1;
                for (int bay=0; bay<6; bay++)
                {
                    float z=132f+bay*5f;
                    trim.Panel(steel,new Vector3(side*4.85f,3.5f,z),new Vector3(.3f,7,4.8f));
                    trim.Panel(dark,new Vector3(side*4.58f,3.4f,z),new Vector3(.28f,6.8f,.55f));
                    trim.Panel(cyan,new Vector3(side*4.4f,3.4f,z),new Vector3(.06f,6.65f,.14f));
                    trim.Panel(cyan,new Vector3(side*2.35f,6.83f,z),new Vector3(.28f,.09f,4.3f));
                    trim.Panel(steel,new Vector3(side*1.7f,.025f,z),new Vector3(.055f,.015f,4.95f));
                    trim.Panel(cyan,new Vector3(side*1.78f,.026f,z),new Vector3(.022f,.015f,4.5f));
                    trim.Tube(steel,new Vector3(side*3.65f,6.55f,z-2.45f),new Vector3(side*3.65f,6.55f,z+2.45f),.28f);
                    trim.Panel(amber,new Vector3(side*4.25f,5.25f,z),new Vector3(.13f,.24f,.75f));
                    trim.Panel(dark,new Vector3(side*4.55f,.52f,z+1.6f),new Vector3(.7f,1f,1.8f));
                    trim.Panel(steel,new Vector3(side*4.18f,.54f,z+1.6f),new Vector3(.05f,.85f,1.6f));
                    for(int slat=0;slat<6;slat++)
                        trim.Panel(dark,new Vector3(side*4.14f,.22f+slat*.12f,z+1.6f),new Vector3(.06f,.045f,1.5f));
                    trim.Panel(steel,new Vector3(side*4.35f,3.8f,z+1.25f),new Vector3(.48f,1.1f,1.6f));
                    trim.Panel(dark,new Vector3(side*4.09f,3.8f,z+1.25f),new Vector3(.05f,.94f,1.43f));
                    trim.Panel(bay%2==0?amber:cyan,new Vector3(side*4.05f,4.14f,z+1.25f),new Vector3(.05f,.035f,1.12f));
                    trim.Tube(steel,new Vector3(side*4.28f,4.4f,z+1.25f),new Vector3(side*4.28f,6.6f,z+1.25f),.1f);
                }
                for (int bay=0; bay<3; bay++)
                {
                    float z=137+bay*7;
                    // Keep the exit lane clear after a full lateral dodge from the handoff.
                    float x=bay==2?4.1f:3.05f;
                    var post=new GameObject("Spaceport · destructible pillar").transform;
                    post.SetParent(district,false);
                    post.localPosition=new Vector3(side*x,.02f,z);
                    var pillar=post.gameObject.AddComponent<SpaceportPillar>();
                    lobbyPillars[bay*2+i]=pillar;
                    pillar.Build(steel,dark,amber,soot,vapor);
                    trim.Panel(dark,post.localPosition+Vector3.up*.085f,new Vector3(1.59f,.16f,1.07f));
                    for (int j=0;j<12;j++)
                    {
                        float radius=.65f+.08f*j;
                        var piece=post.localPosition+new Vector3(side*Mathf.Sin(j*2.7f)*radius,.014f,Mathf.Cos(j*2.7f)*radius);
                        trim.Panel(j%3==0?soot:steel,piece,new Vector3(.09f,.025f,.045f),j*27f);
                        if(j%2==0) trim.Tube(brass,piece+Vector3.up*.025f,piece+new Vector3(.055f,.025f,.03f),.018f);
                    }
                }
            }
            for(int i=0;i<15;i++)
            {
                var p=new Vector3(0,.024f,131+i*2f);
                trim.Panel(soot,p,new Vector3(9.8f,.009f,.018f));
                trim.Panel(steel,p+Vector3.right*3.65f,new Vector3(.92f,.012f,.28f));
                trim.Panel(steel,p-Vector3.right*3.65f,new Vector3(.92f,.012f,.28f));
                for(int j=0;j<4;j++)
                {
                    float x=Mathf.Sin(i*2.35f+j*1.42f)*3.8f;
                    var streak=p+new Vector3(x,.002f,.25f+j*.36f);
                    trim.Panel(soot,streak,new Vector3(.018f,.006f,.45f+.21f*j));
                    trim.Panel(steel,streak+Vector3.right*.025f,new Vector3(.008f,.006f,.24f+.15f*j));
                }
            }
            trim.Finish("Spaceport · pressure ribs and service lines");
            for (int i=0;i<4;i++) SurfaceLight(new Vector3(0,3.45f,134+i*7),new Color(.6f,.87f,1),11,7);
            lobbyExit=Sign("INDUSTRIAL MARKET",new Vector3(0,5.75f,159.1f));
        }

        void ArriveInLobby()
        {
            if (!lobbyExit || !max || !kai) return;
            checkpoint.spaceportCleared=true;
            DressLobbyCrew();
            player.RequiresSpacesuit=savedSpacesuitRequirement;
            objective=lobbyExit;
            SetInteraction("Enter the industrial market",OpenMarketGate,lobbyExit,8f,()=>!cyclingGate);
            session.MoveMoonPlayer(LunarOrigin+new Vector3(0,.1f,147),Quaternion.identity);
            max.localPosition=new Vector3(-1.85f,.1f,146);
            kai.localPosition=new Vector3(1.85f,.1f,146);
            max.rotation=kai.rotation=Quaternion.identity;
            Say("MAXIME  The market doors are ahead. Stay with me.");
            session.SaveNow();
        }

        void DressLobbyCrew()
        {
            if (max && max.GetComponentInChildren<FAHPlayerSpacesuit>() is { } suit) suit.enabled=false;
            if (kai && kai.GetComponentInChildren<FAHPlayerSpacesuit>() is { } uniform) uniform.HideLifeSupport = true;
        }

        void BeginLobbyFilm()
        {
            DressLobbyCrew();
            lobbyAssets=Resources.Load<TitleAssault>("IntroMenu/TitleAssault");
            var model=InvasionTransportAsset.LoadTandem()?.MountedPlayerAvatar;
            sceneMaximus=model ? CarrierSuiteConversation.StageMaximus(model,district,LunarOrigin+new Vector3(-2,.04f,133),
                Quaternion.identity,"Maximus · spaceport") : null;
            if (!sceneMaximus || !lobbyAssets || !lobbyAssets.run || !lobbyAssets.pistol)
            {
                EndScene();
                return;
            }
            lobbyWait=0;
            lobbyCue=0;
            lobbyImpacts=0;
            filmStart=-10f;
            lobbyCast[0]=new TitleAssault.Actor {root=sceneMaximus};
            lobbyCast[1]=new TitleAssault.Actor {root=max};
            var idle=max.GetComponent<PenalColonyActor>();
            if (idle) idle.enabled=false;
            max.localPosition=new Vector3(2,.04f,133);
            for (int i=0;i<4;i++)
            {
                Spawn("Spaceport security "+(i+1),new Vector3((i%2==0?1:-1)*1.65f,.05f,143+i*3.6f),false,false,false);
                var guard=lobbyGuards[i]=hostiles[hostiles.Count-1];
                guard.transform.rotation=Quaternion.Euler(0,180,0);
                SlowRig(guard.GetComponent<InvasionCombatMotion>());
            }
            lobbyAudio=sceneMaximus.gameObject.AddComponent<AudioSource>();
            lobbyAudio.spatialBlend=0;
            lobbyAudio.playOnAwake=false;
            filmFlash=new GameObject("Lobby muzzle flare").AddComponent<Light>();
            filmFlash.transform.SetParent(district,false);
            filmFlash.range=4.5f;
            filmFlash.color=new Color(1,.53f,.18f);
            filmFlash.intensity=0;
            filmRound=new GameObject("Lobby tracer").AddComponent<LineRenderer>();
            filmRound.transform.SetParent(district,false);
            filmRound.positionCount=2;
            filmRound.startWidth=.018f;
            filmRound.endWidth=.035f;
            filmStreak=new Material(Shader.Find("Sprites/Default"));
            filmRound.sharedMaterial=filmStreak;
            filmRound.enabled=false;
        }

        bool BindLobbyActor(TitleAssault.Actor actor)
        {
            if (actor.muzzle) return true;
            actor.rig=actor.root.GetComponentInChildren<Animator>();
            if (!actor.rig || !actor.rig.isHuman || !actor.rig.avatar || !actor.rig.avatar.isValid) return false;
            if (!TitleAssault.BindSidearm(actor,lobbyAssets.pistol)) return false;
            actor.rig.applyRootMotion=false;
            actor.rig.runtimeAnimatorController=null;
            actor.rig.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            actor.rig.fireEvents=false;
            actor.graph=PlayableGraph.Create("Spaceport entry");
            actor.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            actor.clip=AnimationClipPlayable.Create(actor.graph,lobbyAssets.run);
            AnimationPlayableOutput.Create(actor.graph,"Lobby",actor.rig).SetSourcePlayable(actor.clip);
            actor.graph.Play();
            return true;
        }

        static float Beat(float time,float start,float end) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,time));

        float LobbyStep(float time)
        {
            float slow=0f;
            foreach(var shot in lobbyShots)
            {
                float age=time-shot.time;
                slow=Mathf.Max(slow,Beat(age,-.18f,.02f)*(1f-Beat(age,.38f,.62f)));
            }
            lobbySpeed=Mathf.Lerp(1f,.42f,slow);
            foreach(var pillar in lobbyPillars) if(pillar) pillar.Speed=lobbySpeed;
            foreach(var rig in filmMotion) if(rig) rig.FilmSpeed=.55f*lobbySpeed;
            return lobbyStep=Time.deltaTime*lobbySpeed;
        }

        void UpdateLobbyFilm(float t)
        {
            if (!BindLobbyActor(lobbyCast[0]) || !BindLobbyActor(lobbyCast[1]))
            {
                lobbyWait+=Time.deltaTime;
                sceneTime=0;
                FrameShot(LunarOrigin+new Vector3(0,2.8f,139),LunarOrigin+new Vector3(0,1.6f,133),49);
                if (lobbyWait>25f) EndScene();
                return;
            }
            if (t>=LobbyDuration) { EndScene(); return; }
            for (int i=0;i<2;i++)
            {
                var actor=lobbyCast[i];
                int side=i==0?-1:1;
                float advance=Beat(t,0,2.4f)*3.1f+Beat(t,6+i*1.1f,11+i)*5.5f+Beat(t,17.2f,21.5f)*5.4f;
                float evade=Beat(t,7.3f+i,8.5f+i)-Beat(t,9.3f+i,11.1f+i);
                float lateral=side*(1.55f+1.15f*Beat(t,0,2.4f)-1.25f*Beat(t,3.3f,5f)-1.15f*evade);
                actor.root.localPosition=new Vector3(lateral,.045f,133+advance);
                actor.root.rotation=Quaternion.identity;
                float stride=(advance*.24f+i*.32f)%lobbyAssets.run.length;
                actor.clip.SetTime(stride);
                actor.graph.Evaluate(0);
                if (actor.rig.transform!=actor.root)
                    actor.rig.transform.SetPositionAndRotation(actor.root.position,actor.root.rotation);
                InvasionTacticalCamera.ApplyEvadePose(actor.root,-side*evade,0f);
                int target=t<6.2f?i==0?1:0:t<12.5f?2:3;
                Vector3 aim=LunarOrigin+new Vector3((target%2==0?1:-1)*1.65f,1.4f,143+target*3.6f);
                float kick=lobbyCue>0 && lobbyShots[lobbyCue-1].shooter==i ? Mathf.Max(0,.16f-(t-filmStart)) : 0;
                TitleAssault.AimSidearm(actor,aim,kick);
                TitleAssault.FreeArm(actor,Mathf.Sin(stride*6f),false);
            }
            if (lobbyCue<lobbyShots.Length && t>=lobbyShots[lobbyCue].time)
            {
                var shot=lobbyShots[lobbyCue++];
                var guard=lobbyGuards[shot.target];
                filmStart=t;
                returnFire=shot.shooter<0;
                if (returnFire)
                {
                    guard.GetComponent<InvasionCombatMotion>()?.Fire();
                    filmOrigin=guard.AimPoint+Vector3.back*.55f;
                    var pillar=lobbyPillars[shot.target];
                    filmImpact=pillar.transform.position+new Vector3(.16f,1.32f,.46f);
                }
                else
                {
                    var muzzle=lobbyCast[shot.shooter].muzzle;
                    filmOrigin=muzzle.position+muzzle.forward*.15f;
                    filmImpact=guard.AimPoint;
                }
                filmFlash.transform.position=filmOrigin;
                filmRound.startColor=returnFire?Color.red:new Color(.65f,.92f,1);
                filmRound.endColor=Color.white;
                var report=FAHArmoryPresentation.CombatReport(returnFire);
                if (report) lobbyAudio.PlayOneShot(report,.85f);
            }
            float age=t-filmStart;
            filmFlash.intensity=Mathf.Max(0,6f*(1-age/.15f));
            filmRound.enabled=age<LobbyFlight;
            if (filmRound.enabled)
            {
                filmRound.SetPosition(0,Vector3.Lerp(filmOrigin,filmImpact,(age-.08f)/LobbyFlight));
                filmRound.SetPosition(1,Vector3.Lerp(filmOrigin,filmImpact,age/LobbyFlight));
            }
            else if (age-lobbyStep<LobbyFlight && lobbyCue>0)
            {
                var shot=lobbyShots[lobbyCue-1];
                lobbyImpacts++;
                if (returnFire)
                    lobbyPillars[shot.target].Impact(filmImpact,Vector3.forward,42f);
                else
                {
                    FAHProceduralCombatFX.EmitSparks(filmImpact,(filmOrigin-filmImpact).normalized,
                        FAHArmoryPresentation.ShotSparkColor,24,7,streaks:true,playbackSpeed:lobbySpeed);
                    if (shot.target<2 || shot.shooter==0) lobbyGuards[shot.target].Hit(1000,player.gameObject);
                    else lobbyGuards[shot.target].GetComponent<InvasionCombatMotion>()?.Flinch();
                }
            }
            FrameLobby(t);
        }

        void FrameLobby(float t)
        {
            Vector3 a=lobbyCast[0].root.position, b=lobbyCast[1].root.position;
            Vector3 center=(a+b)*.5f+Vector3.up*1.28f;
            if (returnFire && t-filmStart<.76f && t-filmStart>.15f)
            {
                float sweep=Beat(t-filmStart,.15f,.76f);
                float side=filmImpact.x<LunarOrigin.x ? 1f : -1f;
                FrameShot(filmImpact+new Vector3(side*(1.9f-.6f*sweep),.25f,2.05f),
                    filmImpact+Vector3.up*.12f,46);
            }
            else if (t<3.6f)
                FrameShot(center+new Vector3(.18f,.42f,5.6f-t*.18f),center,55);
            else if (t<6.7f)
                FrameShot(b+new Vector3(-1.4f,1.5f,1.95f),b+Vector3.up*1.22f,47);
            else if (t<11.5f)
                FrameShot(a+new Vector3(2.6f,.8f,1.7f),a+Vector3.up*1.18f,54);
            else if (t<17.3f)
                FrameShot(center+new Vector3(-.2f,.7f,-3.3f),center+Vector3.forward*3,58);
            else
                FrameShot(center+new Vector3(.45f,.45f,3.45f),center,55);
        }

        void EndLobbyFilm()
        {
            foreach(var pillar in lobbyPillars) if(pillar) pillar.FinishShot();
            foreach (var actor in lobbyCast)
            {
                if (actor==null) continue;
                if (actor.graph.IsValid()) actor.graph.Destroy();
                if (actor.muzzle) Destroy(actor.muzzle.gameObject);
            }
            System.Array.Clear(lobbyCast,0,lobbyCast.Length);
            foreach (var guard in lobbyGuards)
            {
                if (!guard) continue;
                hostiles.Remove(guard);
                guard.gameObject.SetActive(false);
                Destroy(guard.gameObject);
            }
            System.Array.Clear(lobbyGuards,0,lobbyGuards.Length);
            if (max && max.TryGetComponent<PenalColonyActor>(out var idle)) idle.enabled=true;
            EndMarketFilm();
        }
    }
}
