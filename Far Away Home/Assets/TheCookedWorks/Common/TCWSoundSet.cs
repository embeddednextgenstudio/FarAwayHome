using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheCookedWorks
{
    /// <summary>
    /// A named collection of sounds: every entry has a name such as "button_click", a group, a short note about what it is
    /// for, a loop flag and one or more variants (the same sound recorded in slightly different takes). The sets that come
    /// with the packs are filled by The Cooked Works; you can also create your own set (Assets &gt; Create &gt;
    /// The Cooked Works &gt; Sound Set) and mix sounds from several packs.
    /// </summary>
    [CreateAssetMenu(fileName = "SoundSet", menuName = "The Cooked Works/Sound Set")]
    public class TCWSoundSet : ScriptableObject
    {
        /// <summary>One named sound with its variants.</summary>
        [Serializable]
        public class Sound
        {
            /// <summary>Lookup name, for example "button_click".</summary>
            public string name;
            /// <summary>Group the sound belongs to, for example "Buttons".</summary>
            public string group;
            /// <summary>What the sound is meant for, for example "pointer enters a button".</summary>
            public string use;
            /// <summary>True for seamless loops (hold, counter and loading sounds).</summary>
            public bool loop;
            /// <summary>The variants. Hovers, clicks, ticks and other frequent sounds have two to four.</summary>
            public AudioClip[] variants = new AudioClip[0];
        }

        /// <summary>Display name of the theme, for example "Soft Glass".</summary>
        public string theme;

        /// <summary>All sounds of the set.</summary>
        public List<Sound> sounds = new List<Sound>();

        Dictionary<string, Sound> _byName;

        void OnEnable()
        {
            _byName = null;
        }

        /// <summary>Finds a sound by name. Returns null when the set has no sound with that name.</summary>
        public Sound Get(string soundName)
        {
            if (string.IsNullOrEmpty(soundName)) return null;
            if (_byName == null)
            {
                _byName = new Dictionary<string, Sound>(sounds.Count, StringComparer.OrdinalIgnoreCase);
                foreach (var s in sounds)
                    if (s != null && !string.IsNullOrEmpty(s.name)) _byName[s.name] = s;
            }
            Sound found;
            return _byName.TryGetValue(soundName, out found) ? found : null;
        }

        /// <summary>True when the set contains a sound with that name.</summary>
        public bool Contains(string soundName)
        {
            return Get(soundName) != null;
        }

        /// <summary>Names of the groups in the order they first appear.</summary>
        public List<string> Groups()
        {
            var list = new List<string>();
            foreach (var s in sounds)
                if (s != null && !string.IsNullOrEmpty(s.group) && !list.Contains(s.group)) list.Add(s.group);
            return list;
        }

        /// <summary>Picks a variant. When the sound has several, <paramref name="lastIndex"/> is used so that the same
        /// variant never plays twice in a row; it is updated with the picked index.</summary>
        public AudioClip Pick(Sound sound, ref int lastIndex)
        {
            if (sound == null || sound.variants == null || sound.variants.Length == 0) return null;
            int n = sound.variants.Length;
            int i;
            if (n == 1) i = 0;
            else if (lastIndex < 0 || lastIndex >= n) i = UnityEngine.Random.Range(0, n);
            else
            {
                i = UnityEngine.Random.Range(0, n - 1);               // one of the other variants
                if (i >= lastIndex) i++;
            }
            lastIndex = i;
            return sound.variants[i];
        }
    }
}
