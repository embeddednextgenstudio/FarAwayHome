using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class PenalColonyCast : ScriptableObject
    {
        public GameObject Guard, Mara;
        public AnimationClip GuardIdle, GuardWalk, CivilianIdle, CivilianWalk;
        public AudioClip Door, Footstep, Machinery;
        public Texture2D SteelAlbedo, SteelNormal, ConcreteAlbedo, ConcreteNormal;
    }
}
