using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsSandboard
    {
        const string RecordKey="FAH.RedDunes.Best.v2";
        internal static bool IsolatedTest { get; set; }
        [System.Serializable]
        sealed class RunRecord
        {
            public float seconds;
            public int points;
            public List<Vector3> samples=new();
        }

        readonly List<Transform> flags=new();
        readonly List<Vector3> obstacles=new();
        RunRecord best, current;
        Transform ghost;
        int combo, checkpoint, checkpointScore, checkpointGates, ghostFrame;
        float lastTrick, crashTime, nextSample;
        bool shortcut, newRecord;
        string trickText;
        AudioClip checkpointClip, crashClip;
        GameObject fpsHud;
        MainHubPlayerShield shield;
        bool shieldHud;
        Transform crashFocus;
        Transform haze;
        UniversalAdditionalCameraData cameraData;
        CameraOverrideOption previousColor;
        GUIStyle panel, heading, detail;

        void BuildRace()
        {
            best=JsonUtility.FromJson<RunRecord>(IsolatedTest ? "{}" : PlayerPrefs.GetString(RecordKey,"{}")) ?? new RunRecord();
            if (best.samples==null || best.samples.Count<2) best=new RunRecord();
            var hologram=Finish(new Color(.2f,.85f,1f),.1f);
            hologram.SetColor("_EmissionColor",new Color(.25f,.9f,1f));
            hologram.EnableKeyword("_EMISSION");
            ghost=Part(transform,"Personal best",Vector3.zero,new Vector3(.35f,.08f,1.8f),hologram);
            ghost.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            ghost.gameObject.SetActive(false);
            var shader=Resources.Load<Shader>("RedDunesHaze");
            if (shader && shader.isSupported && view.TryGetComponent(out cameraData))
            {
                var material=new Material(shader);
                owned.Add(material);
                haze=Part(transform,"Heat shimmer",Vector3.zero,new Vector3(245f,28f,1f),material,PrimitiveType.Quad);
                var renderer=haze.GetComponent<Renderer>();
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                haze.gameObject.SetActive(false);
            }
            for (int i=0;i<obstacles.Count;i++)
            {
                var point=obstacles[i];
                var stone=Part(transform,"Sandstone",transform.InverseTransformPoint(point)+Vector3.up*.25f,
                    new Vector3(1.5f,.95f,1.6f),metal,PrimitiveType.Sphere);
                stone.GetComponent<Collider>().enabled=true;
            }
        }

        void AnimateCourse()
        {
            if (haze && riding)
            {
                var direction=Heading(progress)*Vector3.forward;
                haze.SetPositionAndRotation(board.position+direction*95f+Vector3.up*2f,Quaternion.LookRotation(direction));
            }
            for (int i=0;i<flags.Count;i++)
            {
                float phase=Time.time*3.1f+i*.65f;
                flags[i].localRotation=Quaternion.Euler(0,Mathf.Sin(phase)*17f,Mathf.Sin(phase*1.6f)*5f);
            }
        }

        void BeginRace()
        {
            fpsHud=GameObject.Find("GameHUD");
            if (fpsHud) fpsHud.SetActive(false);
            if (haze && cameraData)
            {
                previousColor=cameraData.requiresColorOption;
                cameraData.requiresColorTexture=true;
                haze.gameObject.SetActive(true);
            }
            shield=player.GetComponent<MainHubPlayerShield>();
            if (shield)
            {
                shieldHud=shield.ShowStatusHUD;
                shield.ShowStatusHUD=false;
            }
            current=new RunRecord();
            checkpoint=checkpointScore=checkpointGates=combo=ghostFrame=0;
            lastTrick=-10f;
            nextSample=0;
            shortcut=newRecord=crashing=false;
            spine=null;
            chase=chaseVelocity=Vector3.zero;
            tuckAmount=ollieCharge=flip=airTime=shake=compression=edgeAngle=slip=driftTime=0;
            tucked=release=grabbing=drifting=false;
            ghost.gameObject.SetActive(best.seconds>0);
            resultUntil=0;
        }

        void RestartRace()
        {
            if (crashing) RestoreRider();
            points=gates=nextGate=0;
            elapsed=0;
            checkpoint=checkpointScore=checkpointGates=ghostFrame=0;
            nextSample=0;
            current=new RunRecord();
            shortcut=false;
            ghost.gameObject.SetActive(best.seconds>0);
            ResetAt(6);
        }

        void ResetAt(float distance)
        {
            grounded=true;
            grinding=crashing=grabbing=drifting=tucked=release=false;
            across=height=vertical=lateral=trick=flip=airTime=shake=compression=edgeAngle=slip=driftTime=0;
            tuckAmount=ollieCharge=landingImpact=0;
            progress=distance;
            speed=8;
            combo=0;
            lastTrick=-10;
            chase=chaseVelocity=Vector3.zero;
            track.Clear();
            spray.Clear();
            grains.Clear();
            PlaceBoard(.1f);
            player.transform.position=board.position;
        }

        void CheckRace(float previous)
        {
            if (nextGate<gatePositions.Length && progress>=gatePositions[nextGate])
            {
                int gate=nextGate++;
                if (Mathf.Abs(across-gateOffsets[gate])<6f)
                {
                    gates++;
                    points+=100;
                    if ((gate+1)%3==0)
                    {
                        checkpoint=nextGate;
                        checkpointScore=points;
                        checkpointGates=gates;
                        PlayContact(checkpointClip,.52f,1.1f);
                    }
                }
            }
            if (!shortcut && previous<415 && progress>=415 && across>9f)
            {
                shortcut=true;
                Award("Ridge shortcut",400);
            }
            if (speed>crashSpeed*.75f && height<.85f)
            {
                var location=Point(across,progress);
                foreach (var obstacle in obstacles)
                {
                    if ((location-obstacle).sqrMagnitude>1.25f) continue;
                    Crash();
                    return;
                }
            }
            if (progress>=gatePositions[gatePositions.Length-1]) Dismount(true);
        }

        void Award(string name,int value)
        {
            combo=elapsed-lastTrick<4f ? Mathf.Min(5,combo+1) : 1;
            lastTrick=elapsed;
            points+=value*combo;
            trickText=$"{name}   +{value*combo}   ×{combo}";
        }

        void PlayContact(AudioClip clip,float volume,float pitch)
        {
            if (!clip || !impacts) return;
            impacts.volume=1;
            impacts.pitch=pitch;
            impacts.PlayOneShot(clip,volume);
        }

        void Crash()
        {
            if (crashing || !rig) return;
            crashing=true;
            crashTime=Time.time;
            track.emitting=false;
            scrape.Stop();
            PlayContact(crashClip,.8f,.78f);
            landingImpact=10;
            SpraySand(.04f);
            crashFocus=rig.GetBoneTransform(HumanBodyBones.Hips);
            rider.SetParent(transform,true);
            InvasionCombatMotion.ReleaseRagdoll(rig,Heading(progress)*new Vector3(lateral*.4f,1.5f,Mathf.Min(12f,speed*.65f)));
            rig=null;
        }

        void FollowCrash()
        {
            if (!crashFocus || !view) return;
            var focus=crashFocus.position;
            var offset=Heading(progress)*new Vector3(1.6f,2.1f,-4f);
            view.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));
        }

        void RecoverCrash()
        {
            if (Time.time-crashTime<1.6f) return;
            elapsed+=4;
            for (int i=0;i<40;i++) current.samples.Add(new Vector3(across,progress,height));
            nextSample+=4;
            nextGate=checkpoint;
            points=checkpointScore;
            gates=checkpointGates;
            RestoreRider();
            ResetAt(checkpoint>0 ? gatePositions[checkpoint-1]+2f : 6f);
        }

        void RestoreRider()
        {
            if (rider) Destroy(rider.gameObject);
            var prefab=CarrierSuiteConversation.ResolveMaximusAvatar(player);
            rider=CarrierSuiteConversation.StageMaximus(prefab,board,board.position,board.rotation,"Maximus · sandboard",
                actor=>MaximusDialogueIdle.Attach(actor,false));
            rider.localRotation=Quaternion.Euler(0,75,0);
            rider.localPosition=Vector3.up*.085f;
            rig= null;
            spine=crashFocus=null;
        }

        void RecordRace()
        {
            while (elapsed>=nextSample)
            {
                current.samples.Add(new Vector3(across,progress,height));
                nextSample+=.1f;
            }
            if (!ghost.gameObject.activeSelf || best.samples.Count<2) return;
            float frame=elapsed*10f;
            ghostFrame=Mathf.Min((int)frame,best.samples.Count-2);
            var position=Vector3.Lerp(best.samples[ghostFrame],best.samples[ghostFrame+1],frame-ghostFrame);
            ghost.SetPositionAndRotation(Point(position.x,position.y)+Vector3.up*(position.z+.1f),Heading(position.y));
        }

        void EndRace(bool complete)
        {
            if (fpsHud) fpsHud.SetActive(true);
            if (haze && cameraData)
            {
                cameraData.requiresColorOption=previousColor;
                haze.gameObject.SetActive(false);
            }
            if (shield) shield.ShowStatusHUD=shieldHud;
            if (ghost) ghost.gameObject.SetActive(false);
            if (!complete) return;
            newRecord=best.seconds<=0 || elapsed<best.seconds;
            if (newRecord)
            {
                current.seconds=elapsed;
                current.points=points;
                best=current;
                if (!IsolatedTest)
                {
                    PlayerPrefs.SetString(RecordKey,JsonUtility.ToJson(best));
                    PlayerPrefs.Save();
                }
            }
            string medal=elapsed<55 && gates>=12 ? "Gold" : elapsed<75 && gates>=10 ? "Silver" : "Bronze";
            result=$"{medal}   ·   {elapsed:F2} s   ·   {gates}/{gatePositions.Length} gates   ·   {points} pts";
        }

        void DrawRaceHud()
        {
            if (!riding && Time.unscaledTime>=resultUntil) return;
            if (panel==null)
            {
                panel=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleCenter,fontSize=17};
                heading=new GUIStyle(GUI.skin.label){fontSize=24,fontStyle=FontStyle.Bold};
                heading.normal.textColor=new Color(.37f,.94f,1f);
                detail=new GUIStyle(GUI.skin.label){fontSize=15};
            }
            var matrix=GUI.matrix;
            float scale=Mathf.Clamp(Mathf.Min(Screen.width/980f,Screen.height/555f),.65f,2f);
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float w=Screen.width/scale,h=Screen.height/scale;
            if (riding)
            {
                GUI.Box(new Rect(20,18,305,118),"",panel);
                GUI.Label(new Rect(34,24,280,36),$"{speed*3.6f:0} km/h     {elapsed:F2} s",heading);
                GUI.Label(new Rect(34,60,280,27),$"{points} pts    ×{(elapsed-lastTrick<4 ? combo : 1)}    {gates}/{gatePositions.Length} gates",detail);
                float next=gatePositions[Mathf.Min(nextGate,gatePositions.Length-1)];
                int nextCheckpoint=Mathf.Min(gatePositions.Length-1,(nextGate/3+1)*3-1);
                float checkpointDistance=gatePositions[nextCheckpoint]-progress;
                GUI.Label(new Rect(34,85,280,25),$"Gate {nextGate+1} · {Mathf.Max(0,next-progress):0} m    CP · {checkpointDistance:0} m",detail);
                var color=GUI.color;
                GUI.color=new Color(.22f,.83f,.95f);
                GUI.DrawTexture(new Rect(34,117,275*progress/803f,4),Texture2D.whiteTexture);
                GUI.color=color;
                string status=crashing ? "Crash   ·   Returning to checkpoint   +4 s" : !rig ? "Preparing rider…" :
                    elapsed-lastTrick<2f ? trickText : grabbing ? "Grab" : grinding ? "Grind" : drifting ? "Drift" : "";
                if (!string.IsNullOrEmpty(status)) GUI.Box(new Rect(w*.5f-210,42,420,38),status,panel);
                GUI.Box(new Rect(20,h-55,w-40,38),input.UsesGamepad ?
                    "Stick steer   ·   A jump   ·   LS crouch   ·   RB grab / flip   ·   LB drift   ·   ↑ restart   ·   B exit" :
                    "WASD steer / brake   ·   Space jump   ·   Ctrl crouch   ·   Shift grab / flip   ·   Alt drift   ·   R restart   ·   Esc exit",detail);
            }
            else if (newRecord || progress>=803f)
            {
                GUI.Box(new Rect(w*.5f-250,52,500,118),"",panel);
                GUI.Label(new Rect(w*.5f-225,60,450,36),newRecord ? "RED DUNES   ·   NEW BEST" : "RED DUNES   ·   FINISH",heading);
                GUI.Label(new Rect(w*.5f-225,99,450,28),result,detail);
                GUI.Label(new Rect(w*.5f-225,128,450,25),$"Personal best   {best.seconds:F2} s",detail);
            }
            else GUI.Box(new Rect(w*.5f-210,90,420,46),result,panel);
            GUI.matrix=matrix;
        }
    }
}
