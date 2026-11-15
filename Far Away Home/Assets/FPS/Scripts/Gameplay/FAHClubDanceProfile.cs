using System;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    [CreateAssetMenu(menuName = "Far Away Home/Club Dance Profile")]
    public sealed class FAHClubDanceProfile : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public AnimationClip Clip;
            [Min(0)] public float Weight;
        }

        public Entry[] Dances = Array.Empty<Entry>();
        public AnimationClip RelaxedIdle;
        public Vector2 DanceSeconds = new Vector2(14, 24);
        public Vector2 IdleSeconds = new Vector2(2.4f, 4.2f);
        public Vector2 Speed = new Vector2(.94f, 1.06f);
        [Range(0, 1)] public float PauseChance = .14f;
        [Min(0)] public float RepeatCooldown = 24f;
        [Min(.05f)] public float FadeSeconds = .65f;

        public static bool IsCompatible(AnimationClip clip) =>
            clip && clip.isHumanMotion && !clip.legacy && clip.length > .15f;
    }
}
