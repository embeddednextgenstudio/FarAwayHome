using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal static class NpcVoice
    {
        internal static AudioClip Clip(string key) => Resources.Load<AudioClip>("NpcDialogue/" + key);

        internal static AudioClip Line(string key, bool female) => Clip(key + (female ? "_f" : "_m"));
    }
}
