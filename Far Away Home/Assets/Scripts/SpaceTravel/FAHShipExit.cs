using UnityEngine;

namespace FarAwayHome.SpaceTravel
{
    /// <summary>Disembark from the existing exterior airlock, only when docked.</summary>
    public sealed class FAHShipExit : MonoBehaviour
    {
        public FAHSpaceTravelManager TravelManager;
        [Min(1f)] public float InteractionRange = 5f;

        void Update()
        {
            if (TravelManager == null || TravelManager.Player == null ||
                TravelManager.State != FAHSpaceTravelManager.FlightState.Docked) return;
            if (Vector3.Distance(TravelManager.Player.position, transform.position) <= InteractionRange &&
                FAHSpaceTravelManager.InteractPressed)
                TravelManager.Disembark();
        }

        void OnGUI()
        {
            if (TravelManager == null || TravelManager.Player == null ||
                TravelManager.State != FAHSpaceTravelManager.FlightState.Docked) return;
            if (Vector3.Distance(TravelManager.Player.position, transform.position) <= InteractionRange)
                GUI.Box(new Rect(20, Screen.height - 85, 320, 54), "E / X: Disembark at spaceport");
        }
    }
}
