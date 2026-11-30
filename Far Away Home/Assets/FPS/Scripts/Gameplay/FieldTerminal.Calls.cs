using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        CompanionBedSleep pendingAlly, callingAlly;
        RoseyGameplayVoice callVoice;
        AudioSource otherAllyVoice, callPlayerVoice;
        Coroutine callExchange;
        Camera callCamera;
        RenderTexture callImage;
        GameObject playerPhone, allyPhone;
        Transform phoneHand;
        Quaternion phoneHandOffset = Quaternion.identity;
        bool handOffsetApplied;
        Quaternion lastHandResult;
        FarAwayHomeRealHands phoneHands;
        GameObject phoneWeapons;
        bool phoneWeaponsWereActive;
        float phoneRaisedAt;
        Transform phoneUpper,phoneFore;
        Quaternion upperRest,foreRest,upperResult,foreResult;
        bool armPoseApplied;
        float exchangeUntil;
        int phoneSelection;
        int contactSelection;
        readonly string[] phoneQuestions = { "How are you?", "Let's go swimming later.", "How about a jet ski ride?", "I'll talk to you soon." };
        public bool HasAnyCall => caller != null || contact != null;
        public bool IsAllyCallActive => callingAlly && contact != null;
        CompanionBedSleep FindPhoneContact(string name)
        {
            foreach(var ally in CompanionBedSleep.ActiveResidents)
                if(ally && !ally.IsSeparated && string.Equals(ally.CompanionName,name,System.StringComparison.OrdinalIgnoreCase))return ally;
            return null;
        }

        public bool QueueAllyIncoming(CompanionBedSleep ally)
        {
            if (!ally || ally.IsSeparated || HasAnyCall) return false;
            if (!QueueIncoming(ally.CompanionName, "Hey, have you got a moment?")) return false;
            pendingAlly = ally; return true;
        }

        public bool CallAlly(CompanionBedSleep ally)
        {
            if (!ally || ally.IsSeparated || HasAnyCall) return false;
            StartAllyCall(ally); CallResolved?.Invoke(ally.CompanionName, true); return true;
        }

        void StartAllyCall(CompanionBedSleep ally)
        {
            EndAllyCall(); callingAlly = ally;
            OpenCall(ally.CompanionName, "Connected."); SetPage(Page.Phone); phoneSelection = 0;
            callVoice = ally.GetComponent<RoseyGameplayVoice>();
            if (callVoice) SpeakPhone(callVoice.Choose(CompanionVoiceContext.PhoneOpening));
            else
            {
                var dialogue = ally.GetComponent<CompanionDialogue>();
                var topics = dialogue && dialogue.Profile ? dialogue.Profile.Topics : dialogue ? dialogue.Topics : null;
                if (topics != null && topics.Length > 0)
                {
                    var topic = topics[0]; conversation = ally.CompanionName + ": " + topic.OpeningLine;
                    otherAllyVoice = dialogue.VoiceSource;
                    var opening=MaximeVoice.IsMaxime(ally)?MaximeVoice.Resolve(topic.OpeningLine,topic.OpeningVoice):topic.OpeningVoice;
                    if (opening && otherAllyVoice)
                    {
                        opening.LoadAudioData(); otherAllyVoice.spatialBlend = 0; otherAllyVoice.Stop();
                        otherAllyVoice.PlayOneShot(opening);
                        ally.GetComponent<CompanionAudioLipSync>()?.NotifyVoiceStarted(otherAllyVoice, opening);
                        exchangeUntil = Time.unscaledTime + opening.length;
                    }
                }
            }
            BuildCallVisuals(ally);
        }

        void SpeakPhone(CompanionGameplayLine line)
        {
            if (line == null) return;
            callVoice.Play(line, true); conversation = callingAlly.CompanionName + ": " + line.Text;
            var clip=MaximeVoice.IsMaxime(callingAlly)?MaximeVoice.Resolve(line.Text,line.Clip):line.Clip;
            float length = clip ? clip.length : Mathf.Clamp(line.Text.Length / 16f, 3, 7);
            exchangeUntil = Time.unscaledTime + length + .25f;
            callEnds = Time.unscaledTime + Mathf.Max(45, length + 15);
        }

        public void SelectPhoneReply(int choice)
        {
            if (!IsAllyCallActive || choice < 0 || choice >= 4 || Time.unscaledTime < exchangeUntil) return;
            if(callExchange!=null)return;
            callExchange=StartCoroutine(PlayPhoneExchange(choice));
        }
        System.Collections.IEnumerator PlayPhoneExchange(int choice)
        {
            var playerClip=MaximeVoice.Player(phoneQuestions[choice]);
            conversation="YOU: "+phoneQuestions[choice];
            if(playerClip){
                if(!callPlayerVoice){callPlayerVoice=gameObject.AddComponent<AudioSource>();callPlayerVoice.playOnAwake=false;callPlayerVoice.spatialBlend=0;}
                callPlayerVoice.PlayOneShot(playerClip);
            }
            float wait=playerClip?playerClip.length+.2f:1.5f;
            exchangeUntil=Time.unscaledTime+wait;
            callEnds=Time.unscaledTime+wait+45;
            yield return new WaitForSecondsRealtime(wait);
            if(!IsAllyCallActive){callExchange=null;yield break;}
            if (callVoice)
            {
                var ids=new[]{"phone_mood","phone_swim","phone_race","phone_goodbye"};
                CompanionGameplayLine reply=null;
                var profile=callVoice.Dialogue?callVoice.Dialogue.Profile:null;
                if(profile&&profile.GameplayLines!=null)foreach(var candidate in profile.GameplayLines)
                    if(candidate!=null&&candidate.Id==ids[choice]){reply=candidate;break;}
                SpeakPhone(reply??callVoice.Choose(CompanionVoiceContext.PhoneReply, choice * 4, 4));
            }
            else
            {
                conversation = "YOU: " + phoneQuestions[choice] + "\n" + callingAlly.CompanionName + ": " +
                    (choice == 0 ? "I'm doing all right. It's good to hear from you." : choice == 3 ? "Take care. Talk soon." : "Sounds good. Come find me and we'll go together.");
                string reply=choice==0?"I'm doing all right. It's good to hear from you.":choice==3?"Take care. Talk soon.":"Sounds good. Come find me and we'll go together.";
                var clip=MaximeVoice.IsMaxime(callingAlly)?MaximeVoice.Resolve(reply,null):null;
                var d=callingAlly.GetComponent<CompanionDialogue>();
                if(clip&&d&&d.VoiceSource){otherAllyVoice=d.VoiceSource;otherAllyVoice.spatialBlend=0;otherAllyVoice.PlayOneShot(clip);callingAlly.GetComponent<CompanionAudioLipSync>()?.NotifyVoiceStarted(otherAllyVoice,clip);}
                exchangeUntil = Time.unscaledTime + (clip?clip.length+.25f:2); callEnds = Time.unscaledTime + 45;
            }
            if (choice == 3) callEnds = Mathf.Max(Time.unscaledTime + 2, exchangeUntil);
            callExchange=null;
        }

        void UpdateAllyCalls()
        {
            if(callCamera && !callingAlly)EndAllyCall();
            if (callingAlly && (!callingAlly.isActiveAndEnabled || contact == null || Player.IsDead || PhotoMode.IsActive)) EndAllyCall();
            var pad = Gamepad.current;
            if(PhoneOpen && pad?.rightShoulder.wasPressedThisFrame==true && (page==Page.Trails || !HasAnyCall))
                SetPage(page == Page.Phone ? Page.Trails : Page.Phone);
            if (page != Page.Phone) return;
            if (caller != null)
            {
                if (Keyboard.current?.enterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true) ResolveIncoming(true);
                else if (pad?.buttonEast.wasPressedThisFrame == true) ResolveIncoming(false);
            }
            else if (IsAllyCallActive)
            {
                if (pad?.dpad.down.wasPressedThisFrame == true || Keyboard.current?.downArrowKey.wasPressedThisFrame == true) phoneSelection = (phoneSelection + 1) % 4;
                if (pad?.dpad.up.wasPressedThisFrame == true || Keyboard.current?.upArrowKey.wasPressedThisFrame == true) phoneSelection = (phoneSelection + 3) % 4;
                if (pad?.buttonSouth.wasPressedThisFrame == true || Keyboard.current?.enterKey.wasPressedThisFrame == true) SelectPhoneReply(phoneSelection);
                if (pad?.buttonEast.wasPressedThisFrame == true) EndAllyCall();
            }
            else if(contact==null && !DrawLegacyPhone){MessageInput();}
            else if(contact==null && !showSavedContacts)
            {
                var contacts=PhoneContacts();
                if(contacts.Count>0)
                {
                    int previousSelection=contactSelection;
                    if(pad?.dpad.down.wasPressedThisFrame==true || Keyboard.current?.downArrowKey.wasPressedThisFrame==true)contactSelection=(contactSelection+1)%contacts.Count;
                    if(pad?.dpad.up.wasPressedThisFrame==true || Keyboard.current?.upArrowKey.wasPressedThisFrame==true)contactSelection=(contactSelection+contacts.Count-1)%contacts.Count;
                    contactSelection=Mathf.Clamp(contactSelection,0,contacts.Count-1);
                    if(previousSelection!=contactSelection)scroll.y=Mathf.Max(0,contactSelection*50-150);
                    if(pad?.buttonSouth.wasPressedThisFrame==true || Keyboard.current?.enterKey.wasPressedThisFrame==true)CallAlly(contacts[contactSelection]);
                }
                if(pad?.buttonEast.wasPressedThisFrame==true)SetPage(Page.Closed);
            }
        }

        bool DrawAllyCall()
        {
            if (!IsAllyCallActive) return false;
            GUI.Label(new Rect(32, 86, 570, 45), callingAlly.CompanionName + " · CONNECTED", title);
            if (callImage) GUI.DrawTexture(new Rect(635, 94, 330, 300), callImage, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(32, 145, 565, 180), conversation, body);
            bool ready = Time.unscaledTime >= exchangeUntil;
            for (int i = 0; i < 4; i++)
            {
                bool was = GUI.enabled; GUI.enabled = ready;
                if (GUI.Button(new Rect(32, 335 + i * 49, 565, 43), (i == phoneSelection ? "› " : "") + phoneQuestions[i], i == phoneSelection ? selected : button)) SelectPhoneReply(i);
                GUI.enabled = was;
            }
            if (GUI.Button(new Rect(665, 430, 270, 45), "Hang up", button)) EndAllyCall();
            GUI.Label(new Rect(32, 558, 900, 55), "↑ ↓ / D-pad · Choose   Enter / A · Speak   B · Hang up\nPlans are invitations: meet your ally to start an activity.", body);
            return true;
        }

        void EndAllyCall()
        {
            if(callExchange!=null){StopCoroutine(callExchange);callExchange=null;}if(callPlayerVoice)callPlayerVoice.Stop();
            if (callVoice) callVoice.StopSpeech(); if (otherAllyVoice) otherAllyVoice.Stop();
            RestorePhoneHand();
            RestoreCallArm();
            if(phoneHands)phoneHands.HideInteraction();phoneHands=null;
            if(phoneWeapons)phoneWeapons.SetActive(phoneWeaponsWereActive);phoneWeapons=null;
            if (playerPhone) Destroy(playerPhone); if (allyPhone) Destroy(allyPhone);
            if (callCamera) Destroy(callCamera.gameObject);
            if (callImage) { callImage.Release(); Destroy(callImage); }
            callingAlly = null; callVoice = null; otherAllyVoice = null; phoneHand = null; callCamera = null; callImage = null;
            contact = conversation = null; exchangeUntil = 0;
        }

        bool DrawActiveContacts()
        {
            if(showSavedContacts){if(GUI.Button(new Rect(680,590,285,40),"Back to active allies",button))showSavedContacts=false;return false;}
            // Include every recruited, currently spawned ally, even when they aren't the default companion.
            var residents = PhoneContacts();
            if (residents.Count == 0) return false;
            GUI.Label(new Rect(32, 88, 900, 40), "ALLY CONTACTS · P / Controller View", title);
            scroll = GUI.BeginScrollView(new Rect(32, 145, 930, 425), scroll, new Rect(0, 0, 905, Mathf.Max(425, residents.Count * 50 + 48)));
            for (int i=0;i<residents.Count;i++)
                if (GUI.Button(new Rect(0, i*50, 875, 44), (i==contactSelection?"› ":"")+"Call " + residents[i].CompanionName, i==contactSelection?selected:button)) CallAlly(residents[i]);
            if (CompanionComputer && GUI.Button(new Rect(0,residents.Count*50,875,44),"Saved contacts / invite an ally home",button)) showSavedContacts=true;
            GUI.EndScrollView();
            return true;
        }
        bool showSavedContacts;
        List<CompanionBedSleep> PhoneContacts()
        {
            var contacts=new List<CompanionBedSleep>();
            foreach(var ally in CompanionBedSleep.ActiveResidents)if(ally&&ally.isActiveAndEnabled&&!ally.IsSeparated)contacts.Add(ally);
            contacts.Sort((a,b)=>string.Compare(a.CompanionName,b.CompanionName,System.StringComparison.Ordinal));return contacts;
        }

        void BuildCallVisuals(CompanionBedSleep ally)
        {
            var anim = ally.GetComponent<Animator>();
            var head = anim && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            phoneHand = anim && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftHand) : null;
            phoneUpper=anim&&anim.isHuman?anim.GetBoneTransform(HumanBodyBones.LeftUpperArm):null;
            phoneFore=anim&&anim.isHuman?anim.GetBoneTransform(HumanBodyBones.LeftLowerArm):null;
            var cameraObject = new GameObject("Ally call camera"); callCamera = cameraObject.AddComponent<Camera>();
            callCamera.fieldOfView = 35; callCamera.nearClipPlane = .05f; callCamera.farClipPlane = 45;
            callCamera.allowHDR = false; callCamera.allowMSAA = false;
            callImage = new RenderTexture(384, 384, 16); callImage.Create(); callCamera.targetTexture = callImage;
            if (phoneHand) allyPhone = MakePhone(phoneHand, new Vector3(0, .035f, .045f), Quaternion.Euler(90, 0, 0));
            if (Player && Player.PlayerCamera) playerPhone = MakePhone(Player.PlayerCamera.transform, new Vector3(.25f, -.2f, .48f), Quaternion.Euler(-8, -12, -5));
            phoneRaisedAt=Time.unscaledTime;
            phoneHands=Player&&Player.PlayerCamera?Player.PlayerCamera.GetComponent<FarAwayHomeRealHands>():null;
            var weapons=Player?Player.GetComponent<Unity.FPS.Gameplay.PlayerWeaponsManager>():null;
            if(weapons&&weapons.WeaponParentSocket){phoneWeapons=weapons.WeaponParentSocket.gameObject;phoneWeaponsWereActive=phoneWeapons.activeSelf;phoneWeapons.SetActive(false);}
        }

        static GameObject MakePhone(Transform parent, Vector3 position, Quaternion rotation)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "Commlink handset";
            Destroy(go.GetComponent<Collider>()); go.transform.SetParent(parent, false); go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            var scale=parent.lossyScale;
            go.transform.localPosition=parent.InverseTransformVector(parent.rotation*position);
            go.transform.localScale=new Vector3(.07f/Mathf.Max(.0001f,Mathf.Abs(scale.x)),.14f/Mathf.Max(.0001f,Mathf.Abs(scale.y)),.009f/Mathf.Max(.0001f,Mathf.Abs(scale.z)));
            var renderer = go.GetComponent<Renderer>(); var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = new Color(.025f, .065f, .09f); renderer.material = mat;
            var cleanup = go.AddComponent<PhoneMaterialCleanup>(); cleanup.Owned = mat;
            return go;
        }

        void RestorePhoneHand()
        {
            if (handOffsetApplied && phoneHand && Quaternion.Angle(phoneHand.localRotation, lastHandResult) < .1f)
                phoneHand.localRotation *= Quaternion.Inverse(phoneHandOffset);
            handOffsetApplied = false;
        }
        void RestoreCallArm()
        {
            if(!armPoseApplied)return;
            if(phoneUpper&&Quaternion.Angle(phoneUpper.localRotation,upperResult)<.1f)phoneUpper.localRotation=upperRest;
            if(phoneFore&&Quaternion.Angle(phoneFore.localRotation,foreResult)<.1f)phoneFore.localRotation=foreRest;
            armPoseApplied=false;
        }

        void LateUpdate()
        {
            UpdateItemDetail();
            UpdateCompanionPreview();
            if (!IsAllyCallActive || !callCamera) return;
            var anim = callingAlly.GetComponent<Animator>(); var head = anim && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            Vector3 focus = head ? head.position : callingAlly.transform.position + Vector3.up * 1.6f;
            callCamera.transform.position = focus + callingAlly.transform.forward * 1.25f + Vector3.up * .04f;
            callCamera.transform.LookAt(focus - Vector3.up * .12f);
            RestorePhoneHand();
            RestoreCallArm();
            if(phoneUpper&&phoneFore&&phoneHand)
            {
                upperRest=phoneUpper.localRotation;foreRest=phoneFore.localRotation;
                Vector3 target=focus-callingAlly.transform.right*.18f+callingAlly.transform.forward*.10f;
                // A short CCD reach raises the existing rig's handset toward the ear.
                for(int i=0;i<5;i++)
                {
                    phoneFore.rotation=Quaternion.FromToRotation(phoneHand.position-phoneFore.position,target-phoneFore.position)*phoneFore.rotation;
                    phoneUpper.rotation=Quaternion.FromToRotation(phoneHand.position-phoneUpper.position,target-phoneUpper.position)*phoneUpper.rotation;
                }
                upperResult=phoneUpper.localRotation;foreResult=phoneFore.localRotation;armPoseApplied=true;
            }
            if (phoneHand)
            {
                phoneHandOffset = Quaternion.Euler(-18, 0, 12); phoneHand.localRotation *= phoneHandOffset;
                lastHandResult = phoneHand.localRotation; handOffsetApplied = true;
            }
            if(playerPhone)
            {
                float raised=Mathf.SmoothStep(0,1,(Time.unscaledTime-phoneRaisedAt)/.45f);
                playerPhone.transform.localPosition=Vector3.Lerp(new Vector3(.25f,-.65f,.48f),new Vector3(.25f,-.2f,.48f),raised);
                if(phoneHands)phoneHands.PoseInteraction(Vector3.zero,playerPhone.transform.position-playerPhone.transform.up*.03f,raised,false,Vector3.right,-Player.PlayerCamera.transform.right,Player.PlayerCamera.transform.up);
            }
        }
    }

    internal sealed class PhoneMaterialCleanup : MonoBehaviour
    {
        internal Material Owned;
        void OnDestroy() { if (Owned) Destroy(Owned); }
    }
}
