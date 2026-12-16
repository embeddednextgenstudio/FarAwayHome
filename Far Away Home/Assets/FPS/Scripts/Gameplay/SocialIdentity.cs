using UnityEngine;

namespace FarAwayHome.Gameplay.Social
{
    public sealed class SocialIdentity : MonoBehaviour
    {
        public string Id, DisplayName;
        public bool Female;
        public SocialResidentActor Resident;
        AudioSource dialogueVoice, reactionVoice;
        CompanionAudioLipSync lipSync;
        float nextReaction;

        internal void Speak(string text, AudioClip clip, bool phone)
        {
            if (MaximeVoice.IsMaxime(this) || string.Equals(DisplayName, "Maxime", System.StringComparison.OrdinalIgnoreCase))
                clip = MaximeVoice.Resolve(text, clip);
            if (Resident)
            {
                Resident.Speak(text, clip, phone);
                return;
            }
            if (!clip || !isActiveAndEnabled) return;
            if (!dialogueVoice) dialogueVoice = AddVoice("NPC dialogue");
            if (!lipSync) lipSync = GetComponentInChildren<CompanionAudioLipSync>();
            if (!lipSync && GetComponentInChildren<Animator>())
                lipSync = gameObject.AddComponent<CompanionAudioLipSync>();
            dialogueVoice.spatialBlend = phone ? 0f : 1f;
            dialogueVoice.clip = clip;
            dialogueVoice.Play();
            if (lipSync) lipSync.SetStoryVoice(dialogueVoice);
        }

        internal void ReactToDamage()
        {
            if (Time.unscaledTime < nextReaction || !isActiveAndEnabled) return;
            var camera = Camera.main;
            if (!camera || (camera.transform.position - transform.position).sqrMagnitude > 24f * 24f) return;
            var clip = NpcVoice.Line("reaction", Female);
            if (!clip) return;
            nextReaction = Time.unscaledTime + 2.5f;
            if (!reactionVoice) reactionVoice = AddVoice("NPC pain reaction");
            reactionVoice.PlayOneShot(clip, .64f);
        }

        AudioSource AddVoice(string label)
        {
            var emitter = new GameObject(label);
            emitter.transform.SetParent(transform, false);
            emitter.transform.localPosition = Vector3.up * 1.5f;
            var voice = emitter.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 2f;
            voice.maxDistance = 18f;
            voice.dopplerLevel = 0f;
            return voice;
        }

        void OnDisable()
        {
            if (lipSync && dialogueVoice) lipSync.ClearStoryVoice(dialogueVoice);
            if (dialogueVoice) dialogueVoice.Stop();
            if (reactionVoice) reactionVoice.Stop();
        }

        public bool Available
        {
            get
            {
                if (CivilianMedicalResponse.IsDowned(transform)) return false;
                if(!isActiveAndEnabled)return false;
                var health=GetComponent<Unity.FPS.Game.Health>();
                if(health&&health.CurrentHealth<=0)return false;
                var ally=GetComponent<CompanionBedSleep>();
                return !ally || ally.IsPhotoAvailable&&ally.CanSpeakGameplay;
            }
        }
    }
}
