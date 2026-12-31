using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        readonly struct MarsStop
        {
            internal readonly string Name, Kind;
            internal readonly Vector3 Point;
            internal readonly Vector2 Coordinates;
            internal readonly bool Outpost;

            internal MarsStop(string name, string kind, Vector3 point, Vector2 coordinates, bool outpost = false)
            {
                Name = name;
                Kind = kind;
                Point = point;
                Coordinates = coordinates;
                Outpost = outpost;
            }
        }

        static readonly MarsStop[] MarsStops =
        {
            new("Glass Meridian", "City", new Vector3(1030, -5.83f, -65), new Vector2(-32, 12)),
            new("Helix City", "City", new Vector3(89, -11.73f, -138), new Vector2(32, -10)),
            new("Lake Helix", "Resort", new Vector3(-130, .65f, -18), new Vector2(46, 19)),
            new("Aurora Relay", "Surface outpost", new Vector3(-88, -12.2f, -264), new Vector2(-108, 24), true),
            new("Redstone Survey Camp", "Surface outpost", new Vector3(251, -12.3f, -111), new Vector2(127, -24), true),
            new(AtlantisCityRuntime.CityName, "City", AtlantisCityRuntime.Arrival, new Vector2(-71, 30)),
            new(MarsSandboard.Destination, "Sandboarding", new Vector3(-450, 80, 200), new Vector2(-135, 8))
        };

        static readonly Color GlobeBackground = new(.025f, .044f, .066f, 1f);
        readonly Transform[] outpostPads = new Transform[MarsStops.Length];
        bool globeOpen, marsMissionSelected;
        float globeZoom = 1f, renderedZoom;
        int marsStop;
        string travelStatus;
        const float GlobeRadius = 1.19f;
        GameObject outpostRoot;
        Mesh globeMesh;
        Matrix4x4 globeModelMatrix;
        CommandBuffer globeCommands;
        RenderTexture globeImage;
        Material globeMaterial;
        Quaternion renderedHeading;
        bool globeNeedsRender = true;
        Material outpostMetal, outpostTrim;
        float globeDraggedAt;
        float nextOutpostCheck;
        Quaternion globeHeading = Quaternion.identity;

        void ToggleGlobe()
        {
            if (FreeRoamSession.InNewEden) return;
            globeOpen = !globeOpen;
            travelStatus = null;
            if (globeOpen)
            {
                globeDraggedAt = -10f;
                EnsureGlobe();
            }
            InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
        }

        void UpdateMarsTravel()
        {
            if (page != Page.Map) return;
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (keys?.gKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true)
            {
                ToggleGlobe();
                return;
            }
            if (!globeOpen) return;

            var target = MissionTarget(out _, out _);
            if (!target) marsMissionSelected = false;
            if (keys?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true)
                StepMarsSelection(1, target);
            if (keys?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true)
                StepMarsSelection(-1, target);
            if (keys?.equalsKey.wasPressedThisFrame == true || keys?.numpadPlusKey.wasPressedThisFrame == true ||
                pad?.rightShoulder.wasPressedThisFrame == true) ZoomMars(1f);
            if (keys?.minusKey.wasPressedThisFrame == true || keys?.numpadMinusKey.wasPressedThisFrame == true ||
                pad?.leftShoulder.wasPressedThisFrame == true) ZoomMars(-1f);
            if (keys?.enterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
            {
                if (marsMissionSelected && target) InspectMarsObjective(target);
                else TravelToMarsStop();
            }
            RenderGlobe();
        }

        void StepMarsSelection(int delta, Transform mission)
        {
            int count = MarsStops.Length + (mission ? 1 : 0);
            int current = marsMissionSelected ? MarsStops.Length : marsStop;
            int next = (current + delta + count) % count;
            if (next == MarsStops.Length) SelectMarsMission();
            else SelectMarsStop(next);
        }

        void ZoomMars(float steps) => globeZoom = Mathf.Clamp(globeZoom * Mathf.Pow(1.19f, steps), .8f, 3.2f);

        void SelectMarsMission()
        {
            marsMissionSelected = true;
            globeDraggedAt = -10f;
            travelStatus = null;
            InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
        }

        static Vector2 MissionCoordinates(Vector3 point)
        {
            int closest = 0;
            for (int i = 1; i < MarsStops.Length; i++)
                if ((MarsStops[i].Point - point).sqrMagnitude < (MarsStops[closest].Point - point).sqrMagnitude)
                    closest = i;
            Vector2 site = MarsStops[closest].Coordinates;
            return site + new Vector2(-9f, 10f);
        }

        Vector3 StopDirection(int index)
        {
            var coordinates = MarsStops[index].Coordinates;
            return Quaternion.Euler(coordinates.y, coordinates.x, 0f) * Vector3.back;
        }

        void SelectMarsStop(int index)
        {
            marsStop = index;
            marsMissionSelected = false;
            globeDraggedAt = -10f;
            travelStatus = null;
            InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
        }

        void EnsureGlobe()
        {
            if (globeImage) return;
            var asset = Resources.Load<GameObject>("WorldAdditions/invasion-mars");
            var shader = Resources.Load<Shader>("MarsTravel/MarsAtlasGlobe");
            var terrain = Resources.Load<Texture2D>("MarsTravel/MarsSurface");
            if (!asset || !shader || !terrain) return;
            var filter = asset.GetComponent<MeshFilter>();
            if (!filter || !filter.sharedMesh) return;
            var mesh = filter.sharedMesh;
            Vector3 size = mesh.bounds.size;
            float diameter = Mathf.Max(size.x, size.y, size.z);
            if (diameter <= .001f) return;
            globeMesh = mesh;
            globeModelMatrix = Matrix4x4.Rotate(asset.transform.localRotation) *
                Matrix4x4.Scale(Vector3.one * (2f / diameter)) * Matrix4x4.Translate(-mesh.bounds.center);
            globeMaterial = new Material(shader);
            globeMaterial.SetTexture("_BaseMap", terrain);
            globeImage = new RenderTexture(512, 512, 16) { name = "Mars atlas globe" };
            globeImage.Create();
            globeCommands = new CommandBuffer { name = "Draw Mars atlas globe" };
        }

        void RenderGlobe()
        {
            if (!globeMesh || !globeImage) return;
            if (Time.unscaledTime - globeDraggedAt > 3f)
            {
                var target = marsMissionSelected ? MissionTarget(out _, out _) : null;
                var stop = target ? MissionCoordinates(target.position) : MarsStops[marsStop].Coordinates;
                globeHeading = Quaternion.Slerp(globeHeading,
                    Quaternion.Inverse(Quaternion.Euler(stop.y, stop.x, 0f)),
                    1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
            }
            if (!globeNeedsRender && Quaternion.Angle(renderedHeading, globeHeading) < .03f &&
                Mathf.Approximately(renderedZoom, globeZoom)) return;

            var view = Matrix4x4.TRS(new Vector3(0f, 0f, -4.8f), Quaternion.identity, new Vector3(1f, 1f, -1f)).inverse;
            float extent = GlobeRadius / globeZoom;
            var projection = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-extent, extent, -extent, extent, .1f, 8f), true);
            globeCommands.Clear();
            globeCommands.SetRenderTarget(globeImage);
            globeCommands.ClearRenderTarget(true, true, GlobeBackground);
            globeCommands.SetViewProjectionMatrices(view, projection);
            globeCommands.DrawMesh(globeMesh, Matrix4x4.Rotate(globeHeading) * globeModelMatrix, globeMaterial);
            Graphics.ExecuteCommandBuffer(globeCommands);
            renderedHeading = globeHeading;
            renderedZoom = globeZoom;
            globeNeedsRender = false;
        }

        void DisposeMarsGlobe()
        {
            globeCommands?.Release();
            if (globeImage) { globeImage.Release(); Destroy(globeImage); }
            if (globeMaterial) Destroy(globeMaterial);
            if (outpostRoot) Destroy(outpostRoot);
            if (outpostMetal) Destroy(outpostMetal);
            if (outpostTrim) Destroy(outpostTrim);
        }

        void DrawMarsGlobe()
        {
            var viewport = new Rect(22, 91, 548, 530);
            FillMap(viewport, GlobeBackground);
            var globe = new Rect(42, 98, 508, 508);
            var ev = Event.current;
            var mission = MissionTarget(out var missionTitle, out var objective);
            if (globe.Contains(ev.mousePosition) && ev.type == EventType.ScrollWheel)
            {
                ZoomMars(-ev.delta.y * .26f);
                ev.Use();
            }
            if (globe.Contains(ev.mousePosition) && ev.type == EventType.MouseDrag && ev.button == 0)
            {
                globeHeading = Quaternion.Euler(ev.delta.y * .35f, -ev.delta.x * .35f, 0f) * globeHeading;
                globeDraggedAt = Time.unscaledTime;
                ev.Use();
            }

            if (globeImage && !globeNeedsRender)
            {
                GUI.DrawTexture(globe, globeImage);
                for (int i = 0; i < MarsStops.Length; i++)
                {
                    var direction = renderedHeading * StopDirection(i);
                    if (direction.z > -.16f) continue;
                    var at = GlobeToScreen(globe, direction);
                    if (globe.Contains(at) && Pin(at, null, !marsMissionSelected && i == marsStop ? RouteInk : MapInk, true))
                        SelectMarsStop(i);
                }
                if (mission)
                {
                    var location = MissionCoordinates(mission.position);
                    var direction = renderedHeading * (Quaternion.Euler(location.y, location.x, 0f) * Vector3.back);
                    var at = GlobeToScreen(globe, direction);
                    if (direction.z < -.16f && globe.Contains(at) && Pin(at, null, MissionInk, true)) SelectMarsMission();
                }
            }
            else GUI.Label(globe, "Mars globe unavailable", body);

            FillMap(new Rect(592, 91, 386, 530), new Color(.044f, .080f, .111f));
            GUI.Label(new Rect(612, 105, 340, 40), "DESTINATIONS", selected);
            for (int i = 0; i < MarsStops.Length; i++)
            {
                var stop = MarsStops[i];
                if (GUI.Button(new Rect(612, 151 + i * 44, 344, 39), $"{stop.Name}  ·  {stop.Kind}",
                    !marsMissionSelected && i == marsStop ? selected : button))
                    SelectMarsStop(i);
            }

            float destinationBottom = 151 + MarsStops.Length * 44f;
            if (mission && GUI.Button(new Rect(612, destinationBottom + 5, 344, 40), missionTitle, marsMissionSelected ? selected : button))
                SelectMarsMission();
            if (marsMissionSelected && mission)
            {
                GUI.Label(new Rect(612, destinationBottom + 50, 344, 66), objective, body);
                if (GUI.Button(new Rect(612, destinationBottom + 117, 344, 41), "Track objective on district map", selected))
                    InspectMarsObjective(mission);
            }
            else
            {
                string blocked = MarsTravelBlock(MarsStops[marsStop].Name == MarsSandboard.Destination);
                if (blocked == null && GUI.Button(new Rect(612, destinationBottom + 53, 344, 40), "Travel to " + MarsStops[marsStop].Name, selected))
                    TravelToMarsStop();
                if (GUI.Button(new Rect(612, destinationBottom + 99, 344, 39), "Inspect on district map", button))
                    InspectMarsDistrict(MarsStops[marsStop].Point);
                if (travelStatus != null || blocked != null)
                    GUI.Label(new Rect(612, destinationBottom + 145, 344, 54), travelStatus ?? blocked, body);
            }
            GUI.Label(new Rect(42, 604, 440, 26), "Drag to rotate · Scroll / LB / RB to zoom", body);
            GUI.Label(new Rect(610, 623, 345, 24), "D-pad to select · A to confirm", body);
            if (GUI.Button(new Rect(474, 602, 37, 29), "−", button)) ZoomMars(-1f);
            if (GUI.Button(new Rect(518, 602, 37, 29), "+", button)) ZoomMars(1f);
        }

        Vector2 GlobeToScreen(Rect globe, Vector3 direction) => globe.center +
            new Vector2(direction.x, -direction.y) * (globe.width * renderedZoom / (2f * GlobeRadius));

        void InspectMarsObjective(Transform target)
        {
            TrackActiveMission();
            InspectMarsDistrict(target.position);
        }

        void InspectMarsDistrict(Vector3 position)
        {
            mapCenter = new Vector2(position.x, position.z);
            mapZoom = 6f;
            ToggleGlobe();
        }

        string MarsTravelBlock(bool sandboarding = false)
        {
            if (!Player || !Player.isActiveAndEnabled || Player.IsDead || UsingMountedView || Player.PickupSeat)
                return "Disembark before travelling.";
            var session = FindAnyObjectByType<FreeRoamSession>();
            if (!session || session.Player != Player) return "Travel is unavailable here.";
            if (!sandboarding && session.OpeningInProgress) return "Complete Invasion before using planetary travel.";
            return null;
        }

        void TravelToMarsStop()
        {
            TravelToMarsStop(marsStop);
        }

        void TravelToMarsStop(int index)
        {
            MarsStop stop = MarsStops[index];
            travelStatus = MarsTravelBlock(stop.Name == MarsSandboard.Destination);
            if (travelStatus != null) return;
            if (stop.Name == MarsSandboard.Destination)
            {
                if (!MarsSandboard.Visit(FindAnyObjectByType<FreeRoamSession>()))
                {
                    travelStatus = "Red Dunes unavailable. Check that you are on foot on Mars.";
                    return;
                }
                destination = null;
                trackIncursion = trackMission = false;
                routePoints = null;
                SetPage(Page.Closed);
                return;
            }
            bool atlantis = stop.Name == AtlantisCityRuntime.CityName;
            if (atlantis && !AtlantisCityRuntime.EnsureReady())
            {
                travelStatus = "Atlantis City is unavailable.";
                return;
            }
            Physics.SyncTransforms();
            Vector3 arrival;
            if (stop.Outpost)
            {
                EnsureOutpost(marsStop);
                if (!outpostPads[marsStop]) { travelStatus = "No safe arrival point is available."; return; }
                Physics.SyncTransforms();
                if (!TryMarsGround(outpostPads[marsStop].position + Vector3.up * .23f, out arrival))
                { travelStatus = "No safe arrival point is available."; return; }
            }
            else if (!TryMarsGround(stop.Point, out arrival))
            {
                travelStatus = "No safe arrival point is available.";
                return;
            }

            var session = FindAnyObjectByType<FreeRoamSession>();
            if (atlantis) session.TravelOnMars(arrival, Quaternion.Euler(0f, 90f, 0f));
            else session.TravelOnMars(arrival);
            destination = null;
            trackIncursion = trackMission = false;
            routeRefresh = 0;
            routePoints = null;
            mapCenter = new Vector2(arrival.x, arrival.z);
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
            SetPage(Page.Closed);
        }

        static bool TryMarsGround(Vector3 point, out Vector3 arrival)
        {
            foreach (var offset in new[] { Vector3.zero, Vector3.forward * 3f, Vector3.back * 3f, Vector3.left * 3f, Vector3.right * 3f })
            {
                var hits = Physics.RaycastAll(point + offset + Vector3.up * 8f, Vector3.down,
                    25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => Mathf.Abs(a.point.y - point.y).CompareTo(Mathf.Abs(b.point.y - point.y)));
                foreach (var hit in hits)
                {
                    if (hit.normal.y < .78f || Mathf.Abs(hit.point.y - point.y) > 4f ||
                        hit.collider.GetComponentInParent<Unity.FPS.Game.Actor>() || hit.collider.attachedRigidbody) continue;
                    if (Physics.CheckCapsule(hit.point + Vector3.up * .48f, hit.point + Vector3.up * 1.63f,
                        .39f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    arrival = hit.point + Vector3.up * .10f;
                    return true;
                }
            }
            arrival = default;
            return false;
        }

        void DiscoverMarsOutposts()
        {
            if (Time.unscaledTime < nextOutpostCheck || !Player || !Player.isActiveAndEnabled) return;
            nextOutpostCheck = Time.unscaledTime + 1f;
            Vector3 position = Player.transform.position;
            for (int i = 0; i < MarsStops.Length; i++)
                if (MarsStops[i].Outpost && (position - MarsStops[i].Point).sqrMagnitude < 145f * 145f)
                {
                    EnsureOutpost(i);
                    var owner = FreeRoamSession.ActiveSession;
                    if (owner && owner.CanManageSaves && outpostPads[i] && !MoonMission.AwayFromMars &&
                        !OrbitalPrisonWalkthrough.CampaignTransportActive && !CapturesInput &&
                        (position - outpostPads[i].position).sqrMagnitude <= 20f * 20f)
                    {
                        if (MarsStops[i].Name == "Aurora Relay") owner.Reward(Milestone.Aurora);
                        if (MarsStops[i].Name == "Redstone Survey Camp") owner.Reward(Milestone.Redstone);
                    }
                }
        }

        void EnsureOutpost(int index)
        {
            if (outpostPads[index]) return;
            var stop = MarsStops[index];
            if (!TryMarsGround(stop.Point, out var ground)) return;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) return;
            outpostMetal ??= new Material(shader) { color = new Color(.20f, .24f, .28f) };
            outpostTrim ??= new Material(shader) { color = new Color(.11f, .68f, .79f) };
            if (!outpostRoot) outpostRoot = new GameObject("Mars surface outposts");
            var root = new GameObject(stop.Name).transform;
            root.SetParent(outpostRoot.transform, false);
            root.position = ground;
            OutpostPiece(root, "Arrival platform", Vector3.zero, new Vector3(8f, .46f, 7f), outpostMetal, true);
            OutpostPiece(root, "Arrival stripe", new Vector3(0, .235f, 2.75f), new Vector3(7f, .025f, .24f), outpostTrim, false);
            OutpostPiece(root, "Comms housing", new Vector3(-2.75f, 1.15f, -1.4f), new Vector3(1.5f, 2.0f, 2.4f), outpostMetal, true);
            OutpostPiece(root, "Comms marker", new Vector3(-2.75f, 2.36f, -1.4f), new Vector3(.22f, 1.1f, .22f), outpostTrim, false);
            OutpostPiece(root, "Beacon", new Vector3(-2.75f, 2.99f, -1.4f), Vector3.one * .35f, outpostTrim, false);
            OutpostPiece(root, "Power bank", new Vector3(2.5f, .68f, -1.8f), new Vector3(1.4f, .85f, 1.8f), outpostMetal, true);
            var ramp = OutpostPiece(root, "Surface ramp", new Vector3(0, -.02f, 3.9f), new Vector3(2.1f, .22f, 1.3f), outpostMetal, true);
            ramp.localRotation = Quaternion.Euler(13f, 0f, 0f);
            if (index == 3)
            {
                var dish = OutpostPiece(root, "Relay antenna", new Vector3(-2.75f, 3.25f, -1.4f), new Vector3(1.55f, .16f, .92f), outpostTrim, false);
                dish.localRotation = Quaternion.Euler(23f, 0f, -20f);
            }
            else
            {
                var panel = OutpostPiece(root, "Survey solar panel", new Vector3(2.5f, 1.43f, -1.8f), new Vector3(2.2f, .13f, 1.6f), outpostTrim, false);
                panel.localRotation = Quaternion.Euler(20f, 0f, 0f);
            }
            outpostPads[index] = root;
        }

        static Transform OutpostPiece(Transform root, string name, Vector3 position, Vector3 scale, Material material, bool solid)
        {
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = name;
            panel.transform.SetParent(root, false);
            panel.transform.localPosition = position;
            panel.transform.localScale = scale;
            panel.GetComponent<Renderer>().sharedMaterial = material;
            panel.GetComponent<Collider>().enabled = solid;
            return panel.transform;
        }
    }
}
