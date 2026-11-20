using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class RoseyKissSceneProfile : ScriptableObject
    {
        public GameObject DressedRosey, DressedPlayer;
        public AnimationClip Idle, Kiss;
        public float Duration = 30f;
    }
}
