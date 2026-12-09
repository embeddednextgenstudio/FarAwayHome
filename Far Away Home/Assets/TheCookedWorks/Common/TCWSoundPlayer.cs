using System.Collections.Generic;
using UnityEngine;

namespace TheCookedWorks
{
    /// <summary>
    /// Plays sounds from a <see cref="TCWSoundSet"/> by name. Add it once to a GameObject in your first scene, assign a
    /// sound set, then call <c>TCWSoundPlayer.Main.Play("button_click")</c> from anywhere. It keeps a small pool of
    /// AudioSources so overlapping sounds do not cut each other off, never plays the same variant twice in a row and can
    /// vary the pitch a little so frequent sounds do not wear out.
    /// </summary>
    [AddComponentMenu("The Cooked Works/Sound Player")]
    public class TCWSoundPlayer : MonoBehaviour
    {
        /// <summary>The set used by <see cref="Play(string, float)"/>.</summary>
        public TCWSoundSet soundSet;

        /// <summary>Master volume of this player, 0 to 1.</summary>
        [Range(0f, 1f)] public float volume = 1f;

        /// <summary>Random pitch change for one-shot sounds: 0.03 = plus or minus 3 percent. 0 = off.</summary>
        [Range(0f, 0.2f)] public float pitchVariation = 0f;

        /// <summary>How many one-shot sounds can play at the same time.</summary>
        [Min(1)] public int voices = 8;

        /// <summary>Keep this player when a new scene is loaded.</summary>
        public bool dontDestroyOnLoad = false;

        /// <summary>The first player that woke up in the scene, for <c>TCWSoundPlayer.Main.Play(...)</c>.</summary>
        public static TCWSoundPlayer Main { get; private set; }

        AudioSource[] _pool;
        int _next;
        readonly Dictionary<string, int> _last = new Dictionary<string, int>();
        readonly Dictionary<string, AudioSource> _loops = new Dictionary<string, AudioSource>();

        void Awake()
        {
            if (Main == null) Main = this;
            if (dontDestroyOnLoad)
            {
                if (Main != this) { Destroy(gameObject); return; }
                DontDestroyOnLoad(gameObject);
            }
            _pool = new AudioSource[Mathf.Max(1, voices)];
            for (int i = 0; i < _pool.Length; i++) _pool[i] = NewSource("Voice " + i);
        }

        void OnDestroy()
        {
            if (Main == this) Main = null;
        }

        AudioSource NewSource(string sourceName)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            return src;
        }

        /// <summary>Plays a sound of the player's own set. A loop sound starts looping until <see cref="Stop"/>.</summary>
        public AudioSource Play(string soundName, float volumeScale = 1f)
        {
            return Play(soundSet, soundName, volumeScale);
        }

        /// <summary>Plays a sound of any set. Returns the AudioSource that plays it, or null when the sound is missing.</summary>
        public AudioSource Play(TCWSoundSet set, string soundName, float volumeScale = 1f)
        {
            if (set == null) return null;
            var sound = set.Get(soundName);
            if (sound == null)
            {
                Debug.LogWarning("TCWSoundPlayer: the sound set '" + set.name + "' has no sound named '" + soundName + "'.", this);
                return null;
            }
            if (_pool == null) Awake();
            string key = set.GetEntityId().ToString() + ":" + sound.name;
            int last;
            if (!_last.TryGetValue(key, out last)) last = -1;
            var clip = set.Pick(sound, ref last);
            _last[key] = last;
            if (clip == null) return null;

            if (sound.loop)
            {
                AudioSource loop;
                if (!_loops.TryGetValue(key, out loop) || loop == null)
                {
                    loop = NewSource("Loop " + sound.name);
                    _loops[key] = loop;
                }
                loop.clip = clip;
                loop.loop = true;
                loop.volume = volume * volumeScale;
                loop.pitch = 1f;
                loop.Play();
                return loop;
            }

            var src = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            src.loop = false;
            src.clip = clip;
            src.volume = volume * volumeScale;
            src.pitch = 1f + (pitchVariation > 0f ? Random.Range(-pitchVariation, pitchVariation) : 0f);
            src.Play();
            return src;
        }

        /// <summary>Starts a loop sound, or stops it when it is already playing.</summary>
        public bool Toggle(TCWSoundSet set, string soundName, float volumeScale = 1f)
        {
            var sound = set != null ? set.Get(soundName) : null;
            if (sound != null && sound.loop)
            {
                AudioSource loop;
                if (_loops.TryGetValue(set.GetEntityId().ToString() + ":" + sound.name, out loop) && loop != null && loop.isPlaying)
                {
                    loop.Stop();
                    return false;
                }
            }
            return Play(set, soundName, volumeScale) != null;
        }

        /// <summary>True while the loop sound is playing.</summary>
        public bool IsLooping(TCWSoundSet set, string soundName)
        {
            var sound = set != null ? set.Get(soundName) : null;
            AudioSource loop;
            return sound != null && _loops.TryGetValue(set.GetEntityId().ToString() + ":" + sound.name, out loop) && loop != null && loop.isPlaying;
        }

        /// <summary>Stops a loop sound of the player's own set.</summary>
        public void Stop(string soundName)
        {
            var sound = soundSet != null ? soundSet.Get(soundName) : null;
            AudioSource loop;
            if (sound != null && _loops.TryGetValue(soundSet.GetEntityId().ToString() + ":" + sound.name, out loop) && loop != null) loop.Stop();
        }

        /// <summary>Stops everything this player plays.</summary>
        public void StopAll()
        {
            if (_pool != null) foreach (var s in _pool) if (s != null) s.Stop();
            foreach (var l in _loops.Values) if (l != null) l.Stop();
        }
    }
}
