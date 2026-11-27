using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        const float AtlasMinX = -460f, AtlasMinZ = -660f, AtlasWidth = 2160f, AtlasHeight = 1350f;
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
            if (keyboard?.mKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true)
                SetPage(page == Page.Map ? Page.Closed : Page.Map);
            else if (page == Page.Map && (keyboard?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true))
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
            mapZoom = 4f;
            routeRefresh = 0;
            controllerRow = 0;
            revealControllerRow = false;
        }

        Transform MissionTarget(out string title, out string objective)
        {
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
                title = "Mission 01 · Invasion";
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
            if (!RouteTarget(out var target, out var label)) return;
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
            GUI.Box(new Rect(22f, Screen.height - 118f, Mathf.Min(450f, Screen.width - 44f), 48f),
                $"{arrow}  {label}  ·  {delta.magnitude:0} m  ·  M", button);
        }

        void UpdateAtlasSelection(Gamepad pad)
        {
            if (page != Page.Map || globeOpen || pad == null) return;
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

        void DrawAtlas()
        {
            var chart = new Rect(0f, 0f, 706f, 510f);
            var viewport = new Rect(20f, 90f, chart.width, chart.height);
            float meters = AtlasWidth / mapZoom;
            float factor = chart.width / meters;
            var ev = Event.current;

            if (viewport.Contains(ev.mousePosition) && ev.type == EventType.ScrollWheel)
            {
                var atInput = (ev.mousePosition - viewport.center) / factor;
                atInput.y /= .68f;
                var before = mapCenter + new Vector2(atInput.x, -atInput.y);
                mapZoom = Mathf.Clamp(mapZoom * Mathf.Exp(-ev.delta.y * .15f), .75f, 15f);
                float afterFactor = chart.width / (AtlasWidth / mapZoom);
                mapCenter = before - new Vector2(ev.mousePosition.x - viewport.center.x, (viewport.center.y - ev.mousePosition.y) / .68f) / afterFactor;
                ev.Use();
            }
            if (viewport.Contains(ev.mousePosition) && ev.type == EventType.MouseDrag && ev.button == 0)
            {
                mapCenter -= new Vector2(ev.delta.x, -ev.delta.y / .68f) / factor;
                ev.Use();
            }
            mapCenter.x = Mathf.Clamp(mapCenter.x, AtlasMinX, AtlasMinX + AtlasWidth);
            mapCenter.y = Mathf.Clamp(mapCenter.y, AtlasMinZ, AtlasMinZ + AtlasHeight);

            var missionAnchor = MissionTarget(out var missionTitle, out var objective);
            Transform incursion = null;
            if (mappedInvasion) mappedInvasion.TryGetIncursion(out incursion, out _);
            Vector3 position = NavigationPosition;
            GUI.BeginGroup(viewport);
            FillMap(chart, new Color(.015f, .075f, .10f));
            Vector2 At(Vector3 p) => chart.center + new Vector2(p.x - mapCenter.x, (mapCenter.y - p.z) * .68f) * factor;
            DrawHologram(chart, factor);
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
                    if (place.Point && Pin(At(place.Point.position), mapZoom >= 2f && !place.Name.Contains(" · home") && !place.Name.Contains(" - home") ? place.Name : null, MapInk, true))
                        PointTo(place.Point.position, place.Name);
                }
            }
            if (missionAnchor && Pin(At(missionAnchor.position), "OBJECTIVE", MissionInk, true)) TrackActiveMission();
            if (incursion && Pin(At(incursion.position), "INCURSION", MissionInk, true)) TrackActiveIncursion();
            Pin(At(position), "YOU", Color.white, false);
            GUI.Label(new Rect(12, 8, 44, 30), "N ↑", selected);
            if (chart.Contains(ev.mousePosition) && ev.type == EventType.MouseDown && ev.button == 1)
            {
                var offset = (ev.mousePosition - chart.center) / factor;
                var point = new Vector3(mapCenter.x + offset.x, position.y, mapCenter.y - offset.y / .68f);
                if (Physics.Raycast(point + Vector3.up * 170f, Vector3.down, out var floor, 320f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    point.y = floor.point.y;
                PointTo(point, "Custom waypoint");
                ev.Use();
            }
            GUI.EndGroup();

            var list = new Rect(744f, 90f, 237f, 510f);
            FillMap(list, new Color(.045f, .082f, .112f));
            float row = 0;
            int missionCount = (missionAnchor ? 1 : 0) + (incursion ? 1 : 0);
            int locationCount = Locations?.Length ?? 0;
            float locationsY = 37f + (missionAnchor ? 96f : !incursion ? 36f : 0f) +
                (incursion ? 39f : 0f) + 37f;
            float contentHeight = Mathf.Max(list.height, locationsY + locationCount * 38f);
            if (revealControllerRow)
            {
                float top = controllerRow >= missionCount ? locationsY + (controllerRow - missionCount) * 38f :
                    controllerRow == 0 ? 37f : 133f;
                scroll.y = Mathf.Clamp(scroll.y, Mathf.Max(0f, top + 38f - list.height), top);
                revealControllerRow = false;
            }
            scroll = GUI.BeginScrollView(list, scroll, new Rect(0, 0, 217f, contentHeight));
            GUI.Label(new Rect(10, row, 200, 36), "MISSIONS", selected);
            row += 37;
            if (missionAnchor)
            {
                if (GUI.Button(new Rect(9, row, 201, 36), missionTitle, controllerRow == 0 ? selected : button))
                    TrackActiveMission();
                row += 37;
                GUI.Label(new Rect(9, row, 201, 55), objective, body);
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
                    if (place.Point && GUI.Button(new Rect(9, row, 201, 34), place.Name,
                        controllerRow == i + missionCount ? selected : button))
                        PointTo(place.Point.position, place.Name);
                    row += 38;
                }
            GUI.EndScrollView();
            if (Gamepad.current != null)
                GUI.Label(new Rect(745, 65, 237, 22), "D-pad / stick · A to set route", body);
            GUI.Label(new Rect(22, 612, 510, 30),
                !string.IsNullOrEmpty(destinationName) && destination.HasValue
                    ? "Waypoint set · " + destinationName
                    : "Drag to pan · Scroll to zoom · Right-click to mark", body);
            if (GUI.Button(new Rect(544, 608, 177, 32), "Center on player", button))
                { mapCenter = new Vector2(position.x, position.z); mapZoom = 5f; InterfaceAudio.Play(InterfaceAudio.Cue.Navigate); }
            if (GUI.Button(new Rect(746, 608, 233, 32), "Clear custom waypoint", button))
                { destination = null; trackMission = false; trackIncursion = false; routePoints = null; InterfaceAudio.Play(InterfaceAudio.Cue.Navigate); }
        }

        // Isolated miniature scene: actual meshes rendered by an orthographic camera.
        GameObject holoRoot;
        Camera holoCamera;
        RenderTexture holoTexture;
        Material holoMaterial, holoGround;
        Mesh holoMesh;
        Vector2 holoCenter;
        float holoZoom;
        float holoRefresh;

        void DrawHologram(Rect chart, float factor)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!holoRoot)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                if (!shader) return;
                holoRoot = new GameObject("Navigation hologram");
                holoRoot.hideFlags = HideFlags.HideAndDontSave;
                holoRoot.transform.position = new Vector3(0,-10000,0);
                holoMaterial = new Material(shader);
                holoMaterial.color = new Color(.10f,.72f,.91f);
                holoMaterial.SetColor("_BaseColor", new Color(.10f,.72f,.91f));
                holoMaterial.SetFloat("_Cull", 0f);
                holoGround = new Material(shader);
                holoGround.color = new Color(.12f,.35f,.45f);
                holoGround.SetColor("_BaseColor", new Color(.025f,.14f,.19f));
                holoGround.SetFloat("_Cull", 0f);
                var cameraObject = new GameObject("Projection camera");
                cameraObject.transform.SetParent(holoRoot.transform,false);
                holoCamera = cameraObject.AddComponent<Camera>();
                holoCamera.enabled = true;
                holoCamera.depth = -100f;
                holoCamera.orthographic = true;
                holoCamera.clearFlags = CameraClearFlags.SolidColor;
                holoCamera.backgroundColor = new Color(.008f,.035f,.055f);
                holoCamera.cullingMask = 1 << 31;
                holoCamera.nearClipPlane = .1f;
                holoCamera.farClipPlane = 6000f;
                holoTexture = new RenderTexture(1024,740,24);
                holoCamera.targetTexture = holoTexture;
                var surface = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(surface.GetComponent<Collider>());
                surface.layer = 31;
                surface.transform.SetParent(holoRoot.transform,false);
                surface.transform.localPosition = new Vector3(AtlasMinX+AtlasWidth*.5f,0,AtlasMinZ+AtlasHeight*.5f);
                surface.transform.localRotation = Quaternion.Euler(90,0,0);
                surface.transform.localScale = new Vector3(AtlasWidth,AtlasHeight,1);
                surface.GetComponent<Renderer>().sharedMaterial = holoGround;
                var geometry = new GameObject("Raised city geometry");
                geometry.layer = 31;
                geometry.transform.SetParent(holoRoot.transform,false);
                holoMesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                geometry.AddComponent<MeshFilter>().sharedMesh = holoMesh;
                geometry.AddComponent<MeshRenderer>().sharedMaterial = holoMaterial;
            }
            if (Time.unscaledTime >= holoRefresh || (holoCenter-mapCenter).sqrMagnitude > 400 || Mathf.Abs(holoZoom-mapZoom)>.1f)
            {
                holoRefresh = Time.unscaledTime + 3f;
                holoCenter = mapCenter;
                holoZoom = mapZoom;
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                float radius = AtlasWidth / mapZoom;
                foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    if (!renderer.enabled || renderer.transform.IsChildOf(holoRoot.transform)) continue;
                    var bounds = renderer.bounds;
                    var size = bounds.size;
                    if (size.y < 2f || size.x < 1f || size.z < 1f || size.x > 350f || size.z > 350f) continue;
                    if (Mathf.Abs(bounds.center.x-mapCenter.x)>radius || Mathf.Abs(bounds.center.z-mapCenter.y)>radius) continue;
                    float x = bounds.min.x, z = bounds.min.z, X = bounds.max.x, Z = bounds.max.z;
                    float h = Mathf.Min(size.y,150f)*1.1f;
                    int i = vertices.Count;
                    vertices.AddRange(new[]{new Vector3(x,0,z),new Vector3(X,0,z),new Vector3(X,0,Z),new Vector3(x,0,Z),
                        new Vector3(x,h,z),new Vector3(X,h,z),new Vector3(X,h,Z),new Vector3(x,h,Z)});
                    foreach (int j in new[]{0,4,5,0,5,1,1,5,6,1,6,2,2,6,7,2,7,3,3,7,4,3,4,0,4,7,6,4,6,5}) triangles.Add(i+j);
                    if (vertices.Count >= 24000) break;
                }
                holoMesh.Clear();
                holoMesh.SetVertices(vertices);
                // Reverse the original inward-facing winding for visible exterior faces.
                for (int t = 0; t < triangles.Count; t += 3)
                { int swap = triangles[t+1]; triangles[t+1] = triangles[t+2]; triangles[t+2] = swap; }
                holoMesh.SetTriangles(triangles,0);
                holoMesh.RecalculateBounds();
                holoMesh.RecalculateNormals();
            }
            float angle = Mathf.Asin(.68f)*Mathf.Rad2Deg;
            holoCamera.transform.localRotation = Quaternion.Euler(angle,0,0);
            holoCamera.transform.localPosition = new Vector3(mapCenter.x,0,mapCenter.y) - holoCamera.transform.forward*2500f;
            holoCamera.aspect = chart.width / chart.height;
            holoCamera.orthographicSize = chart.height / factor * .5f;
            // URP renders enabled target-texture cameras in its normal frame loop.
            // Never invoke Camera.Render from IMGUI.
            GUI.DrawTexture(chart,holoTexture);
        }

        void DisposeHologram()
        {
            if (holoCamera) { holoCamera.enabled = false; holoCamera.targetTexture = null; }
            if (holoTexture) { holoTexture.Release(); Destroy(holoTexture); }
            if (holoMesh) Destroy(holoMesh);
            if (holoMaterial) Destroy(holoMaterial);
            if (holoGround) Destroy(holoGround);
            if (holoRoot) Destroy(holoRoot);
            holoRoot = null;
        }

        bool Pin(Vector2 point, string label, Color color, bool clickable)
        {
            FillMap(new Rect(point.x - 4, point.y - 4, 8, 8), color);
            if (label != null) GUI.Label(new Rect(point.x + 8, point.y - 12, 195, 26), label, selected);
            return clickable && GUI.Button(new Rect(point.x - 8, point.y - 8, label == null ? 16 : Mathf.Min(160, 18 + label.Length * 7), 21),
                GUIContent.none, GUIStyle.none);
        }

        static void FillMap(Rect rect, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void DrawRouteLine(Vector2 start, Vector2 end, bool actual)
        {
            var delta = end - start;
            var previous = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, start);
            float length = delta.magnitude;
            if (actual) FillMap(new Rect(start.x, start.y - 1.4f, length, 3f), RouteInk);
            else for (float i = 0; i < length; i += 12f)
                FillMap(new Rect(start.x + i, start.y - 1f, Mathf.Min(6f, length - i), 2f), RouteInk);
            GUI.matrix = previous;
        }
    }
}
