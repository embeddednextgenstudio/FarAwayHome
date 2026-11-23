using UnityEngine;

namespace FarAwayHome.SpaceTravel
{
    /// <summary>Keyboard interaction and landing selection from inside the existing Command Bridge.</summary>
    public sealed class FAHShipBridgeConsole : MonoBehaviour
    {
        public FAHSpaceTravelManager TravelManager;
        public Transform ConsoleInteractionPoint;
        [Min(1f)] public float InteractionRange = 5f;

        void Update()
        {
            if (TravelManager == null || TravelManager.Player == null ||
                !IsNearby() || TravelManager.IsBusy) return;

            if (Input.GetKeyDown(KeyCode.E) &&
                TravelManager.State == FAHSpaceTravelManager.FlightState.Docked)
                TravelManager.Launch();
            if (TravelManager.State == FAHSpaceTravelManager.FlightState.InOrbit)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) TravelManager.LandAtFirstPort();
                if (Input.GetKeyDown(KeyCode.Alpha2)) TravelManager.LandAtSecondPort();
            }
        }

        void OnGUI()
        {
            if (TravelManager == null || TravelManager.Player == null ||
                !IsNearby() || TravelManager.IsBusy) return;
            string prompt = TravelManager.State == FAHSpaceTravelManager.FlightState.Docked
                ? "E: Launch into orbit"
                : TravelManager.State == FAHSpaceTravelManager.FlightState.InOrbit
                    ? "1: Land at City 1     2: Land at City 2"
                    : "";
            if (!string.IsNullOrEmpty(prompt))
                GUI.Box(new Rect(20, Screen.height - 85, 430, 54), prompt);
        }

        bool IsNearby()
        {
            Vector3 point = ConsoleInteractionPoint != null ? ConsoleInteractionPoint.position : transform.position;
            return Vector3.Distance(TravelManager.Player.position, point) <= InteractionRange;
        }
    }
}
