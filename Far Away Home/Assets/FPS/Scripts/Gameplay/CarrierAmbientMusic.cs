using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierAmbientMusic : MonoBehaviour
    {
        const float CabinVolume = .11f;
        AudioSource playback;
        MarsInvasion invasion;

        internal static CarrierAmbientMusic Install(Transform ship, MarsInvasion director)
        {
            if (ship.TryGetComponent<CarrierAmbientMusic>(out var existing)) return existing;
            var library = Resources.Load<GameObject>("WorldAdditions/mars-score-library");
            var entry = library ? library.transform.Find("CarrierInterior")?.GetComponent<AudioSource>() : null;
            if (!entry || !entry.clip) return null;

            var music = ship.gameObject.AddComponent<CarrierAmbientMusic>();
            music.invasion = director;
            var source = ship.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.clip = entry.clip;
            source.loop = true;
            source.outputAudioMixerGroup = entry.outputAudioMixerGroup;
            source.volume = 0f;
            music.playback = source;
            if (Application.isPlaying && GameMusic.Enabled) source.Play();
            return music;
        }

        void Update()
        {
            if (!playback) return;
            bool dialogue = (invasion && invasion.HasScoreDialogue) || CarrierSuiteConversation.CapturesInput ||
                CompanionDialogue.Current || DialogueCloseUp.IsActive;
            bool allowed = GameMusic.Enabled && !CarrierSuiteShower.CapturesInput;
            float target = !allowed ? 0f : dialogue ? CabinVolume * .35f : CabinVolume;
            if (allowed && !playback.isPlaying && !AudioListener.pause) playback.Play();
            playback.volume = Mathf.MoveTowards(playback.volume, target, Time.unscaledDeltaTime * .15f);
            if (!GameMusic.Enabled && playback.volume <= 0f && playback.isPlaying) playback.Stop();
        }

        void OnDisable()
        {
            if (playback) playback.Stop();
        }
    }
}
