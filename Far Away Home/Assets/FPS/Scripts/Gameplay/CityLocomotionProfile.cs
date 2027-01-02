using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class CityLocomotionProfile : ScriptableObject
    {
        public AnimationClip Idle, Walk, Run;
        public AnimationClip OfficerFall, OfficerRise;
        public UMA.CharacterSystem.UMAWardrobeRecipe[] FemalePatrol, MalePatrol;
        public UMA.CharacterSystem.UMAWardrobeRecipe FemaleHair, MaleHair;
        public AnimationClip Punch, Hook, Kick, MmaKick, DropKick;
    }
}
