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

        void Speak(string key, string speaker, string line, bool ally = false, Transform actor = null,
            AudioClip recordedTake = null)
        {
            if (!ally && allySpeaking && Time.unscaledTime < subtitleUntil) return;
            int preview = storyboardPresentation && previewStoryboardDialogue
                ? System.Array.IndexOf(StoryboardVoiceKeys, key) : -1;
            var clip = recordedTake ? recordedTake : preview >= 0 || string.IsNullOrEmpty(key)
                ? null : Resources.Load<AudioClip>("InvasionDialogue/" + key);
            if (preview >= 0) line = StoryboardVoicePreview[preview];
            if (!recordedTake && preview < 0 && string.Equals(speaker, "Maxime", System.StringComparison.OrdinalIgnoreCase)) clip = MaximeVoice.Resolve(line, clip);
            if (MaximeVoice.IsPlayerName(speaker))
            {
                if (!recordedTake) clip = MaximeVoice.Player(line, clip);
                ally = false;
            }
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
                radio.enabled = !ally && !recordedTake;
                grit.enabled = !ally && !recordedTake;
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
                    storyLipSync.NotifyVoiceStarted(clip);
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

        [SerializeField] bool playMaximusRooftopVoiceTest = true;

        static readonly (string Key, string Caption)[] RooftopTakes =
        {
            ("maximus_roof_mayday", "Mayday, mayday! We need help."),
            ("maximus_roof_cover", "Take cover!"),
            ("maximus_roof_jets", "Where the hell are these goddamn jets coming from? We need to take them out now!")
        };

        int rooftopTake;
        float nextRooftopLine;

        void TickMaximusRooftopVoice()
        {
            float now = Time.unscaledTime;
            if (!playMaximusRooftopVoiceTest || !cityAssaultRoot || rooftopTake >= RooftopTakes.Length ||
                now < storyboardPhaseStarted + 2f || now < nextRooftopLine || now < subtitleUntil ||
                FieldTerminal.CapturesInput || PhotoMode.IsActive) return;

            var take = RooftopTakes[rooftopTake++];
            var clip = Resources.Load<AudioClip>("InvasionDialogue/" + take.Key);
            if (!clip) return;
            Speak(null, "Maximus", take.Caption, recordedTake: clip);
            nextRooftopLine = subtitleUntil + .65f;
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
            if (ShadowsActive) ReadableGameText.DrawCompactSubtitle(activeSubtitle, activeSpeaker, cinema ? .94f : .90f);
            else ReadableGameText.DrawSubtitle(activeSubtitle, activeSpeaker, cinema ? .79f : .86f);
        }
    }
}
