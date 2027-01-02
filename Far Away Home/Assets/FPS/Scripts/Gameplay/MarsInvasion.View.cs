using UnityEngine;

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
            if (phase != Phase.Dogfight && phase != Phase.OrbitCruise)
                SelectedView = InvasionTacticalCamera.WorldView ? MissionView.ThirdPerson : MissionView.Default;
        }

        static GUIStyle objectiveMarkerStyle;
        GUIStyle cornerObjective;
        string previousObjective;
        float objectiveChanged;

        void DrawInvasionWaypoint(bool showLabel = true)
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
            float meters = Vector3.Distance(ShadowsActive ? ShadowsGroundPoint : InvasionGroundPosition, marker.position);
            objectiveMarkerStyle ??= new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter, fontSize = 22, fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, .7f, .31f) }
            };
            GUI.Box(new Rect(x - 31f, y - 19f, 62f, 38f), symbol, objectiveMarkerStyle);
            if (!showLabel) return;
            if (previousObjective != label)
            {
                previousObjective = label;
                objectiveChanged = Time.unscaledTime;
            }
            float opacity = Mathf.Clamp01((objectiveChanged + 6f - Time.unscaledTime) / 1.5f);
            if (opacity <= 0f) return;
            cornerObjective ??= new GUIStyle(GUI.skin.box) { wordWrap = true, alignment = TextAnchor.MiddleLeft };
            cornerObjective.fontSize = Mathf.Clamp(Screen.height / 46, 16, 36);
            float width = Mathf.Min(Screen.width * .39f, cornerObjective.fontSize * 23f);
            var content = new GUIContent($"{label} · {meters:0} m");
            var previousColor = GUI.color;
            GUI.color = new Color(previousColor.r, previousColor.g, previousColor.b, previousColor.a * opacity);
            GUI.Box(new Rect(24f, Screen.height * .13f, width, cornerObjective.CalcHeight(content, width) + 10f), content, cornerObjective);
            GUI.color = previousColor;
        }

        GUIStyle missionStatus;
        void DrawMissionStatus(string line)
        {
            missionStatus ??= new GUIStyle(GUI.skin.box) { wordWrap=true,alignment=TextAnchor.MiddleRight };
            missionStatus.fontSize=Mathf.Clamp(Screen.height/56,15,28);
            float width=Mathf.Min(Screen.width*.34f,missionStatus.fontSize*25f);
            var content=new GUIContent(line);
            GUI.Box(new Rect(Screen.width-width-22f,Screen.height*.13f,width,
                missionStatus.CalcHeight(content,width)+12f),content,missionStatus);
        }

        void AttachMissionView()
        {
            tacticalCamera = InvasionTacticalCamera.Install(player);
        }

        static void ResetMissionView()
        {
            ViewControlActive = false;
            SelectedView = MissionView.Default;
        }
    }
}
