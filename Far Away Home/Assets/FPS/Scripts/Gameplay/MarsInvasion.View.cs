using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        internal enum MissionView { Default, FirstPerson, ThirdPerson }
        internal static MissionView SelectedView { get; private set; }
        internal static bool ViewControlActive { get; private set; }
        internal static string ViewLabel => SelectedView switch
        {
            MissionView.FirstPerson => "First person",
            MissionView.ThirdPerson => "Third person",
            _ => "Default"
        };

        void UpdateMissionView()
        {
            ViewControlActive = phase == Phase.Patrol || OpeningActive && phase is
                Phase.Battle or Phase.Portals or Phase.Runway or Phase.Dogfight or Phase.CarrierDeck or Phase.OrbitCruise or Phase.Debrief or Phase.Recovery;
            if (!ViewControlActive || PhotoMode.IsActive || FieldTerminal.CapturesInput || DialogueCloseUp.IsActive ||
                Time.timeScale <= 0f || Cursor.lockState != CursorLockMode.Locked) return;
            if (Keyboard.current?.f5Key.wasPressedThisFrame == true || Gamepad.current?.rightStickButton.wasPressedThisFrame == true)
            {
                bool vehicle = phase is Phase.Dogfight or Phase.OrbitCruise || FAHHoverbike.PlayerRide;
                bool firstPerson = SelectedView == MissionView.FirstPerson || (SelectedView == MissionView.Default && !vehicle);
                SelectedView = firstPerson ? MissionView.ThirdPerson : MissionView.FirstPerson;
            }
        }

        static GUIStyle objectiveMarkerStyle;

        void DrawInvasionWaypoint()
        {
            if (!CurrentObjective(out var marker, out var label) || !marker) return;
            Camera view = InvasionTacticalCamera.WorldView;
            if (!view && FAHHoverbike.PlayerRide) view = FAHHoverbike.PlayerRide.ChaseCamera;
            if (!view) view = player.PlayerCamera;
            if (!view || !view.isActiveAndEnabled) view = Camera.main;
            if (!view || !view.isActiveAndEnabled) return;
            Vector3 target = marker.position + Vector3.up * .35f;
            Vector3 point = view.WorldToViewportPoint(target);
            bool visible = point.z > 0f && point.x >= .08f && point.x <= .92f && point.y >= .14f && point.y <= .83f;
            string symbol = "◆";
            if (!visible)
            {
                Vector3 bearing = view.transform.InverseTransformPoint(target);
                if (point.z <= 0f && Mathf.Abs(bearing.x) < Mathf.Abs(bearing.z) * .55f)
                {
                    point.x = .5f;
                    point.y = .14f;
                    symbol = "▼";
                }
                else if (point.z <= 0f || point.x < .08f || point.x > .92f)
                {
                    point.x = bearing.x < 0f ? .08f : .92f;
                    point.y = .48f;
                    symbol = bearing.x < 0f ? "◀" : "▶";
                }
                else symbol = point.y < .14f ? "▼" : "▲";
            }

            float x = Mathf.Clamp(point.x, .08f, .92f) * Screen.width;
            float y = (1f - Mathf.Clamp(point.y, .14f, .83f)) * Screen.height;
            float meters = Vector3.Distance(InvasionGroundPosition, marker.position);
            objectiveMarkerStyle ??= new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter, fontSize = 22, fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, .7f, .31f) }
            };
            GUI.Box(new Rect(x - 31f, y - 19f, 62f, 38f), symbol, objectiveMarkerStyle);
            ReadableGameText.DrawNotice($"{label} · {meters:0} m", .218f);
        }

        void AttachMissionView()
        {
            if (!tacticalCamera) tacticalCamera = gameObject.AddComponent<InvasionTacticalCamera>();
            tacticalCamera.TrackPlayer(player);
        }

        static void ResetMissionView()
        {
            ViewControlActive = false;
            SelectedView = MissionView.Default;
        }
    }
}
