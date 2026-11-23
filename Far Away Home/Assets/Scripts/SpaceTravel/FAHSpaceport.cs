using UnityEngine;

namespace FarAwayHome.SpaceTravel
{
    /// <summary>A physical city landing zone and disembark location.</summary>
    public sealed class FAHSpaceport : MonoBehaviour
    {
        public string DisplayName = "City Spaceport";
        public Transform LandingAnchor;
        public Transform PlayerArrival;
        public FAHSpaceTravelManager TravelManager;
        [Min(1f)] public float InteractionRange = 8f;
        public Transform InteractionPoint;

        void Reset()
        {
            LandingAnchor = transform.Find("Ship Landing Anchor");
            PlayerArrival = transform.Find("Player Arrival");
            InteractionPoint = transform.Find("Boarding Terminal");
        }

        void OnGUI()
        {
            if (TravelManager == null || TravelManager.CurrentPort != this ||
                TravelManager.State != FAHSpaceTravelManager.FlightState.Docked) return;
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;
            Vector3 target = InteractionPoint != null ? InteractionPoint.position : transform.position;
            if (Vector3.Distance(player.transform.position, target) > InteractionRange) return;
            GUI.Box(new Rect(20, Screen.height - 108, 420, 84), DisplayName);
            GUI.Label(new Rect(32, Screen.height - 78, 395, 35), "Press E to board your spaceship");
        }

        void Update()
        {
            if (TravelManager == null || !Input.GetKeyDown(KeyCode.E)) return;
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;
            Vector3 target = InteractionPoint != null ? InteractionPoint.position : transform.position;
            if (Vector3.Distance(player.transform.position, target) <= InteractionRange)
                TravelManager.Board(this);
        }
    }
}
