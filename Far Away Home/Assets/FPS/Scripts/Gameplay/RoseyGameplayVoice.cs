using System;
using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public enum CompanionVoiceContext { Dance, Combat, Walk, Run, Swim, JetSki, JetRace, JetFinish, Home, PhoneOpening, PhoneReply }
    [Serializable] public sealed class CompanionGameplayLine
    {
        public string Id;
        public CompanionVoiceContext Context;
        [TextArea] public string Text;
        public AudioClip Clip;
    }

    /// <summary>Low-frequency context detection. Shared speech lock prevents ten residents talking over one another.</summary>
    [DisallowMultipleComponent]
    public sealed class RoseyGameplayVoice : MonoBehaviour
    {
        public bool ChatterEnabled = true;
        [Min(15)] public float MinimumInterval = 35;
        [Min(30)] public float MaximumInterval = 65;
        public bool IncomingCallsEnabled = true;
        public CompanionDialogue Dialogue;
        public CompanionVoiceContext CurrentContext { get; private set; }
        public string Subtitle { get; private set; }
        public bool IsSpeaking => voice && voice.isPlaying;
        public bool InCombat => soldier && soldier.RecentlyFired;
        public bool CanCall => isActiveAndEnabled && home && !home.IsSeparated && home.CanSpeakGameplay && !home.VehicleSeated && !GetComponent<PoolActorSwimmer>() && !InCombat;
        public CompanionBedSleep Resident => home;
        static RoseyGameplayVoice speaking;
        static float nextGlobalSpeech;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSpeechState(){speaking=null;nextGlobalSpeech=0;}
        readonly Dictionary<CompanionVoiceContext, int> last = new();
        CompanionBedSleep home;
        MainHubFemaleSoldierCompanion soldier;
        MainHubCompanionAnimatorDriver driver;
        Animator animator;
        AudioSource voice;
        CompanionAudioLipSync lip;
        Transform listener;
        LakeJetSki[] skis;
        float nextPoll, nextLine, nextCall, nextDiscovery, lastSampleTime, subtitleUntil;
        Vector3 previousPosition;
        CompanionVoiceContext observed;
        float observedSince;
        bool hadFinished;
        float finishPendingUntil;
        public void QueueRaceFinish() { finishPendingUntil = Time.time + 30; nextLine = Time.time; observedSince = Time.time - 4; }

        void Start()
        {
            Dialogue = GetComponent<CompanionDialogue>();
            home = GetComponent<CompanionBedSleep>(); soldier = GetComponent<MainHubFemaleSoldierCompanion>();
            driver = GetComponent<MainHubCompanionAnimatorDriver>(); animator = GetComponent<Animator>();
            voice = Dialogue ? Dialogue.VoiceSource : null; lip = GetComponent<CompanionAudioLipSync>();
            previousPosition = transform.position; lastSampleTime = Time.time;
            nextLine = Time.time + UnityEngine.Random.Range(15, 30); nextCall = Time.time + UnityEngine.Random.Range(180, 300);
        }

        void Update()
        {
            if (RoseyKissCutscene.IsActive || LakeRaceIntroduction.IsActive) return;
            if (Time.time < nextPoll) return;
            nextPoll = Time.time + .4f;
            if (!Dialogue || !Dialogue.Profile || Dialogue.Profile.GameplayLines == null) return;
            if (Time.time >= nextDiscovery)
            {
                nextDiscovery = Time.time + 8;
                var player = FindAnyObjectByType<PlayerCharacterController>(FindObjectsInactive.Include);
                if (player) listener = player.transform;
                skis = FindObjectsByType<LakeJetSki>(FindObjectsSortMode.None);
            }
            float elapsed = Mathf.Max(.01f, Time.time - lastSampleTime);
            Vector3 delta = transform.position - previousPosition; delta.y = 0;
            float speed = delta.magnitude / elapsed;
            previousPosition = transform.position; lastSampleTime = Time.time;
            var terminal = FieldTerminal.Instance;
            bool blocked = PhotoMode.IsActive || Time.timeScale <= 0 || CompanionDialogue.Current ||
                DialogueCloseUp.IsActive || FieldTerminal.CapturesInput || (terminal && terminal.HasAnyCall) || HomeCompanionComputer.CapturesInput;
            if (blocked || !home || !home.CanSpeakGameplay || !listener) return;
            Transform ears=listener;
            if(!listener.gameObject.activeInHierarchy && Camera.main)ears=Camera.main.transform;
            float distance = Vector3.Distance(ears.position, transform.position);
            if (IncomingCallsEnabled && CanCall && Time.time >= nextCall && distance > 30 && terminal)
            {
                // Only one actual resident queues a call. Declined calls wait several minutes.
                if (terminal.QueueAllyIncoming(home)) nextCall = Time.time + UnityEngine.Random.Range(300, 540);
                else nextCall = Time.time + 30;
            }
            CurrentContext = DetectContext(speed);
            if (CurrentContext != observed) { observed = CurrentContext; observedSince = Time.time; }
            float audibleDistance=CurrentContext==CompanionVoiceContext.JetFinish?400:CurrentContext==CompanionVoiceContext.JetRace?120:22;
            if (!ChatterEnabled || distance > audibleDistance || Time.time < nextLine || Time.time < nextGlobalSpeech || IsSpeaking) return;
            if (Time.time - observedSince < (CurrentContext == CompanionVoiceContext.Combat ? .4f : 3f)) return;
            if (CurrentContext == CompanionVoiceContext.PhoneOpening) return; // no idle field chatter
            if (TrySpeak(CurrentContext)) { if(CurrentContext == CompanionVoiceContext.JetFinish)finishPendingUntil=0; nextLine = Time.time + UnityEngine.Random.Range(MinimumInterval, MaximumInterval); }
        }

        CompanionVoiceContext DetectContext(float speed)
        {
            if (InCombat) return CompanionVoiceContext.Combat;
            if (Time.time < finishPendingUntil) return CompanionVoiceContext.JetFinish;
            if (skis != null) foreach (var ski in skis)
            {
                if (!ski || !ski.Carries(transform)) continue;
                if (ski.FinishedAt >= 0 && !hadFinished) { hadFinished = true; return CompanionVoiceContext.JetFinish; }
                if (ski.FinishedAt < 0) hadFinished = false;
                return ski.Course && (ski.Course.Racing || ski.Course.CountingDown) ? CompanionVoiceContext.JetRace : CompanionVoiceContext.JetSki;
            }
            hadFinished = false;
            if (GetComponent<PoolActorSwimmer>()) return CompanionVoiceContext.Swim;
            if ((driver && driver.IsDancing) || (animator && animator.isInitialized && (animator.GetCurrentAnimatorStateInfo(0).IsName("Home Dance") || animator.GetCurrentAnimatorStateInfo(0).IsName("Club Dance")))) return CompanionVoiceContext.Dance;
            if (home.IsAtHomeForVoice) return CompanionVoiceContext.Home;
            if (home.VehicleSeated) return CompanionVoiceContext.PhoneOpening;
            if (speed > 4.2f && speed < 15) return CompanionVoiceContext.Run;
            if (speed > .3f && speed <= 4.2f) return CompanionVoiceContext.Walk;
            return CompanionVoiceContext.PhoneOpening;
        }

        public CompanionGameplayLine Choose(CompanionVoiceContext context, int start = 0, int count = int.MaxValue)
        {
            if (!Dialogue) Dialogue = GetComponent<CompanionDialogue>();
            var lines = Dialogue && Dialogue.Profile ? Dialogue.Profile.GameplayLines : null;
            if (lines == null) return null;
            var choices = new List<CompanionGameplayLine>();
            foreach (var line in lines) if (line != null && line.Context == context && (line.Clip || !string.IsNullOrWhiteSpace(line.Text))) choices.Add(line);
            int n = Mathf.Min(choices.Count - start, count); if (n <= 0) return null;
            int pick = UnityEngine.Random.Range(start, start + n);
            if (last.TryGetValue(context, out int prior) && pick == prior && n > 1) pick = start + (pick - start + 1) % n;
            last[context] = pick; return choices[pick];
        }

        public bool TrySpeak(CompanionVoiceContext context)
        {
            if (!home || !home.CanSpeakGameplay || CompanionDialogue.Current || (FieldTerminal.Instance && FieldTerminal.Instance.HasAnyCall)) return false;
            if (speaking && speaking != this && speaking.IsSpeaking) return false;
            return Play(Choose(context), context==CompanionVoiceContext.JetRace||context==CompanionVoiceContext.JetFinish);
        }

        public bool Play(CompanionGameplayLine line, bool phone)
        {
            if (line == null || !voice || string.IsNullOrWhiteSpace(line.Text)) return false;
            if (!phone && (voice.isPlaying || (speaking && speaking != this && speaking.IsSpeaking))) return false;
            voice.Stop(); voice.spatialBlend = phone ? 0 : .85f; voice.minDistance = 3; voice.maxDistance = 25;
            var clip=MaximeVoice.IsMaxime(this)?MaximeVoice.Resolve(line.Text,line.Clip):line.Clip;
            float duration = clip ? clip.length : Mathf.Clamp(line.Text.Length / 16f, 3f, 7f);
            if(clip)
            {
                if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
                voice.PlayOneShot(clip, .85f); lip?.NotifyVoiceStarted(voice, clip);
            }
            Subtitle = line.Text; subtitleUntil = Time.unscaledTime + Mathf.Max(3, duration);
            speaking = this; nextGlobalSpeech = Time.time + Mathf.Max(12, duration + 4);
            return true;
        }

        public void StopSpeech() { if (voice) voice.Stop(); lip?.StopVoice(); Subtitle = null; }
        void OnDisable() { StopSpeech(); if (speaking == this) speaking = null; }
        internal static bool HasCaption => speaking && Time.unscaledTime <= speaking.subtitleUntil && !string.IsNullOrEmpty(speaking.Subtitle);

        void OnGUI()
        {
            if (speaking != this || Time.unscaledTime > subtitleUntil || PhotoMode.IsActive || CompanionDialogue.Current ||
                FieldTerminal.CapturesInput || MarsInvasion.HasStoryCaption || PoliceOfficerVoice.HasCaption || (FieldTerminal.Instance && FieldTerminal.Instance.HasAnyCall)) return;
            ReadableGameText.DrawSubtitle(Subtitle, home ? home.CompanionName : "Rosey");
        }
    }
}
