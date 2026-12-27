using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        bool carrierLanding, carrierLanded, carrierLaunching, carrierSurfaceWalk;
        float carrierLandingTime, carrierPadY, carrierApproachDuration;
        Vector3 carrierLandingStart, carrierTouchdown, carrierBoardingPoint;
        Quaternion carrierLandingRotation, carrierLandingInitial;
        CarrierLandingExhaust carrierExhaust;
        CarrierApproachPath carrierApproach;
        BoxCollider carrierSurfaceHull;

        internal static Renderer MeridianDeck()
        {
            var port = GameObject.Find("Spaceport 2");
            var deck = port ? port.GetComponent<Renderer>() : null;
            float best = float.PositiveInfinity;
            foreach (var collider in FindObjectsByType<BoxCollider>())
            {
                if (!collider.enabled || collider.name != "Vesper landing deck" ||
                    !collider.TryGetComponent<Renderer>(out var surface) || !surface.enabled) continue;
                if (!port && !collider.transform.parent.name.Contains("Meridian")) continue;
                float distance = port ? (collider.transform.position-port.transform.position).sqrMagnitude : 0;
                if (distance >= best) continue;
                best = distance;
                deck = surface;
            }
            return deck && deck.enabled ? deck : null;
        }

        bool BeginCarrierLanding()
        {
            if (!pilotedHull || !freeJet || carrierLanding || carrierLanded) return false;
            Bounds pad;
            bool mars = !freeInSpace && lunarPhase == LunarPhase.None;
            if (mars)
            {
                var padRenderer = MeridianDeck();
                if (!padRenderer || !padRenderer.enabled)
                {
                    GetComponent<FreeRoamSession>()?.Notify("Mars spaceport landing pad unavailable.");
                    return false;
                }
                pad = padRenderer.bounds;
                EnsureMarsPadFoundation(padRenderer);
            }
            else if (LandingOnEarth && earthLandingDeck) pad = earthLandingDeck.bounds;
            else if (landingBody == PlanetaryNavigation.Arrival.Moon && lunarRoot)
            {
                var runway = lunarRoot.transform.Find("Landing strip");
                var floor = lunarRoot.transform.Find("Crater floor");
                if (!runway || !floor) return false;
                // The carrier uses the full spaceport apron, with a walkable surface underneath.
                var runwayCollider = runway.GetComponent<Collider>();
                if (!runwayCollider) runwayCollider = runway.gameObject.AddComponent<BoxCollider>();
                runwayCollider.enabled = true;
                var floorCollider = floor.GetComponent<Collider>();
                if (!floorCollider) floorCollider = floor.gameObject.AddComponent<BoxCollider>();
                floorCollider.enabled = true;
                runway.localScale = new Vector3(56f,.2f,185f);
                pad = runway.GetComponent<Renderer>().bounds;
            }
            else return false;

            carrierLandingInitial = freeJet.rotation;
            freeJet.rotation = Quaternion.Euler(0f, freeJet.eulerAngles.y, 0f);
            Bounds hull = CarrierWorldBounds();
            float clearance = freeJet.position.y - hull.min.y;
            freeJet.rotation = carrierLandingInitial;
            carrierPadY = pad.max.y;
            carrierTouchdown = new Vector3(pad.center.x, carrierPadY + clearance + .12f, pad.center.z);
            if (landingBody == PlanetaryNavigation.Arrival.Moon) carrierTouchdown.z = LunarTouchdown.z;
            carrierLandingStart = freeJet.position;
            carrierApproach = new CarrierApproachPath(carrierLandingStart, freeJet.forward, carrierTouchdown + Vector3.up * 62f);
            carrierLandingRotation = Quaternion.LookRotation(carrierApproach.ArrivalHeading, Vector3.up);
            carrierApproachDuration = Mathf.Clamp(carrierApproach.Length / 65f, 7f, 35f);
            carrierLandingTime = 0f;
            carrierLanding = true;
            SetCarrierCockpit(false);
            CreateCarrierLandingVapor();
            SetFreeFlightAudio(SciFiSoundBank.Get(SciFiSoundBank.Cue.Landing), .53f, false, .6f);
            return true;
        }

        Bounds CarrierWorldBounds()
        {
            Bounds bounds = new Bounds(freeJet.position, Vector3.one);
            bool found = false;
            foreach (var renderer in pilotedHull.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled) continue;
                if (found) bounds.Encapsulate(renderer.bounds);
                else { bounds = renderer.bounds; found = true; }
            }
            return bounds;
        }

        void CreateCarrierLandingVapor()
        {
            if (carrierExhaust) carrierExhaust.Finish();
            var effects = new GameObject("Carrier vertical landing exhaust");
            effects.layer = freeJet.gameObject.layer;
            effects.transform.SetParent(freeJet, false);
            Vector3 scale=freeJet.lossyScale;
            effects.transform.localScale=new Vector3(1f/Mathf.Max(.001f,Mathf.Abs(scale.x)),1f/Mathf.Max(.001f,Mathf.Abs(scale.y)),1f/Mathf.Max(.001f,Mathf.Abs(scale.z)));
            carrierExhaust = effects.AddComponent<CarrierLandingExhaust>();
            Color tint = !freeInSpace ? new Color(.8f,.59f,.42f) : LandingOnEarth ? new Color(.76f,.86f,.91f) : new Color(.68f,.70f,.74f);
            carrierExhaust.Install(CarrierBoundsIn(effects.transform), carrierPadY, tint);
        }

        bool TickCarrierLanding(Keyboard keys, Gamepad pad, bool controls)
        {
            if (carrierSurfaceWalk)
            {
                if (controls && (keys?.eKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true) &&
                    Vector3.Distance(player.transform.position, carrierBoardingPoint) < 9f)
                    BoardLandedCarrier();
                return true;
            }
            if (!carrierLanding && !carrierLaunching && !(carrierLanded && carrierPiloting)) return false;
            if (!controls) return true;
            if (carrierLanding || carrierLaunching)
            {
                carrierLandingTime += Mathf.Min(.06f, Time.deltaTime);
                float hover = 62f;
                if (carrierLanding)
                {
                    const float descent = 7f;
                    float approach = carrierApproachDuration;
                    float raw = Mathf.Clamp01(carrierLandingTime / approach);
                    float d = Mathf.SmoothStep(0f,1f,Mathf.Clamp01((carrierLandingTime - approach) / descent));
                    if (carrierLandingTime < approach)
                    {
                        carrierApproach.Sample(raw, out Vector3 position, out Quaternion heading);
                        freeJet.SetPositionAndRotation(position, Quaternion.Slerp(carrierLandingInitial, heading, Mathf.Clamp01(raw * 8f)));
                    }
                    else
                    {
                        freeJet.SetPositionAndRotation(carrierTouchdown + Vector3.up * (hover * (1f - d)), carrierLandingRotation);
                    }
                    if (carrierExhaust)
                    {
                        float thrust = carrierLandingTime < approach ? 0f : Mathf.Lerp(.95f,.25f,d);
                        float wash = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.50f,1f,d));
                        carrierExhaust.Drive(thrust, wash);
                    }
                    FrameCarrierLanding(raw, carrierLandingTime >= approach);
                    if (carrierLandingTime < approach + descent) return true;
                    carrierLanding = false; carrierLanded = true; freeJetSpeed = 0f;
                    if (lunarPhase != LunarPhase.None) lunarPhase = LunarPhase.Landed;
                    SetFreeFlightAudio(null);
                    if (carrierExhaust) carrierExhaust.Finish();
                    SciFiSoundBank.PlayAt(freeJet, SciFiSoundBank.Cue.PressureRelease, .6f, 85f);
                    EnableCarrierSurfaceHull();
                    GetComponent<FreeRoamSession>()?.Notify("Carrier touchdown confirmed. F to disembark, E to launch, I to walk the deck.");
                }
                else
                {
                    float t = Mathf.SmoothStep(0f,1f,Mathf.Clamp01(carrierLandingTime / 6f));
                    freeJet.SetPositionAndRotation(carrierTouchdown + Vector3.up * (hover * t),carrierLandingRotation);
                    if (carrierExhaust) carrierExhaust.Drive(.95f,1f-t);
                    FrameCarrierLanding(1f, true);
                    if (carrierLandingTime < 6f) return true;
                    carrierLaunching = false;
                    if (carrierExhaust) carrierExhaust.Finish();
                    SetFreeFlightAudio(shipEngine,.25f,true,.55f);
                    freeJetYaw = freeJet.eulerAngles.y; freeJetPitch = 0f; freeJetSpeed = 35f; freeJetStart = Time.unscaledTime;
                    if (landingBody == PlanetaryNavigation.Arrival.Moon) StartLunarLaunch();
                    else if (LandingOnEarth) lunarPhase = LunarPhase.EarthFreeFlight;
                }
                return true;
            }

            if (keys?.vKey.wasPressedThisFrame == true || pad?.rightStickButton.wasPressedThisFrame == true) SetCarrierCockpit(!carrierCockpit);
            else if (keys?.iKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true) ParkCarrierAtHelm();
            else if (keys?.fKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true) DisembarkLandedCarrier();
            else if (keys?.eKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
            {
                SetCarrierCockpit(false);
                carrierLanded = false; carrierLaunching = true; carrierLandingTime = 0f;
                if (carrierSurfaceHull) carrierSurfaceHull.enabled = false;
                CreateCarrierLandingVapor();
                SetFreeFlightAudio(SciFiSoundBank.Get(SciFiSoundBank.Cue.Launch),.48f,false,.6f);
            }
            RefreshCarrierSensor();
            return true;
        }

        void FrameCarrierLanding(float approachProgress, bool vertical)
        {
            Vector3 position;
            Vector3 focus;
            if (!vertical && approachProgress < .72f)
            {
                // Damp a trailing shot so the carrier moves through the landscape instead of
                // appearing stationary while the entire spaceport travels underneath it.
                Vector3 desired = freeJet.position - freeJet.forward * 76f + freeJet.right * 26f + Vector3.up * 22f;
                position = Vector3.Lerp(cinema.transform.position, desired, 1f-Mathf.Exp(-Time.deltaTime*2.4f));
                focus = freeJet.position + freeJet.forward * 9f;
            }
            else
            {
                // Establish a fixed shot from the landing apron. The ship travels into frame
                // and then descends against an unmoving, recognizable ground reference.
                Vector3 right = carrierLandingRotation * Vector3.right;
                Vector3 forward = carrierLandingRotation * Vector3.forward;
                position = carrierTouchdown + right * 65f + forward * 48f + Vector3.up * 24f;
                focus = Vector3.Lerp(freeJet.position, carrierTouchdown, .20f);
            }
            cinema.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus-position, Vector3.up));
        }

        Bounds CarrierBoundsIn(Transform frame)
        {
            Bounds result = default;
            bool found = false;
            foreach (var renderer in pilotedHull.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled) continue;
                Bounds local = renderer.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = local.center + Vector3.Scale(local.extents,
                        new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                    point = frame.InverseTransformPoint(renderer.transform.TransformPoint(point));
                    if (found) result.Encapsulate(point);
                    else { result = new Bounds(point, Vector3.zero); found = true; }
                }
            }
            return result;
        }

        void EnsureMarsPadFoundation(Renderer surface)
        {
            const string foundationName = "Grounded carrier landing platform supports";
            if (surface.transform.Find(foundationName)) return;
            Bounds pad = surface.bounds;
            var foundation = new GameObject(foundationName).transform;
            foundation.SetParent(surface.transform, true);
            Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                { name = "Spaceport foundation steel", color = new Color(.22f,.25f,.28f) };
            material.SetFloat("_Metallic", .25f);
            carrierSurfaces.Add(material);
            float width = Mathf.Clamp(pad.size.x * .11f, 3f, 7f);
            float depth = Mathf.Clamp(pad.size.z * .11f, 3f, 7f);
            foreach (int side in new[]{-1,0,1})
            foreach (int end in new[]{-1,1})
            {
                Vector3 top = new Vector3(pad.center.x + side * pad.extents.x * .72f, pad.min.y, pad.center.z + end * pad.extents.z * .72f);
                float ground = float.NegativeInfinity;
                foreach (var hit in Physics.RaycastAll(top - Vector3.up * .05f,Vector3.down,90f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform.IsChildOf(surface.transform) || hit.rigidbody || hit.normal.y < .45f) continue;
                    if (hit.point.y < top.y && hit.point.y > ground) ground = hit.point.y;
                }
                if (float.IsNegativeInfinity(ground))
                    foreach (var terrain in Terrain.activeTerrains)
                    {
                        Vector3 local = top - terrain.transform.position;
                        Vector3 size = terrain.terrainData.size;
                        if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) continue;
                        float height = terrain.SampleHeight(top) + terrain.transform.position.y;
                        if (height < top.y && height > ground) ground = height;
                    }
                if (float.IsNegativeInfinity(ground) || top.y-ground < .25f) continue;
                float heightToGround = top.y-ground + .35f;
                var pier = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pier.name = "Load-bearing foundation pier";
                pier.transform.position = top - Vector3.up * (heightToGround * .5f);
                pier.transform.localScale = new Vector3(width, heightToGround, depth);
                pier.transform.SetParent(foundation,true);
                pier.GetComponent<Renderer>().sharedMaterial = material;
            }
        }
        void EnableCarrierSurfaceHull()
        {
            if (!carrierSurfaceHull)
            {
                carrierSurfaceHull = freeJet.gameObject.AddComponent<BoxCollider>();
                Bounds hull = CarrierBoundsIn(freeJet);
                carrierSurfaceHull.center = hull.center;
                carrierSurfaceHull.size = hull.size * .90f;
            }
            carrierSurfaceHull.enabled = true;
        }

        void DisembarkLandedCarrier()
        {
            if (!carrierLanded || !player || !GetComponent<FreeRoamSession>()) return;
            SetCarrierCockpit(false);
            ReleaseEarthCockpitControls();
            if (commandDeck && player.PickupSeat == commandDeck.PilotSeat) player.LeavePickupSeat(shipHelm.position);
            Bounds hull = CarrierBoundsIn(freeJet);
            Vector3 exit = freeJet.TransformPoint(new Vector3(hull.max.x + 2.5f / Mathf.Max(.001f,Mathf.Abs(freeJet.lossyScale.x)),0f,hull.center.z));
            exit.y = carrierPadY + .15f;
            if (Physics.Raycast(exit + Vector3.up * 8f,Vector3.down,out var ground,15f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) exit.y = ground.point.y + .15f;
            carrierBoardingPoint = exit;
            carrierPiloting = false; carrierSurfaceWalk = true; aboardShip = false;
            SetShipWalkView(true);
            Camera view = player.PlayerCamera;
            view.cullingMask = cinema.cullingMask | 1;
            view.clearFlags = cinema.clearFlags; view.backgroundColor = cinema.backgroundColor;
            view.farClipPlane = Mathf.Max(1500f, cinema.farClipPlane);
            if (view.TryGetComponent<Skybox>(out var sky)) sky.enabled = false;
            if (LandingOnEarth) ApplyEarthSky(view);
            GetComponent<FreeRoamSession>().TravelOnMars(exit, Quaternion.LookRotation(-freeJet.right));
            player.ResetEarthGrounding();
        }

        void BoardLandedCarrier()
        {
            carrierSurfaceWalk = false; aboardShip = true;
            var view = player.PlayerCamera;
            view.cullingMask |= 1 | (1 << OrbitalLayer);
            if (shipHelm && shipHelm.parent.TryGetComponent<CarrierViewport>(out var viewport)) viewport.ShowSpace();
            GetComponent<FreeRoamSession>()?.TravelOnMars(shipHelm.position, shipHelm.rotation);
            player.ResetEarthGrounding();
        }

        bool DrawCarrierLanding()
        {
            if (carrierSurfaceWalk)
            {
                if (player && Vector3.Distance(player.transform.position,carrierBoardingPoint)<9f) ReadableGameText.DrawNotice("CARRIER AIRLOCK · E / A board ship",.88f);
                return true;
            }
            if (carrierLanding || carrierLaunching)
            {
                ReadableGameText.DrawNotice(carrierLaunching ? "CARRIER · VTOL ASCENT" : "SPACEPORT · AUTOMATED CARRIER LANDING",.87f);
                return true;
            }
            if (!carrierLanded || !carrierPiloting) return false;
            ReadableGameText.DrawNotice("CARRIER LANDED · E / A launch · F / X disembark · I / Y leave helm · V / R3 view",.88f);
            return true;
        }
        void ReleaseCarrierLanding()
        {
            carrierLanding = carrierLanded = carrierLaunching = carrierSurfaceWalk = false;
            carrierApproach = null;
            if (carrierExhaust) carrierExhaust.Finish();
            carrierExhaust = null;
            if (carrierSurfaceHull) Destroy(carrierSurfaceHull);
            carrierSurfaceHull = null;
        }
    }
}
