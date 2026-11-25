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
                !TravelManager.Aboard || TravelManager.AtHelm || !IsNearby() || TravelManager.IsBusy ||
                FarAwayHome.Gameplay.FieldTerminal.CapturesInput) return;

            if (FAHSpaceTravelManager.NavigationPressed && TravelManager.OpenNavigation()) return;
            if (FAHSpaceTravelManager.InteractPressed &&
                TravelManager.State == FAHSpaceTravelManager.FlightState.Docked)
                TravelManager.Launch();
            if (TravelManager.State == FAHSpaceTravelManager.FlightState.InOrbit)
            {
                if (FAHSpaceTravelManager.InteractPressed) TravelManager.EngageHelm();
            }
        }

        void OnGUI()
        {
            if (TravelManager == null || TravelManager.Player == null ||
                !TravelManager.Aboard || TravelManager.AtHelm || !IsNearby() || TravelManager.IsBusy ||
                FarAwayHome.Gameplay.FieldTerminal.CapturesInput) return;
            string prompt = TravelManager.State == FAHSpaceTravelManager.FlightState.Docked
                ? "E / X: Launch into orbit"
                : TravelManager.State == FAHSpaceTravelManager.FlightState.InOrbit
                    ? "E / X: Resume flight control"
                    : "";
            if (!string.IsNullOrEmpty(prompt))
                GUI.Box(new Rect(20, Screen.height - 92, 455, 66), prompt + "\nN / D-pad Up: Star map");
        }

        bool IsNearby()
        {
            Vector3 point = ConsoleInteractionPoint != null ? ConsoleInteractionPoint.position : transform.position;
            return Vector3.Distance(TravelManager.Player.position, point) <= InteractionRange;
        }
    }
}
