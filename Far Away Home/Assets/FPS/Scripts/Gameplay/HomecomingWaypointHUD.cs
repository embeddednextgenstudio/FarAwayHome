using UnityEngine;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    /// <summary>Screen-space objective direction and distance for Homecoming. No camera modifications.</summary>
    [DisallowMultipleComponent]
    public sealed class HomecomingWaypointHUD : MonoBehaviour
    {
        public HomecomingMission Mission;
        public Camera ViewCamera;
        public bool ShowWaypoint = true;
        public bool ShowWorldMarker = true;
        [Min(0f)] public float WorldMarkerHeight = 2.5f;
        GUIStyle markerStyle;
        GUIStyle distanceStyle;
        Texture2D markerTexture;

        void Awake()
        {
            if (Mission == null) Mission = GetComponent<HomecomingMission>();
        }

        Transform GetTarget()
        {
            if (Mission == null) return null;
            switch (Mission.CurrentStage)
            {
                case HomecomingMission.Stage.Briefing:
                case HomecomingMission.Stage.Debrief: return Mission.Companion;
                case HomecomingMission.Stage.Prepare: return Mission.PreparationPoint;
                case HomecomingMission.Stage.Deploy:
                    return Mission.IsDeployed ? Mission.StationPoint : Mission.AirlockPoint;
                case HomecomingMission.Stage.ClearStation: return Mission.StationPoint;
                case HomecomingMission.Stage.RetrieveCore: return Mission.DataCorePoint;
                case HomecomingMission.Stage.ReturnHome: return Mission.ReturnPoint;
                default: return null;
            }
        }

        void OnGUI()
        {
            if (FarAwayHome.Gameplay.PhotoMode.IsActive) return;
            if (!ShowWaypoint || Mission == null || Mission.Finished) return;
            Transform target = GetTarget();
            if (target == null) return;
            if (Mission.Player == null)
            {
                PlayerInputHandler input = FindAnyObjectByType<PlayerInputHandler>();
                if (input != null) Mission.Player = input.transform;
            }
            if (Mission.Player == null) return;
            Camera cam = ViewCamera;
            if (cam == null || !cam.isActiveAndEnabled)
            {
                // Do not choose the disabled intro/animation cameras.
                cam = Camera.main;
                if (cam == null || !cam.isActiveAndEnabled) return;
            }

            if (markerStyle == null)
            {
                markerStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter, fontSize = 22,
                    fontStyle = FontStyle.Bold, normal = { textColor = new Color(.35f, 1f, 1f) }
                };
                distanceStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter, fontSize = 14,
                    fontStyle = FontStyle.Bold
                };
            }
            Vector3 world = target.position + Vector3.up * WorldMarkerHeight;
            Vector3 screen = cam.WorldToScreenPoint(world);
            bool inFront = screen.z > 0f;
            float x = inFront ? screen.x : Screen.width - screen.x;
            float y = inFront ? Screen.height - screen.y : screen.y;
            const float margin = 54f;
            bool onScreen = inFront && x >= margin && x <= Screen.width - margin &&
                            y >= 90f && y <= Screen.height - margin;
            x = Mathf.Clamp(x, margin, Screen.width - margin);
            y = Mathf.Clamp(y, 95f, Screen.height - margin);
            float meters = Vector3.Distance(Mission.Player.position, target.position);
            string symbol = onScreen && ShowWorldMarker ? "◆" : "➤";
            if (!onScreen)
            {
                Vector2 fromCenter = new Vector2(x - Screen.width * .5f, y - Screen.height * .5f);
                symbol = fromCenter.x < 0f ? "◀" : "▶";
            }
            if (onScreen && !ShowWorldMarker) return;
            GUI.Box(new Rect(x - 32f, y - 30f, 64f, 48f), symbol, markerStyle);
            GUI.Box(new Rect(x - 46f, y + 19f, 92f, 28f), Mathf.RoundToInt(meters) + " m", distanceStyle);
        }
    }
}
