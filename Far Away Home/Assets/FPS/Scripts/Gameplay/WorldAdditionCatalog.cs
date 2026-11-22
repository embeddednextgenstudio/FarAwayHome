using UnityEngine;
namespace FarAwayHome.Gameplay
{
    public sealed class WorldAdditionCatalog:ScriptableObject
    {
        [System.Serializable]public sealed class Item
        {
            public string Slug;
            public string Resource,FurnishingsResource;
        }
        public Item[] Items;
    }
}
