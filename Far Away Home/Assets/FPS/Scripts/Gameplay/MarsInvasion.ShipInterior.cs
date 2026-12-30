using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        const string ShipScenePath = "Assets/ShipInterior.unity";
        AsyncOperation shipInteriorLoad;
        CarrierAmbientMusic carrierMusic;
        Scene shipInteriorScene, spaceFlightScene;
        Transform shipHelm, shipNavigation, shipOperationsNavigation, shuttleBoarding;
        Vector3 shipReturnPosition;
        Quaternion shipReturnRotation;
        bool aboardShip, airlockEntryQueued;
        internal static bool HideMarsTravelHud => streetDirector && streetDirector.freeInSpace;
        CarrierFitness carrierFitness;
        CarrierLeisure carrierLeisure;
        float shipPreviousFarClip;
        int shipPreviousCullingMask;
        CameraClearFlags shipPreviousClearFlags;
        Color shipPreviousBackground;
        Renderer marsLaunchPad;
        float nextLaunchPadSearch, padLaunchStarted = -1f;
        Vector3 padLaunchOrigin;
        Quaternion padLaunchFacing;

        bool AtMarsLaunchPad()
        {
            if (mission || phase != Phase.Patrol || group || CapturesInput || !player || player.IsDead ||
                !player.isActiveAndEnabled || player.IsSwimming || player.PickupSeat) return false;
            if (!marsLaunchPad && Time.unscaledTime >= nextLaunchPadSearch)
            {
                nextLaunchPadSearch = Time.unscaledTime + 2f;
                var pad = GameObject.Find("Spaceport 2");
                if (pad) pad.TryGetComponent(out marsLaunchPad);
            }
            if (!marsLaunchPad) return false;
            var bounds = marsLaunchPad.bounds;
            var at = player.transform.position;
            return Mathf.Abs(at.x - bounds.center.x) <= bounds.extents.x - 2f &&
                Mathf.Abs(at.z - bounds.center.z) <= bounds.extents.z - 2f &&
                Mathf.Abs(at.y - bounds.max.y) <= 3f;
        }

        bool TickMarsLaunchBoarding()
        {
            return Time.timeScale > 0f && !PhotoMode.IsActive && !FieldTerminal.CapturesInput &&
                (Keyboard.current?.iKey.wasPressedThisFrame == true || Gamepad.current?.buttonNorth.wasPressedThisFrame == true) &&
                AtMarsLaunchPad() && TryCallFreeJet();
        }

        void StartMarsPadLaunch()
        {
            var pad = marsLaunchPad.bounds;
            padLaunchOrigin = new Vector3(pad.center.x, pad.max.y + 2.8f, pad.center.z);
            padLaunchFacing = Quaternion.identity;
            padLaunchStarted = Time.unscaledTime;
            freeJet.SetPositionAndRotation(padLaunchOrigin, padLaunchFacing);
            TickMarsPadLaunch();
        }

        void TickMarsPadLaunch()
        {
            if (Time.timeScale <= 0f || PhotoMode.IsActive) return;
            float t = Mathf.Clamp01((Time.unscaledTime - padLaunchStarted) / 4.5f);
            var position = padLaunchOrigin + Vector3.up * (130f * t) + Vector3.forward * (155f * t * t);
            freeJet.SetPositionAndRotation(position, padLaunchFacing * Quaternion.Euler(-22f * t, 0f, 0f));
            var cameraOffset = new Vector3(15f, 7f, -23f);
            cinema.transform.SetPositionAndRotation(position + cameraOffset, Quaternion.LookRotation(-cameraOffset));
            if (freeJet.TryGetComponent<FreeJetThrusters>(out var exhaust)) exhaust.Throttle = .25f + .5f * t;
            if (t < 1f) return;
            freeJetYaw = 0f;
            freeJetPitch = -22f;
            freeJetSpeed = 55f;
            freeJetStart = Time.unscaledTime;
            padLaunchStarted = -1f;
        }

        bool TickShipInterior(Keyboard keys, Gamepad pad)
        {
            bool controlsAvailable = Time.timeScale > 0f && !PhotoMode.IsActive && !FieldTerminal.CapturesInput &&
                !HomeArcade.IsActive && !HomePoolGame.IsAnyActive && !CarrierSuiteConversation.CapturesInput;
            bool toggle = controlsAvailable &&
                (keys?.iKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true);
            if (shipInteriorLoad != null || TickCarrierShuttle()) return true;
            if (TickCarrierLanding(keys, pad, controlsAvailable)) return true;
            if (carrierPiloting) return TickCarrierPilot(keys, pad, controlsAvailable);
            if (shuttleOnDeck)
            {
                if (player.transform.position.y < hangarArrival.position.y - 5f)
                    GetComponent<FreeRoamSession>()?.TravelOnMars(hangarArrival.position, carrierShuttleDeck.rotation);
                bool interact = controlsAvailable && (keys?.eKey.wasPressedThisFrame == true ||
                    pad?.buttonSouth.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true);
                bool nearAirlock = NearHangarAirlock();
                if (interact && nearAirlock) airlockEntryQueued = true;
                if (!nearAirlock) airlockEntryQueued = false;
                TickHangarAirlock(nearAirlock);
                if (airlockEntryQueued && hatchOpening >= .96f)
                {
                    airlockEntryQueued = false;
                    OpenShipInterior();
                }
                else if (toggle && !nearAirlock && NearParkedShuttle())
                {
                    LeaveShipInterior();
                    BeginCarrierUndocking();
                }
                return true;
            }
            if (aboardShip)
            {
                bool returnToVoss = controlsAvailable && CarrierVisitStage && AtShipStation(shipHelm) &&
                    (keys?.rKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true);
                if (returnToVoss)
                {
                    EndFreeJet();
                    if (!player.IsDead)
                        PlaceShadowsCompanion(Ground(player.transform.position + player.transform.right * 2f), player.transform.forward);
                    return true;
                }
                if (player.transform.position.y < shipHelm.position.y - 6f)
                    GetComponent<FreeRoamSession>()?.TravelOnMars(shipHelm.position, shipHelm.rotation);
                bool goToHangar = controlsAvailable && (keys?.eKey.wasPressedThisFrame == true ||
                    pad?.buttonSouth.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true);
                if (goToHangar && AtShipStation(shuttleBoarding))
                {
                    if (carrierLanded) DisembarkLandedCarrier();
                    else if (freeInSpace && lunarPhase == LunarPhase.None)
                    {
                        if (carrierHangarReady) ReturnToHangar();
                        else
                        {
                            if (carrierHangarBuild == null && EnsureTravelCarrier()) carrierHangarBuild = StartCoroutine(BuildCarrierHangar());
                            GetComponent<FreeRoamSession>()?.Notify("Preparing the shuttle bay. Try again when ready.");
                        }
                    }
                    else GetComponent<FreeRoamSession>()?.Notify("Return to orbit before using the shuttle bay.");
                }
                else if (toggle && AtShipStation(shipHelm))
                {
                    BeginCarrierPilot();
                }
                else if (controlsAvailable && (AtShipStation(shipNavigation) || AtShipStation(shipOperationsNavigation)) &&
                    (keys?.eKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true) &&
                    freeOrbit && freeOrbit.TryGetComponent<PlanetaryNavigation>(out var nav))
                {
                    nav.RequestSurfaceLanding(PlanetaryNavigation.Arrival.Earth, false);
                    GetComponent<FreeRoamSession>()?.Notify("Earth approach armed. Return to the helm to resume flight.");
                }
                return true;
            }
            if (!toggle || !freeInSpace || !freeOrbit || lunarPhase != LunarPhase.None) return false;
            if (freeOrbit.TryGetComponent<PlanetaryNavigation>(out var guidance) &&
                guidance.NearbySurface(freeJet.position) != PlanetaryNavigation.Arrival.None) return false;
            return BeginCarrierDocking();
        }

        bool NearHangarAirlock()
        {
            if (!hangarAirlock) return false;
            var at = hangarAirlock.InverseTransformPoint(player.transform.position);
            return Mathf.Abs(at.x) <= 3.6f && Mathf.Abs(at.z) <= 4.7f && Mathf.Abs(at.y) <= 2f;
        }

        bool NearParkedShuttle()
        {
            if (AtShipStation(hangarArrival)) return true;
            if (!parkedShuttleCollider || !parkedShuttleCollider.enabled) return false;
            var at = player.transform.position;
            return (parkedShuttleCollider.ClosestPoint(at) - at).sqrMagnitude <= 25f;
        }

        bool AtShipStation(Transform station) => station &&
            (player.transform.position - station.position).sqrMagnitude <= 6.25f;

        void OpenShipInterior()
        {
            var session = GetComponent<FreeRoamSession>();
            if (!session || SceneUtility.GetBuildIndexByScenePath(ShipScenePath) < 0 ||
                SceneManager.GetSceneByPath(ShipScenePath).isLoaded)
            {
                session?.Notify("Ship interior unavailable.");
                return;
            }

            var jet = freeJet;
            var load = SceneManager.LoadSceneAsync(ShipScenePath, LoadSceneMode.Additive);
            if (load == null) return;
            shipInteriorLoad = load;
            load.completed += _ =>
            {
                shipInteriorLoad = null;
                var interior = SceneManager.GetSceneByPath(ShipScenePath);
                if (!interior.IsValid() || !interior.isLoaded) return;
                if (!this || !isActiveAndEnabled || !jet || jet != freeJet || !player || player.IsDead || !session)
                {
                    SceneManager.UnloadSceneAsync(interior);
                    return;
                }

                var root = System.Array.Find(interior.GetRootGameObjects(), item => item.name == "Ship Interior");
                shipHelm = root ? root.transform.Find("Helm") : null;
                shipNavigation = root ? root.transform.Find("Navigation") : null;
                shipOperationsNavigation = root ? root.transform.Find("Operations Navigation") : null;
                shuttleBoarding = root ? root.transform.Find("Shuttle Boarding") : null;
                if (!shipHelm || !shipNavigation || !cinema || !player.PlayerCamera)
                {
                    SceneManager.UnloadSceneAsync(interior);
                    session.Notify("Ship interior is missing the helm or navigation station.");
                    return;
                }

                commandDeck = CarrierCommandDeck.Install(root.transform);
                CarrierSharedShower.Install(root.transform);
                CarrierChartHolograms.Install(root.transform);
                shipInteriorScene = interior;
                carrierMusic = CarrierAmbientMusic.Install(root.transform, this);
                shuttleOnDeck = false;
                airlockEntryQueued = false;
                aboardShip = true;
                PhotoMode.CloseForCinematic();
                BringCarrierCrew(root.transform, shipReturnPosition);
                CarrierCrewContact.BoardAll(transform, root.transform, player);
                var chamber = root.transform.Find("Boarding Airlock/Inbound arrival");
                var entry = chamber ? chamber : shuttleBoarding ? shuttleBoarding : shipHelm;
                session.TravelOnMars(entry.position, entry.rotation);
                player.ResetEarthGrounding();
                ShipPosterCollection.Ensure(player, session).Board(root.transform);
                CarrierRecreation.InstallOnShip(root.transform, player);
                var fitnessRoom = root.transform.Find("Fitness");
                if (fitnessRoom)
                {
                    carrierFitness = fitnessRoom.gameObject.AddComponent<CarrierFitness>();
                    carrierFitness.Install(player);
                }
                carrierLeisure = root.AddComponent<CarrierLeisure>();
                carrierLeisure.Install(root.transform, player);
                if (TryGetIndependentMaxime(out var independent))
                    carrierLeisure.StartLeisure(independent);
                var engineering = root.transform.Find("Engineering Lab");
                if (engineering) engineering.gameObject.AddComponent<CarrierHangarService>().InstallEngineering();
                int aboard = carrierCrew.Count + 1;
                foreach (var ally in FindObjectsByType<MainHubFemaleSoldierCompanion>())
                    if (ally && MaximeVoice.IsMaxime(ally) && (ally.transform.position - entry.position).sqrMagnitude < 64f)
                    {
                        aboard++;
                        break;
                    }
                root.AddComponent<CarrierTelemetry>().Install(aboard);
                var operations = root.transform.Find("Operations Hub");
                var hum = SciFiSoundBank.Get(SciFiSoundBank.Cue.ShipHum);
                if (operations && hum)
                {
                    var ambience = SciFiSoundBank.Emitter(operations.gameObject, 4f, 35f);
                    ambience.clip = hum;
                    ambience.loop = true;
                    ambience.volume = .19f;
                    ambience.Play();
                }
                root.AddComponent<CarrierViewport>().Connect(player.PlayerCamera);
            };
        }

        internal static bool ShipPhotoAvailable => CarrierViewport.Active ||
            (streetDirector && (streetDirector.aboardShip || streetDirector.carrierPiloting ||
                streetDirector.shuttleOnDeck || streetDirector.carrierSurfaceWalk));

        void SetShipWalkView(bool walking)
        {
            if (cinema)
            {
                cinema.enabled = !walking;
                if (walking) PhotoMode.EndMounted(cinema);
                else if (carrierPiloting) PhotoMode.BeginMounted(cinema, player);
                if (cinema.TryGetComponent<AudioListener>(out var listener)) listener.enabled = !walking;
            }
            if (player && player.PlayerCamera)
            {
                var view = player.PlayerCamera;
                if (walking)
                {
                    shipPreviousFarClip = view.farClipPlane;
                    shipPreviousCullingMask = view.cullingMask;
                    view.cullingMask |= 1 << OrbitalLayer;
                    shipPreviousClearFlags = view.clearFlags;
                    shipPreviousBackground = view.backgroundColor;
                    view.farClipPlane = Mathf.Max(400f, shipPreviousFarClip);
                    view.clearFlags = aboardShip ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                    view.backgroundColor = new Color(.003f, .006f, .015f);
                }
                else
                {
                    view.farClipPlane = shipPreviousFarClip;
                    view.cullingMask = shipPreviousCullingMask;
                    view.clearFlags = shipPreviousClearFlags;
                    view.backgroundColor = shipPreviousBackground;
                }
                view.enabled = walking && playerViewEnabled;
            }
            if (playerListener) playerListener.enabled = walking && listenerEnabled;
            if (screenCanvases != null)
                foreach (var canvas in screenCanvases) if (canvas) canvas.enabled = walking;
            if (player && player.TryGetComponent<PlayerInputHandler>(out var input)) input.RequireFireRelease();
            CapturesInput = !walking;
        }

        void LeaveShipInterior()
        {
            if (!aboardShip && !shuttleOnDeck && !carrierSurfaceWalk) return;
            ReleaseCarrierPilot();
            shuttleOnDeck = false;
            airlockEntryQueued = false;
            aboardShip = false;
            if (carrierFitness) carrierFitness.Release();
            ReturnCarrierCrew();
            if (player && !player.IsDead && GetComponent<FreeRoamSession>() is { } session)
                session.TravelOnMars(shipReturnPosition, shipReturnRotation);
            SetShipWalkView(false);
            UnloadShipInterior();
        }

        void ReturnToHangar()
        {
            var session = GetComponent<FreeRoamSession>();
            if (!session || !hangarAirlock) return;
            bool returningFromHelm = pilotedHull;
            ReleaseCarrierPilot();
            if (returningFromHelm && carrierShuttleDeck && freeJet)
            {
                freeJet.SetPositionAndRotation(carrierShuttleDeck.TransformPoint(new Vector3(0f, shuttleTouchdownHeight, 0f)), carrierShuttleDeck.rotation);
                if (parkedShuttleCollider) parkedShuttleCollider.enabled = true;
                if (hangarService) hangarService.SetShuttleParked(true, freeJet);
            }
            aboardShip = false;
            shuttleOnDeck = true;
            if (carrierFitness) carrierFitness.Release();
            ReturnCarrierCrew();
            session.TravelOnMars(hangarAirlock.position - carrierShuttleDeck.forward * 1.8f, carrierShuttleDeck.rotation);
            player.ResetEarthGrounding();
            UnloadShipInterior();
        }

        void UnloadShipInterior()
        {
            if (carrierMusic) carrierMusic.enabled = false;
            carrierMusic = null;
            CarrierCrewContact.LeaveAll(transform, shipReturnPosition);
            if (carrierLeisure) carrierLeisure.Release(stow: true);
            carrierLeisure = null;
            if (shipInteriorScene.IsValid() && shipInteriorScene.isLoaded)
                SceneManager.UnloadSceneAsync(shipInteriorScene);
            shipInteriorScene = default;
            shipHelm = shipNavigation = shipOperationsNavigation = shuttleBoarding = null;
            commandDeck = null;
        }

        bool DrawShipInterior()
        {
            if (carrierPiloting) return false;
            if (!aboardShip && !shuttleOnDeck && shipInteriorLoad == null && !shuttleDocking && !shuttleLaunching) return false;
            if (CarrierSuiteAccess.CapturesInput || CarrierSuiteConversation.CapturesInput || CarrierSuiteShower.CapturesInput) return true;
            string message = shuttleDocking || shuttleLaunching
                ? $"CARRIER FLIGHT DECK   ·   {CarrierFlightStatus()}" : "Loading ship interior…";
            if (aboardShip)
            {
                if (AtShipStation(shuttleBoarding)) message = carrierLanded ? "AIRLOCK   ·   E / A / X disembark at spaceport" : "SHUTTLE BAY   ·   E / A / X to return to hangar";
                else if (AtShipStation(shipHelm)) message = CarrierVisitStage
                    ? "HELM   ·   I / Y fly carrier   |   R / D-pad Right return to outpost"
                    : "HELM   ·   I / Y to sit and pilot the carrier";
                else if ((AtShipStation(shipNavigation) || AtShipStation(shipOperationsNavigation))) message = "NAVIGATION   ·   E / A to arm Earth approach";
                else message = "CARRIER   ·   Forward to crew quarters and bridge";
            }
            if (shuttleOnDeck && shipInteriorLoad == null)
                message = NearHangarAirlock()
                    ? airlockEntryQueued ? "AIRLOCK   ·   Opening hatch…" : "AIRLOCK   ·   E / A / X to enter carrier"
                    : NearParkedShuttle() ? "SHUTTLE   ·   I / Y to launch into space"
                    : "HANGAR   ·   Follow the starboard lights to the carrier airlock";
            float fade = CarrierCutFade();
            if (fade > 0f)
            {
                Color previous = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, fade);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = previous;
            }
            ReadableGameText.DrawNotice(message, .90f);
            return true;
        }

        void ReleaseSpaceFlightScene()
        {
            ReleaseCarrierHangar();
            if (spaceFlightScene.IsValid() && spaceFlightScene.isLoaded)
                SceneManager.UnloadSceneAsync(spaceFlightScene);
            spaceFlightScene = default;
            shuttleDocking = shuttleLaunching = shuttleOnDeck = false;
            travelCarrier = carrierShuttleDeck = null;
        }
    }
}
