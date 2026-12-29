using System.Collections;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine.InputSystem;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MoonMission
    {
        enum SceneShot { None, Market, Thanks, Breach, Aftermath }
        SceneShot sceneShot;
        float sceneTime, nextSceneFire;
        int lineIndex;
        Vector3 savedView, blastPoint;
        Quaternion savedLook;
        float savedLens;
        bool savedMovement, savedWeapons, savedWeaponView;
        PlayerWeaponsManager sceneWeapons;
        Transform sceneMaximus;
        Light blastLight, portraitLight;
        Transform damagedMech;
        internal bool KeepWreck(Transform target) => damagedMech == target;
        bool returnShot;

        void StartScene(SceneShot shot)
        {
            if (!player || player.IsDead || !rescue || naomiDown || !player.PlayerCamera) return;
            EndScene();
            sceneShot = shot;
            sceneTime = nextSceneFire = 0;
            lineIndex = -1;
            var view = player.PlayerCamera;
            savedView = view.transform.localPosition;
            savedLook = view.transform.localRotation;
            savedLens = view.fieldOfView;
            savedMovement = player.enabled;
            player.enabled = false;
            sceneWeapons = player.GetComponent<PlayerWeaponsManager>();
            if (sceneWeapons)
            {
                savedWeapons = sceneWeapons.enabled;
                sceneWeapons.enabled = false;
                savedWeaponView = sceneWeapons.WeaponCamera && sceneWeapons.WeaponCamera.enabled;
                if (sceneWeapons.WeaponCamera) sceneWeapons.WeaponCamera.enabled = false;
            }
            dialogueActor = rescue;
            StopNarration();
            subtitleUntil = 0;
            if (shot == SceneShot.Market) UpdateRescue();
            if (shot is SceneShot.Thanks or SceneShot.Breach)
            {
                portraitLight = new GameObject("Dialogue key light").AddComponent<Light>();
                portraitLight.transform.SetParent(district,false);
                portraitLight.color = new Color(1f,.88f,.76f);
                portraitLight.range = 3.2f;
                portraitLight.intensity = 2.2f;
                if (rescueGrip) rescueGrip.gameObject.SetActive(false);
            }
            if (shot == SceneShot.Thanks)
            {
                var toward = Vector3.ProjectOnPlane(player.transform.position - rescue.position, Vector3.up);
                if (toward.sqrMagnitude < .01f) toward = Vector3.back;
                rescue.forward = toward.normalized;
                sceneMaximus = StagePilot(rescue.position + rescue.forward * 1.65f, -rescue.forward);
                if (rescueCombat) rescueCombat.Reload();
            }
            if (shot == SceneShot.Breach)
            {
                flank = 1;
                tactic = Tactic.Withdraw;
                Block("Freight blast shield",new Vector3(6,1.35f,-8.7f),new Vector3(3.2f,2.7f,.45f),steel);
            }
            if (shot == SceneShot.Aftermath)
            {
                blastLight = new GameObject("Reactor flash").AddComponent<Light>();
                blastLight.transform.SetParent(district,false);
                blastLight.transform.position = blastPoint;
                blastLight.color = new Color(1,.44f,.13f);
                blastLight.range = 18;
                var clip = Resources.Load<AudioClip>("FAHSoundFX/explosion");
                if (clip) AudioSource.PlayClipAtPoint(clip,blastPoint,1);
                for (int i=0;i<5;i++)
                    FAHProceduralCombatFX.EmitSparks(blastPoint,Quaternion.Euler(0,72*i,0)*new Vector3(1,.6f,0),
                        new Color(1,.48f,.1f),48,14f);
            }
        }

        Transform StagePilot(Vector3 point, Vector3 direction)
        {
            var avatar = CarrierSuiteConversation.ResolveMaximusAvatar(player);
            return avatar ? CarrierSuiteConversation.StageMaximus(avatar,district,point,
                Quaternion.LookRotation(direction),"Maximus · cinematic",MaximusDialogueIdle.Attach) : null;
        }

        void EndScene()
        {
            if (sceneShot == SceneShot.None) return;
            sceneShot = SceneShot.None;
            StopNarration();
            subtitleUntil = 0;
            dialogueActor = null;
            if (sceneMaximus) Destroy(sceneMaximus.gameObject);
            sceneMaximus = null;
            if (blastLight) Destroy(blastLight.gameObject);
            if (portraitLight) Destroy(portraitLight.gameObject);
            if (rescueGrip) rescueGrip.gameObject.SetActive(true);
            if (damagedMech)
            {
                Destroy(damagedMech.gameObject);
                damagedMech = null;
            }
            if (player)
            {
                player.enabled = savedMovement;
                if (player.PlayerCamera)
                {
                    player.PlayerCamera.transform.SetLocalPositionAndRotation(savedView,savedLook);
                    player.PlayerCamera.fieldOfView = savedLens;
                }
            }
            if (sceneWeapons)
            {
                sceneWeapons.enabled = savedWeapons;
                if (sceneWeapons.WeaponCamera) sceneWeapons.WeaponCamera.enabled = savedWeaponView;
            }
        }

        void SceneLine(int index, string line)
        {
            if (lineIndex == index) return;
            lineIndex = index;
            sceneTime = 0f;
            Say(line);
        }

        void FrameShot(Vector3 eye, Vector3 focusPoint, float lens)
        {
            var view = player.PlayerCamera;
            view.fieldOfView = lens;
            if (portraitLight)
                portraitLight.transform.position = focusPoint + Vector3.up*.56f + (eye-focusPoint).normalized*.85f;
            view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focusPoint-eye));
        }

        static Vector3 Face(Transform actor)
        {
            var rig = actor.GetComponentInChildren<Animator>();
            var head = rig && rig.isHuman ? rig.GetBoneTransform(HumanBodyBones.Head) : null;
            return head ? head.position + Vector3.up*.07f : actor.position + Vector3.up*1.58f;
        }

        void Portrait(Transform actor, float side, float travel)
        {
            Vector3 face = Face(actor);
            Vector3 eye = face + actor.forward*(1.16f-travel*.08f) + actor.right*side - Vector3.up*.09f;
            FrameShot(eye,face,36);
        }

        void UpdateScene()
        {
            if (player.IsDead || !rescue || !district || !player.PlayerCamera) { EndScene(); return; }
            if (Time.timeScale <= 0 || FieldTerminal.CapturesInput) return;
            bool skip = Keyboard.current?.enterKey.wasPressedThisFrame == true || Gamepad.current?.buttonSouth.wasPressedThisFrame == true;
            sceneTime += Time.deltaTime;
            float t = sceneTime;
            if (sceneShot == SceneShot.Breach && breachPending)
            {
                if (skip) breachTime = 4.35f;
                UpdateBreach();
            }
            if (skip) { EndScene(); return; }
            Vector3 face = Face(rescue);
            switch (sceneShot)
            {
                case SceneShot.Market:
                    if (t < 1.4f)
                        FrameShot(LunarOrigin+new Vector3(-3,2.1f,-14+t), LunarOrigin+new Vector3(1,1.4f,1),54);
                    else
                    {
                        FrameShot(face-rescue.forward*1.45f-rescue.right*.58f, LunarOrigin+new Vector3(0,1.65f,4),48);
                        if (t >= nextSceneFire && hostiles.Count > 0)
                        {
                            nextSceneFire = t+.36f;
                            var target = hostiles[(int)(t*3)%hostiles.Count];
                            if (target && target.Alive)
                            {
                                rescueAim = target;
                                if (rescueCombat) rescueCombat.Fire();
                                if (rescueRifle && rescueRifle.clip) rescueRifle.PlayOneShot(rescueRifle.clip,.55f);
                                var muzzle = rescueGrip ? rescueGrip.TransformPoint(Vector3.forward*.53f) : rescue.position+Vector3.up*1.35f;
                                HellraizerPulse.DrawArc(muzzle,target.AimPoint);
                                FAHProceduralCombatFX.EmitSparks(target.AimPoint,Vector3.back,Color.yellow,8,4f);
                            }
                        }
                    }
                    if (!armed && (!naomiAppearance || naomiAppearance.Ready)) UpdateRescue();
                    if (t>=3.8f) EndScene();
                    break;
                case SceneShot.Thanks:
                    if (lineIndex < 0 || (lineIndex == 0 && (t < 2.8f || narration != null)))
                    {
                        SceneLine(0,"NAOMI  Thank you... You saved me.");
                        FrameShot(face+rescue.forward*1.95f+rescue.right*.46f,face-Vector3.up*.12f,33);
                    }
                    else if (lineIndex == 0 || (lineIndex == 1 && (t < 2.6f || narration != null)))
                    {
                        SceneLine(1,"MAXIMUS  Who sent those men?");
                        if (sceneMaximus) Portrait(sceneMaximus,-.4f,sceneTime);
                        else Portrait(rescue,.45f,0);
                    }
                    else
                    {
                        SceneLine(2,"NAOMI  Kron. Come inside. I’ll show you what he bought.");
                        Portrait(rescue,.32f,sceneTime);
                        if (sceneTime >= 3.2f && narration == null) EndScene();
                    }
                    break;
                case SceneShot.Breach:
                    if (lineIndex < 0 && t < 4.4f)
                    {
                        MoveNaomi(new Vector3(6,0,-10.25f));
                        FrameShot(LunarOrigin+new Vector3(-2,1.35f,12+t),breacher.transform.position+Vector3.up*1.9f,48);
                        if (t>=2.6f && nextSceneFire==0)
                        {
                            nextSceneFire = t;
                            var impact = LunarOrigin+new Vector3(5.5f,1.5f,-8.45f);
                            HellraizerPulse.DrawArc(breacher.AimPoint,impact);
                            FAHProceduralCombatFX.EmitSparks(impact,Vector3.forward,Color.yellow,42,9f);
                            var report = FAHArmoryPresentation.CombatReport(false);
                            if (report) AudioSource.PlayClipAtPoint(report,impact);
                        }
                    }
                    else
                    {
                        rescue.rotation = Quaternion.LookRotation(new Vector3(-1,0,-.4f));
                        SceneLine(0,"NAOMI  They want to kill me, please help me!");
                        Portrait(rescue,-.48f,sceneTime);
                        if (sceneTime >= 3f && narration == null) EndScene();
                    }
                    break;
                case SceneShot.Aftermath:
                    blastLight.intensity = 140*Mathf.Exp(-3*t);
                    if (damagedMech)
                    {
                        float collapse = Mathf.SmoothStep(0,1,t/1.35f);
                        damagedMech.localRotation = Quaternion.Euler(18*collapse,180,66*collapse);
                        var position = damagedMech.localPosition;
                        position.y = -.52f*collapse;
                        damagedMech.localPosition = position;
                        if (t > .28f && nextSceneFire == 0)
                        {
                            nextSceneFire = t;
                            FAHProceduralCombatFX.EmitSparks(blastPoint+Vector3.up*.65f,Vector3.up,
                                new Color(1,.32f,.06f),60,9f);
                        }
                    }
                    FrameShot(blastPoint+new Vector3(-4+t,0,-9-t),blastPoint,54);
                    SceneLine(0,"NAOMI  It’s down. The freight lift is clear!");
                    if (sceneTime >= 3f && narration == null) EndScene();
                    break;
            }
        }

        void DrawScene()
        {
            var old = GUI.color;
            GUI.color = Color.black;
            float bar = Screen.height*.095f;
            GUI.DrawTexture(new Rect(0,0,Screen.width,bar),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0,Screen.height-bar,Screen.width,bar),Texture2D.whiteTexture);
            GUI.color = old;
            var caption = new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter, fontSize=Mathf.Clamp(Screen.height/36,16,34),wordWrap=true };
            if (Time.unscaledTime < subtitleUntil)
                GUI.Label(new Rect(0,Screen.height-bar,Screen.width,bar),subtitle,caption);
            GUI.Label(new Rect(Screen.width-205,8,200,30),"Enter / A   Skip",GUI.skin.label);
        }

        Transform dialogueActor;
        AudioSource dialogueSource;
        Coroutine narration;
        CompanionAudioLipSync speakingActor;
        string spokenLine;

        readonly System.Collections.Generic.List<(Renderer renderer, Material[] original,
            UnityEngine.Rendering.ShadowCastingMode shadows)> vossSurfaces = new();
        readonly System.Collections.Generic.List<Material> vossSignal = new();
        GameObject vossEmitter;

        bool incomingVoss;
        float pendingVossCall;
        Vector3 vossPosition, vossScale;
        Quaternion vossRotation;
        Transform projectedVoss;
        Camera callWeaponView;
        bool callWeaponViewEnabled;

        void OfferVossCall()
        {
            if (!dialogueActor || !player.PlayerCamera || player.IsDead) return;
            var shader = Shader.Find("Far Away Home/City Hologram");
            if (!shader || !shader.isSupported)
            {
                if (checkpoint.phase == Phase.Briefing)
                {
                    session.VossMeetingPending = true;
                    Finish(false);
                }
                return;
            }
            var view = player.PlayerCamera.transform;
            float distance = 1.65f;
            if (Physics.SphereCast(view.position,.16f,view.forward,out var obstruction,distance,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                distance = obstruction.distance - .12f;
            if (distance < .55f)
            {
                if (checkpoint.phase == Phase.Briefing)
                {
                    session.VossMeetingPending = true;
                    Finish(false);
                }
                return;
            }
            projectedVoss = dialogueActor;
            if (player.TryGetComponent<PlayerWeaponsManager>(out var weapons) && weapons.WeaponCamera)
            {
                callWeaponView = weapons.WeaponCamera;
                callWeaponViewEnabled = callWeaponView.enabled;
                callWeaponView.enabled = false;
            }
            vossPosition = projectedVoss.localPosition;
            vossRotation = projectedVoss.localRotation;
            vossScale = projectedVoss.localScale;
            float scale = distance * .38f;
            projectedVoss.localScale = vossScale * scale;
            var position = view.position + view.forward * distance - Vector3.up * (1.22f * scale);
            var front = Vector3.ProjectOnPlane(-view.forward,Vector3.up);
            if (front.sqrMagnitude < .01f) front = -player.transform.forward;
            projectedVoss.SetPositionAndRotation(position,Quaternion.LookRotation(front));
            foreach (var renderer in projectedVoss.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is not (SkinnedMeshRenderer or MeshRenderer)) continue;
                var originals = renderer.sharedMaterials;
                var projected = new Material[originals.Length];
                for (int i = 0; i < originals.Length; i++)
                {
                    var source = originals[i];
                    if (!source) continue;
                    var signal = new Material(shader) { name = "Dr. Voss · incoming call" };
                    signal.SetColor("_Tint",new Color(.12f,.8f,1f,.68f));
                    if (source.HasProperty("_BaseMap") && source.GetTexture("_BaseMap"))
                        signal.SetTexture("_BaseMap",source.GetTexture("_BaseMap"));
                    else if (source.HasProperty("_MainTex") && source.GetTexture("_MainTex"))
                        signal.SetTexture("_BaseMap",source.GetTexture("_MainTex"));
                    vossSignal.Add(signal);
                    projected[i] = signal;
                }
                vossSurfaces.Add((renderer,originals,renderer.shadowCastingMode));
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.sharedMaterials = projected;
            }
            if (vossSurfaces.Count == 0) { EndVossProjection(); return; }
            vossEmitter = new GameObject("Voss · signal ring");
            vossEmitter.transform.SetParent(projectedVoss,false);
            var ring = vossEmitter.AddComponent<LineRenderer>();
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.widthMultiplier = .018f;
            ring.positionCount = 64;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var edge = new Material(shader);
            edge.SetColor("_Tint",new Color(.2f,.95f,1f,1f));
            vossSignal.Add(edge);
            ring.sharedMaterial = edge;
            for (int i = 0; i < ring.positionCount; i++)
            {
                float angle = i * 2f * Mathf.PI / ring.positionCount;
                ring.SetPosition(i,new Vector3(Mathf.Cos(angle)*.48f,.035f,Mathf.Sin(angle)*.48f));
            }
            incomingVoss = true;
            subtitleUntil=0;
            subtitle=null;
            ShowModal("Incoming call   /   Dr. Voss", "Answer", "Decline · Meet at the outpost");
        }

        void EndVossProjection()
        {
            foreach (var surface in vossSurfaces)
            {
                if (!surface.renderer) continue;
                surface.renderer.sharedMaterials = surface.original;
                surface.renderer.shadowCastingMode = surface.shadows;
            }
            vossSurfaces.Clear();
            if (projectedVoss)
            {
                projectedVoss.SetLocalPositionAndRotation(vossPosition,vossRotation);
                projectedVoss.localScale = vossScale;
            }
            projectedVoss = null;
            if (callWeaponView) callWeaponView.enabled = callWeaponViewEnabled;
            callWeaponView = null;
            incomingVoss = false;
            if (vossEmitter) Destroy(vossEmitter);
            foreach (var material in vossSignal) if (material) Destroy(material);
            vossSignal.Clear();
        }

        void BeginSceneDialogue(string text)
        {
            if (projectedVoss)
            {
                PlayNarration(text);
                return;
            }
            if (!flyingMission && dialogueActor &&
                checkpoint.phase is Phase.Briefing or Phase.Naomi or Phase.Gift or Phase.Intel or Phase.MarketReturn or Phase.Debrief)
                DialogueCloseUp.Begin(this, dialogueActor);
            PlayNarration(text);
        }

        void PlayNarration(string text)
        {
            StopNarration();
            if (string.IsNullOrEmpty(text) || !text.Contains("  ")) return;
            if (!dialogueSource)
            {
                var sound = new GameObject("Mission 03 · spoken dialogue");
                sound.transform.SetParent(transform,false);
                dialogueSource = sound.AddComponent<AudioSource>();
                dialogueSource.playOnAwake = false;
                dialogueSource.spatialBlend = 0f;
                dialogueSource.priority = 12;
                dialogueSource.volume = .92f;
                sound.AddComponent<AudioHighPassFilter>().cutoffFrequency = 145f;
                sound.AddComponent<AudioLowPassFilter>().cutoffFrequency = 4500f;
                if (FindAnyObjectByType<AudioManager>())
                    dialogueSource.outputAudioMixerGroup = AudioUtility.GetAudioGroup(AudioUtility.AudioGroups.HUDObjective);
            }
            narration = StartCoroutine(Narrate(text));
        }

        IEnumerator Narrate(string text)
        {
            foreach (var paragraph in text.Split('\n'))
            {
                int separator = paragraph.IndexOf("  ", System.StringComparison.Ordinal);
                if (separator <= 0) continue;
                string speaker = paragraph.Substring(0,separator).Trim();
                string line = paragraph.Substring(separator+2).Trim();
                if (line.Length == 0) continue;
                string path = "Mission03Voice/" + speaker.Replace(' ','_') + "/" + MaximeVoice.Key(line);
                var clip = Resources.Load<AudioClip>(path);
                spokenLine = FAHQuality.Display(speaker) + "  " + line;
                subtitle = spokenLine;
                subtitleUntil = Time.unscaledTime + (clip ? clip.length : Mathf.Max(2f,line.Length*.05f)) + .3f;
                if (clip)
                {
                    Transform speakerActor = speaker == "KAI" ? kai : speaker == "MAXIME" ? max :
                        speaker == "NAOMI" ? (rescue ? rescue : dialogueActor) :
                        speaker == "VOSS" ? dialogueActor :
                        speaker == "MAXIMUS" ? (returnShot ? returnCrew[2] : sceneMaximus) : null;
                    bool radio = flyingMission || PilotingMech ||
                        (sceneShot == SceneShot.None && !modal && speaker is "KAI" or "MAXIME");
                    dialogueSource.GetComponent<AudioHighPassFilter>().enabled = radio;
                    dialogueSource.GetComponent<AudioLowPassFilter>().enabled = radio;
                    dialogueSource.volume = radio ? .98f : .92f;
                    if (speakerActor)
                    {
                        speakingActor = speaker == "NAOMI" ? speakerActor.GetComponentInChildren<CompanionAudioLipSync>() :
                            speakerActor.GetComponent<CompanionAudioLipSync>();
                        if (!speakingActor) speakingActor = speakerActor.gameObject.AddComponent<CompanionAudioLipSync>();
                        speakingActor.NotifyVoiceStarted(dialogueSource,clip);
                    }
                    dialogueSource.clip = clip;
                    dialogueSource.Play();
                    yield return new WaitForSecondsRealtime(clip.length+.16f);
                    ReleaseSpeaker();
                }
                else yield return new WaitForSecondsRealtime(Mathf.Max(2f,line.Length*.05f));
            }
            narration = null;
        }

        void ReleaseSpeaker()
        {
            if (!speakingActor) return;
            speakingActor.StopVoice();
            speakingActor.VoiceSource = null;
            speakingActor = null;
        }

        void StopNarration()
        {
            if (narration != null) StopCoroutine(narration);
            narration = null;
            ReleaseSpeaker();
            if (dialogueSource) dialogueSource.Stop();
            spokenLine = null;
        }

        void EndSceneDialogue()
        {
            DialogueCloseUp.End(this);
            EndVossProjection();
            subtitleUntil = 0f;
            StopNarration();
        }

        void DisposeDialogue()
        {
            EndSceneDialogue();
            if (dialogueSource) Destroy(dialogueSource.gameObject);
        }
    }
}
