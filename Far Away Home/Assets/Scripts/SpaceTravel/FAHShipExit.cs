using UnityEngine;
using Unity.FPS.Gameplay;

namespace FarAwayHome.SpaceTravel
{
    /// <summary>Disembark from the existing exterior airlock, only when docked.</summary>
    public sealed class FAHShipExit : MonoBehaviour
    {
        public FAHSpaceTravelManager TravelManager;
        [Min(1f)] public float InteractionRange = 5f;
        PlayerInputHandler input;

        void Start()
        {
            input=TravelManager && TravelManager.Player ? TravelManager.Player.GetComponent<PlayerInputHandler>() : null;
            if(input) input.RegisterContextInteraction(this,transform,"Disembark",InteractionRange,25,
                ()=>TravelManager.Aboard && TravelManager.State==FAHSpaceTravelManager.FlightState.Docked,
                TravelManager.Disembark);
        }

        void OnGUI()
        {
            if (TravelManager == null || TravelManager.Player == null ||
                !TravelManager.Aboard || FarAwayHome.Gameplay.FieldTerminal.CapturesInput ||
                TravelManager.State != FAHSpaceTravelManager.FlightState.Docked) return;
            if (input && input.OwnsContextInteraction(this))
                GUI.Box(new Rect(20, Screen.height - 85, 320, 54),
                    input.BindingName(UnifiedControl.Interact,input.UsesGamepad)+" · Disembark at spaceport");
        }
    }
}
