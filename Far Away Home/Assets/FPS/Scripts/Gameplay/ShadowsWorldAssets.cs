using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class ShadowsWorldAssets : ScriptableObject
    {
        public GameObject BrokenWall, WindowWall, CableRig, CargoCase;
        public GameObject MarsMech, EarthTree;
        [Tooltip("Planet prefab used by the Mission 2 orbital approach and escort.")]
        public GameObject OrbitalEarth;
        public Texture2D EarthMap;
        public Material Concrete, Asphalt, OxideSteel;
    }
}
