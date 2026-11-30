using System;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        const float VoiceFinalizationSeconds = 4f;
        VoiceDictation dictation;
        PhoneThread dictatedThread;
        CompanionBedSleep voiceAlly;
        MarsUmaCivilian voiceCivilian;
        Social.SocialIdentity voiceResident;
        FarAwayHome.LivingWorld.FAHLivingWorldAgent voiceAgent;
        bool wasVoiceHeld, holdToDictate, voiceDraft, focusDictatedDraft;
        float voiceDeadline, finalDeadline, voiceNoticeUntil;
        float? volumeBeforeDictation;
        string voiceNotice;
        string CurrentVoiceNotice => dictation != null || Time.unscaledTime < voiceNoticeUntil ? voiceNotice : null;
        bool ChatCanDictate => page == Page.Phone && CanComposeChat && !HasAnyCall;

        static bool VoiceHeld => Keyboard.current?.f8Key.isPressed == true ||
            (Gamepad.current?.leftShoulder.isPressed == true && Gamepad.current.rightShoulder.isPressed);
        bool CanTalkInWorld => page == Page.Closed && Player && !Player.IsSwimming && !UsingMountedView &&
            !Player.PickupSeat && !HasAnyCall && Player.TryGetComponent<PlayerInputHandler>(out var input) &&
            input.CanProcessInput() && !input.ActivityCapturesInput;

        void TickVoiceInput()
        {
            bool held = VoiceHeld;
            bool start = held && !wasVoiceHeld;
            wasVoiceHeld = held;
            if (dictation == null)
            {
                if (start && (ChatCanDictate || CanTalkInWorld)) BeginVoice(true);
                return;
            }

            bool valid = dictatedThread != null
                ? ChatCanDictate && openThread == dictatedThread
                : CanTalkInWorld;
            if (!valid) { CancelVoice(); return; }
            if (holdToDictate && !held && finalDeadline == 0f)
            {
                finalDeadline = Time.unscaledTime + VoiceFinalizationSeconds;
                ShowVoiceNotice("Finishing speech…");
            }
            if (dictation.Finished || Time.unscaledTime >= voiceDeadline ||
                (finalDeadline > 0f && Time.unscaledTime >= finalDeadline))
                FinishVoice();
        }

        void ToggleChatMic()
        {
            if (!ChatCanDictate) return;
            if (dictation != null)
            {
                if (finalDeadline == 0f)
                {
                    finalDeadline = Time.unscaledTime + VoiceFinalizationSeconds;
                    ShowVoiceNotice("Finishing speech…");
                }
            }
            else BeginVoice(false);
        }

        void BeginVoice(bool held)
        {
            if (!ChatCanDictate && !FindVoiceTarget())
            {
                ShowVoiceNotice("Look at a nearby ally or civilian before speaking.");
                return;
            }

            dictatedThread = ChatCanDictate ? openThread : null;
            holdToDictate = held;
            finalDeadline = 0f;
            voiceDeadline = Time.unscaledTime + 20f;
            volumeBeforeDictation = AudioListener.volume;
            AudioListener.volume = 0f;
            dictation = new VoiceDictation();
            if (!dictation.Start())
            {
                FinishVoice();
                return;
            }
            ShowVoiceNotice(dictatedThread != null ? "Listening… Speak your message." : "Listening… Speak to your target.");
        }

        bool FindVoiceTarget()
        {
            var view = Player ? Player.PlayerCamera : null;
            if (!view) return false;
            voiceAlly = null;
            voiceCivilian = null;
            voiceResident = null;
            voiceAgent = null;
            float best = .78f;
            foreach (var ally in CompanionBedSleep.ActiveResidents)
            {
                if (!ally || !ally.isActiveAndEnabled || ally.IsSeparated || ally.VehicleSeated) continue;
                var point = ally.transform.position + Vector3.up * 1.35f;
                var delta = point-view.transform.position;
                if (delta.sqrMagnitude > 7f*7f) continue;
                float score = Vector3.Dot(delta.normalized,view.transform.forward);
                if (score <= best) continue;
                if (Physics.Linecast(view.transform.position,point,out var hit,Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(ally.transform)) continue;
                best = score;
                voiceAlly = ally;
            }
            if (voiceAlly) return true;
            voiceCivilian = MarsUmaCivilian.FindTalkTarget(view,4f);
            if (!voiceCivilian) voiceAgent = FarAwayHome.LivingWorld.FAHLivingWorldAgent.FindTalkTarget(view,4f);
            if (!voiceCivilian && !voiceAgent &&
                Physics.Raycast(view.transform.position, view.transform.forward, out var target, 4f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var identity = target.collider.GetComponentInParent<Social.SocialIdentity>();
                if (identity && identity.Available) voiceResident = identity;
            }
            return voiceCivilian || voiceAgent || voiceResident;
        }

        void FinishVoice()
        {
            var words = dictation.Transcript;
            var error = dictation.Error;
            ReleaseDictation();
            if (!string.IsNullOrEmpty(error)) ShowVoiceNotice(error);
            else if (string.IsNullOrWhiteSpace(words)) ShowVoiceNotice("No speech recognized. Try speaking after Listening appears.");
            else if (dictatedThread != null && dictatedThread == openThread && ChatCanDictate)
            {
                string draft = string.IsNullOrWhiteSpace(compose) ? words : compose.TrimEnd() + " " + words;
                compose = draft.Length > 240 ? draft.Substring(0,240) : draft;
                voiceDraft = focusDictatedDraft = true;
                ShowVoiceNotice("Review the transcript, then press Send, Enter or Xbox A.");
            }
            else if (dictatedThread == null && CanTalkInWorld) RespondInWorld(words);
            dictatedThread = null;
            voiceAlly = null;
            voiceCivilian = null;
            voiceResident = null;
            voiceAgent = null;
        }

        void RespondInWorld(string words)
        {
            var intent = CommlinkIntent.Read(words);
            if (voiceAlly && voiceAlly.isActiveAndEnabled && !voiceAlly.IsSeparated && !voiceAlly.VehicleSeated &&
                (voiceAlly.transform.position-Player.transform.position).sqrMagnitude <= 8f*8f)
            {
                switch (SpokenAllyCommand(words,voiceAlly.CompanionName))
                {
                    case 1:
                        if (CompanionRecruitmentRules.CanFollow(voiceAlly,out var refusal))
                        { voiceAlly.CommandFollow(); ShowVoiceNotice(voiceAlly.CompanionName + ": I'm with you."); }
                        else ShowVoiceNotice(refusal);
                        return;
                    case 2:
                        voiceAlly.CommandRest();
                        ShowVoiceNotice("Asked " + voiceAlly.CompanionName + " to rest.");
                        return;
                    case 3:
                        voiceAlly.WakeUp();
                        ShowVoiceNotice("Asked " + voiceAlly.CompanionName + " to wake up.");
                        return;
                }

                var thread = ThreadFor(voiceAlly);
                AddMessage(thread,true,words);
                ReplyToText(thread,voiceAlly,words);
                if (thread.messages.Count > 0)
                {
                    var reply = thread.messages[thread.messages.Count-1];
                    if (!reply.outgoing)
                    {
                        ShowVoiceNotice(voiceAlly.CompanionName + ": " + reply.text);
                        var audio = voiceAlly.GetComponent<CompanionDialogue>();
                        if (audio && intent is CommlinkIntent.Kind.Greeting or CommlinkIntent.Kind.Mood)
                        {
                            string key = reply.text switch
                            {
                                "Hey, you. What are you up to?" => "ally_greeting",
                                "I was hoping you'd text. What's on your mind?" => "ally_greeting_alt",
                                "Doing alright. It's nice hearing from you. How are you holding up?" => "ally_mood",
                                "Better now that you've checked in." => "ally_mood_alt",
                                _ => null
                            };
                            var clip = key == null ? null : NpcVoice.Clip("VoiceInput/" + key);
                            if(MaximeVoice.IsMaxime(voiceAlly))clip=MaximeVoice.Resolve(reply.text,clip);
                            if (clip && audio.VoiceSource)
                            {
                                audio.VoiceSource.PlayOneShot(clip);
                                var lip = voiceAlly.GetComponent<CompanionAudioLipSync>();
                                if (lip) lip.NotifyVoiceStarted(audio.VoiceSource,clip);
                            }
                        }
                    }
                }
                return;
            }
            if (intent is not (CommlinkIntent.Kind.Greeting or CommlinkIntent.Kind.Mood or CommlinkIntent.Kind.Thanks))
            {
                ShowVoiceNotice("Try a greeting, or speak to your ally for a conversation.");
                return;
            }
            if (voiceCivilian && voiceCivilian.CanTalk && (voiceCivilian.transform.position-Player.transform.position).sqrMagnitude < 25f)
                ShowVoiceNotice(voiceCivilian.DialogueLabel + ": " + voiceCivilian.VoiceGreeting());
            else if (voiceAgent && voiceAgent.CanInteract && (voiceAgent.transform.position-Player.transform.position).sqrMagnitude < 25f)
                ShowVoiceNotice(voiceAgent.DisplayLabel + ": " + voiceAgent.VoiceGreeting());
            else if (voiceResident && voiceResident.Available &&
                (voiceResident.transform.position-Player.transform.position).sqrMagnitude < 25f)
            {
                var line = NpcVoice.Idle;
                voiceResident.Speak(line.Text,line.Record(voiceResident.Female),false);
                ShowVoiceNotice(voiceResident.DisplayName + ": " + line.Text);
            }
            else ShowVoiceNotice("The person you were speaking to moved out of range.");
        }

        static int SpokenAllyCommand(string words, string allyName)
        {
            string text = (words ?? "").ToLowerInvariant().Trim().TrimEnd('.', '!', '?', ',');
            string name = allyName?.Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(name) &&
                (text.StartsWith(name + " ",StringComparison.Ordinal) || text.StartsWith(name + ",",StringComparison.Ordinal)))
                text = text.Substring(name.Length).TrimStart(' ', ',');
            else if (name == "soldier" && (text.StartsWith("maxime ",StringComparison.Ordinal) ||
                text.StartsWith("maxime,",StringComparison.Ordinal)))
                text = text.Substring(6).TrimStart(' ', ',');
            if (text.StartsWith("please ",StringComparison.Ordinal)) text = text.Substring(7).TrimStart();
            if (text.EndsWith(" please",StringComparison.Ordinal)) text = text.Substring(0,text.Length-7).TrimEnd(',', ' ');
            return text switch
            {
                "follow me" or "come with me" or "stay with me" or "come here" => 1,
                "rest" or "rest here" or "get some rest" => 2,
                "wake up" or "time to wake up" => 3,
                _ => 0
            };
        }

        void CancelVoice()
        {
            ReleaseDictation();
            dictatedThread = null;
            voiceAlly = null;
            voiceCivilian = null;
            voiceResident = null;
            voiceAgent = null;
            voiceNoticeUntil = 0f;
        }

        void ReleaseDictation()
        {
            var session = dictation;
            dictation = null;
            try
            {
                session?.Dispose();
            }
            finally
            {
                if (volumeBeforeDictation is float volume)
                    AudioListener.volume = volume;
                volumeBeforeDictation = null;
            }
        }

        void ShowVoiceNotice(string text)
        {
            voiceNotice = text;
            voiceNoticeUntil = Time.unscaledTime + 6f;
        }

        void DrawWorldVoiceNotice()
        {
            if (page != Page.Closed || CurrentVoiceNotice == null || PhotoMode.IsActive) return;
            float width = Mathf.Min(690f,Screen.width-25f);
            GUI.Box(new Rect((Screen.width-width)*.5f,Screen.height-178f,width,45f),voiceNotice);
        }
    }
}
