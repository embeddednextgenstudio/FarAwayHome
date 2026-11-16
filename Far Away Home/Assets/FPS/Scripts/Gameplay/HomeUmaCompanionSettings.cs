using System;
using UMA;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class HomeUmaCompanionSettings : ScriptableObject
    {
        [Serializable]
        public sealed class Outfit
        {
            public string Label;
            public UMATextRecipe Top;
            public UMATextRecipe Bottom;
            public MeshHideAsset[] Coverage;
        }

        public GameObject FemaleModel;
        public UMATextRecipe[] Hair;
        public Outfit[] Outfits;
        public UMATextRecipe Shoes;
        public GameObject Glasses;
        public GameObject Headscarf;
        public Material CompatibleMaterial;
    }
}
