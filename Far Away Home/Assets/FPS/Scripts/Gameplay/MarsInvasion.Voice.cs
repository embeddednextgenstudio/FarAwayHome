using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        AudioSource dialogue;
        CompanionAudioLipSync storyLipSync;
        AudioHighPassFilter radio;
        AudioDistortionFilter grit;
        string activeSubtitle, activeSpeaker;
        float subtitleUntil;
        static float storyCaptionUntil;
        internal static bool HasStoryCaption => Time.unscaledTime < storyCaptionUntil;
        bool allySpeaking, streetLinePlayed, debriefLinePlayed, pursuitLinePlayed, finalThreatPlayed;
        const string MayStreet = "Maxim, those are people in those suits. Earth command sent them. Get the civilians inside!";
        const string MayLaunch = "I've got your wing, Maxim. Don't let that fighter reach the carrier.";
        const string MayVictory = "Commander down. Let's take these birds back to Mars.";
        const string MayDebrief = "That wreck is still transmitting. This was only the first attack.";

        void Speak(string key, string speaker, string line, bool ally = false, Transform actor = null)
        {
            if (!ally && allySpeaking && Time.unscaledTime < subtitleUntil) return;
            var clip = string.IsNullOrEmpty(key) ? null : Resources.Load<AudioClip>("InvasionDialogue/" + key);
            if(string.Equals(speaker,"Maxime",System.StringComparison.OrdinalIgnoreCase))clip=MaximeVoice.Resolve(line,clip);
            if (MaximeVoice.IsPlayerName(speaker)) { clip = MaximeVoice.Player(line,clip); ally = false; }
            if (!dialogue)
            {
                var emitter = new GameObject("Invasion dialogue");
                emitter.transform.SetParent(transform, false);
                dialogue = emitter.AddComponent<AudioSource>();
                dialogue.playOnAwake = false;
                dialogue.spatialBlend = 0f;
                dialogue.volume = .86f;
                radio = emitter.AddComponent<AudioHighPassFilter>();
                radio.cutoffFrequency = 295f;
                grit = emitter.AddComponent<AudioDistortionFilter>();
                grit.distortionLevel = .055f;
            }
            StopStoryDialogue();
            if (clip)
            {
                radio.enabled = !ally;
                grit.enabled = !ally;
                dialogue.pitch = 1f;
                dialogue.clip = clip;
                dialogue.Play();
                var speakerActor = actor ? actor : ally ? may : null;
                if (speakerActor)
                {
                    if (!speakerActor.TryGetComponent(out storyLipSync))
                        storyLipSync = speakerActor.gameObject.AddComponent<CompanionAudioLipSync>();
                    storyLipSync.enabled = true;
                    if (storyLipSync.Jaw)
                        storyLipSync.JawLocalAxis = storyLipSync.Jaw.InverseTransformDirection(speakerActor.right);
                    storyLipSync.SetStoryVoice(dialogue);
                }
            }

            allySpeaking = ally;
            activeSubtitle = line;
            activeSpeaker = speaker;
            float readingTime = Mathf.Clamp(line.Length / 17f, 3.1f, 7.5f);
            subtitleUntil = Time.unscaledTime + Mathf.Max(readingTime, clip ? clip.length / dialogue.pitch + .15f : 0f);
            storyCaptionUntil = subtitleUntil;
        }

        void StopStoryDialogue()
        {
            storyCaptionUntil = 0f;
            if (storyLipSync) storyLipSync.ClearStoryVoice(dialogue);
            storyLipSync = null;
            if (dialogue) dialogue.Stop();
        }

        bool combatTauntPlayed, combatReplyPending;

        void TickCombatDialogue()
        {
            if (!may || Time.unscaledTime < subtitleUntil) return;
            if (combatReplyPending)
            {
                combatReplyPending = false;
                Speak("janet_motherfuckers", "Maxime", "You motherfuckers!", true);
                return;
            }
            if (combatTauntPlayed) return;
            combatTauntPlayed = true;
            combatReplyPending = true;
            Speak("norman_eliminate", "Earth command", "Eliminate all resistance forces.");
        }

        void DrawVoiceCaption()
        {
            if (string.IsNullOrEmpty(activeSubtitle) || Time.unscaledTime >= subtitleUntil) return;
            ReadableGameText.DrawSubtitle(activeSubtitle, activeSpeaker, cinema ? .79f : .86f);
        }
    }
}
