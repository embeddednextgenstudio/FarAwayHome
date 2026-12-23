using System;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        StarMapCatalog starCatalog;
        StarMapView starView;
        MonoBehaviour starOwner;
        Func<bool> starReady;
        Func<string, string> starSiteBlock;
        Action<string> starPlot;
        Action<string> starConfirm;
        string starPort, starRoute;
        bool starOrbit, starFromHub;

        public static Func<Transform, bool> DepartEarthByShip;
        public static Func<Transform, string, string> SurfaceShipBlock;
        public static Func<Transform, string, bool> StartSurfaceShipRoute;

        void OpenDirectPlanetNavigation()
        {
            var session = FindAnyObjectByType<FreeRoamSession>();
            if (!session || session.Player != Player) return;
            string current = session.PrisonMission && session.PrisonMission.OnRescueCarrier ? MarsInvasion.CarrierSite :
                EarthDistrict.ForPlayer(Player) ? MarsInvasion.EarthDistrictSite :
                MarsInvasion.IsTravelCarrierWalker(Player) ? MarsInvasion.CarrierSite :
                SidonSurface.Contains(Player.transform.position) ? "sidon-valley" :
                OrbitalStationHub.Contains(Player.transform.position) ? OrbitalStationHub.SiteId :
                CityStreet.District(Player.transform.position) == 1 ? "meridian" : "helix";
            OpenShipNavigation(this, () => Player && Player.isActiveAndEnabled && !Player.IsDead, current,
                false, null, DirectTravelBlock, null, site => TravelFromHub(session, site), true);
        }

        string DirectTravelBlock(string destination)
        {
            if (!Player || !Player.isActiveAndEnabled || Player.IsDead || UsingMountedView || Player.PickupSeat)
                return "Disembark before travelling.";
            var prison = OrbitalPrisonWalkthrough.CampaignPrison;
            if (prison) return prison.OnRescueCarrier ? "Return to Mars from the carrier helm." : "Finish the rescue before departing.";
            if (MarsInvasion.CapturesInput || MarsInvasion.PreventsRest(Player.transform.position))
                return "Clear the current battle before travelling.";
            if ((destination is MarsInvasion.EarthDistrictSite or MarsInvasion.CarrierSite or MarsInvasion.MoonSite) &&
                DepartEarthByShip?.Invoke(Player.transform) != true)
                return MarsInvasion.FastFlightBlock(Player, destination);
            if (UsesShipRoute(destination))
                return SurfaceShipBlock != null
                    ? SurfaceShipBlock(Player.transform, destination)
                    : "Orbital transport is unavailable.";
            return destination is "helix" or "meridian" or OrbitalStationHub.SiteId or "khepri-outpost"
                ? null : "No public route is available.";
        }

        bool UsesShipRoute(string site) =>
            site is SidonSurface.SiteId or EuropaDive.SiteId ||
            DepartEarthByShip?.Invoke(Player.transform) == true;

        void TravelFromHub(FreeRoamSession session, string site)
        {
            if (!session || DirectTravelBlock(site) != null) return;
            if ((site is MarsInvasion.EarthDistrictSite or MarsInvasion.CarrierSite or MarsInvasion.MoonSite) &&
                DepartEarthByShip?.Invoke(Player.transform) != true)
            {
                if (!MarsInvasion.FastFlight(Player, site))
                    session.Notify("Unable to start the flight from this location.");
                return;
            }
            if (UsesShipRoute(site))
            {
                MarsInvasion.EndWalkableFlightForFastTravel(Player);
                if (StartSurfaceShipRoute?.Invoke(Player.transform, site) != true)
                    session.Notify("The ship could not start this route.");
                return;
            }
            Vector3 arrival;
            string name;
            switch (site)
            {
                case "khepri-outpost":
                    if (!OrbitalStationHub.Ensure(true)) { session.Notify("The mining station is unavailable."); return; }
                    arrival = OrbitalStationHub.MiningDock + new Vector3(0f, .25f, 35f);
                    name = "Khepri Mining Outpost";
                    break;
                case OrbitalStationHub.SiteId:
                    if (!OrbitalStationHub.Ensure()) { session.Notify("The orbital station is unavailable."); return; }
                    arrival = OrbitalStationHub.Dock + Vector3.up * .25f;
                    name = "Orbital Station";
                    break;
                default:
                    int index = site == "meridian" ? 0 : 1;
                    var stop = MarsStops[index];
                    Physics.SyncTransforms();
                    if (!TryMarsGround(stop.Point, out arrival))
                    {
                        session.Notify("No safe arrival point at " + stop.Name + ".");
                        return;
                    }
                    name = stop.Name + " · Mars";
                    break;
            }

            MarsInvasion.EndWalkableFlightForFastTravel(Player);
            session.TravelOnMars(arrival, Quaternion.Euler(0f, 90f, 0f));
            destination = null;
            trackIncursion = trackMission = false;
            routeRefresh = 0f;
            routePoints = null;
            mapCenter = new Vector2(arrival.x, arrival.z);
            session.Notify("Arrived at " + name);
            session.SaveNow();
        }
        float starZoom = 1f, starTargetZoom = 1f, starYaw, starPitch = 51f, starNextRender;
        int starBody, starSite = -1, starOpenedFrame;
        Vector2 starList;
        string starStatus;
        GUIStyle starTitle;
        bool starDrag;
        Vector2 starPointer;

        public bool ShipNavigationOpen => page == Page.StarMap;

        public bool OpenShipNavigation(MonoBehaviour owner, Func<bool> ready, string currentPort, bool inOrbit,
            string plotted, Func<string, string> siteBlock, Action<string> plot, Action<string> confirm, bool fromHub = false)
        {
                        if (!owner || ready == null || !ready() || (page != Page.Closed && !(fromHub && page == Page.Hub)) ||
                (!ownsPause && Time.timeScale <= 0f) ||
                DialogueCloseUp.IsActive || PhotoMode.CapturesInput || HomeCompanionComputer.CapturesInput ||
                Social.SocialWorld.CapturesInput || MarsInvasion.CapturesInput || HomeArcade.IsActive ||
                HomePoolGame.IsAnyActive || LeisureVenue.IsActive) return false;
            starCatalog ??= StarMapCatalog.Load();
            if (starCatalog == null) return false;
            if (starView == null)
            {
                var shader = Resources.Load<Shader>("MarsTravel/VesperStarMap");
                if (!shader || !shader.isSupported) return false;
                starView = new StarMapView(starCatalog, shader);
            }

            starFromHub = fromHub;
            starOwner = owner;
            starReady = ready;
            starSiteBlock = siteBlock;
            starPlot = plot;
            starConfirm = confirm;
            starPort = currentPort;
            starOrbit = inOrbit;
            starRoute = starCatalog.FindSite(plotted)?.id;
            starStatus = null;
            starDrag = false;
            starNextRender = 0f;
            starOpenedFrame = Time.frameCount;
            string desiredSite = starRoute ?? currentPort;
            int matched = Array.FindIndex(starCatalog.sites, site => site.id == desiredSite);
            string bodyId=matched>=0 ? starCatalog.sites[matched].body : "mars";
            SelectStarBody(Mathf.Max(0,Array.FindIndex(starCatalog.bodies,body=>body.id==bodyId)),true);
            if (matched >= 0) starSite = matched;
            SetPage(Page.StarMap);
            RenderStarMap();
            return true;
        }

        public void CloseShipNavigation(MonoBehaviour owner)
        {
            if (ShipNavigationOpen && starOwner == owner) SetPage(Page.Closed);
        }

        void ClearShipNavigation()
        {
            starOwner = null;
            starFromHub = false;
            starReady = null;
            starSiteBlock = null;
            starPlot = null;
            starConfirm = null;
            starDrag = false;
        }

        void TickStarMap()
        {
            if (Time.frameCount == starOpenedFrame) return;
            if (!starOwner || starReady == null || !starReady() || PhotoMode.CapturesInput ||
                MarsInvasion.CapturesInput)
            {
                SetPage(Page.Closed);
                return;
            }
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (keyboard?.escapeKey.wasPressedThisFrame == true || (!starFromHub && keyboard?.nKey.wasPressedThisFrame == true) ||
                pad?.buttonEast.wasPressedThisFrame == true || (starFromHub
                    ? unifiedInput && unifiedInput.Pressed(UnifiedControl.Hub) : pad?.selectButton.wasPressedThisFrame == true))
            {
                SetPage(starFromHub ? Page.Hub : Page.Closed);
                return;
            }
            int count = starCatalog.bodies.Length;
            if (keyboard?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true)
                SelectStarBody((starBody + count - 1) % count, true);
            if (keyboard?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true)
                SelectStarBody((starBody + 1) % count, true);
            if (keyboard?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true)
                StepStarSite(-1);
            if (keyboard?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true)
                StepStarSite(1);
            if (keyboard?.equalsKey.wasPressedThisFrame == true || pad?.rightShoulder.wasPressedThisFrame == true)
                ZoomStarMap(1);
            if (keyboard?.minusKey.wasPressedThisFrame == true || pad?.leftShoulder.wasPressedThisFrame == true)
                ZoomStarMap(-1);
            if (keyboard?.deleteKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true)
                ClearStarCourse();
            if (keyboard?.enterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
                ActivateStarSite();
            if (!ShipNavigationOpen) return;
            Vector2 steer = pad == null ? Vector2.zero : pad.rightStick.ReadValue();
            if (keyboard?.aKey.isPressed == true) steer.x -= 1f;
            if (keyboard?.dKey.isPressed == true) steer.x += 1f;
            if (keyboard?.wKey.isPressed == true) steer.y += 1f;
            if (keyboard?.sKey.isPressed == true) steer.y -= 1f;
            RotateStarMap(steer * (75f * Time.unscaledDeltaTime));
            if (Time.unscaledTime < starNextRender) return;
            starNextRender = Time.unscaledTime + 1f / 30f;
            RenderStarMap();
        }

        void RenderStarMap()
        {
            starZoom = Mathf.Lerp(starZoom, starTargetZoom, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
            starView.Render(Time.unscaledTime, Quaternion.Euler(starPitch, starYaw, 0f), starZoom, starBody, starRoute,
                starCatalog.FindSite(starPort)?.body??"mars");
        }

        void RotateStarMap(Vector2 movement)
        {
            starYaw = Mathf.Repeat(starYaw + movement.x, 360f);
            starPitch = Mathf.Clamp(starPitch + movement.y, 18f, 82f);
        }

        void ZoomStarMap(float step) => starTargetZoom = Mathf.Clamp(starTargetZoom * Mathf.Pow(1.25f, step), .88f, 6f);

        void SelectStarBody(int index, bool reveal)
        {
            starBody = index;
            string id = starCatalog.bodies[index].id;
            if (starSite < 0 || starSite >= starCatalog.sites.Length || starCatalog.sites[starSite].body != id)
                starSite = Array.FindIndex(starCatalog.sites, candidate => candidate.body == id);
            if (reveal)
            {
                const float rowHeight = 26f;
                float listHeight = starSite >= 0 ? 133f : 271f;
                starList.y = Mathf.Clamp(starList.y, Mathf.Max(0f, (index + 1) * rowHeight - listHeight), index * rowHeight);
            }
            starStatus = null;
            InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
        }

        void StepStarSite(int step)
        {
            string id = starCatalog.bodies[starBody].id;
            int count = starCatalog.sites.Length;
            if (starSite < 0 || count < 2) return;
            for (int i = 1; i < count; i++)
            {
                int next = (starSite + step * i + count) % count;
                if (starCatalog.sites[next].body != id) continue;
                SelectStarSite(next);
                return;
            }
        }

        void SelectStarSite(int index)
        {
            starSite = index;
            starStatus = null;
            InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
        }

        void ActivateStarSite()
        {
            if (starSite < 0 || starSiteBlock == null) return;
            var site = starCatalog.sites[starSite];
            starStatus = starSiteBlock(site.id);
            if (starStatus != null) return;
            if (starFromHub || starRoute == site.id)
            {
                var confirm = starConfirm;
                SetPage(Page.Closed);
                InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
                confirm?.Invoke(site.id);
                return;
            }

            starRoute = site.id;
            starPlot?.Invoke(site.id);
            InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
        }

        void ClearStarCourse()
        {
            if (string.IsNullOrEmpty(starRoute)) return;
            starRoute = null;
            starStatus = null;
            starPlot?.Invoke(null);
            InterfaceAudio.Play(InterfaceAudio.Cue.Navigate);
        }

        GUIStyle starSmall;

        void DrawStarMap()
        {
            var viewport = new Rect(24f, 98f, 600f, 480f);
            starSmall ??= new GUIStyle(body) { fontSize = 17, wordWrap = true };
            DrawStarMapInput(viewport);
            GUI.DrawTexture(viewport, starView.Image);
            DrawStarMapLabels(viewport);
            var target = MissionTarget(out var missionName, out var objective);
            string routeName = starCatalog.FindSite(starRoute)?.name;
            var port=starCatalog.FindSite(starPort);
            string origin=starCatalog.FindBody(port?.body??"mars")?.name??"Mars";
            GUI.Label(new Rect(35, 60, 790, 31),
                "VESPER-9   /   " + (starOrbit ? origin+" orbit" : port?.name??origin) +
                (routeName == null ? "" : "   /   Course " + routeName), body);
            if (target) GUI.Label(new Rect(34, 582, 594, 34), missionName + " · " + objective, starSmall);
            else GUI.Label(new Rect(34, 584, 594, 24), "Drag / right stick / WASD orbit · Scroll / LB / RB zoom", starSmall);
            GUI.Label(new Rect(34, 614, 594, 24), "← → / D-pad: body   ·   ↑ ↓: landing   ·   Enter / A: action", starSmall);
            if (starRoute != null && GUI.Button(new Rect(810, 60, 166, 31), "Clear course", button)) ClearStarCourse();

            // One column, stacked by measured height so text never overlaps.
            FillMap(new Rect(642, 98, 334, 542), new Color(.039f, .074f, .110f));
            var entry = starCatalog.bodies[starBody];
            starTitle ??= new GUIStyle(title) { fontSize = 24, wordWrap = true };
            GUI.Label(new Rect(656, 102, 228, 40), entry.name, starTitle);
            int count = starCatalog.bodies.Length;
            if (GUI.Button(new Rect(890, 107, 36, 30), "<", button)) SelectStarBody((starBody + count - 1) % count, false);
            if (GUI.Button(new Rect(930, 107, 36, 30), ">", button)) SelectStarBody((starBody + 1) % count, false);
            entry = starCatalog.bodies[starBody];

            Color oldColor = GUI.color;
            GUI.color = entry.status switch
            {
                "Available" => RouteInk,
                "Locked" => MissionInk,
                "Undiscovered" => new Color(.83f, .76f, 1f),
                _ => new Color(.66f, .74f, .88f)
            };
            GUI.Label(new Rect(658, 142, 304, 24), entry.kind + "  ·  " + entry.status, starSmall);
            GUI.color = oldColor;

            float at = 170f;
            void Paragraph(string text)
            {
                if (string.IsNullOrEmpty(text)) return;
                float height = Mathf.Min(starSmall.CalcHeight(new GUIContent(text), 304f), Mathf.Max(0f, 636f - at));
                GUI.Label(new Rect(658f, at, 304f, height), text, starSmall);
                at += height + 8f;
            }
            Paragraph(entry.description);
            Paragraph(entry.environment);

            for (int i = 0; i < starCatalog.sites.Length; i++)
            {
                var site = starCatalog.sites[i];
                if (site.body != entry.id) continue;
                if (GUI.Button(new Rect(657f, at, 303f, 29f), site.name + (site.id == starPort && !starOrbit ? (starFromHub ? " · current" : " · docked") : ""),
                    i == starSite ? selected : button)) SelectStarSite(i);
                at += 31f;
            }

            if (starSite >= 0)
            {
                var site = starCatalog.sites[starSite];
                string block = starSiteBlock?.Invoke(site.id);
                bool oldEnabled = GUI.enabled;
                GUI.enabled = oldEnabled && block == null;
                if (GUI.Button(new Rect(657f, at + 6f, 303f, 33f),
                    starFromHub ? "Travel to " + site.name : starRoute == site.id ? "Confirm flight" : "Plot course", selected)) ActivateStarSite();
                GUI.enabled = oldEnabled;
                if (!ShipNavigationOpen) return;
                at += 46f;
                Paragraph(starStatus ?? block ?? site.description);
            }
            else
                Paragraph("No playable landing corridor is registered.");
        }

        void DrawStarMapLabels(Rect viewport)
        {
            if (Event.current.type != EventType.Repaint) return;
            var placed = new System.Collections.Generic.List<Rect>();
            for (int i = 0; i < starCatalog.bodies.Length; i++)
            {
                var item = starCatalog.bodies[i];
                if (i != starBody && item.kind != "Planet" && item.kind != "Gas giant" && item.kind != "Ice giant" &&
                    !(starZoom > 2f && item.parent == starCatalog.bodies[starBody].id)) continue;
                Vector2 point = starView.ScreenPoint(i, viewport);
                if (!viewport.Contains(point)) continue;
                FillMap(new Rect(point.x + 6, point.y - 17, 3, 12), i == starBody ? RouteInk : MapInk);
                var label = new Rect(point.x + 12, point.y - 27, Mathf.Min(body.CalcSize(new GUIContent(item.name)).x + 4f, viewport.xMax - point.x), 28);
                // Move a label down until it no longer covers one already drawn.
                for (int tries = 0; tries < 6 && placed.Exists(other => other.Overlaps(label)); tries++) label.y += 24f;
                placed.Add(label);
                GUI.Label(label, item.name, body);
            }
            int mars = Array.FindIndex(starCatalog.bodies, body => body.id == "mars");
            if (mars < 0) return;
            var marker = starView.ScreenPoint(mars, viewport) + new Vector2(12, 16);
            if (viewport.Contains(marker))
            {
                FillMap(new Rect(marker.x, marker.y, 5, 5), RouteInk);
                GUI.Label(new Rect(marker.x + 8, marker.y - 7, 156, 28), "Vesper-9", body);
            }
        }

        void DrawStarMapInput(Rect viewport)
        {
            var input = Event.current;
            if (input.type == EventType.ScrollWheel && viewport.Contains(input.mousePosition))
            {
                ZoomStarMap(-input.delta.y * .35f);
                input.Use();
            }
            else if (input.type == EventType.MouseDown && input.button == 0 && viewport.Contains(input.mousePosition))
            {
                starDrag = true;
                starPointer = input.mousePosition;
                input.Use();
            }
            else if (input.type == EventType.MouseDrag && input.button == 0 && starDrag)
            {
                RotateStarMap(new Vector2(input.delta.x, -input.delta.y) * .38f);
                input.Use();
            }
            else if (input.type == EventType.MouseUp && input.button == 0 && starDrag)
            {
                starDrag = false;
                if ((input.mousePosition - starPointer).sqrMagnitude < 16f && viewport.Contains(input.mousePosition))
                {
                    int bodyIndex = starView.Pick(input.mousePosition, viewport);
                    if (bodyIndex >= 0) SelectStarBody(bodyIndex, true);
                }
                input.Use();
            }
        }
    }
}
