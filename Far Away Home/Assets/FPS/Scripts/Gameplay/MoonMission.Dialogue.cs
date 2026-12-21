using System.Collections;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MoonMission
    {
        Transform dialogueActor;
        AudioSource dialogueSource;
        Coroutine narration;
        CompanionAudioLipSync speakingActor;
        string spokenLine;

        void BeginSceneDialogue(string text)
        {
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
                dialogueSource.volume = .92f;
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
                        speaker is "NAOMI" or "VOSS" ? dialogueActor : null;
                    if (speakerActor)
                    {
                        speakingActor = speakerActor.GetComponent<CompanionAudioLipSync>();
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
