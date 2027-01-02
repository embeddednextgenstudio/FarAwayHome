using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        const float AtlasMinX = -700f, AtlasMinZ = -700f, AtlasWidth = 3600f, AtlasHeight = 2850f;
        static readonly Vector2 AtlasCenter = new(620f, 15f);
        static readonly Color MapInk = new(.33f, .76f, .92f);
        static readonly Color RouteInk = new(.26f, .96f, .73f);
        static readonly Color MissionInk = new(1f, .75f, .26f);
        Texture2D atlas;
        HomecomingMission mappedMission;
        MarsInvasion mappedInvasion;
        float nextInvasionSearch;
        float nextMissionSearch;
        Vector2 mapCenter = AtlasCenter;
        float mapZoom = 1.22f;
        Vector3? destination;
        string destinationName;
        bool trackMission, trackIncursion;
        float routeRefresh;
        bool routed;
        Vector3[] routePoints;
        NavMeshPath navRoute;
        int controllerRow;
        bool revealControllerRow;

        bool UsingMountedView => Player && !Player.gameObject.activeInHierarchy && Camera.main &&
            !Player.IsDead && !PhotoMode.CapturesInput && !MarsInvasion.CapturesInput;

        Vector3 NavigationPosition
        {
            get
            {
                if (FAHHoverbike.PlayerRide) return FAHHoverbike.PlayerRide.transform.position;
                if (!UsingMountedView) return Player.transform.position;
                var view = Camera.main;
                var orbit = view.GetComponent<MarsRoverOrbitCamera>();
                return orbit && orbit.Target ? orbit.Target.position : view.transform.position;
            }
        }

        internal void UpdateMountedMap()
        {
            if (ShipNavigationOpen) return;
            if (!UsingMountedView)
            {
                if (Player && !Player.gameObject.activeInHierarchy && page == Page.Map) SetPage(Page.Closed);
                return;
            }
            if (!ownsPause && Time.timeScale <= 0f) return;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (keyboard?.mKey.wasPressedThisFrame == true || keyboard?.escapeKey.wasPressedThisFrame == true ||
                pad?.startButton.wasPressedThisFrame == true)
                SetPage(page == Page.Map ? Page.Closed : Page.Map);
            else if (page == Page.Map && pad?.buttonEast.wasPressedThisFrame == true)
                SetPage(Page.Closed);
            UpdateAtlasSelection(pad);
        }

        internal void DrawMountedMap()
        {
            if (!UsingMountedView) return;
            if (page == Page.Map || page == Page.Closed) DrawTerminal();
        }

        void OpenMap()
        {
            atlas ??= Resources.Load<Texture2D>("WorldAdditions/terrain-atlas");
            mapCenter = new Vector2(NavigationPosition.x, NavigationPosition.z);
            mapZoom = 9f;
            routeRefresh = 0;
            controllerRow = 0;
            travelStatus = null;
            revealControllerRow = false;
        }

        Transform MissionTarget(out string title, out string objective)
        {
            if (OrbitalPrisonWalkthrough.CampaignPrison is { } prison && prison)
            {
                title = "Mission 02 · Orbital Prison";
                return prison.CurrentPrisonObjective(out objective);
            }
            title = null;
            objective = null;
            if (!mappedInvasion && Time.unscaledTime >= nextInvasionSearch)
            {
                nextInvasionSearch = Time.unscaledTime + 1f;
                mappedInvasion = FindAnyObjectByType<MarsInvasion>();
            }
            var invasion = mappedInvasion;
            if (invasion && invasion.CurrentObjective(out var anchor, out objective))
            {
                title = invasion.UsesShadowsWaypoint ? "Mission 02 · Shadows of Earth" : "Mission 01 · Invasion";
                return anchor;
            }
            if (Time.unscaledTime >= nextMissionSearch)
            {
                nextMissionSearch = Time.unscaledTime + 1f;
                mappedMission = FindAnyObjectByType<HomecomingMission>();
            }
            if (!mappedMission || !mappedMission.isActiveAndEnabled || mappedMission.Finished) return null;
            title = "Mission 01 · Invasion";
            objective = mappedMission.Objective();
            return mappedMission.Target();
        }

        internal bool RouteFromDistrictGuide(Vector3 origin, out string label)
        {
            label = null;
            Vector3 target = default;
            float nearest = 220f * 220f;
            foreach (var location in Locations ?? System.Array.Empty<Location>())
            {
                if (!location.Point || !location.Point.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(location.Name))
                    continue;
                string name = location.Name.ToLowerInvariant();
                if (!(name.Contains("market") || name.Contains("park") || name.Contains("beach") ||
                    name.Contains("nightclub") || name.Contains("sports") || name.Contains("transit") ||
                    name.Contains("clinic") || name.Contains("lounge") || name.Contains("lake"))) continue;
                float distance = (location.Point.position - origin).sqrMagnitude;
                if (distance < 25f || distance >= nearest) continue;
                nearest = distance;
                label = location.Name;
                target = location.Point.position;
            }
            if (label == null) return false;
            PointTo(target, label);
            return true;
        }

        internal bool TrackFromDistrictGuide()
        {
            if (!MissionTarget(out _, out _)) return false;
            TrackActiveMission();
            return true;
        }

        void PointTo(Vector3 point, string label)
        {
            trackMission = false;
            trackIncursion = false;
            destination = point;
            destinationName = label;
            routeRefresh = 0;
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        }

        void TrackActiveMission()
        {
            trackMission = true;
            trackIncursion = false;
            destination = null;
            routeRefresh = 0;
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        }

        void TrackActiveIncursion()
        {
            trackIncursion = true;
            trackMission = false;
            destination = null;
            routeRefresh = 0;
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        }

        bool RouteTarget(out Vector3 target, out string text)
        {
            var objective = MissionTarget(out _, out var label);
            if (trackIncursion)
            {
                if (mappedInvasion && mappedInvasion.TryGetIncursion(out var incursion, out text))
                {
                    target = incursion.position;
                    return true;
                }
                trackIncursion = false;
            }
            if ((trackMission || !destination.HasValue) && objective)
            {
                target = objective.position;
                text = label;
                return true;
            }

            target = destination.GetValueOrDefault();
            text = destinationName;
            return destination.HasValue;
        }

        void UpdateRoute(Vector3 origin, Vector3 target)
        {
            if (routePoints != null && Time.unscaledTime < routeRefresh) return;
            routeRefresh = Time.unscaledTime + 1f;
            if (mappedInvasion && mappedInvasion.TryGetShadowsVossRoute(origin, target, out var vossRoute))
            {
                routed = true;
                routePoints = vossRoute;
                return;
            }
            navRoute ??= new NavMeshPath();
            routed = NavMesh.SamplePosition(origin, out var from, 7f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(target, out var to, 7f, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, navRoute) &&
                navRoute.status == NavMeshPathStatus.PathComplete && navRoute.corners.Length > 1;
            routePoints = routed ? navRoute.corners : new[] { origin, target };
        }

        internal bool TryVehicleWaypoint(Vector3 origin,out Vector3 waypoint)
        {
            waypoint=default;
            if (!destination.HasValue || Mathf.Abs(destination.Value.y-origin.y)>5f) return false;
            waypoint=destination.Value;
            UpdateRoute(origin,waypoint);
            if (routed)
                for (int i=1;i<routePoints.Length;i++)
                    if ((routePoints[i]-origin).sqrMagnitude>49f)
                    { waypoint=routePoints[i];break; }
            return true;
        }

        void DrawNavigation()
        {
            if (!RouteTarget(out var target, out var label) || (mappedInvasion && mappedInvasion.UsesShadowsWaypoint)) return;
            var view = Camera.main;
            if (!view) return;
            var origin = NavigationPosition;
            UpdateRoute(origin, target);
            var delta = target - origin;
            if (delta.sqrMagnitude < 9f && destination.HasValue && !trackMission)
            {
                destination = null;
                routePoints = null;
                return;
            }
            Vector3 next = target;
            if (routed)
            {
                for (int i = 1; i < routePoints.Length; i++)
                    if ((routePoints[i] - origin).sqrMagnitude > 16f) { next = routePoints[i]; break; }
            }
            var relative = Quaternion.Euler(0, -view.transform.eulerAngles.y, 0) * (next - origin);
            string arrow = relative.z < -.35f * Mathf.Abs(relative.x) ? "↓" :
                Mathf.Abs(relative.x) > .45f * relative.z ? (relative.x < 0 ? "←" : "→") : "↑";
            // Sits to the right of the health panel so the two never overlap.
            float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            float trackerX = 476f * scale;
            if (DialogueUI.IsOpen) return;
            var trackingStyle = new GUIStyle(button) { fontSize = Mathf.Clamp(Mathf.RoundToInt(22f*scale),16,34), wordWrap=true };
            float width=Mathf.Min(620f*scale,Screen.width-trackerX-24f);
            var text=new GUIContent($"{arrow}  {label}  ·  {delta.magnitude:0} m  ·  M");
            float height=Mathf.Max(48f,trackingStyle.CalcHeight(text,width)+8f);
            GUI.Box(new Rect(trackerX,Screen.height-height-14f,width,height),text,trackingStyle);
        }

        void UpdateAtlasSelection(Gamepad pad)
        {
            if (page != Page.Map || globeOpen || FreeRoamSession.InNewEden ||
                OrbitalPrisonWalkthrough.CampaignTransportActive) return;
            if (Keyboard.current?.rKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true)
            {
                TravelToMarsStop(MarsStops.Length - 1);
                return;
            }
            if (pad == null) return;
            // Right stick pans in screen space, using the same inverse projection as mouse drag.
            Vector2 pan = pad.rightStick.ReadValue();
            if (pan.sqrMagnitude > .04f)
            {
                float metersPerPixel = AtlasWidth / (mapZoom * 706f);
                mapCenter += IsoInverse(new Vector2(pan.x, -pan.y)) *
                    (420f * metersPerPixel * Time.unscaledDeltaTime);
                mapCenter.x = Mathf.Clamp(mapCenter.x, AtlasMinX, AtlasMinX + AtlasWidth);
                mapCenter.y = Mathf.Clamp(mapCenter.y, AtlasMinZ, AtlasMinZ + AtlasHeight);
            }
            mapZoom = Mathf.Clamp(mapZoom * Mathf.Exp((pad.rightTrigger.ReadValue()-pad.leftTrigger.ReadValue()) * Time.unscaledDeltaTime * 1.8f), .75f, 15f);
            bool up = pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame;
            bool down = pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame;
            bool confirm = pad.buttonSouth.wasPressedThisFrame;
            if (!up && !down && !confirm) return;

            bool hasMission = MissionTarget(out _, out _) != null;
            bool hasIncursion = mappedInvasion && mappedInvasion.TryGetIncursion(out var incursion, out _) && incursion;
            int missionCount = (hasMission ? 1 : 0) + (hasIncursion ? 1 : 0);
            int count = missionCount + (Locations?.Length ?? 0);
            if (count == 0) return;
            controllerRow = Mathf.Clamp(controllerRow, 0, count - 1);
            if (up != down)
            {
                controllerRow = (controllerRow + (up ? count - 1 : 1)) % count;
                revealControllerRow = true;
                InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
            }
            if (!confirm) return;
            int item = controllerRow - missionCount;
            if (item < 0)
            {
                if (hasMission && controllerRow == 0) TrackActiveMission();
                else TrackActiveIncursion();
            }
            else if (Locations[item].Point)
            {
                PointTo(Locations[item].Point.position, Locations[item].Name);
            }
        }

        void DrawNewEdenMap()
        {
            var chart = new Rect(0f, 0f, 706f, 510f);
            GUI.BeginGroup(new Rect(20f, 90f, chart.width, chart.height));
            BeginMapLabels(chart, new Rect(0,0,85,40));
            FillMap(chart, new Color(.047f, .105f, .105f));
            var origin = MarsInvasion.NewEdenOrigin;
            Vector2 At(Vector3 point) => chart.center + new Vector2(point.x, -point.z) * 2.25f;
            DrawRouteLine(At(new Vector3(0f, 0f, -85f)), At(new Vector3(0f, 0f, 76f)), false);
            var activeObjective = MissionTarget(out _, out var objective);
            Pin(At(NavigationPosition - origin), "YOU", Color.white, false);
            if (activeObjective) Pin(At(activeObjective.position - origin), objective, MissionInk, false);
            Pin(At(new Vector3(0f, 0f, -76f)), "LANDING ZONE", MapInk, false);
            Pin(At(new Vector3(7f, 0f, -38f)), "WATER EXCHANGE", MapInk, false);
            Pin(At(new Vector3(0f, 0f, 16f)), "LOGISTICS DEPOT", MapInk, false);
            Pin(At(new Vector3(0f, 0f, 61f)), "HANGAR", MapInk, false);
            GUI.Label(new Rect(12f, 8f, 120f, 30f), "N ↑", selected);
            GUI.EndGroup();
        }

        void DrawOrbitalPrisonMap(OrbitalPrisonWalkthrough prison)
        {
            var chart = new Rect(0f, 0f, 706f, 510f);
            GUI.BeginGroup(new Rect(20f, 90f, chart.width, chart.height));
            BeginMapLabels(chart, new Rect(0,0,225,48));
            FillMap(chart, new Color(.034f, .059f, .073f));
            var target = prison.CurrentPrisonObjective(out var objective);
            if (prison.OnRescueCarrier)
            {
                GUI.Label(new Rect(22f, 20f, 650f, 46f), "Carrier bridge", selected);
                GUI.Label(new Rect(22f, 73f, 650f, 45f), objective, body);
                GUI.Label(new Rect(22f, 126f, 650f, 45f), "Helm · Return to Mars", body);
            }
            else
            {
                Vector2 At(Vector3 point) => chart.center + new Vector2(point.x, 12f - point.z) * 4.65f;
                DrawRouteLine(At(new Vector3(0, 0, -25)), At(new Vector3(0, 0, 48)), false);
                Pin(At(NavigationPosition - prison.PrisonMapOrigin), "You", Color.white, false);
                if (target) Pin(At(target.position - prison.PrisonMapOrigin), objective, MissionInk, false);
                Pin(At(new Vector3(0, 0, -24)), "Docking bay", MapInk, false);
                Pin(At(new Vector3(0, 0, 7)), "Intake", MapInk, false);
                Pin(At(new Vector3(0, 0, 23)), "Detention", MapInk, false);
                Pin(At(new Vector3(0, 0, 50)), "K-07 isolation", MapInk, false);
                GUI.Label(new Rect(18f, 12f, 620f, 35f), "Orbital Prison", selected);
            }
            GUI.EndGroup();
        }

        void DrawAtlas()
        {
            var prison = OrbitalPrisonWalkthrough.CampaignPrison;
            if (prison)
            {
                DrawOrbitalPrisonMap(prison);
                return;
            }
            if (FreeRoamSession.InNewEden)
            {
                DrawNewEdenMap();
                return;
            }
            var chart = new Rect(0f, 0f, 706f, 510f);
            var viewport = new Rect(20f, 90f, chart.width, chart.height);
            float meters = AtlasWidth / mapZoom;
            float factor = chart.width / meters;
            var ev = Event.current;

            if (viewport.Contains(ev.mousePosition) && ev.type == EventType.ScrollWheel)
            {
                var before = mapCenter + IsoInverse((ev.mousePosition - viewport.center) / factor);
                mapZoom = Mathf.Clamp(mapZoom * Mathf.Exp(-ev.delta.y * .15f), .75f, 15f);
                float afterFactor = chart.width / (AtlasWidth / mapZoom);
                mapCenter = before - IsoInverse((ev.mousePosition - viewport.center) / afterFactor);
                ev.Use();
            }
            if (viewport.Contains(ev.mousePosition) && ev.type == EventType.MouseDrag && ev.button == 0)
            {
                mapCenter -= IsoInverse(ev.delta / factor);
                ev.Use();
            }
            mapCenter.x = Mathf.Clamp(mapCenter.x, AtlasMinX, AtlasMinX + AtlasWidth);
            mapCenter.y = Mathf.Clamp(mapCenter.y, AtlasMinZ, AtlasMinZ + AtlasHeight);

            var missionAnchor = MissionTarget(out var missionTitle, out var objective);
            Transform incursion = null;
            if (mappedInvasion) mappedInvasion.TryGetIncursion(out incursion, out _);
            Vector3 position = NavigationPosition;
            GUI.BeginGroup(viewport);
            BeginMapLabels(chart, new Rect(0,0,60,40), new Rect(0,chart.height-30,chart.width,30));
            FillMap(chart, new Color(.015f, .075f, .10f));
            Vector2 At(Vector3 p) => chart.center + IsoProject(p.x-mapCenter.x,p.z-mapCenter.y) * factor;
            DrawHologram(chart, factor);
            foreach (var stop in MarsStops)
            {
                if (stop.Outpost) continue;
                var location = At(stop.Point);
                if (chart.Contains(location) && Pin(location, stop.Name, RouteInk, true))
                {
                    if (stop.Name == MarsSandboard.Destination) TravelToMarsStop(MarsStops.Length - 1);
                    else PointTo(stop.Point, stop.Name);
                }
            }
            if (missionAnchor && Pin(At(missionAnchor.position), "OBJECTIVE", MissionInk, true)) TrackActiveMission();
            if (incursion && Pin(At(incursion.position), "INCURSION", MissionInk, true)) TrackActiveIncursion();
            var playerAt = At(position);
            PlaceMapLabel(playerAt, "YOU", Color.white, out _);
            if (RouteTarget(out var goal, out _))
            {
                UpdateRoute(position, goal);
                for (int i = 1; i < routePoints.Length; i++) DrawRouteLine(At(routePoints[i - 1]), At(routePoints[i]), routed);
                Pin(At(goal), "WAYPOINT", RouteInk, false);
            }

            if (Locations != null)
            {
                for (int i = 0; i < Locations.Length; i++)
                {
                    var place = Locations[i];
                    if (!place.Point) continue;
                    var at = At(place.Point.position);
                    if (!chart.Contains(at)) continue;
                    string name = place.Name ?? "";
                    bool show = mapZoom >= 2f && !name.Contains(" · home") && !name.Contains(" - home");
                    if (Pin(at, show ? name : null, MapInk, true))
                        PointTo(place.Point.position, place.Name);
                }
            }
            var forward = UsingMountedView ? Camera.main.transform.forward : Player.transform.forward;
            var heading = IsoProject(forward.x,forward.z).normalized;
            if (heading.sqrMagnitude < .01f) heading = Vector2.up;
            var side = new Vector2(-heading.y,heading.x);
            if (chart.Contains(playerAt))
            {
                DrawLocalLine(playerAt+heading*16,playerAt-heading*7+side*7,Color.white,3,chart);
                DrawLocalLine(playerAt+heading*16,playerAt-heading*7-side*7,Color.white,3,chart);
                DrawLocalLine(playerAt-heading*7+side*7,playerAt-heading*7-side*7,Color.white,2,chart);
            }
            GUI.Label(new Rect(12, 8, 44, 30), "N ↑", selected);
            if (chart.Contains(ev.mousePosition) && ev.type == EventType.MouseDown && ev.button == 1)
            {
                var offset = IsoInverse((ev.mousePosition - chart.center) / factor);
                var point = new Vector3(mapCenter.x + offset.x, position.y, mapCenter.y + offset.y);
                if (Physics.Raycast(point + Vector3.up * 170f, Vector3.down, out var floor, 320f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    point.y = floor.point.y;
                PointTo(point, "Custom waypoint");
                ev.Use();
            }
            GUI.EndGroup();

            var mapButton = new GUIStyle(selected) { fontSize = 17, alignment = TextAnchor.MiddleCenter };
            if (GUI.Button(new Rect(744f, 90f, 237f, 42f), "Red Dunes · Ride  [R / Y]", mapButton))
                TravelToMarsStop(MarsStops.Length - 1);
            bool controller = Gamepad.current != null;
            var list = new Rect(744f, controller ? 170f : 138f, 237f, controller ? 430f : 462f);
            FillMap(list, new Color(.045f, .082f, .112f));
            float row = 0;
            int missionCount = (missionAnchor ? 1 : 0) + (incursion ? 1 : 0);
            int locationCount = Locations?.Length ?? 0;
            float locationsY = 37f + (missionAnchor ? 96f : !incursion ? 36f : 0f) +
                (incursion ? 39f : 0f) + 37f;
            var locationStyle = new GUIStyle(button) { fontSize = 17, wordWrap = true };
            float[] heights = new float[locationCount];
            float contentHeight = locationsY;
            for (int i = 0; i < locationCount; i++)
            {
                var name = new GUIContent(Locations[i].Name);
                heights[i] = Mathf.Max(38f, locationStyle.CalcHeight(name, 201f) + 8f);
                contentHeight += heights[i];
            }
            contentHeight = Mathf.Max(list.height, contentHeight);
            if (revealControllerRow)
            {
                int index = controllerRow - missionCount;
                float top = index >= 0 ? locationsY : controllerRow == 0 ? 37f : 133f;
                for (int i = 0; i < index && i < locationCount; i++) top += heights[i];
                float height = index >= 0 && index < locationCount ? heights[index] : 38f;
                scroll.y = Mathf.Clamp(scroll.y, Mathf.Max(0f, top + height - list.height), top);
                revealControllerRow = false;
            }
            scroll = GUI.BeginScrollView(list, scroll, new Rect(0, 0, 217f, contentHeight));
            GUI.Label(new Rect(10, row, 200, 36), "MISSIONS", selected);
            row += 37;
            if (missionAnchor)
            {
                var missionStyle=controllerRow==0?selected:button;
                if (GUI.Button(new Rect(9, row, 201, 36), FitMapLabel(missionTitle,missionStyle,185f), missionStyle))
                    TrackActiveMission();
                row += 37;
                GUI.Label(new Rect(9, row, 201, 55), FitMapLabel(objective,body,190f), body);
                row += 59;
            }
            else if (!incursion)
            {
                GUI.Label(new Rect(9, row, 201, 36), "No active mission", body);
                row += 36;
            }
            if (incursion)
            {
                if (GUI.Button(new Rect(9, row, 201, 36), "Earth incursion", controllerRow == (missionAnchor ? 1 : 0) ? selected : button))
                    TrackActiveIncursion();
                row += 39;
            }
            GUI.Label(new Rect(10, row, 200, 36), "LOCATIONS", selected);
            row += 37;
            if (Locations != null)
                for (int i = 0; i < Locations.Length; i++)
                {
                    var place = Locations[i];
                    locationStyle.normal.textColor = controllerRow == i + missionCount ? cyan : button.normal.textColor;
                    if (place.Point && GUI.Button(new Rect(9, row, 201, heights[i]-4f), place.Name, locationStyle))
                        PointTo(place.Point.position, place.Name);
                    row += heights[i];
                }
            GUI.EndScrollView();
            if (controller)
                GUI.Label(new Rect(745, 135, 237, 30), "D-pad · A route · LT/RT", mapButton);
            string mapHint=!string.IsNullOrEmpty(destinationName) && destination.HasValue
                ? "Waypoint set · " + destinationName : "Drag/RS · Pan   Scroll/LT/RT · Zoom   RMB · Pin";
            GUI.Label(new Rect(22, 612, 510, 30), FitMapLabel(travelStatus ?? mapHint,body,505f),body);
            if (GUI.Button(new Rect(544, 608, 177, 32), "Center on player", button))
                { mapCenter = new Vector2(position.x, position.z); mapZoom = 9f; InterfaceAudio.Play(InterfaceAudio.Cue.Navigate); }
            if (GUI.Button(new Rect(746, 608, 233, 32), "Clear custom waypoint", button))
                { destination = null; trackMission = false; trackIncursion = false; routePoints = null; InterfaceAudio.Play(InterfaceAudio.Cue.Navigate); }
        }

        static Vector2 IsoProject(float x,float z) => new Vector2(.8660254f*x-.5f*z,-(.5f*x+.8660254f*z)*.68f);
        static Vector2 IsoInverse(Vector2 p)
        {
            float v=-p.y/.68f;
            return new Vector2(.8660254f*p.x+.5f*v,-.5f*p.x+.8660254f*v);
        }

        readonly List<Bounds> hologramBuildings = new();
        float holoRefresh;
        Vector2 holoCenter;
        float holoZoom;

        void DrawHologram(Rect chart, float factor)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (Time.unscaledTime >= holoRefresh || (holoCenter-mapCenter).sqrMagnitude > 400f || Mathf.Abs(holoZoom-mapZoom)>.1f)
            {
                holoRefresh = Time.unscaledTime + 3f;
                holoCenter = mapCenter;
                holoZoom = mapZoom;
                hologramBuildings.Clear();
                float radius = AtlasWidth / mapZoom;
                foreach (var renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!(renderer is MeshRenderer) || !renderer.enabled) continue;
                    var bounds = renderer.bounds;
                    var size = bounds.size;
                    if (size.y < 3f || size.x < 2f || size.z < 2f || size.x > 350f || size.z > 350f) continue;
                    if (Mathf.Abs(bounds.center.x-mapCenter.x)>radius || Mathf.Abs(bounds.center.z-mapCenter.y)>radius) continue;
                    hologramBuildings.Add(bounds);
                }
                hologramBuildings.Sort((a,b) => (a.center-new Vector3(mapCenter.x,a.center.y,mapCenter.y)).sqrMagnitude.CompareTo((b.center-new Vector3(mapCenter.x,b.center.y,mapCenter.y)).sqrMagnitude));
            }
            Vector2 Project(float x,float z,float h=0f) => chart.center +
                (IsoProject(x-mapCenter.x,z-mapCenter.y) + new Vector2(0,-h*.85f))*factor;
            void Line(Vector2 a,Vector2 b,Color color,float width=1f)
            {
                // Rasterize in group-local coordinates; rotating GUI.matrix uses
                // screen-space pivots and breaks nested/scaled IMGUI groups.
                var delta = b-a;
                float length = delta.magnitude;
                if (length < .01f) return;
                int steps = Mathf.CeilToInt(length / 1.5f);
                for (int j = 0; j <= steps; j++)
                {
                    Vector2 point = Vector2.Lerp(a,b,j/(float)steps);
                    if (!chart.Contains(point)) continue;
                    FillMap(new Rect(point.x-width*.5f,point.y-width*.5f,
                        Mathf.Max(width,1.6f),Mathf.Max(width,1.6f)),color);
                }
            }
            float span=AtlasWidth/mapZoom;
            float step=span>1000f?100f:span>400f?50f:20f;
            float x0=Mathf.Floor((mapCenter.x-span)/step)*step;
            float z0=Mathf.Floor((mapCenter.y-span)/step)*step;
            var grid=new Color(.12f,.65f,.85f,.25f);
            for(float x=x0;x<mapCenter.x+span;x+=step)
                Line(Project(x,z0),Project(x,mapCenter.y+span),grid);
            for(float z=z0;z<mapCenter.y+span;z+=step)
                Line(Project(x0,z),Project(mapCenter.x+span,z),grid);
            float pulse = .85f + .15f*Mathf.Sin(Time.unscaledTime*2f);
            var roof=new Color(.30f,.95f,1f,.85f*pulse);
            var wall=new Color(.08f,.65f,.95f,.65f);
            int count=Mathf.Min(300,hologramBuildings.Count);
            for(int i=0;i<count;i++)
            {
                var box=hologramBuildings[i];
                float x=box.min.x,X=box.max.x,z=box.min.z,Z=box.max.z,h=Mathf.Min(box.size.y,150f);
                var a=Project(x,z);var b=Project(X,z);var d=Project(x,Z);var e=Project(X,Z);
                var A=Project(x,z,h);var B=Project(X,z,h);var D=Project(x,Z,h);var E=Project(X,Z,h);
                Line(a,b,wall);Line(b,e,wall);Line(e,d,wall);Line(d,a,wall);
                Line(a,A,wall);Line(b,B,wall);Line(d,D,wall);Line(e,E,wall);
                Line(A,B,roof,1.5f);Line(B,E,roof,1.5f);Line(E,D,roof,1.5f);Line(D,A,roof,1.5f);
            }
            float scan = Mathf.Repeat(Time.unscaledTime*45f,chart.height);
            FillMap(new Rect(0,scan,chart.width,2),new Color(.2f,.9f,1f,.12f));
            GUI.Label(new Rect(12,chart.height-28,chart.width-24,24), "LIVE NAVIGATION  /  "+count+" structures",body);
        }

        void DisposeHologram()
        {
            hologramBuildings.Clear();
            holoRefresh=0f;
        }

        readonly List<Rect> mapLabelBounds = new();
        Rect mapLabelViewport;

        void BeginMapLabels(Rect viewport, params Rect[] reserved)
        {
            mapLabelViewport = viewport;
            mapLabelBounds.Clear();
            mapLabelBounds.AddRange(reserved);
        }

        bool PlaceMapLabel(Vector2 point, string label, Color color, out Rect bounds)
        {
            bounds = default;
            if (string.IsNullOrEmpty(label) || !mapLabelViewport.Contains(point)) return false;
            const float maxWidth = 188f;
            var display=FitMapLabel(label,selected,maxWidth-10f);
            float width = Mathf.Min(maxWidth, selected.CalcSize(display).x + 10f);
            if (!TryPlaceMapLabel(point,width,mapLabelViewport,mapLabelBounds,out bounds)) return false;
            DrawLocalLine(point, new Vector2(Mathf.Clamp(point.x,bounds.xMin,bounds.xMax),Mathf.Clamp(point.y,bounds.yMin,bounds.yMax)),color,.8f,mapLabelViewport);
            FillMap(bounds, new Color(.015f,.04f,.055f,.82f));
            GUI.Label(bounds,display,selected);
            return true;
        }

        static GUIContent FitMapLabel(string label,GUIStyle style,float width)
        {
            label??="";
            string display=label;
            while(display.Length>1 && style.CalcSize(new GUIContent(display==label?display:display+"…")).x>width)
                display=display.Substring(0,display.Length-1);
            if(display!=label)display+="…";
            return new GUIContent(display,label);
        }

        public static bool TryPlaceMapLabel(Vector2 point,float width,Rect viewport,List<Rect> occupied,out Rect bounds)
        {
            bounds=default;
            const float height=24f;
            if(!viewport.Contains(point) || viewport.width<width+8f || viewport.height<height+8f)return false;
            for (int ring = 0; ring < 4; ring++)
            foreach (int side in new[] { 1, -1 })
            foreach (int vertical in new[] { 0, -1, 1 })
            {
                float x = side > 0 ? point.x + 12f : point.x - width - 12f;
                float y = point.y - height*.5f + vertical * (height + ring*16f) + (vertical == 0 ? ring*height : 0f);
                var candidate = new Rect(Mathf.Clamp(x,viewport.xMin+4f,viewport.xMax-width-4f),Mathf.Clamp(y,viewport.yMin+4f,viewport.yMax-height-4f),width,height);
                var padded = new Rect(candidate.x-3f,candidate.y-2f,candidate.width+6f,candidate.height+4f);
                if (padded.Contains(point) || occupied.Exists(rect => rect.Overlaps(padded))) continue;
                bounds = candidate;
                occupied.Add(padded);
                return true;
            }
            return false;
        }

        bool Pin(Vector2 point, string label, Color color, bool clickable)
        {
            if (label != null && !mapLabelViewport.Contains(point)) return false;
            FillMap(new Rect(point.x - 4, point.y - 4, 8, 8), color);
            bool shown = PlaceMapLabel(point,label,color,out var bounds);
            if (!clickable) return false;
            bool marker = GUI.Button(new Rect(point.x-8,point.y-8,16,16),GUIContent.none,GUIStyle.none);
            return (shown && GUI.Button(bounds,GUIContent.none,GUIStyle.none)) || marker;
        }

        static void FillMap(Rect rect, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void DrawLocalLine(Vector2 a,Vector2 b,Color color,float width,Rect clip,bool dashed=false)
        {
            if (Event.current.type != EventType.Repaint) return;
            float length=Vector2.Distance(a,b);
            int steps=Mathf.Max(1,Mathf.CeilToInt(length/1.5f));
            for(int i=0;i<=steps;i++)
            {
                if(dashed && (i/5)%2!=0) continue;
                var point=Vector2.Lerp(a,b,i/(float)steps);
                if(clip.Contains(point)) FillMap(new Rect(point.x-width*.5f,point.y-width*.5f,width,width),color);
            }
        }

        static void DrawRouteLine(Vector2 start, Vector2 end, bool actual)
        {
            var clip=new Rect(0,0,706,510);
            DrawLocalLine(start,end,new Color(.15f,1f,.45f,.18f),8,clip,!actual);
            DrawLocalLine(start,end,new Color(.45f,1f,.55f,1f),3,clip,!actual);
        }
    }
}
