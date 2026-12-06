using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class ShadowsWorldAssets : ScriptableObject
    {
        public GameObject BrokenWall, WindowWall, CableRig, CargoCase;
        public GameObject MarsMech, EarthTree;
        public Texture2D EarthMap;
        public GameObject FreeEarthModel;
        public Texture2D FreeEarthAlbedo;
        public Material Concrete, Asphalt, OxideSteel;
    }
}
