using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class PenalColonyCast : ScriptableObject
    {
        public GameObject Guard, Mara, CarrierAsuna, CarrierMara, CarrierRosey;
        public RuntimeAnimatorController CarrierIdle;
        public Mesh CarrierRoseyTop, CarrierRoseyShorts;
        public Material CarrierRoseyTopMaterial, CarrierRoseyShortsMaterial, CarrierRoseyPupils;
        public Mesh CarrierRoseyHair;
        public Material CarrierRoseyHairMaterial;
        public AnimationClip GuardIdle, GuardWalk, CivilianIdle, CivilianWalk;
        public AudioClip Door, Footstep, Machinery;
        public Texture2D SteelAlbedo, SteelNormal, ConcreteAlbedo, ConcreteNormal;
    }
}
