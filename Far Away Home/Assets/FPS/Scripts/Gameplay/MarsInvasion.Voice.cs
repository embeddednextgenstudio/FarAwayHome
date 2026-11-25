using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        AudioSource dialogue;
        CompanionAudioLipSync maximeLipSync;
        AudioHighPassFilter radio;
        AudioDistortionFilter grit;
        string activeSubtitle;
        float subtitleUntil;
        bool allySpeaking, streetLinePlayed, debriefLinePlayed, pursuitLinePlayed, finalThreatPlayed;
        const string MayStreet = "Maxim! Get those people inside. I'll keep it looking at me.";
        const string MayLaunch = "I've got your wing, Maxim. Don't let that fighter reach the carrier.";
        const string MayVictory = "Commander down. Let's take these birds back to Mars.";
        const string MayDebrief = "That wreck is still transmitting. This was only the first attack.";

        void Speak(string key, string speaker, string line, bool ally = false)
        {
            if (!ally && allySpeaking && Time.unscaledTime < subtitleUntil) return;
            var clip = Resources.Load<AudioClip>("InvasionDialogue/" + key);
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
                grit.distortionLevel = .17f;
            }
            StopStoryDialogue();
            if (clip)
            {
                radio.enabled = !ally;
                grit.enabled = !ally;
                dialogue.pitch = ally ? 1f : .91f;
                dialogue.clip = clip;
                dialogue.Play();
                if (ally && may)
                {
                    if (!may.TryGetComponent(out maximeLipSync))
                        maximeLipSync = may.gameObject.AddComponent<CompanionAudioLipSync>();
                    if (maximeLipSync.Jaw)
                        maximeLipSync.JawLocalAxis = maximeLipSync.Jaw.InverseTransformDirection(may.right);
                    maximeLipSync.SetStoryVoice(dialogue);
                }
            }

            allySpeaking = ally;
            activeSubtitle = speaker + ": " + line;
            subtitleUntil = Time.unscaledTime + Mathf.Max(2.65f, clip ? clip.length / dialogue.pitch + .15f : 0f);
        }

        void StopStoryDialogue()
        {
            if (maximeLipSync) maximeLipSync.ClearStoryVoice(dialogue);
            maximeLipSync = null;
            if (dialogue) dialogue.Stop();
        }

        int combatTauntWave;
        bool combatReplyPending;

        void TickCombatDialogue()
        {
            if (!may || Time.unscaledTime < subtitleUntil) return;

            if (combatReplyPending)
            {
                combatReplyPending = false;
                if (combatTauntWave == 1)
                    Speak("janet_motherfuckers", "Maxime", "You motherfuckers!", true);
                else
                    Speak("janet_cyborgs", "Maxime", "Fuck these cyborgs!", true);
                return;
            }

            if (combatTauntWave == groundWave) return;
            combatTauntWave = groundWave;
            combatReplyPending = true;
            if (groundWave == 1)
                Speak("norman_inferior_ants", "Cyborg radio", "Eliminate these inferior ants.");
            else
                Speak("norman_ants", "Cyborg radio", "You are nothing but ants.");
        }

        void DrawVoiceCaption()
        {
            if (string.IsNullOrEmpty(activeSubtitle) || Time.unscaledTime >= subtitleUntil) return;
            float w = Screen.width, h = Screen.height;
            caption ??= new GUIStyle(GUI.skin.box) { wordWrap = true, alignment = TextAnchor.MiddleCenter };
            caption.fontSize = Mathf.RoundToInt(Mathf.Clamp(w * .016f, 14f, 23f));
            GUI.Box(new Rect(w * .17f, h * .705f, w * .66f, 55f), activeSubtitle, caption);
        }
    }
}
