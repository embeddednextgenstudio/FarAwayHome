using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class CityLocomotionProfile : ScriptableObject
    {
        public AnimationClip Idle, Walk, Run;
        public AnimationClip Punch, Hook, Kick, MmaKick, DropKick;
    }
}
