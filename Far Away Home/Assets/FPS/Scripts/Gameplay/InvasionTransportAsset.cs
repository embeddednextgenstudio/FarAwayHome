using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class InvasionTransportAsset : ScriptableObject
    {
        [SerializeField] FAHHoverbike tandem;

        internal static FAHHoverbike LoadTandem()
        {
            var asset = Resources.Load<InvasionTransportAsset>("WorldAdditions/InvasionTransport");
            return asset ? asset.tandem : null;
        }
    }
}
