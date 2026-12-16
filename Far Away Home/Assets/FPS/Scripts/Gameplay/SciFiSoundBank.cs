using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    public sealed class SciFiSoundBank : ScriptableObject
    {
        public enum Cue
        {
            DoorOpen, DoorClose, PressureRelease, Lift, Unlock, ShipHum,
            Launch, Orbit, Landing, Flyby, Cannon, GlassBreak
        }

        [SerializeField] AudioClip[] clips;
        static SciFiSoundBank bank;
        static bool lookedUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            bank = null;
            lookedUp = false;
        }

        public static AudioClip Get(Cue cue, AudioClip fallback = null)
        {
            if (!lookedUp)
            {
                lookedUp = true;
                bank = Resources.Load<SciFiSoundBank>("SciFiEvolutionAudio");
            }

            int index = (int)cue;
            if (!bank || bank.clips == null || index < 0 || index >= bank.clips.Length || !bank.clips[index])
                return fallback;
            return bank.clips[index];
        }

        public static AudioSource Emitter(GameObject owner, float minDistance, float maxDistance)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            return source;
        }

        public static void PlayDoor(Component door, ref AudioSource emitter, bool opening,
            float volume = .56f, bool airlock = false, AudioClip fallback = null)
        {
            var cue = opening ? Cue.DoorOpen : airlock ? Cue.PressureRelease : Cue.DoorClose;
            var clip = Get(cue, fallback);
            if (!clip) return;
            float reach = airlock ? 23f : 16f;
            var view = Camera.main;
            if (view && (view.transform.position - door.transform.position).sqrMagnitude > reach * reach) return;
            if (!emitter) emitter = Emitter(door.gameObject, airlock ? 2.3f : 1.4f, reach);
            emitter.PlayOneShot(clip, volume);
        }

        public static void PlayAt(Component origin, Cue cue, float volume, float range)
        {
            var clip = Get(cue);
            if (!clip) return;
            var point = new GameObject("Sci-fi sound · " + cue);
            SceneManager.MoveGameObjectToScene(point, origin.gameObject.scene);
            point.transform.position = origin.transform.position;
            var audio = Emitter(point, Mathf.Min(3f, range * .15f), range);
            audio.PlayOneShot(clip, volume);
            Destroy(point, clip.length + .2f);
        }
    }
}
