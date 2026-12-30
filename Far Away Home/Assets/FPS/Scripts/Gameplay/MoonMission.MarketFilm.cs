using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MoonMission
    {
        const float MarketFilmSeconds=30f;
        readonly List<InvasionCombatMotion> filmMotion=new();
        readonly List<MoonHostile> filmGuards=new();
        readonly Vector3[] filmPosts=new Vector3[4];
        readonly Transform[] filmCrew=new Transform[4];
        readonly Transform[] filmGuns=new Transform[4];
        readonly AudioSource[] filmAudio=new AudioSource[4];
        readonly InvasionCombatMotion[] filmRigs=new InvasionCombatMotion[4];
        SquadMember filmPilot;
        Light filmFlash, filmFill;
        LineRenderer filmRound;
        Material filmStreak;
        int filmCue;
        float filmStart, filmWait;
        bool returnFire;
        Vector3 filmOrigin, filmImpact;

        // Naomi holds the lift, then the three arrivals cover her retreat.
        static readonly (float time,int shooter,int guard)[] marketShots={
            (2.1f,0,1),(3.3f,0,1),(4.25f,-1,1),(6.1f,1,0),(7.5f,1,0),
            (10.4f,2,1),(11.8f,2,1),(14.6f,3,0),(15.9f,3,0),
            (19.1f,0,1),(20.3f,1,0),(21.7f,2,1),(22.45f,-1,0),(23.1f,3,0),
            (25.1f,1,0),(26.5f,2,1),(27.8f,0,1),(29f,3,0)
        };

        void BeginMarketFilm()
        {
            filmCue=0;
            filmWait=0;
            filmStart=-10;
            filmCrew[0]=rescue;
            filmCrew[1]=max;
            filmCrew[2]=kai;
            var avatar=CarrierSuiteConversation.ResolveMaximusAvatar(player);
            if(avatar)
                sceneMaximus=CarrierSuiteConversation.StageMaximus(avatar,district,LunarOrigin+new Vector3(0,0,-13),
                    Quaternion.identity,"Maximus · market");
            filmCrew[3]=sceneMaximus;
            for(int i=0;i<4;i++)
                if(filmCrew[i]) filmPosts[i]=filmCrew[i].localPosition;
            foreach(var enemy in hostiles)
            {
                if(!enemy || !enemy.name.StartsWith("Private security")) continue;
                filmGuards.Add(enemy);
                SlowRig(enemy.GetComponent<InvasionCombatMotion>());
            }
            filmFlash=new GameObject("Market muzzle light").AddComponent<Light>();
            filmFlash.transform.SetParent(district,false);
            filmFlash.color=new Color(1,.6f,.26f);
            filmFlash.range=4;
            filmFlash.intensity=0;
            filmFill=new GameObject("Market portrait light").AddComponent<Light>();
            filmFill.transform.SetParent(district,false);
            filmFill.color=new Color(.65f,.85f,1f);
            filmFill.range=10;
            filmFill.intensity=3.6f;
            filmRound=new GameObject("Market tracer").AddComponent<LineRenderer>();
            filmRound.transform.SetParent(district,false);
            filmStreak=new Material(Shader.Find("Sprites/Default"));
            filmRound.sharedMaterial=filmStreak;
            filmRound.startColor=new Color(1,.57f,.17f,.25f);
            filmRound.endColor=Color.white;
            filmRound.startWidth=.015f;
            filmRound.endWidth=.045f;
            filmRound.enabled=false;
            FrameShot(LunarOrigin+new Vector3(5,1.9f,-7.7f),Face(rescue),44);
        }

        void SlowRig(InvasionCombatMotion motion)
        {
            if(!motion || filmMotion.Contains(motion)) return;
            filmMotion.Add(motion);
            motion.FilmSpeed=.28f;
        }

        bool BindMarketCast()
        {
            if(!armed) UpdateRescue();
            if(sceneMaximus && filmPilot==null)
            {
                var rig=sceneMaximus.GetComponentInChildren<Animator>();
                if(rig && rig.isHuman)
                {
                    EquipAlly(sceneMaximus);
                    filmPilot=squad.Find(member=>member.actor==sceneMaximus);
                }
            }
            filmGuns[0]=rescueGrip;
            filmAudio[0]=rescueRifle;
            filmRigs[0]=rescueCombat;
            for(int i=1;i<4;i++)
            {
                var member=squad.Find(entry=>entry.actor==filmCrew[i]);
                if(member==null) continue;
                filmGuns[i]=member.grip;
                filmAudio[i]=member.rifle;
                filmRigs[i]=member.motion;
            }
            for(int i=0;i<4;i++)
            {
                SlowRig(filmRigs[i]);
                if(!filmGuns[i]) return false;
            }
            return true;
        }

        void EndMarketFilm()
        {
            foreach(var motion in filmMotion) if(motion) motion.FilmSpeed=1;
            filmMotion.Clear();
            filmGuards.Clear();
            if(filmPilot!=null) squad.Remove(filmPilot);
            filmPilot=null;
            for(int i=0;i<4;i++)
            {
                if(filmCrew[i]) filmCrew[i].localPosition=filmPosts[i];
                if(filmAudio[i]) filmAudio[i].pitch=1;
                filmCrew[i]=filmGuns[i]=null;
                filmAudio[i]=null;
                filmRigs[i]=null;
            }
            if(filmFlash) Destroy(filmFlash.gameObject);
            if(filmFill) Destroy(filmFill.gameObject);
            if(filmRound) Destroy(filmRound.gameObject);
            if(filmStreak) Destroy(filmStreak);
        }

        void UpdateMarketFilm(float time)
        {
            if(filmGuards.Count<2 || !sceneMaximus) { EndScene(); return; }
            if(filmCue==0 && !BindMarketCast())
            {
                filmWait+=Time.deltaTime;
                sceneTime=0;
                if(filmWait>20f) EndScene();
                return;
            }
            if(time>=MarketFilmSeconds) { EndScene(); return; }
            for(int i=0;i<4;i++)
            {
                var actor=filmCrew[i];
                var guard=filmGuards[i%2==0?1:0];
                var post= i==0 ? new Vector3(3.35f,0,-10.25f) :
                    i==1 ? new Vector3(-2.6f,0,-12.1f) :
                    i==2 ? new Vector3(1.45f,0,-13.1f) : new Vector3(-.72f,0,-11.2f);
                float advance=Mathf.SmoothStep(0,1,(time-17f-i*.45f)/9f);
                actor.localPosition=post+Vector3.forward*advance*(i==0?.45f:1.75f);
                actor.forward=Vector3.ProjectOnPlane(guard.AimPoint-actor.position,Vector3.up).normalized;
                if(advance>0 && advance<1 && filmRigs[i]) filmRigs[i].Step(InvasionCombatMotion.Pose.Walk);
                if(i==0) rescueAim=guard;
                else squad.Find(member=>member.actor==actor).target=guard;
            }
            if(filmCue<marketShots.Length && time>=marketShots[filmCue].time)
            {
                var cue=marketShots[filmCue++];
                var guard=filmGuards[cue.guard];
                filmStart=time;
                returnFire=cue.shooter<0;
                AudioSource report;
                if(returnFire)
                {
                    var motion=guard.GetComponent<InvasionCombatMotion>();
                    if(motion) motion.Fire();
                    filmOrigin=guard.transform.position+Vector3.up*1.38f+guard.transform.forward*.85f;
                    filmImpact=filmCrew[cue.guard].position+Vector3.up*1.65f+Vector3.right*(cue.guard==0?1.3f:-1.3f);
                    report=guard.GetComponent<AudioSource>();
                }
                else
                {
                    filmOrigin=filmGuns[cue.shooter].TransformPoint(0,-.015f,.53f);
                    filmImpact=guard.AimPoint+Vector3.up*.49f+Vector3.right*(filmCue%2==0?.12f:-.12f);
                    if(filmRigs[cue.shooter]) filmRigs[cue.shooter].Fire();
                    report=filmAudio[cue.shooter];
                }
                filmRound.startColor=returnFire?new Color(1,.13f,.04f,.6f):new Color(1,.57f,.17f,.25f);
                filmRound.endColor=returnFire?new Color(1,.38f,.06f):Color.white;
                if(report && report.clip)
                {
                    report.pitch=.73f+.035f*cue.shooter;
                    report.PlayOneShot(report.clip,.85f);
                }
                filmFlash.transform.position=filmOrigin;
            }
            float elapsed=time-filmStart;
            filmFlash.intensity=elapsed<.16f ? 5f*(1-elapsed/.16f) : 0;
            filmRound.enabled=elapsed<.64f;
            if(filmRound.enabled)
            {
                filmRound.SetPosition(0,Vector3.Lerp(filmOrigin,filmImpact,(elapsed-.1f)/.64f));
                filmRound.SetPosition(1,Vector3.Lerp(filmOrigin,filmImpact,elapsed/.64f));
            }
            else if(!returnFire && elapsed-Time.deltaTime<.64f)
            {
                var guard=filmGuards[marketShots[filmCue-1].guard];
                var motion=guard.GetComponent<InvasionCombatMotion>();
                if(motion) motion.Flinch();
                FAHProceduralCombatFX.EmitSparks(filmImpact,Vector3.back,FAHArmoryPresentation.ShotSparkColor,22,6);
            }
            MarketCamera(time);
            filmFill.transform.position=player.PlayerCamera.transform.position+Vector3.up*.65f;
            filmFill.intensity=time>=17f?7f:3.6f;
        }

        void MarketCamera(float time)
        {
            if(time<4 || time>=5 && time<17)
            {
                int index=time<4 ? 0 : time<9 ? 1 : time<13 ? 2 : 3;
                var actor=filmCrew[index];
                var focus=Face(actor)-Vector3.up*.21f;
                float progress=Mathf.Repeat(time-1,4)/4;
                float side=index%2==0 ? 1 : -1;
                var eye=focus+actor.forward*(1.85f-.42f*progress)+actor.right*side*(1.15f+.45f*progress);
                FrameShot(eye,focus+actor.forward*.22f,42);
            }
            else if(time<5)
            {
                var guard=filmGuards[1];
                FrameShot(guard.transform.position+new Vector3(1.35f,1.5f,-2.5f),guard.AimPoint+Vector3.up*.61f,43);
            }
            else if(time<21)
            {
                float u=(time-17)/4;
                FrameShot(LunarOrigin+new Vector3(-3+u*6,1.27f,-5.7f),LunarOrigin+new Vector3(.35f,1.25f,-11.5f),55);
            }
            else if(time<25)
            {
                float u=(time-21)/4;
                FrameShot(LunarOrigin+new Vector3(3-u*5,1.83f,-13),LunarOrigin+new Vector3(-2,1.1f,5),48);
            }
            else
            {
                float u=(time-25)/5;
                FrameShot(LunarOrigin+new Vector3(-1.5f+u*2,1.5f,-4.7f+u*.85f),LunarOrigin+new Vector3(.3f,1.2f,-10.5f),52);
            }
        }
    }
}

