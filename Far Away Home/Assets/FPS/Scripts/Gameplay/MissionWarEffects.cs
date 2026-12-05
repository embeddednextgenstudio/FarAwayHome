using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class MissionWarEffects : ScriptableObject
    {
        internal const string ResourcePath = "War FX Mission Effects";
        public Shader ParticleShader;
        public GameObject HullImpact, CityStrike, FighterBlast;
    }
}
