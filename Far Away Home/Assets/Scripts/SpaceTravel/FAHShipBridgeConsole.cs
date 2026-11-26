using UnityEngine;
using Unity.FPS.Gameplay;

namespace FarAwayHome.SpaceTravel
{
    /// <summary>Keyboard interaction and landing selection from inside the existing Command Bridge.</summary>
    public sealed class FAHShipBridgeConsole : MonoBehaviour
    {
        public FAHSpaceTravelManager TravelManager;
        public Transform ConsoleInteractionPoint;
        [Min(1f)] public float InteractionRange = 5f;
        PlayerInputHandler input;

        void Start()
        {
            input=TravelManager && TravelManager.Player ? TravelManager.Player.GetComponent<PlayerInputHandler>() : null;
            if(input) input.RegisterContextInteraction(this,ConsoleInteractionPoint?ConsoleInteractionPoint:transform,
                "Pilot station",InteractionRange,20,CanUse,Use);
        }

        bool CanUse() => TravelManager && TravelManager.Aboard && !TravelManager.AtHelm && !TravelManager.IsBusy;

        void Use()
        {
            if(TravelManager.State==FAHSpaceTravelManager.FlightState.Docked) TravelManager.Launch();
            else if(TravelManager.State==FAHSpaceTravelManager.FlightState.InOrbit) TravelManager.EngageHelm();
        }

        void Update()
        {
            if (TravelManager == null || TravelManager.Player == null ||
                !TravelManager.Aboard || TravelManager.AtHelm || !IsNearby() || TravelManager.IsBusy ||
                FarAwayHome.Gameplay.FieldTerminal.CapturesInput) return;

            if (!TravelManager.HologramTargeted && FAHSpaceTravelManager.NavigationPressed && TravelManager.OpenNavigation()) return;
        }

        void OnGUI()
        {
            if (TravelManager == null || TravelManager.Player == null ||
                !TravelManager.Aboard || TravelManager.AtHelm || !IsNearby() || TravelManager.IsBusy ||
                FarAwayHome.Gameplay.FieldTerminal.CapturesInput || TravelManager.HologramTargeted ||
                !input || !input.OwnsContextInteraction(this)) return;
            string prompt = TravelManager.State == FAHSpaceTravelManager.FlightState.Docked
                ? "E / X: Launch into orbit"
                : TravelManager.State == FAHSpaceTravelManager.FlightState.InOrbit
                    ? "E / X: Resume flight control"
                    : "";
            if (!string.IsNullOrEmpty(prompt))
                GUI.Box(new Rect(20, Screen.height - 76, 330, 37), prompt);
        }

        bool IsNearby()
        {
            Vector3 point = ConsoleInteractionPoint != null ? ConsoleInteractionPoint.position : transform.position;
            return Vector3.Distance(TravelManager.Player.position, point) <= InteractionRange;
        }
    }
}
