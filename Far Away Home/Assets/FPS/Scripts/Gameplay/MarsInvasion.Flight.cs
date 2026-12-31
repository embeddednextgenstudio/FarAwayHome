using Unity.FPS.Gameplay;
using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public static class PlayerJet
    {
        public static bool FlightToolsActive => MarsInvasion.FlightToolsActive || MoonMission.FlightToolsActive;
        public static int PauseChangedFrame { get; set; } = -1;

        internal struct Steering
        {
            Vector2 rates;
            internal float bank;

            internal void Turn(ref float yaw, ref float pitch, Vector2 stick, Vector2 mouse, float dt,
                float pitchLimit, bool carrier=false)
            {
                if (dt<=0) return;
                var target=Vector2.Scale(Vector2.ClampMagnitude(stick,1f),
                    carrier ? new Vector2(48,42) : new Vector2(100,76));
                target+=Vector2.Scale(mouse,carrier ? new Vector2(.055f,.055f) : new Vector2(.11f,.1f))/dt;
                rates=Vector2.Lerp(rates,Vector2.ClampMagnitude(target,180f),1f-Mathf.Exp(-dt*12f*FreeRoamSession.Modifier(3)));
                yaw+=rates.x*dt;
                pitch=Mathf.Clamp(pitch-rates.y*dt,-pitchLimit,pitchLimit);
                bank=Mathf.Lerp(bank,Mathf.Clamp(-rates.x*.32f,-34f,34f),1f-Mathf.Exp(-dt*5.5f));
            }
        }
        public static GameObject LoadPrefab() =>
            Resources.Load<GameObject>("WorldAdditions/invasion-artifacts-fighter");
    }

    internal sealed partial class MarsInvasion
    {
        const float FighterHull = 230f, CommanderHull = 560f;
        const float FlightRadius = 290f;
        const float FlightCeiling = 140f;
        const float LaunchDuration = 4.2f;
        const float ReturnHaze = .72f;
        const float RunwayYaw = 90f;
        const float LandingDuration = 5.05f;
        float commanderDepartureAt;
        Transform leadJet, mayJet, enemyJet, escapeCommander;
        GameObject humanFighterPrefab, earthFighterPrefab;
        Material flightBeam;
        readonly List<FlightBolt> bolts = new();
        readonly Vector3[] pads = new Vector3[3];
        readonly float[] fighterClearance = new float[3];
        bool alternateLanding, alternateLandingAvailable;
        float ownHull, enemyHull, ownFire, enemyFire, wingFire, lastDamage, flightTime;
        float turnYaw, turnPitch, velocity, stumbleUntil, nextEnemyBurst;
        float flightShield, rollAt = -10f, reverseAt = -10f, reverseYaw;
        int rollDirection;
        const float FlightShieldMax = 150f;
        int burstRemaining;
        bool fighterDestroyed;
        readonly Stack<FlightBolt> idleBolts = new();
        float bankAngle;
        void Recycle(FlightBolt bolt)
        {
            if(!bolt.Line) return;
            if(idleBolts.Count>=64) {Destroy(bolt.Line.gameObject); return;}
            bolt.Line.gameObject.SetActive(false);
            idleBolts.Push(bolt);
        }

        class FlightBolt
        {
            internal LineRenderer Line, Glow;
            internal float Distance;
            internal Vector3 Position, Direction;
            internal float Speed, Damage, Expires;
            internal bool Friendly, PlayerShot;
        }

        Transform freeJet;
        PlayerJet.Steering freeSteering, missionSteering;
        internal static bool FlightToolsActive => streetDirector && streetDirector.cinema &&
            (streetDirector.freeJet ? !streetDirector.carrierPiloting && !streetDirector.aboardShip &&
                !streetDirector.shuttleOnDeck && !streetDirector.freeTurning && streetDirector.freeTransition==0 &&
                streetDirector.freeDepartureAt<0 && streetDirector.freeDockAt<0 && streetDirector.padLaunchStarted<0 &&
                (streetDirector.lunarPhase==LunarPhase.None || streetDirector.lunarPhase==LunarPhase.EarthFreeFlight) :
                (streetDirector.phase==Phase.Dogfight || streetDirector.phase==Phase.OrbitCruise) && !streetDirector.firstOrbitStage &&
                !streetDirector.fighterDestroyed);
        VehicleIntegrity freeJetIntegrity;
        internal static bool FreeFlightActive => streetDirector && streetDirector.freeJet &&
            streetDirector.lunarPhase != LunarPhase.OnFoot && !streetDirector.carrierSurfaceWalk;
        GameObject freeOrbit, freeDust;
        AudioSource freeFlightAudio;
        FreeOrbitAsteroids freeAsteroids;
        Transform miningStation, dockTarget;
        bool miningDeparture;
        readonly List<UnityEngine.Object> freeOrbitAssets=new(), freeDustAssets=new();
        Vector3 freeEntry;
        int freeSurfaceMask, freeJetLayer;
        CameraClearFlags freeSurfaceClear;
        Color freeSurfaceColor;
        float freeSurfaceFar;
        const float FreeSpaceAltitude=650f;
        bool freeInSpace;
        Bounds freeFlightBounds;
        bool freeBoundaryReady, freeTurning;
        float freeTurnAt, freeTurnYaw, freeTurnTarget;
        Vector3 freeTurnOrigin;
        int freeTransition;
        float freeTransitionAt, freeTransitionFov;
        Vector3 freeTransitionOrigin;
        bool freeTransitionSwitched;
        Vector3 freeJetOrigin;
        Quaternion freeJetFacing;
        float freeJetYaw, freeJetPitch, freeJetSpeed, freeJetStart;
        internal static void CallFreeRoamFighter()
        {
            var director=FindAnyObjectByType<MarsInvasion>();
            if(!director || (!director.TryRecallEarthJet() && !director.TryCallFreeJet()))
                FindAnyObjectByType<FreeRoamSession>()?.Notify("Fighter unavailable. Return to open ground in free roam.");
        }
        internal static void EndWalkableFlightForFastTravel(PlayerCharacterController actor)
        {
            var director = FindAnyObjectByType<MarsInvasion>();
            if (director && director.player == actor && (director.aboardShip || director.shuttleOnDeck ||
                director.LandingOnEarth && director.lunarPhase == LunarPhase.OnFoot))
                director.EndFreeJet(true);
        }

        internal static bool IsTravelCarrierWalker(PlayerCharacterController actor) =>
            streetDirector && streetDirector.player == actor && (streetDirector.aboardShip || streetDirector.shuttleOnDeck);

        internal const string EarthDistrictSite = "meridian-landing";
        internal const string MoonSite = "lunar-crater";
        internal const string CarrierSite = "crew-carrier";

        internal static string FastFlightBlock(PlayerCharacterController actor, string site)
        {
            var director = streetDirector;
            if (!director || director.player != actor) return "The flight controller is unavailable.";
            if (CarrierSuiteConversation.CapturesInput) return "Finish the conversation before travelling.";
            if ((director.aboardShip || director.shuttleOnDeck) && site == CarrierSite) return "You are already aboard the carrier.";
            if (director.LandingOnEarth && director.lunarPhase == LunarPhase.OnFoot)
                return site == EarthDistrictSite ? "You are already in the Earth landing district." : null;
            if ((director.aboardShip || director.shuttleOnDeck) && director.freeOrbit) return null;
            Vector3 position = actor.transform.position;
            if (!OrbitalStationHub.Contains(position) && (SidonSurface.Contains(position) || position.y > 180f ||
                actor.IsSwimming || Physics.Raycast(position + Vector3.up * 2f, Vector3.up, 100f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)))
                return "Reach a spaceport or open ground before departing.";
            return null;
        }

        internal static bool FastFlight(PlayerCharacterController actor, string site)
        {
            if (FastFlightBlock(actor, site) != null) return false;
            var director = streetDirector;
            if (director.LandingOnEarth && director.lunarPhase == LunarPhase.OnFoot)
            {
                director.SetEarthWalk(false);
                if (director.lunarPhase != LunarPhase.Landed) return false;
                if (director.earthJetCollision) director.earthJetCollision.enabled = false;
                director.ReturnToLunarOrbit(true);
            }
            else if ((director.aboardShip || director.shuttleOnDeck))
            {
                director.LeaveShipInterior();
                if (director.parkedShuttleCollider) director.parkedShuttleCollider.enabled = false;
            }
            else if (!director.TryCallFreeJet(OrbitalStationHub.Contains(actor.transform.position), site == CarrierSite)) return false;

            director.padLaunchStarted = -1f;
            director.freeDepartureAt = -1f;
            if (!director.freeInSpace)
                director.EnterFreeJetOrbit(director.freeJetOrigin + Vector3.up * (FreeSpaceAltitude + 100f));
            if (site == CarrierSite) return director.BeginCarrierDocking();

            var nav = director.freeOrbit.GetComponent<PlanetaryNavigation>();
            var body = site == MoonSite ? PlanetaryNavigation.Arrival.Moon : PlanetaryNavigation.Arrival.Earth;
            Vector3 planet = nav.SurfaceCenter(body);
            Vector3 outward = (director.freeOrbit.transform.position - planet).normalized;
            director.freeJet.SetPositionAndRotation(planet + outward * 560f, Quaternion.LookRotation(-outward));
            director.freeJetYaw = director.freeJet.eulerAngles.y;
            director.freeJetPitch = Mathf.DeltaAngle(0f, director.freeJet.eulerAngles.x);
            director.SetLunarCamera();
            nav.RequestSurfaceLanding(body, true);
            return true;
        }

        static bool orbitalReturnSaved;
        static Vector3 orbitalReturnOrigin, orbitalReturnEntry;
        static Quaternion orbitalReturnFacing;
        internal static bool DepartOrbitalStation()
        {
            if(!streetDirector){Debug.LogWarning("[Airlock] Free roam flight controller missing.");return false;}
            return streetDirector.TryCallFreeJet(true);
        }
        internal bool TryCallFreeJet(bool departing=false, bool carrierDetour=false)
        {
            if(departing)
            {
                if(!player)player=FindAnyObjectByType<PlayerCharacterController>();
                if(!player || player.IsDead || !player.isActiveAndEnabled){Debug.LogWarning("[Airlock] Player unavailable.");return false;}
                if(!OrbitalStationHub.Contains(player.transform.position)){Debug.LogWarning("[Airlock] Player outside station.");return false;}
                if(freeJet || CapturesInput){Debug.LogWarning("[Airlock] Another flight or cinematic owns input.");return false;}
            }
            else if(((!carrierDetour || !CanVisitCarrierAfterBriefing) && ((mission && !mission.Finished)||phase!=Phase.Patrol||group))||freeJet||CapturesInput||!player||!player.isActiveAndEnabled||
                player.IsDead||player.IsSwimming||player.PickupSeat||player.transform.position.y>180f||
                SidonSurface.Contains(player.transform.position)||OrbitalStationHub.Contains(player.transform.position))return false;
            var cc=player.GetComponent<CharacterController>();
            if(!cc||(!departing&&!cc.enabled)){if(departing)Debug.LogWarning("[Airlock] Character controller missing.");return false;}
            var asset = PlayerJet.LoadPrefab();
            if(!asset){if(departing)Debug.LogWarning("[Airlock] Fighter prefab missing.");return false;}
            if(departing&&!Resources.Load<GameObject>("WorldAdditions/free-orbit-station")){Debug.LogWarning("[Airlock] Station prefab missing.");return false;}
            bool launchFromPad = !departing && AtMarsLaunchPad();
            if(!departing){freeJetOrigin=player.transform.position;freeJetFacing=player.transform.rotation;orbitalReturnSaved=false;}
            else if(orbitalReturnSaved){freeJetOrigin=orbitalReturnOrigin;freeJetFacing=orbitalReturnFacing;freeEntry=orbitalReturnEntry;}
            else {
                var session=FindAnyObjectByType<FreeRoamSession>();
                if(!session||!session.ClinicBed){Debug.LogWarning("[Airlock] No Mars recovery destination available.");return false;}
                freeJetOrigin=session.ClinicBed.position;freeJetFacing=session.ClinicBed.rotation;
                freeEntry=freeJetOrigin+Vector3.up*(FreeSpaceAltitude+100f);
                Debug.Log("[Airlock] No docking history; using verified Mars clinic recovery destination.");
            }
            if(!departing&&Physics.Raycast(freeJetOrigin+Vector3.up*2f,Vector3.up,100f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            freeJet=Fighter(asset,transform,"Free roam interceptor");
            freeJetLayer=freeJet.gameObject.layer;
            foreach(var collider in freeJet.GetComponentsInChildren<Collider>())collider.enabled=false;
            foreach(var rb in freeJet.GetComponentsInChildren<Rigidbody>()){rb.isKinematic=true;rb.useGravity=false;}
            freeJetIntegrity = VehicleIntegrity.Attach(freeJet.gameObject, 360f, OnFreeJetWreck, proxyForWeapons: true);
            freeJetYaw=player.transform.eulerAngles.y;freeJetPitch=0;freeJetSpeed=0;freeJetStart=Time.unscaledTime;
            freeJet.SetPositionAndRotation(freeJetOrigin+Vector3.up*75f,Quaternion.Euler(0,freeJetYaw,0));
            SetFreeFlightAudio(shipEngine, .14f, true, .55f);
            TakeCamera();
            freeSteering=default;
            SetupFreeCockpit();
            CacheFlightObstacles();
            cinema.farClipPlane=Mathf.Max(cinema.farClipPlane,4200f);
            freeSurfaceMask=cinema.cullingMask;freeSurfaceClear=cinema.clearFlags;
            freeSurfaceColor=cinema.backgroundColor;freeSurfaceFar=cinema.farClipPlane;
            freeTurning=false;freeBoundaryReady=false;
            BuildFreeDust();
            if(departing){
                miningDeparture=OrbitalStationHub.IsMining(player.transform.position);
                if(miningDeparture)SonyaRescue.Board();
                EnterFreeJetOrbit(freeEntry);
                var departureStation=miningDeparture&&miningStation?miningStation:freeStation;
                var outward=(freeOrbit.transform.position-departureStation.position).normalized;
                freeJet.position=departureStation.position+outward*180f;
                freeJet.rotation=Quaternion.LookRotation(outward);
                freeJetYaw=freeJet.eulerAngles.y;freeJetPitch=freeJet.eulerAngles.x;
                if(freeJetPitch>180f)freeJetPitch-=360f;
                freeDepartureStart=freeJet.position;freeDepartureAt=Time.unscaledTime;
                SetFreeFlightAudio(SciFiSoundBank.Get(SciFiSoundBank.Cue.Launch), .32f);
                Debug.Log("[Airlock] Fighter launched; orbital departure cinematic started.");
            }
            else if (launchFromPad) StartMarsPadLaunch();
            else TickFreeJet();
            return true;
        }
        float freeDepartureAt=-1f;
        Vector3 freeDepartureStart;
        void TickFreeDeparture(){
            float t=Mathf.Clamp01((Time.unscaledTime-freeDepartureAt)/6f);
            freeJet.position=freeDepartureStart+freeJet.forward*(120f*Mathf.SmoothStep(0,1,t));
            Vector3 offset=Vector3.Lerp(freeJet.right*22f+Vector3.up*8f-freeJet.forward*8f,-freeJet.forward*16f+Vector3.up*6.3f,t);
            cinema.transform.SetPositionAndRotation(freeJet.position+offset,Quaternion.LookRotation(freeJet.forward*20f-offset));
            if(t>=1){UseOrbitFlightAudio();freeDepartureAt=-1;freeJetSpeed=55;freeJetStart=Time.unscaledTime;}
        }
        void TickFreeJet()
        {
            if(!freeJet||!cinema)return;
            if(player.IsDead){EndFreeJet();return;}
            if (PhotoMode.CapturesInput || Time.timeScale<=0f || PlayerJet.PauseChangedFrame==Time.frameCount) return;
            if (freeJetIntegrity && freeJetIntegrity.Wrecked) return;
            if(padLaunchStarted>=0f){TickMarsPadLaunch();return;}
            if(freeDepartureAt>=0f){TickFreeDeparture();return;}
            if(freeDockAt>=0f){TickFreeDock();return;}
            if(freeTransition!=0){TickFreeTransition();return;}
            if(freeTurning){TickFreeBoundaryTurn();return;}
            var keys=Keyboard.current;var pad=Gamepad.current;
            if (TickShipInterior(keys, pad)) return;
            if (lunarPhase != LunarPhase.None) { TickLunarFlight(keys, pad); return; }
            if (freeInSpace && freeOrbit && freeOrbit.TryGetComponent<PlanetaryNavigation>(out var nav))
            {
                bool requestedDirect = false;
                var nearbySurface = nav.NearbySurface(freeJet.position);
                if (Time.timeScale > 0f && !PhotoMode.IsActive)
                {
                    bool interact = keys?.eKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true ||
                        pad?.buttonWest.wasPressedThisFrame == true;
                    if (interact && nearbySurface != PlanetaryNavigation.Arrival.None)
                    {
                        nav.RequestSurfaceLanding(nearbySurface, true);
                        requestedDirect = true;
                    }
                    else if (keys?.rKey.wasPressedThisFrame == true && !nav.LandingRequestPending)
                    {
                        var selected = nav.SelectedArrival;
                        if (selected == PlanetaryNavigation.Arrival.None) selected = PlanetaryNavigation.Arrival.Mars;
                        nav.RequestSurfaceLanding(selected, selected == nearbySurface);
                        requestedDirect = true;
                    }
                }
                var arrival = nav.Tick(freeJet, keys, pad, Time.deltaTime, ReadyLanding);
                if (arrival is PlanetaryNavigation.Arrival.Moon or PlanetaryNavigation.Arrival.Earth)
                {
                    StartLunarApproach();
                    return;
                }
                if (arrival == PlanetaryNavigation.Arrival.Mars) { BeginFreeTransition(-1); return; }
                var preparing = nav.PreparingSurface;
                if (landingBody != preparing) ReleaseLunarSite();
                if (preparing != PlanetaryNavigation.Arrival.None)
                {
                    PrepareLunarSite(preparing);
                    if (Time.timeScale > 0f && !PhotoMode.IsActive &&
                        (landingBuildError || !lunarReady && Time.unscaledTime - landingBuildStartedAt > 35f))
                    {
                        nav.ReportLandingUnavailable($"{preparing} landing area could not load · Press E / A to retry nearby");
                        ReleaseLunarSite();
                        return;
                    }
                }
                // A cleared approach holds position until the destination is ready. Holding or
                // tapping the entry control again does not undo the clearance.
                if (requestedDirect || nav.LandingRequestPending) return;
            }
            if(freeInSpace&&miningStation)SonyaRescue.Approach(Vector3.Distance(freeJet.position,miningStation.position),freeJet.position);
            Transform nearby=freeStation;
            if(miningStation&&(!nearby||Vector3.Distance(freeJet.position,miningStation.position)<Vector3.Distance(freeJet.position,nearby.position)))nearby=miningStation;
            if(freeInSpace && nearby && Vector3.Distance(freeJet.position,nearby.position)<350f &&
                (keys?.eKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true || pad?.buttonWest.wasPressedThisFrame==true)){
                if(OrbitalStationHub.Ensure(nearby==miningStation)){
                    dockTarget=nearby;
                    freeDockAt=Time.unscaledTime;freeDockStart=freeJet.position;freeDockRotation=freeJet.rotation;
                    Debug.Log("[Orbital docking] Clearance accepted; approach started.");
                }else FindAnyObjectByType<FreeRoamSession>()?.Notify("Docking unavailable.");
                return;
            }
            if (Time.timeScale <= 0f || PhotoMode.IsActive) return;
            if (!carrierPiloting && !freeInSpace && Time.unscaledTime - freeJetStart > .5f &&
                (keys?.eKey.wasPressedThisFrame == true || keys?.fKey.wasPressedThisFrame == true ||
                 pad?.buttonWest.wasPressedThisFrame == true))
            {
                TryPlanetaryJetDrop(false);
                return;
            }
            float dt=Mathf.Min(.05f,Time.deltaTime);
            var steer=pad!=null?pad.rightStick.ReadValue():Vector2.zero;
            if(keys!=null){
                steer.x+=(keys.dKey.isPressed?1:0)-(keys.aKey.isPressed?1:0);
                steer.y+=(keys.wKey.isPressed?1:0)-(keys.sKey.isPressed?1:0);
            }
            var mouse=Mouse.current!=null?Vector2.ClampMagnitude(Mouse.current.delta.ReadValue(),120f):Vector2.zero;
            freeSteering.Turn(ref freeJetYaw,ref freeJetPitch,steer,mouse,dt,65f,carrierPiloting);
            bool boost=keys?.leftShiftKey.isPressed==true||pad?.leftShoulder.isPressed==true;
            bool brake=keys?.leftCtrlKey.isPressed==true||pad?.leftTrigger.ReadValue()>.35f;
            freeJetSpeed=Mathf.MoveTowards(freeJetSpeed,brake?12f:boost?110f:55f,65f*dt);
            var exhaust=freeJet.GetComponent<FreeJetThrusters>();if(exhaust)exhaust.Throttle=Mathf.Clamp01(freeJetSpeed/110f);
            var heading=Quaternion.Euler(freeJetPitch,freeJetYaw,0);
            Vector3 next=freeJet.position+heading*Vector3.forward*freeJetSpeed*dt;
            Vector3 travel = next - freeJet.position;
            if (!freeInSpace && SweepFlight(freeJet,travel,out var obstruction))
            {
                next = freeJet.position + travel.normalized * Mathf.Max(0f, obstruction.distance - .12f);
                freeJetIntegrity?.HitObstacle(freeJetSpeed * Mathf.Abs(Vector3.Dot(travel.normalized, obstruction.normal)),
                    obstruction.point);
                if (!freeJet || (freeJetIntegrity && freeJetIntegrity.Wrecked)) return;
                freeJetSpeed *= .5f;
            }
            if(!freeInSpace&&Physics.Raycast(next+Vector3.up*2f,Vector3.down,out var ground,1000f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                next.y=Mathf.Max(next.y,ground.point.y+(carrierPiloting ? 28f : 15f));
            if(!freeInSpace&&freeBoundaryReady&&!InsideFreeBoundary(next)){
                BeginFreeBoundaryTurn();return;
            }
            if(!freeInSpace&&next.y>=freeJetOrigin.y+FreeSpaceAltitude){
                freeJet.position=next;BeginFreeTransition(1);return;
            }
            if(freeInSpace){
                // Orbit is free three-dimensional space. Re-entry requires the explicit R / X command.
                Vector3 offset=next-freeOrbit.transform.position;
                if(offset.magnitude>3600f)next=freeOrbit.transform.position+Vector3.ClampMagnitude(offset,3600f);
                Vector3 marsCenter=freeOrbit.transform.position+new Vector3(0,-650,1150);
                Vector3 radial=next-marsCenter;
                if(radial.sqrMagnitude<565f*565f)next=marsCenter+(radial.sqrMagnitude>.01f?radial.normalized:Vector3.up)*565f;
                Vector3 moonCenter = freeOrbit.transform.TransformPoint(PlanetaryNavigation.MoonOffset);
                Vector3 lunarRadial = next - moonCenter;
                if (lunarRadial.sqrMagnitude < 200f * 200f)
                    next = moonCenter + (lunarRadial.sqrMagnitude > .01f ? lunarRadial.normalized : Vector3.up) * 200f;
                Vector3 earthCenter = freeOrbit.transform.TransformPoint(PlanetaryNavigation.EarthOffset);
                Vector3 earthRadial = next - earthCenter;
                if (earthRadial.sqrMagnitude < 100f * 100f)
                    next = earthCenter + (earthRadial.sqrMagnitude > .01f ? earthRadial.normalized : Vector3.up) * 100f;
            }
            if(freeInSpace&&freeAsteroids)next=freeAsteroids.AvoidCollision(freeJet.position,next);
            if (freeInSpace) next = BlockOrbitalStructures(freeJet.position, next);
            freeJet.SetPositionAndRotation(next,heading*Quaternion.Euler(0,0,freeSteering.bank));
            if(freeInSpace&&freeAsteroids&&(Mouse.current?.leftButton.isPressed==true||pad?.rightTrigger.ReadValue()>.35f))freeAsteroids.Fire(next+heading*Vector3.forward*(carrierPiloting ? CarrierFlightLength*.55f : 5f),heading*Vector3.forward,carrierPiloting);
            Vector3 cameraPoint=next-heading*Vector3.forward*(carrierPiloting ? 64f : 16f)+Vector3.up*(carrierPiloting ? 22f : 6.3f);
            if(freeInSpace){cameraPoint+=heading*Vector3.forward*2f;cameraPoint=Vector3.Lerp(cinema.transform.position,cameraPoint-heading*Vector3.forward*(boost?4f:0),1-Mathf.Exp(-dt*9));cinema.fieldOfView=Mathf.Lerp(cinema.fieldOfView,boost?72f:60f,1-Mathf.Exp(-dt*4));}
            var chaseRotation=Quaternion.LookRotation(next+heading*Vector3.forward*42f-cameraPoint);
            if(freeInSpace)chaseRotation*=Quaternion.Euler(0,0,-Mathf.Clamp(steer.x,-1,1)*5f);
            UpdateFreeCamera(keys,pad,cameraPoint,chaseRotation);
            RefreshCarrierSensor();
        }
        bool InsideFreeBoundary(Vector3 p)
        {
            return p.x>=freeFlightBounds.min.x&&p.x<=freeFlightBounds.max.x&&p.z>=freeFlightBounds.min.z&&p.z<=freeFlightBounds.max.z;
        }
        void BeginFreeBoundaryTurn()
        {
            freeTurning=true;freeTurnAt=Time.unscaledTime;freeTurnYaw=freeJetYaw;
            freeTurnOrigin=freeJet.position;
            Vector3 inward=freeFlightBounds.center-freeTurnOrigin;inward.y=0;
            freeTurnTarget=inward.sqrMagnitude>1f?Quaternion.LookRotation(inward).eulerAngles.y:freeJetYaw+180f;
        }
        void TickFreeBoundaryTurn()
        {
            if(Time.timeScale<=0f||PhotoMode.IsActive)return;
            float t=Mathf.Clamp01((Time.unscaledTime-freeTurnAt)/3f);
            float blend=Mathf.SmoothStep(0f,1f,t);
            float delta=Mathf.DeltaAngle(freeTurnYaw,freeTurnTarget);
            freeJetYaw=freeTurnYaw+delta*blend;
            freeJetPitch=Mathf.MoveTowards(freeJetPitch,0f,60f*Time.deltaTime);
            var heading=Quaternion.Euler(freeJetPitch,freeJetYaw,0);
            Vector3 next=freeJet.position+heading*Vector3.forward*35f*Mathf.Min(.05f,Time.deltaTime);
            next.x=Mathf.Clamp(next.x,freeFlightBounds.min.x,freeFlightBounds.max.x);
            next.z=Mathf.Clamp(next.z,freeFlightBounds.min.z,freeFlightBounds.max.z);
            if(Physics.Raycast(next+Vector3.up*500f,Vector3.down,out var ground,1000f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                next.y=Mathf.Max(next.y,ground.point.y+(carrierPiloting ? 28f : 15f));
            freeJet.SetPositionAndRotation(next,heading*Quaternion.Euler(0,0,-Mathf.Sign(delta)*48f*Mathf.Sin(t*Mathf.PI)));
            Vector3 cameraPoint=next-heading*Vector3.forward*(carrierPiloting ? 64f : 16f)+Vector3.up*(carrierPiloting ? 22f : 6.3f);
            cinema.transform.SetPositionAndRotation(cameraPoint,Quaternion.LookRotation(next+heading*Vector3.forward*42f-cameraPoint));
            RefreshCarrierSensor();
            if(t>=1f){freeTurning=false;freeJetSpeed=35f;}
        }
        void SetFreeFlightAudio(AudioClip clip, float volume = 0f, bool loop = false, float spatialBlend = 0f)
        {
            if (freeFlightAudio) freeFlightAudio.Stop();
            if (!clip || !freeJet) return;
            if (!freeFlightAudio)
                freeFlightAudio = SciFiSoundBank.Emitter(freeJet.gameObject, 12f, 115f);
            freeFlightAudio.clip = clip;
            freeFlightAudio.loop = loop;
            freeFlightAudio.spatialBlend = spatialBlend;
            freeFlightAudio.outputAudioMixerGroup = FAHRealisticSound.OutputGroup;
            freeFlightAudio.volume = volume;
            freeFlightAudio.Play();
        }

        void UseOrbitFlightAudio() =>
            SetFreeFlightAudio(SciFiSoundBank.Get(SciFiSoundBank.Cue.ShipHum), .10f, true);

        void BeginFreeTransition(int direction)
        {
            ReleaseLunarSite();
            freeTransition=direction;freeTransitionAt=Time.unscaledTime;
            freeTransitionOrigin=freeJet.position;freeTransitionSwitched=false;
            freeTransitionFov=cinema.fieldOfView;
        }
        void TickFreeTransition()
        {
            float t=Mathf.Clamp01((Time.unscaledTime-freeTransitionAt)/8f);
            bool ascent=freeTransition>0;
            if(ascent && !freeTransitionSwitched && freeFlightAudio)
                freeFlightAudio.volume = .14f * (1f - Mathf.InverseLerp(.30f, .5f, t));
            if(t>=.5f&&!freeTransitionSwitched){
                freeTransitionSwitched=true;
                if(ascent)EnterFreeJetOrbit(freeJet.position);
                else ReturnFreeJetToMars();
                freeTransitionOrigin=freeJet.position;
            }
            float segment=freeTransitionSwitched?(t-.5f)*2f:t*2f;
            float pitch=ascent?Mathf.Lerp(-48f,-8f,t):Mathf.Lerp(38f,12f,t);
            var heading=Quaternion.Euler(pitch,freeJetYaw,0);
            freeJet.SetPositionAndRotation(freeTransitionOrigin+heading*Vector3.forward*(segment*85f),heading);
            float blend=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.72f,1f,t));
            Vector3 side=heading*new Vector3(Mathf.Lerp(19f,-14f,t),7f,-10f);
            Vector3 chase=-(heading*Vector3.forward)*16f+Vector3.up*6.3f;
            Vector3 offset=Vector3.Lerp(side,chase,blend)*(carrierPiloting?3.8f:1f);
            cinema.transform.SetPositionAndRotation(freeJet.position+offset,Quaternion.LookRotation(Vector3.Lerp(-offset,heading*Vector3.forward*42f-offset,blend)));
            cinema.fieldOfView=Mathf.Lerp(freeTransitionFov+12f*Mathf.Sin(t*Mathf.PI),freeTransitionFov,blend);
            RefreshCarrierSensor();
            if(t>=1f){
                freeTransition=0;freeJetPitch=pitch;freeJetSpeed=75f;
                cinema.fieldOfView=freeTransitionFov;freeJetStart=Time.unscaledTime;
            }
        }
        void DrawFreeTransition()
        {
            float t=Mathf.Clamp01((Time.unscaledTime-freeTransitionAt)/8f);
            float w=Screen.width,h=Screen.height;
            Color previous=GUI.color;
            float haze=Mathf.Clamp01(1f-Mathf.Abs(t-.5f)/.17f);
            GUI.color=Color.Lerp(new Color(.65f,.78f,1f,0),freeTransition>0?new Color(.85f,.91f,1f,1):new Color(1f,.57f,.24f,1),haze);
            GUI.DrawTexture(new Rect(0,0,w,h),Texture2D.whiteTexture);
            GUI.color=Color.black;
            float bars=h*.085f*Mathf.Clamp01(Mathf.Min(t,1f-t)*12f);
            GUI.DrawTexture(new Rect(0,0,w,bars),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0,h-bars,w,bars),Texture2D.whiteTexture);
            GUI.color=Color.white;
            GUI.Box(new Rect(w*.3f,h*.82f,w*.4f,48f),freeTransition>0?"BREAKING ATMOSPHERE  ·  MARS ORBIT":"ATMOSPHERIC RE-ENTRY  ·  MARS");
            GUI.color=previous;
        }
        static readonly Vector3 FreeSunDirection=new Vector3(-.8f,.28f,.55f).normalized;
        void ClearFreeOrbit()
        {
            ReleaseLunarSite();
            if(freeOrbit)freeOrbit.SetActive(false);
            ReleaseSpaceFlightScene();
            ResetOrbitalClearance();
            freeOrbit=null;
            foreach(var asset in freeOrbitAssets)if(asset)Destroy(asset);
            freeOrbitAssets.Clear();
        }
        void BuildFreeSolarSystem(Transform root)
        {
            // Compressed visual distances, not a physical ephemeris. Inner planets stay
            // on the Sun-facing side; outer planets occupy wider elongations.
            FreeCelestial(root,"Sol",FreeSunDirection*1500f,34f,new Color(1f,.79f,.42f),true,false);
            FreeCelestial(root,"Mercury",new Vector3(-.72f,.22f,.68f).normalized*1450f,1.8f,new Color(.56f,.51f,.46f),true,false);
            FreeCelestial(root,"Venus",new Vector3(-.95f,.12f,.25f).normalized*1400f,3.8f,new Color(.91f,.76f,.51f),true,false);
            CreateFreeOrbitEarth(root);
            FreeCelestial(root,"Jupiter",new Vector3(.84f,.07f,-.54f).normalized*1500f,10f,new Color(.81f,.66f,.49f),true,false);
            FreeCelestial(root,"Saturn",new Vector3(.48f,-.04f,.88f).normalized*1550f,7f,new Color(.84f,.74f,.52f),true,false);
            FreeCelestial(root,"Uranus",new Vector3(.2f,.13f,-.98f).normalized*1600f,3f,new Color(.49f,.81f,.85f),true,false);
            FreeCelestial(root,"Neptune",new Vector3(-.42f,-.09f,-.9f).normalized*1650f,2.8f,new Color(.25f,.39f,.8f),true,false);
            FreeCelestial(root,"Phobos",new Vector3(1050,-220,1650),85f,new Color(.43f,.39f,.35f),false,true);
            FreeCelestial(root,"Deimos",new Vector3(-1450,380,1950),48f,new Color(.56f,.51f,.46f),false,true);
            FreeCelestial(root, PlanetaryNavigation.MoonName, PlanetaryNavigation.MoonOffset, 365f,
                new Color(.70f, .73f, .77f), false, false);
        }
        Transform FreeCelestial(Transform root,string label,Vector3 position,float diameter,Color tint,bool unlit,bool rocky)
        {
            var shader=Shader.Find(unlit?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit");
            if(!shader)return null;
            var body=GameObject.CreatePrimitive(PrimitiveType.Sphere);body.name=label;
            body.transform.SetParent(root,false);body.transform.localPosition=position;
            body.transform.localScale=Vector3.one*diameter;
            Destroy(body.GetComponent<Collider>());
            var material=new Material(shader){name="Free orbit "+label};
            freeOrbitAssets.Add(material);
            var tex=new Texture2D(128,64,TextureFormat.RGBA32,false);
            freeOrbitAssets.Add(tex);
            var pixels=new Color[128*64];
            for(int y=0;y<64;y++)for(int x=0;x<128;x++){
                float u=x/127f,v=y/63f;
                float n=Mathf.PerlinNoise(u*12f+label.Length,v*8f);
                float band=label=="Jupiter"||label=="Saturn"?Mathf.Sin(v*62f+n*2f)*.16f:0f;
                Color c=tint*(.72f+n*.48f+band);
                if(label=="Earth")c=Color.Lerp(tint,new Color(.31f,.48f,.25f),Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.48f,.7f,n)));
                if(label=="Sol")c=tint*(1.2f+n*.6f);
                pixels[y*128+x]=c;
            }
            tex.SetPixels(pixels);tex.Apply(false,true);
            material.SetTexture("_BaseMap",tex);
            body.GetComponent<Renderer>().sharedMaterial=material;
            if(rocky){
                var mesh=Instantiate(body.GetComponent<MeshFilter>().sharedMesh);
                freeOrbitAssets.Add(mesh);
                var vertices=mesh.vertices;
                for(int i=0;i<vertices.Length;i++){
                    var v=vertices[i];float n=Mathf.PerlinNoise(v.x*8f+v.z*4f,v.y*8f+3f);
                    vertices[i]=Vector3.Scale(v*(.85f+n*.28f),new Vector3(1.2f,.8f,1f));
                }
                mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();
                body.GetComponent<MeshFilter>().sharedMesh=mesh;
            }
            return body.transform;
        }
        void BuildFreeDust()
        {
            var plane=GameObject.Find("Plane");
            var renderer=plane?plane.GetComponent<Renderer>():null;
            Bounds bounds=renderer?renderer.bounds:new Bounds(new Vector3(750,-8,0),new Vector3(1800,1,1200));
            foreach(var terrain in Terrain.activeTerrains){
                var b=new Bounds(terrain.transform.position+terrain.terrainData.size*.5f,terrain.terrainData.size);
                if(b.size.x>bounds.size.x&&b.size.z>bounds.size.z)bounds=b;
            }
            var surroundings=GameObject.Find("FAH Mars Planetary Surroundings");
            var outer=surroundings?surroundings.GetComponentInChildren<MeshRenderer>():null;
            if(outer)bounds.Encapsulate(outer.bounds);
            // The authored outer invisible walls define safe airspace, not a terrain
            // renderer (which can cover just one streamed city or decorative mesh).
            var perimeter=FindAnyObjectByType<MarsDangerBoundary>();
            if(perimeter && perimeter.WorldMaxXZ.x>perimeter.WorldMinXZ.x &&
                perimeter.WorldMaxXZ.y>perimeter.WorldMinXZ.y)
            {
                var min=perimeter.WorldMinXZ;var max=perimeter.WorldMaxXZ;
                bounds=new Bounds(new Vector3((min.x+max.x)*.5f,bounds.center.y,(min.y+max.y)*.5f),
                    new Vector3(max.x-min.x,bounds.size.y,max.y-min.y));
            }
            else
            {
                // Fallback must include all playable settlements and the lake.
                bounds.Encapsulate(new Vector3(-344,bounds.center.y,-461));
                bounds.Encapsulate(new Vector3(1810,bounds.center.y,700));
            }
            freeFlightBounds=bounds;
            freeBoundaryReady=true;
            freeDust=new GameObject("Free flight distant Martian dust banks");
            var terrainMaterial = outer ? outer.sharedMaterial : renderer ? renderer.sharedMaterial : null;
            BuildFreeTerrainSkirt(bounds, terrainMaterial);
            BuildFreeTerrainInfill(bounds, terrainMaterial);
            var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");if(!shader)return;
            var tex=new Texture2D(64,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            freeDustAssets.Add(tex);
            var pixels=new Color[4096];
            for(int y=0;y<64;y++)for(int x=0;x<64;x++){
                float d=new Vector2((x-31.5f)/31.5f,(y-31.5f)/31.5f).magnitude;
                float a=1f-Mathf.SmoothStep(0f,1f,d);
                pixels[y*64+x]=new Color(1,1,1,a*Mathf.Lerp(.6f,1f,Mathf.PerlinNoise(x*.09f,y*.09f)));
            }
            tex.SetPixels(pixels);tex.Apply(false,true);
            var mat=new Material(shader){name="Distant rust dust",renderQueue=3000};freeDustAssets.Add(mat);
            mat.SetTexture("_BaseMap",tex);mat.SetFloat("_Surface",1);mat.SetFloat("_ZWrite",0);
            mat.SetFloat("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            
            // The storm follows the actual flight limit, not the distant decorative skirt.
            Bounds storm=freeFlightBounds;
            float ground=bounds.min.y;
            for(int edge=0;edge<4;edge++){
                bool alongX=edge<2;float length=alongX?storm.size.x:storm.size.z;
                int count=Mathf.Clamp(Mathf.CeilToInt(length/140f),3,24);
                Vector3 outward=alongX?Vector3.forward*(edge==0?-1:1):Vector3.right*(edge==2?-1:1);
                for(int i=0;i<count;i++){
                    float f=(i+.5f)/count;
                    Vector3 point=alongX?new Vector3(Mathf.Lerp(storm.min.x,storm.max.x,f),ground,edge==0?storm.min.z:storm.max.z):new Vector3(edge==2?storm.min.x:storm.max.x,ground,Mathf.Lerp(storm.min.z,storm.max.z,f));
                    for(int layer=0;layer<2;layer++){
                        var g=new GameObject("Severe perimeter sandstorm");g.transform.SetParent(freeDust.transform,false);
                        g.transform.position=point+outward*210f+Vector3.up*(layer==0?135f:440f);
                        var ps=g.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                        var main=ps.main;main.loop=true;main.prewarm=true;main.duration=16f;
                        main.startLifetime=new ParticleSystem.MinMaxCurve(12f,16f);
                        main.startSpeed=0f;main.startSize=new ParticleSystem.MinMaxCurve(340f,520f);
                        main.startColor=new ParticleSystem.MinMaxGradient(new Color(.65f,.39f,.23f,.72f),new Color(.83f,.57f,.36f,.88f));
                        main.maxParticles=12;main.simulationSpace=ParticleSystemSimulationSpace.World;
                        main.startRotation=new ParticleSystem.MinMaxCurve(-Mathf.PI,Mathf.PI);
                        var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(150f,170f,150f);
                        var emission=ps.emission;emission.rateOverTime=.85f;
                        var wind=ps.velocityOverLifetime;wind.enabled=true;wind.space=ParticleSystemSimulationSpace.World;
                        wind.x=alongX?new ParticleSystem.MinMaxCurve(9f,15f):new ParticleSystem.MinMaxCurve(-2f,2f);
                        wind.z=alongX?new ParticleSystem.MinMaxCurve(-2f,2f):new ParticleSystem.MinMaxCurve(9f,15f);
                        wind.y=new ParticleSystem.MinMaxCurve(.4f,2f);
                        var fade=ps.colorOverLifetime;fade.enabled=true;
                        var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.15f),new GradientAlphaKey(1,.8f),new GradientAlphaKey(0,1)});fade.color=gradient;
                        var pr=ps.GetComponent<ParticleSystemRenderer>();pr.sharedMaterial=mat;pr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                        ps.Play();
                    }
                }
            }
        }
        void BuildFreeTerrainSkirt(Bounds bounds,Material source)
        {
            if(!source)return;
            // A continuous visual-only annulus overlaps the existing outer terrain.
            const int segments=128,rings=16;
            var vertices=new Vector3[(segments+1)*(rings+1)];
            var uv=new Vector2[vertices.Length];
            var triangles=new List<int>();
            for(int j=0;j<=rings;j++)for(int i=0;i<=segments;i++){
                float angle=i/(float)segments*Mathf.PI*2f;
                float x=Mathf.Cos(angle),z=Mathf.Sin(angle);
                float square=1f/Mathf.Max(Mathf.Abs(x),Mathf.Abs(z));
                float t=j/(float)rings;
                float px=x*square*(bounds.extents.x-35f+t*2800f);
                float pz=z*square*(bounds.extents.z-35f+t*2800f);
                float noise=Mathf.PerlinNoise(px*.003f+19f,pz*.003f+31f);
                float y=bounds.min.y-12f+Mathf.Sin(t*Mathf.PI)*noise*150f;
                int index=j*(segments+1)+i;
                vertices[index]=new Vector3(bounds.center.x+px,y,bounds.center.z+pz);
                uv[index]=new Vector2(px/110f,pz/110f);
                if(j<rings&&i<segments){
                    int b=index+segments+1;
                    triangles.Add(index);triangles.Add(index+1);triangles.Add(b);
                    triangles.Add(index+1);triangles.Add(b+1);triangles.Add(b);
                }
            }
            var mesh=new Mesh{name="Extended Martian horizon"};mesh.vertices=vertices;mesh.uv=uv;mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            freeDustAssets.Add(mesh);
            var skirt=new GameObject("Distant continuous Martian landscape");skirt.transform.SetParent(freeDust.transform,false);
            skirt.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mr=skirt.AddComponent<MeshRenderer>();mr.sharedMaterial=source;mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        void BuildFreeTerrainInfill(Bounds bounds, Material material)
        {
            if (!material) return;
            // Keep the visual fill below the authored roads, terrain meshes, and lake.
            const int columns = 48, rows = 32;
            var vertices = new Vector3[(columns + 1) * (rows + 1)];
            var uv = new Vector2[vertices.Length];
            var indices = new int[columns * rows * 6];
            float ground = bounds.min.y - 12f;
            for (int z = 0; z <= rows; z++)
            for (int x = 0; x <= columns; x++)
            {
                float px = Mathf.Lerp(bounds.min.x, bounds.max.x, x / (float)columns);
                float pz = Mathf.Lerp(bounds.min.z, bounds.max.z, z / (float)rows);
                float edge = Mathf.Min(Mathf.Min(x, columns - x), Mathf.Min(z, rows - z));
                float fade = Mathf.SmoothStep(0f, 1f, edge / 4f);
                float relief = (Mathf.PerlinNoise(px * .009f, pz * .012f) - .5f) * 4f;
                int index = z * (columns + 1) + x;
                vertices[index] = new Vector3(px, ground + (5f + relief) * fade, pz);
                uv[index] = new Vector2((px - bounds.center.x) / 110f, (pz - bounds.center.z) / 110f);
                if (x >= columns || z >= rows) continue;
                int upper = index + columns + 1;
                int triangle = (z * columns + x) * 6;
                indices[triangle] = index;
                indices[triangle + 1] = upper;
                indices[triangle + 2] = index + 1;
                indices[triangle + 3] = index + 1;
                indices[triangle + 4] = upper;
                indices[triangle + 5] = upper + 1;
            }

            var mesh = new Mesh { name = "Mars aerial regolith infill", vertices = vertices, uv = uv, triangles = indices };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            freeDustAssets.Add(mesh);
            var fill = new GameObject("Mars aerial regolith infill");
            fill.transform.SetParent(freeDust.transform, false);
            fill.AddComponent<MeshFilter>().sharedMesh = mesh;
            var surface = fill.AddComponent<MeshRenderer>();
            surface.sharedMaterial = material;
            surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Transform freeStation;
        float freeDockAt=-1f;
        Vector3 freeDockStart;
        Quaternion freeDockRotation;
        void EnterFreeJetOrbit(Vector3 entry)
        {
            freeEntry=entry;freeInSpace=true;
            UseOrbitFlightAudio();
            StopSurfaceCombatAudio();
            spaceFlightScene=UnityEngine.SceneManagement.SceneManager.CreateScene("Space Flight");
            freeOrbit=new GameObject("Free roam Mars orbit");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(freeOrbit,spaceFlightScene);
            freeOrbit.transform.position=new Vector3(entry.x,2850f,entry.z);
            var asset=Resources.Load<GameObject>("WorldAdditions/invasion-mars");
            OrbitalBackdrop.BuildMars(freeOrbit.transform,asset,freeOrbitAssets);
            BuildFreeSolarSystem(freeOrbit.transform);
            freeOrbit.AddComponent<PlanetaryNavigation>();
            freeAsteroids=freeOrbit.AddComponent<FreeOrbitAsteroids>();freeAsteroids.Build();
            var stationAsset=Resources.Load<GameObject>("WorldAdditions/free-orbit-station");
            if(stationAsset){
                var station=Instantiate(stationAsset,freeOrbit.transform,false);
                station.name="Mars Orbital Station";
                freeStation=station.transform;
                station.transform.localScale*=2.5f;
                station.transform.localPosition=Quaternion.Euler(0,freeJetYaw,0)*new Vector3(150f,55f,480f);
                station.transform.localRotation=Quaternion.Euler(0,35f,0);
                foreach(var collider in station.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                foreach(var renderer in station.GetComponentsInChildren<Renderer>(true)){
                    var materials=renderer.sharedMaterials;
                    for(int i=0;i<materials.Length;i++){
                        if(!materials[i])continue;
                        var m=new Material(materials[i]);freeOrbitAssets.Add(m);
                        if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",m.GetColor("_BaseColor")*.48f+new Color(0,0,0,.52f));
                        if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",.35f);
                        if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",.42f);
                        materials[i]=m;
                    }
                    renderer.sharedMaterials=materials;
                }
                var shader=Shader.Find("Universal Render Pipeline/Unlit");
                if(shader){
                    var renderers=station.GetComponentsInChildren<MeshRenderer>();
                    var red=new Material(shader);red.SetColor("_BaseColor",new Color(1,.08f,.04f));freeOrbitAssets.Add(red);
                    var blue=new Material(shader);blue.SetColor("_BaseColor",new Color(.08f,.7f,1));freeOrbitAssets.Add(blue);
                    int count=0;
                    foreach(var renderer in renderers){
                        var mesh=renderer.GetComponent<MeshFilter>();if(!mesh||!mesh.sharedMesh||!mesh.sharedMesh.isReadable)continue;
                        var vertices=mesh.sharedMesh.vertices;if(vertices.Length==0)continue;
                        for(int j=0;j<4&&count<32;j++){
                            var point=renderer.transform.TransformPoint(vertices[(j*7919+count*113)%vertices.Length]);
                            var beacon=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                            beacon.name="Hull navigation light";beacon.transform.SetParent(station.transform,true);
                            beacon.transform.position=point;beacon.transform.localScale=Vector3.one*.32f;
                            beacon.GetComponent<Collider>().enabled=false;Destroy(beacon.GetComponent<Collider>());
                            beacon.GetComponent<Renderer>().sharedMaterial=count%3==0?blue:red;count++;
                        }
                        if(count>=32)break;
                    }
                }
                station.AddComponent<FreeOrbitStationSpin>();
            }else Debug.LogWarning("Orbital station missing: run Tools / Far Away Home / Space / Install Orbital Station.");
            if(stationAsset){var mine=Instantiate(stationAsset,freeOrbit.transform,false);mine.name="Khepri abandoned mining outpost";miningStation=mine.transform;mine.transform.localPosition=FreeOrbitAsteroids.Center+new Vector3(0,135,0);mine.transform.localScale*=1.35f;foreach(var c in mine.GetComponentsInChildren<Collider>(true))c.enabled=false;}
            if(!miningStation){
                var fallback=GameObject.CreatePrimitive(PrimitiveType.Cube);
                fallback.name="Khepri mining outpost fallback";fallback.transform.SetParent(freeOrbit.transform,false);
                fallback.transform.localPosition=FreeOrbitAsteroids.Center+Vector3.up*135f;
                fallback.transform.localScale=new Vector3(80,35,65);fallback.GetComponent<Collider>().enabled=false;miningStation=fallback.transform;
            }
            Debug.Log("[Khepri] Mining outpost spawned at "+miningStation.position);
            AddStarField(freeOrbit.transform,1800f);
            OrbitalBackdrop.AddNebula(freeOrbit.transform,freeOrbitAssets);
            if(fightStars)freeOrbitAssets.Add(fightStars);
            if(freeDust)freeDust.SetActive(false);
            freeOrbit.AddComponent<OrbitalDustVisual>().Build(FreeOrbitAsteroids.Center);
            var visuals=freeOrbit.AddComponent<OrbitalVisualV2>();visuals.Setup(cinema,OrbitalLayer,freeStation,miningStation);
            freeOrbit.AddComponent<OrbitalTraffic>().Build(freeStation,miningStation,OrbitalLayer);
            SetRenderLayer(freeOrbit.transform,OrbitalLayer);
            var light=new GameObject("Free orbit sunlight").AddComponent<Light>();
            light.transform.SetParent(freeOrbit.transform,false);
            light.type=LightType.Directional;light.intensity=2.2f;light.color=new Color(1,.97f,.92f);light.cullingMask=1<<OrbitalLayer;
            var fill=new GameObject("Planet reflected light").AddComponent<Light>();fill.transform.SetParent(freeOrbit.transform,false);fill.type=LightType.Directional;fill.color=new Color(.27f,.53f,.8f);fill.intensity=.65f;fill.cullingMask=1<<OrbitalLayer;fill.transform.rotation=Quaternion.LookRotation(FreeSunDirection);
            light.transform.rotation=Quaternion.LookRotation(-FreeSunDirection);
            SetRenderLayer(freeJet,OrbitalLayer);
            if(!freeJet.GetComponent<FreeJetThrusters>())freeJet.gameObject.AddComponent<FreeJetThrusters>();
            freeJet.position=freeOrbit.transform.position;
            freeJetPitch=0;
            cinema.cullingMask=1<<OrbitalLayer;cinema.clearFlags=CameraClearFlags.SolidColor;
            cinema.backgroundColor=new Color(.004f,.007f,.018f);cinema.farClipPlane=10000f;
            EnsureTravelCarrier();
            cinema.transform.SetPositionAndRotation(freeJet.position-freeJet.forward*16f+Vector3.up*6.3f,freeJet.rotation);
        }
        void ReturnFreeJetToMars()
        {
            freeInSpace=false;
            SetFreeFlightAudio(shipEngine, .14f, true, .55f);
            var exhaust=freeJet.GetComponent<FreeJetThrusters>();if(exhaust)Destroy(exhaust);
            ClearFreeOrbit();
            if(freeDust)freeDust.SetActive(true);
            SetRenderLayer(freeJet,freeJetLayer);
            cinema.cullingMask=freeSurfaceMask;cinema.clearFlags=freeSurfaceClear;
            cinema.backgroundColor=freeSurfaceColor;cinema.farClipPlane=freeSurfaceFar;
            freeJet.position=freeEntry-Vector3.up*100f;freeJetPitch=25f;
            freeJet.rotation=Quaternion.Euler(freeJetPitch,freeJetYaw,0);
            cinema.transform.SetPositionAndRotation(freeJet.position-freeJet.forward*16f+Vector3.up*6.3f,freeJet.rotation);
        }
        void OnFreeJetWreck()
        {
            if (!freeJet) return;
            var wreck = freeJet;
            wreck.name = "Interceptor wreck";
            if (wreck.TryGetComponent<FreeJetThrusters>(out var thrusters)) thrusters.enabled = false;
            SetFreeFlightAudio(null);
            Destroy(wreck.gameObject, 16f);
            StartCoroutine(RecoverFromJetWreck(wreck));
        }

        System.Collections.IEnumerator RecoverFromJetWreck(Transform wreck)
        {
            yield return new WaitForSecondsRealtime(.9f);
            if (!wreck || freeJet != wreck) yield break;
            EndFreeJet(leaveWreck: true);
            GetComponent<FreeRoamSession>()?.Notify("Interceptor destroyed. Returned to your boarding point.");
        }

        void EndFreeJet(bool docked=false, bool returnToBoardingPoint=true, bool leaveWreck=false)
        {
            SetFreeCockpit(false);
            ClearFlightObstacles();
            LeaveShipInterior();
            padLaunchStarted = -1f;
            if(docked){orbitalReturnOrigin=freeJetOrigin;orbitalReturnFacing=freeJetFacing;orbitalReturnEntry=freeEntry;orbitalReturnSaved=true;Debug.Log("[Airlock] Mars return coordinates saved: "+orbitalReturnOrigin);}
            // Keep the last successful docking journey available across controller cleanup.
            freeDepartureAt=-1f;freeDockAt=-1f;freeTransition=0;freeTurning=false;freeBoundaryReady=false;
            ClearFreeOrbit();freeInSpace=false;
            if(freeDust)Destroy(freeDust);freeDust=null;
            foreach(var asset in freeDustAssets)if(asset)Destroy(asset);freeDustAssets.Clear();
            SetFreeFlightAudio(null);
            freeFlightAudio = null;
            if(freeJet && !leaveWreck)Destroy(freeJet.gameObject);
            freeJet=null;
            freeJetIntegrity=null;
            ReleaseCamera();
            // Normal cancellation returns to the boarding location.
            var session=GetComponent<FreeRoamSession>();
            if(returnToBoardingPoint&&!docked&&session&&player&&!player.IsDead){session.TravelOnMars(freeJetOrigin,freeJetFacing);SonyaRescue.Arrive(player.transform.position);}
        }
        void TickFreeDock()
        {
            if(!dockTarget){freeDockAt=-1f;return;}
            float t=Mathf.Clamp01((Time.unscaledTime-freeDockAt)/7f);
            Vector3 outward=(freeDockStart-dockTarget.position).normalized;
            Vector3 target=dockTarget.position+outward*45f;
            Vector3 direction=target-freeDockStart;
            Quaternion facing=direction.sqrMagnitude>1f?Quaternion.LookRotation(direction):freeDockRotation;
            freeJet.SetPositionAndRotation(Vector3.Lerp(freeDockStart,target,Mathf.SmoothStep(0,1,t)),Quaternion.Slerp(freeDockRotation,facing,Mathf.Clamp01(t*3)));
            Vector3 offset=freeJet.right*19f-freeJet.forward*22f+Vector3.up*8f;
            cinema.transform.SetPositionAndRotation(freeJet.position+offset,Quaternion.LookRotation(-offset));
            if(t<1f)return;
            var session=GetComponent<FreeRoamSession>();
            if(!session)session=FindAnyObjectByType<FreeRoamSession>();
            bool mine=dockTarget==miningStation;
            if(!session || !OrbitalStationHub.Ensure(mine)){freeDockAt=-1f;Debug.LogWarning("[Orbital docking] Station or session unavailable; remaining in orbit.");return;}
            EndFreeJet(true);
            session.TravelOnMars((mine?OrbitalStationHub.MiningDock:OrbitalStationHub.Dock)+new Vector3(0,.25f,35f),Quaternion.identity);
            Debug.Log("[Orbital docking] Player transferred to station concourse: "+player.transform.position);
        }
        void DrawFreeJet()
        {
            if (PhotoMode.IsActive || Time.timeScale<=0f) return;
            if (DrawCarrierLanding()) return;
            if (DrawShipInterior()) return;
            if (padLaunchStarted >= 0f)
            {
                ReadableGameText.DrawNotice("MARS SPACEPORT · AUTOMATIC DEPARTURE", .83f);
                return;
            }
            SonyaRescue.DrawRadio();
            if(freeDepartureAt>=0f){GUI.Box(new Rect(Screen.width*.25f,Screen.height*.8f,Screen.width*.5f,55f),"AIRLOCK CLEAR · AUTOMATIC ORBITAL DEPARTURE");return;}
            if(freeDockAt>=0f){GUI.Box(new Rect(Screen.width*.25f,Screen.height*.8f,Screen.width*.5f,55f),"DOCKING CLEARANCE GRANTED · AUTOMATIC APPROACH");return;}
            if(freeTransition!=0){DrawFreeTransition();return;}
            if (lunarPhase != LunarPhase.None) { DrawLunarFlight(); return; }
            if (freeInSpace && freeOrbit && freeOrbit.TryGetComponent<PlanetaryNavigation>(out var nav))
                nav.Draw(freeJet, cinema, ReadyLanding);
            if(freeInSpace&&freeAsteroids&&cinema)OrbitalVisualV2.DrawHUD(freeJet,freeJetSpeed,freeAsteroids.Shields,freeStation,miningStation);
            if(freeInSpace&&miningStation&&cinema){
                Vector3 delta=miningStation.position-freeJet.position;
                var p=cinema.WorldToScreenPoint(miningStation.position);
                var local=freeJet.InverseTransformDirection(delta.normalized);
                float bearing=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
                float elevation=Mathf.Atan2(local.y,new Vector2(local.x,local.z).magnitude)*Mathf.Rad2Deg;
                string direction=Mathf.Abs(bearing)<12?"AHEAD":bearing>0?"TURN RIGHT":"TURN LEFT";
                if(Mathf.Abs(elevation)>12)direction+=elevation>0?" / UP":" / DOWN";
                GUI.Box(new Rect(Screen.width*.5f-180,85,360,65),"KHEPRI MINING OUTPOST · "+delta.magnitude.ToString("0")+" m\n"+direction+" · "+Mathf.Abs(bearing).ToString("0")+"°"+(delta.magnitude<350?" · E / A dock":""));
                if(p.z>0&&p.x>0&&p.x<Screen.width&&p.y>0&&p.y<Screen.height)GUI.Box(new Rect(Mathf.Clamp(p.x-100,0,Mathf.Max(0,Screen.width-200)),Mathf.Clamp(Screen.height-p.y-50,155,Mathf.Max(155,Screen.height-90)),200,42),"KHEPRI · "+delta.magnitude.ToString("0")+" m");
            }
            if(freeInSpace && freeStation && cinema){
                var screen=cinema.WorldToScreenPoint(freeStation.position);
                if(screen.z>0 && screen.x>0 && screen.x<Screen.width && screen.y>0 && screen.y<Screen.height){
                    GUI.Box(new Rect(Mathf.Clamp(screen.x-125,0,Mathf.Max(0,Screen.width-250)),Mathf.Clamp(Screen.height-screen.y-65,80,Mathf.Max(80,Screen.height-120)),250,42),$"MARS ORBITAL STATION · {Vector3.Distance(freeJet.position,freeStation.position):0} m");
                }
            }
            if(!freeInSpace){
                Color old=GUI.color;
                float altitude=Mathf.InverseLerp(180f,650f,freeJet.position.y-freeJetOrigin.y);
                GUI.color=new Color(.72f,.48f,.33f,altitude*.16f);
                GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
                GUI.color=old;
            }
            GUI.Box(new Rect(Screen.width*.25f,20f,Screen.width*.5f,52f),
                $"{(freeInSpace ? "MARS ORBIT" : "MARS ATMOSPHERE")}  |  {freeJetSpeed*3.6f:0} km/h  |  {(freeInSpace ? "SPACE FLIGHT" : $"ALT {freeJet.position.y-freeJetOrigin.y:0} m")}");
            if(!freeInSpace&&freeBoundaryReady){
                Vector3 p=freeJet.position;
                float distance=Mathf.Min(p.x-freeFlightBounds.min.x,freeFlightBounds.max.x-p.x,p.z-freeFlightBounds.min.z,freeFlightBounds.max.z-p.z);
                if(freeTurning||distance<35f){
                    Color old=GUI.color;
                    GUI.color=new Color(1f,.75f,.36f,1f);
                    var style=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleCenter,wordWrap=true,fontSize=Mathf.Clamp(Screen.height/42,14,24)};
                    GUI.Box(new Rect(Screen.width*.19f,85f,Screen.width*.62f,76f),
                        freeTurning?"SEVERE DUST STORM · VISIBILITY CRITICAL\nAutopilot initiating emergency turnaround.":"WARNING · SEVERE DUST STORM AHEAD\nDangerous flight conditions. Turn back to safe airspace.",style);
                    GUI.color=old;
                }
            }
            bool nearPlanet = freeInSpace && freeOrbit && freeOrbit.TryGetComponent<PlanetaryNavigation>(out var guidance) &&
                guidance.NearbySurface(freeJet.position) != PlanetaryNavigation.Arrival.None;
            if (freeInSpace && Time.unscaledTime < flightObstructionUntil)
                ReadableGameText.DrawNotice("HULL PROXIMITY   ·   Steer clear or request docking", .72f);
            if (!nearPlanet)
            {
                string controls = freeInSpace
                    ? "I / Y: board carrier   |   J / D-pad Down: Earth   |   N / D-pad Right: destinations   |   L / D-pad Up: arm"
                    : "Climb to 650 m to enter space   |   Shift / LB: boost   |   Ctrl / LT: brake   |   E / X: jetpack exit";
                if (carrierPiloting) controls = freeInSpace
                    ? "CARRIER · I / Y stand · V / R3 bridge view · J Earth · N destinations · L arm approach"
                    : "CARRIER · I / Y stand · V / R3 bridge view · Shift boost · Ctrl brake · E / A land at spaceport";
                if (!carrierPiloting) controls += freeInSpace ? "   |   V / D-pad Left: view" : "   |   V / Y: view";
                GUI.Box(new Rect(Screen.width*.06f,Screen.height-49f,Screen.width*.88f,42f),controls);
            }
        }

        void PreparePursuit()
        {
            EndMayCombatMotion();
            humanFighterPrefab = PlayerJet.LoadPrefab();
            earthFighterPrefab = Resources.Load<GameObject>("WorldAdditions/invasion-earth-gunship");
            if (!earthFighterPrefab) earthFighterPrefab = Resources.Load<GameObject>("WorldAdditions/invasion-earth-fighter");
            if (!humanFighterPrefab || !earthFighterPrefab)
            {
                Debug.LogWarning("Fighter assets missing. Proceeding to the ground debrief.");
                SetPhase(Phase.Debrief);
                return;
            }
            pads[0] = Ground(new Vector3(1030f, -5.96f, -74.5f));
            pads[1] = Ground(new Vector3(1045f, -5.96f, -70.5f));
            pads[2] = Ground(new Vector3(1066f, -5.96f, -72f));
            leadJet = Fighter(humanFighterPrefab, group.transform, "Maxim's interceptor");
            mayJet = Fighter(humanFighterPrefab, group.transform, "Maxime's interceptor");
            enemyJet = Fighter(earthFighterPrefab, group.transform, "Earth squadron leader");
            alternateLanding = false;
            PlaceInterceptorPads();
            AddShipEngine(leadJet, shipEngine, .14f, .55f);
            AddShipEngine(mayJet, shipEngine, .11f);
            AddShipEngine(enemyJet, carrierEngine, .17f);
            PoseStreetFighters(0f);
            PoseCommanderDeparture(0f);
            commanderDepartureAt = Time.unscaledTime;
            SetPhase(Phase.Runway);
        }

        static Transform Fighter(GameObject asset, Transform parent, string label)
        {
            var fighter = Instantiate(asset, parent, false);
            fighter.name = label;
            return fighter.transform;
        }

        void TickRunway(float elapsed)
        {
            if (!leadJet || !enemyJet) { SetPhase(Phase.Debrief); return; }
            float departure = CommanderDeparture();
            PoseCommanderDeparture(departure);
            if (escapeCommander)
            {
                escapeCommander.position = Vector3.MoveTowards(escapeCommander.position, pads[2], 6.5f * Time.deltaTime);
                Face(escapeCommander, pads[2]);
                escapeCommander.GetComponent<InvasionCombatMotion>()?.Step(InvasionCombatMotion.Pose.Walk);
                if (departure > .2f) escapeCommander.gameObject.SetActive(false);
            }
            if (!player.isActiveAndEnabled || FieldTerminal.CapturesInput || PhotoMode.IsActive || !NearLaunch()) return;
            bool board = Keyboard.current?.eKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonWest.wasPressedThisFrame == true;
            if (!board) return;
            if (escapeCommander) escapeCommander.gameObject.SetActive(false);
            TakeCamera();
            SetPhase(Phase.Launching);
            PlayEnemySound(SciFiSoundBank.Get(SciFiSoundBank.Cue.Launch),leadJet.position,.44f,1f,.2f);
            TrackStreetFighters(0f, false);
        }

        bool NearLaunch() => leadJet &&
            (player.transform.position - InterceptorBoardingPoint(pads[0])).sqrMagnitude <= 4.2f * 4.2f;

        void TickLaunch(float elapsed)
        {
            float lift = Mathf.Clamp01(elapsed / LaunchDuration);
            if (may && lift < .3f) may.position = Vector3.MoveTowards(may.position, pads[1] + Vector3.forward * 1.7f, 4f * Time.deltaTime);
            PoseStreetFighters(lift);
            PoseCommanderDeparture(CommanderDeparture());
            TrackStreetFighters(lift, false);
            if (lift >= 1f)
            {
                BeginCitySortie();
            }
        }

        static Vector3 RunwayOffset(float lift, float drift)
        {
            // Keep each aircraft over its pad until it has cleared the rooftops.
            float climb = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .87f, lift));
            float advance = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.68f, 1f, lift));
            return new Vector3(advance * drift, climb * 76f, 0f);
        }

        void PoseStreetFighters(float lift)
        {
            Pose(leadJet, pads[0] + Vector3.up * fighterClearance[0], lift, 38f);
            Pose(mayJet, pads[1] + Vector3.up * fighterClearance[1], Mathf.Clamp01((lift - .07f) / .93f), 38f);

            static void Pose(Transform fighter, Vector3 pad, float t, float drift)
            {
                float pitch = Mathf.SmoothStep(0f, -17f, Mathf.InverseLerp(.68f, 1f, t));
                fighter.SetPositionAndRotation(pad + RunwayOffset(t, drift), Quaternion.Euler(pitch, RunwayYaw, 0f));
            }
        }

        float CommanderDeparture() => Mathf.Clamp01((Time.unscaledTime - commanderDepartureAt - 1.35f) / 4.5f);

        void PoseCommanderDeparture(float progress)
        {
            if (!enemyJet) return;
            var climb = RunwayOffset(progress, 49f);
            enemyJet.SetPositionAndRotation(pads[2] + Vector3.up * fighterClearance[2] + climb,
                Quaternion.Euler(-19f * Mathf.InverseLerp(.68f, 1f, progress), RunwayYaw, 0f));
        }

        void TrackStreetFighters(float altitude, bool returning)
        {
            var focus = Vector3.Lerp(leadJet.position, mayJet.position, .38f) + Vector3.up * 1.45f;
            float highCamera = Mathf.InverseLerp(.44f, 1f, altitude);
            var offset = new Vector3(returning ? -20f : -22f, 4.4f + highCamera * 8f, -2.4f - highCamera * 6f);
            if (cinema) cinema.fieldOfView = Mathf.Lerp(61f, 55f, highCamera);
            SetStreetFlightCamera(focus, offset);
        }

        void SetStreetFlightCamera(Vector3 focal, Vector3 offset)
        {
            if (cinema) cinema.transform.SetPositionAndRotation(focal + offset, Quaternion.LookRotation(-offset));
        }

        void BeginDogfight()
        {
            orbit = new GameObject("High orbit dogfight");
            orbit.transform.SetParent(group.transform, false);
            orbit.transform.position = new Vector3(battleStart.x, 2850f, battleStart.z);
            var orbitBearing = Quaternion.Euler(0f, RunwayYaw, 0f);
            var planetPosition = orbitBearing * new Vector3(135, -114, 375);
            if (ShadowsActive)
                CreateShadowsOrbitalEarth(orbit.transform, planetPosition, 230f);
            else
            {
                var globeAsset = Resources.Load<GameObject>("WorldAdditions/invasion-mars");
                if (globeAsset)
                {
                    var planet = Instantiate(globeAsset, orbit.transform, false);
                    planet.transform.localPosition = planetPosition;
                    planet.transform.localScale = Vector3.one * .23f;
                    planet.transform.localRotation = Quaternion.Euler(13, 135, 17);
                }
            }
            leadJet.SetParent(orbit.transform, true);
            mayJet.SetParent(orbit.transform, true);
            enemyJet.SetParent(orbit.transform, true);
            AddStarField(orbit.transform, 680f);
            if (!ShadowsActive)
            {
                var asteroids = new GameObject("Mission asteroid belt");
                asteroids.transform.SetParent(orbit.transform, false);
                asteroids.AddComponent<FreeOrbitAsteroids>().BuildMissionBackdrop(orbitBearing);
            }
            SetRenderLayer(orbit.transform, OrbitalLayer);
            var light = new GameObject(ShadowsActive ? "Sunlight above Earth" : "Sunlight above Mars").AddComponent<Light>();
            light.transform.SetParent(orbit.transform, false);
            light.type = LightType.Directional;
            light.intensity = 2.6f;
            light.cullingMask = 1 << OrbitalLayer;
            light.transform.localRotation = Quaternion.Euler(32, -43, 0);
            streetMask = cinema.cullingMask;
            streetClear = cinema.clearFlags;
            streetBackground = cinema.backgroundColor;
            streetFar = cinema.farClipPlane;
            streetFov = cinema.fieldOfView;
            orbitalView = true;
            cinema.cullingMask = 1 << OrbitalLayer;
            cinema.clearFlags = CameraClearFlags.SolidColor;
            cinema.backgroundColor = new Color(.004f, .007f, .018f);
            cinema.farClipPlane = 1000f;
            ApplySpaceSky();
            FitInterceptorView();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ResetDogfight();
            SetPhase(Phase.Dogfight);
            if (!ShadowsActive) BeginFirstOrbitCloseup();
        }

        GameObject firstOrbitStage;
        Transform firstOrbitHead;
        float firstOrbitEnd;
        bool firstOrbitPlayed;

        void BeginFirstOrbitCloseup()
        {
            if (firstOrbitPlayed || !may || !mayJet || !cinema) return;
            firstOrbitPlayed = true;
            var cockpit = Resources.Load<GameObject>("WorldAdditions/invasion-wasp-cockpit");
            if (!cockpit) return;
            firstOrbitStage = new GameObject("Maxime first orbit closeup");
            firstOrbitStage.SetActive(false);
            firstOrbitStage.transform.SetParent(mayJet, false);
            var interior = Instantiate(cockpit, firstOrbitStage.transform, false);
            interior.transform.localPosition = new Vector3(0f, 1.19f, .48f);
            var actor = Instantiate(may.gameObject, firstOrbitStage.transform, false);
            actor.name = "Maxime cinematic double";
            actor.transform.localPosition = new Vector3(0f, .15f, .48f);
            actor.transform.localRotation = Quaternion.identity;
            actor.transform.localScale = may.lossyScale;
            foreach (var behaviour in actor.GetComponentsInChildren<MonoBehaviour>(true))
                behaviour.enabled = false;
            foreach (var collider in actor.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (var body in actor.GetComponentsInChildren<Rigidbody>(true))
                body.isKinematic = true;
            foreach (var source in actor.GetComponentsInChildren<AudioSource>(true))
                source.enabled = false;
            foreach (var agent in actor.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true))
                agent.enabled = false;
            foreach (var camera in actor.GetComponentsInChildren<Camera>(true))
                camera.enabled = false;
            foreach (var listener in actor.GetComponentsInChildren<AudioListener>(true))
                listener.enabled = false;
            foreach (var animator in actor.GetComponentsInChildren<Animator>(true))
            {
                animator.applyRootMotion = false;
                if (animator.isHuman && !firstOrbitHead)
                    firstOrbitHead = animator.GetBoneTransform(HumanBodyBones.Head);
                animator.enabled = false;
            }
            if (!firstOrbitHead)
            {
                Destroy(firstOrbitStage);
                firstOrbitStage = null;
                return;
            }
            SetRenderLayer(firstOrbitStage.transform, OrbitalLayer);
            // Hide the exterior shell during the interior shot; restore it afterwards.
            firstOrbitHull = mayJet.GetComponentsInChildren<Renderer>(true);
            firstOrbitHullStates = new bool[firstOrbitHull.Length];
            for (int i = 0; i < firstOrbitHull.Length; i++)
            {
                var renderer = firstOrbitHull[i];
                firstOrbitHullStates[i] = renderer.enabled;
                if (!renderer.transform.IsChildOf(firstOrbitStage.transform)) renderer.enabled = false;
            }
            firstOrbitStage.SetActive(true);
            actor.SetActive(true);
            var lip = actor.GetComponent<CompanionAudioLipSync>();
            if (lip) lip.enabled = true;
            CompanionCameraOverlay.SetFlightComms(may, false);
            Speak("", "Maxime", "Max, how do you like my flying skills? God, I love this adrenaline!", true, actor.transform);
            firstOrbitEnd = Mathf.Max(Time.unscaledTime + 7f, subtitleUntil + .35f);
            cinema.fieldOfView = 42f;
            cinema.nearClipPlane = .035f;
            TickFirstOrbitCloseup();
        }

        Renderer[] firstOrbitHull;
        bool[] firstOrbitHullStates;

        bool TickFirstOrbitCloseup()
        {
            if (!firstOrbitStage) return false;
            if (!firstOrbitHead || !cinema || Time.unscaledTime >= firstOrbitEnd)
            {
                EndFirstOrbitCloseup();
                if (cinema && leadJet)
                {
                    SetCockpitMode(SelectedView == MissionView.FirstPerson);
                    SetFlightCamera(Quaternion.Euler(turnPitch, turnYaw, 0f));
                }
                CompanionCameraOverlay.SetFlightComms(may, true);
                return true;
            }
            var face = firstOrbitHead.position + mayJet.up * .035f;
            var eye = face + mayJet.forward * .72f + mayJet.right * .12f;
            cinema.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(face - eye, mayJet.up));
            return true;
        }

        void EndFirstOrbitCloseup()
        {
            if (!firstOrbitStage) return;
            StopStoryDialogue();
            for (int i = 0; i < firstOrbitHull.Length; i++)
                if (firstOrbitHull[i]) firstOrbitHull[i].enabled = firstOrbitHullStates[i];
            firstOrbitStage.SetActive(false);
            Destroy(firstOrbitStage);
            firstOrbitStage = null;
            firstOrbitHead = null;
        }

        void ResetDogfight()
        {
            bankAngle=0;
            ClearFlightCinematics();
            if (phase == Phase.Dogfight) BeginFlightChaos(1f);
            ClearBolts();
            ClearJetDamage(leadJet);
            ClearJetDamage(enemyJet);
            ownHull = FighterHull;
            flightShield = FlightShieldMax;
            rollAt = reverseAt = -10f;
            enemyHull = urbanSortie ? 310f : CommanderHull;
            flightTime = turnPitch = 0f;
            turnYaw = RunwayYaw;
            velocity = 37f;
            ownFire = enemyFire = wingFire = lastDamage = nextEnemyBurst = 0f;
            burstRemaining = 0;
            fighterDestroyed = false;
            pursuitLinePlayed = false;
            finalThreatPlayed = false;
            var arrivalHeading = Quaternion.Euler(0f, RunwayYaw, 0f);
            leadJet.localPosition = arrivalHeading * new Vector3(0f, 10f, -85f);
            leadJet.localRotation = arrivalHeading;
            mayJet.localPosition = arrivalHeading * new Vector3(-21f, 15f, -90f);
            mayJet.localRotation = arrivalHeading;
            enemyJet.localPosition = arrivalHeading * new Vector3(5f, 11.5f, 14f);
            enemyVelocity = Vector3.zero;
            hitFlashUntil = 0f;
            enemyJet.localRotation = arrivalHeading * Quaternion.Euler(8f, 7f, 0f);
            leadJet.gameObject.SetActive(true);
            enemyJet.gameObject.SetActive(true);
            RestartAssaultFlight();
            ResetShadowsEscort();
            SetFlightCamera(arrivalHeading);
        }

        void TickDogfight()
        {
            if (!cinema || PhotoMode.IsActive || FieldTerminal.CapturesInput || Time.timeScale <= 0f ||
                PlayerJet.PauseChangedFrame==Time.frameCount) return;
            if (TickFirstOrbitCloseup()) return;
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (fighterDestroyed)
            {
                if (Time.unscaledTime >= stumbleUntil &&
                    (keys?.rKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)) ResetDogfight();
                return;
            }

            if (keys?.vKey.wasPressedThisFrame==true || (phase==Phase.OrbitCruise ?
                pad?.dpad.left.wasPressedThisFrame==true : pad?.buttonNorth.wasPressedThisFrame==true))
                SelectedView=SelectedView==MissionView.FirstPerson ? MissionView.ThirdPerson : MissionView.FirstPerson;
            bool firstPerson = SelectedView == MissionView.FirstPerson;
            if (cockpitView != (firstPerson && cockpitAvailable)) SetCockpitMode(firstPerson);
            float dt = Mathf.Min(.05f, Time.unscaledDeltaTime);
            flightTime += dt;
            var steer = pad != null ? pad.rightStick.ReadValue() : Vector2.zero;
            if (keys != null)
            {
                steer.x += (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1 : 0) -
                    (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1 : 0);
                steer.y += (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1 : 0) -
                    (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1 : 0);
            }
            var mouse = Mouse.current;
            var m = mouse != null ? Vector2.ClampMagnitude(mouse.delta.ReadValue(), 120f) : Vector2.zero;
            missionSteering.Turn(ref turnYaw,ref turnPitch,steer,m,dt,74f);
            if (phase == Phase.Dogfight)
            {
                if (flightTime > rollAt + 1.5f && (keys?.qKey.wasPressedThisFrame == true || pad?.rightShoulder.wasPressedThisFrame == true))
                { rollAt = flightTime; rollDirection = steer.x < 0 ? 1 : -1; }
                if (flightTime > reverseAt + 2f && (keys?.xKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true))
                { reverseAt = flightTime; reverseYaw = turnYaw; }
                if (flightTime - reverseAt < .65f) turnYaw = reverseYaw + 180f * Mathf.SmoothStep(0,1,(flightTime-reverseAt)/.65f);
                else if (flightTime - reverseAt < .65f + dt) turnYaw = reverseYaw + 180f;
                if (flightTime > lastDamage + 3f) flightShield = Mathf.Min(FlightShieldMax, flightShield + 24f*dt);
            }
            bool boost = keys?.leftShiftKey.isPressed == true || pad?.leftShoulder.isPressed == true;
            bool brake = keys?.leftCtrlKey.isPressed == true || pad?.leftTrigger.ReadValue() > .4f;
            velocity = Mathf.MoveTowards(velocity, boost ? 85f : brake ? 23f : 41f, 67f * dt);
            var heading = Quaternion.Euler(turnPitch, turnYaw, 0);
            Vector3 travel = leadJet.localPosition + heading * Vector3.forward * velocity * dt;
            Vector3 airCenter = urbanSortie ? new Vector3(66f, 84f, 0f) : Vector3.zero;
            if ((travel - airCenter).magnitude > FlightRadius || (!urbanSortie && Mathf.Abs(travel.y) > FlightCeiling))
            {
                var home = Quaternion.LookRotation((airCenter - leadJet.localPosition).normalized);
                heading = Quaternion.RotateTowards(heading, home, 145f * dt);
                turnYaw = heading.eulerAngles.y;
                turnPitch = Mathf.DeltaAngle(0, heading.eulerAngles.x);
                travel = leadJet.localPosition + heading * Vector3.forward * velocity * dt;
                travel = airCenter + Vector3.ClampMagnitude(travel - airCenter, FlightRadius);
                if (!urbanSortie) travel.y = Mathf.Clamp(travel.y, -FlightCeiling, FlightCeiling);
            }
            if (urbanSortie)
            {
                if (Physics.Raycast(orbit.transform.TransformPoint(travel + Vector3.up * 10f), Vector3.down, out var roof,
                    65f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !roof.transform.IsChildOf(orbit.transform))
                    travel.y = Mathf.Max(travel.y, roof.point.y - orbit.transform.position.y + 13f);
                travel.y = Mathf.Clamp(travel.y, 69f, 118f);
            }
            leadJet.localPosition = travel;
            bankAngle=missionSteering.bank;
            leadJet.rotation = heading * Quaternion.Euler(0f, 0f, bankAngle + (flightTime-rollAt < .65f ? rollDirection*360f*Mathf.SmoothStep(0,1,(flightTime-rollAt)/.65f) : 0f));

            SetFlightCamera(heading);
            if (phase == Phase.OrbitCruise)
            {
                FollowCruiseWing(dt);
                if (keys?.tabKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true)
                    alternateLanding = alternateLandingAvailable && !alternateLanding;
                if (keys?.eKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true)
                    BeginReturn();
                return;
            }
            float t = flightTime;
            if (!ShadowsActive && !pursuitLinePlayed && t > .85f && Time.unscaledTime >= subtitleUntil)
            {
                pursuitLinePlayed = true;
                Speak("norman_give_up", "Commander", "You have no chance. Give up.");
            }
            else if (!ShadowsActive && !finalThreatPlayed && enemyHull < CommanderHull * .5f && Time.unscaledTime >= subtitleUntil)
            {
                finalThreatPlayed = true;
                Speak("norman_final", "Commander", "I'll kill you all.");
            }
            var muzzle=leadJet.position + leadJet.forward * 4.9f + leadJet.up * .66f;
            var cannonAim=SelectFlightAim(muzzle);
            bool shoot = mouse?.leftButton.isPressed == true || keys?.spaceKey.isPressed == true || pad?.rightTrigger.ReadValue() > .35f;
            if (shoot && t >= ownFire)
            {
                ownFire = t + .14f;
                FireBolt(muzzle, cannonAim, true, Mathf.Max(BoltSpeed, 420f), 24f, playerShot: true);
            }

            if (enemyHull > 0f)
            {
                MoveCommander(dt);
                FlyWingman(dt);
                if (urbanSortie)
                {
                    var position = enemyJet.localPosition;
                    position.y = Mathf.Clamp(position.y, 71f, 105f);
                    enemyJet.localPosition = position;
                    position = mayJet.localPosition;
                    position.y = Mathf.Clamp(position.y, 71f, 110f);
                    mayJet.localPosition = position;
                }
            }
            else FollowCruiseWing(dt);
            if (!focusJet || !focusJet.gameObject.activeInHierarchy)
            {
                var closest = airSquad.Find(plane => plane.Hull > 0f && plane.Ship);
                focusJet = closest != null ? closest.Ship : null;
            }
            TickAssaultJets(dt);
            TickShadowsEscort(dt);
            if (urbanSortie) TickStreetBattle();
            TickBolts(dt);
            if (fighterDestroyed) { ClearBolts(); return; }

            if (enemyHull <= 0f && !flightLeaderLost)
            {
                flightLeaderLost = true;
                ExplodeFighter(enemyJet, true);
                enemyJet.gameObject.SetActive(false);
            }
            bool carrierHandoff = !ShadowsActive && !urbanSortie;
            if (enemyHull <= 0f && ActiveEscortCount() == 0 && (carrierHandoff || !FighterDeathSequence.Busy))
            {
                ClearBolts();
                if (ShadowsActive) { AdvanceShadowsAirEscape(); return; }
                if (urbanSortie) { LeaveCitySortie(); return; }
                BeginCarrierBoarding();
                return;
            }
            if (ownHull <= 0f)
            {
                ExplodeFighter(leadJet, false);
                leadJet.gameObject.SetActive(false);
                fighterDestroyed = true;
                stumbleUntil = Time.unscaledTime + .8f;
                ClearBolts();
                return;
            }
            if (t > lastDamage + 5.5f && ownHull < FighterHull * .55f)
                ownHull = Mathf.Min(FighterHull * .55f, ownHull + 10f * dt);
        }

        void SetFlightCamera(Quaternion heading)
        {
            if (SelectedView == MissionView.FirstPerson)
            {
                var eyePoint = cockpitView && waspCockpit ? waspCockpit.transform.position : leadJet.position + leadJet.up * 2f + leadJet.forward * 4f;
                cinema.transform.SetPositionAndRotation(eyePoint, leadJet.rotation);
                cinema.transform.position += cinema.transform.TransformDirection(FlightShake());
                return;
            }
            var cameraPoint = leadJet.position - (heading * Vector3.forward) * 16f + Vector3.up * 6.3f;
            var view = Quaternion.LookRotation(leadJet.position + heading * Vector3.forward * 42f - cameraPoint);
            cinema.transform.SetPositionAndRotation(cameraPoint, view);
            cinema.transform.position += cinema.transform.TransformDirection(FlightShake());
        }

        void MoveCommander(float dt)
        {
            bool enraged = enemyHull < CommanderHull * .5f;
            var here = enemyJet.localPosition;
            var target = leadJet.localPosition;
            var toPlayer = target - here;
            var away = -toPlayer.normalized;
            var weave = Vector3.Cross(Vector3.up, away) * Mathf.Sin(flightTime * (enraged ? 1.65f : .9f));
            var chase = toPlayer.magnitude > 96f ? toPlayer.normalized + weave * .55f :
                toPlayer.magnitude > 44f ? toPlayer.normalized + weave * 1.15f : away + weave;
            if (here.magnitude > 205f) chase = -here.normalized + chase * .17f;
            chase.y += Mathf.Sin(flightTime * 1.25f) * (enraged ? .42f : .25f);
            var face = Quaternion.LookRotation(chase.normalized);
            enemyJet.rotation = Quaternion.RotateTowards(enemyJet.rotation, face, (enraged ? 117f : 79f) * dt);
            enemyJet.localPosition = Vector3.ClampMagnitude(here + enemyJet.forward * (enraged ? 49f : 36f) * dt, 246f);
            enemyVelocity = dt > .0001f ? (enemyJet.localPosition - here) / dt : Vector3.zero;

            float t = flightTime;
            if (t >= enemyFire && toPlayer.magnitude < 163f && Vector3.Angle(enemyJet.forward, toPlayer) < 55f)
            {
                burstRemaining = enraged ? 3 : 2;
                nextEnemyBurst = t + .33f;
                enemyFire = t + (enraged ? 1.85f : 2.55f);
            }
            if (burstRemaining > 0 && t >= nextEnemyBurst)
            {
                burstRemaining--;
                nextEnemyBurst = t + .25f;
                var aim = leadJet.position + leadJet.forward * velocity * Mathf.Min(.36f, toPlayer.magnitude / 170f);
                var origin = enemyJet.position + enemyJet.forward * 4f;
                FireBolt(origin, (aim - origin).normalized, false, 168f, enraged ? 55f : 43f);
            }
        }

        void FlyWingman(float dt)
        {
            var offset = leadJet.position - leadJet.right * 27f - leadJet.forward * 12f + Vector3.up * 6f;
            mayJet.position = Vector3.MoveTowards(mayJet.position, offset, 91f * dt);
            var target = EnemyFlightCenter - mayJet.position;
            mayJet.rotation = Quaternion.RotateTowards(mayJet.rotation, Quaternion.LookRotation(target.normalized), 122f * dt);
            if (flightTime < wingFire || target.magnitude > 155f || enemyHull <= CommanderHull * .40f) return;
            wingFire = flightTime + 1.36f;
            var launch = mayJet.position + mayJet.forward * 4f;
            var aim = target.normalized + enemyJet.forward * .12f;
            FireBolt(launch, aim.normalized, true, 170f, 6f);
        }

        void FireBolt(Vector3 position, Vector3 direction, bool friendly, float speed, float damage, bool playerShot = false)
        {
            PlayEnemySound(SciFiSoundBank.Get(SciFiSoundBank.Cue.Cannon, shipCannon), position,
                playerShot ? .44f : .14f, friendly ? 1.15f : .84f, playerShot ? 0f : 1f);
            while(idleBolts.Count>0 && !idleBolts.Peek().Line) idleBolts.Pop();
            var bolt=idleBolts.Count>0?idleBolts.Pop():new FlightBolt();
            var pulse = bolt.Line ? bolt.Line.gameObject : new GameObject(friendly ? "Interceptor cannon pulse" : "Earth fighter cannon pulse");
            pulse.layer = urbanSortie ? 0 : OrbitalLayer;
            pulse.transform.SetParent(orbit.transform, false);
            var line = bolt.Line ? bolt.Line : pulse.AddComponent<LineRenderer>();
            if (!flightBeam)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader) flightBeam = new Material(shader);
            }
            if (flightBeam) line.sharedMaterial = flightBeam;
            Color tint = friendly ? new Color(.18f, .77f, 1f) : new Color(1f, .25f, .05f);
            line.startColor = Color.Lerp(tint, Color.white, .65f);
            line.endColor = tint;
            line.startWidth = friendly ? .4f : .36f;
            line.numCapVertices = 4;
            line.endWidth = .04f;
            line.positionCount = 2;
            line.SetPosition(0, position);
            line.SetPosition(1, position);
            LineRenderer glow = null;
            if (EnsureIncidentParticleMaterials())
            {
                var halo = bolt.Glow ? bolt.Glow.gameObject : new GameObject("Cannon pulse glow");
                halo.layer = pulse.layer;
                halo.transform.SetParent(pulse.transform, false);
                glow = bolt.Glow ? bolt.Glow : halo.AddComponent<LineRenderer>();
                glow.sharedMaterial = flameMaterial;
                glow.startColor = new Color(tint.r, tint.g, tint.b, .85f);
                glow.endColor = new Color(tint.r, tint.g, tint.b, 0f);
                glow.startWidth = 2.3f;
                glow.endWidth = .12f;
                glow.numCapVertices = 4;
                glow.positionCount = 2;
                glow.SetPosition(0, position);
                glow.SetPosition(1, position);
            }
            bolt.Line=line;
            bolt.Glow=glow;
            bolt.Position=position;
            bolt.Direction=direction;
            bolt.Speed=speed;
            bolt.Distance=0;
            bolt.Expires=flightTime+1.65f;
            bolt.Friendly=friendly;
            bolt.PlayerShot=playerShot;
            bolt.Damage=damage;
            pulse.SetActive(true);
            bolts.Add(bolt);
        }

        void TickBolts(float dt)
        {
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var bolt = bolts[i];
                var next = bolt.Position + bolt.Direction * bolt.Speed * dt;
                bool escortHit = bolt.Friendly && HitFlightEscort(bolt, next);
                bool kaiHit = HitShadowsKai(bolt, next);
                bool hit = bolt.Friendly ? escortHit || (enemyHull > 0f && EnemyHullHit(bolt.Position, next)) :
                    kaiHit || SegmentHits(bolt.Position, next, leadJet.position + Vector3.up, 6.1f);
                if (hit)
                {
                    if (bolt.Friendly && !escortHit)
                    {
                        enemyHull -= bolt.Damage;
                        if (bolt.Damage > 0f) JetDamageImpact(enemyJet, bolt.Position, next, enemyHull / (urbanSortie ? 310f : CommanderHull));
                        if (bolt.PlayerShot) hitFlashUntil = Time.unscaledTime + .21f;
                    }
                    else if (!bolt.Friendly && !kaiHit && bolt.Damage > 0f && flightTime-rollAt >= .65f)
                    {
                        float absorbed = Mathf.Min(flightShield,bolt.Damage);
                        flightShield -= absorbed; ownHull -= bolt.Damage-absorbed; lastDamage = flightTime;
                        FlightCommsBackdrop.Hit(.6f);
                        AddFlightShake(.35f);
                        if (bolt.Damage > absorbed) JetDamageImpact(leadJet, bolt.Position, next, ownHull / FighterHull);
                    }
                    if (bolt.Damage > 0f) FlightSparks(next, bolt.Friendly);
                }
                if (hit || flightTime >= bolt.Expires)
                {
                    Recycle(bolt);
                    bolts.RemoveAt(i);
                }
                else
                {
                    bolt.Distance += Vector3.Distance(bolt.Position, next);
                    bolt.Position = next;
                    var tail = next - bolt.Direction * Mathf.Min(bolt.Distance, bolt.PlayerShot ? 17f : 11f);
                    bolt.Line.SetPosition(0, next);
                    bolt.Line.SetPosition(1, tail);
                    if (bolt.Glow)
                    {
                        bolt.Glow.SetPosition(0, next);
                        bolt.Glow.SetPosition(1, tail);
                    }
                }
            }
        }

        void ClearJetDamage(Transform ship)
        {
            if (!ship) return;
            var damage = ship.Find("Jet hull damage");
            if (damage) { damage.gameObject.SetActive(false); Destroy(damage.gameObject); }
        }

        void JetDamageImpact(Transform ship, Vector3 from, Vector3 to, float integrity)
        {
            if (!ship || !EnsureIncidentParticleMaterials()) return;
            var root = ship.Find("Jet hull damage");
            if (!root)
            {
                root = new GameObject("Jet hull damage").transform;
                root.gameObject.layer = ship.gameObject.layer;
                root.SetParent(ship, false);
            }
            // Approximate contact on the nearest visible hull mesh, not the projectile endpoint.
            Vector3 point = ship.position;
            float best = float.PositiveInfinity;
            foreach (var mesh in ship.GetComponentsInChildren<MeshRenderer>())
            {
                if (!mesh.enabled || mesh.transform.IsChildOf(root)) continue;
                var candidate = mesh.bounds.ClosestPoint(from);
                float distance = (candidate-to).sqrMagnitude;
                if (distance < best) { best=distance; point=candidate; }
            }
            if (float.IsPositiveInfinity(best)) point=ship.position+ship.up;
            var sparks = JetDamageEmitter(root,"Hot impact sparks",point,0f,new Color(1f,.55f,.12f),.16f,.45f,9f,true);
            sparks.Emit(18);
            Destroy(sparks.gameObject,1.2f);
            if (integrity <= .75f && !root.Find("Damaged hull sparks"))
                JetDamageEmitter(root,"Damaged hull sparks",point,5f,new Color(1f,.48f,.08f),.12f,.55f,3f,true);
            if (integrity <= .78f && !root.Find("Hull smoke"))
            {
                var smoke = JetDamageEmitter(root, "Hull smoke", point, 20f,
                    urbanSortie ? new Color(.29f,.26f,.25f,.76f) : new Color(.64f,.60f,.57f,.68f),
                    2.2f, urbanSortie ? 3.9f : 2.65f, 5f, false);
                smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial = smokeMaterial;
                var growth = smoke.sizeOverLifetime;
                growth.enabled = true;
                growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .5f, 1f, 2.6f));
            }
            if (integrity <= .43f && !root.Find("Hull fire"))
            {
                var fire = JetDamageEmitter(root, "Hull fire", point, 29f,
                    new Color(1f,.39f,.075f,.95f), 1.9f, .82f, 8f, false);
                var light=fire.gameObject.AddComponent<Light>();
                light.type=LightType.Point; light.color=new Color(1f,.3f,.06f);
                light.range=5f; light.intensity=2f; light.shadows=LightShadows.None;
                light.cullingMask=1<<ship.gameObject.layer;
            }
        }

        ParticleSystem JetDamageEmitter(Transform root,string label,Vector3 point,float rate,Color color,float size,float lifetime,float speed,bool sparks)
        {
            var go=new GameObject(label);
            go.layer = root.gameObject.layer;
            go.transform.SetParent(root,false);
            go.transform.SetPositionAndRotation(point, root.rotation * Quaternion.Euler(0, 180, 0));
            var ps=go.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.loop=rate>0; main.duration=1f; main.maxParticles=96;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startLifetime=new ParticleSystem.MinMaxCurve(lifetime*.55f,lifetime);
            main.startSize=new ParticleSystem.MinMaxCurve(size*.5f,size);
            main.startSpeed=new ParticleSystem.MinMaxCurve(speed*.5f,speed);
            main.startColor=color;
            var shape=ps.shape; shape.shapeType=ParticleSystemShapeType.Cone; shape.angle=sparks?65f:25f; shape.radius=.15f;
            var emission=ps.emission; emission.rateOverTime=rate;
            var fade=ps.colorOverLifetime; fade.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.gray,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});
            fade.color=gradient;
            var renderer=ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = flameMaterial;
            renderer.renderMode=sparks?ParticleSystemRenderMode.Stretch:ParticleSystemRenderMode.Billboard;
            renderer.lengthScale=2.5f;
            ps.Play();
            return ps;
        }

        void FlightSparks(Vector3 at, bool friendly)
        {
            if (!flightBeam || !orbit) return;
            var fx = new GameObject("Cannon impact sparks");
            fx.transform.SetParent(orbit.transform,true);
            fx.transform.position=at;
            fx.layer=urbanSortie?0:OrbitalLayer;
            var ps=fx.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main; main.loop=false; main.duration=.3f;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.15f,.45f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(8f,25f);
            main.startSize=new ParticleSystem.MinMaxCurve(.15f,.45f);
            main.startColor=new ParticleSystem.MinMaxGradient(friendly?Color.cyan:Color.red,Color.yellow);
            main.maxParticles=24;
            var emission=ps.emission; emission.rateOverTime=0; emission.SetBursts(new[]{new ParticleSystem.Burst(0f,(short)24)});
            var shape=ps.shape; shape.shapeType=ParticleSystemShapeType.Sphere; shape.radius=.15f;
            var renderer=ps.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial=flightBeam;
            renderer.renderMode=ParticleSystemRenderMode.Stretch; renderer.lengthScale=3f;
            ps.Play(); Destroy(fx,1f);
        }

        internal static bool SegmentHits(Vector3 from, Vector3 to, Vector3 target, float radius)
        {
            var span = to - from;
            float dot = span.sqrMagnitude > .0001f ? Mathf.Clamp01(Vector3.Dot(target - from, span) / span.sqrMagnitude) : 0f;
            return (from + span * dot - target).sqrMagnitude <= radius * radius;
        }

        void ClearBolts()
        {
            foreach (var bolt in bolts) Recycle(bolt);
            bolts.Clear();
        }

        void ExplodeFighter(Transform target, bool boss)
        {
            if (PlayCinematicDeath(target, boss)) return;
            PlayEnemySound(shipExplosion ? shipExplosion : boss ? commanderDeath : soldierDeath,
                target.position, .64f, boss ? .84f : 1f, .45f);
            var parent = orbit ? orbit.transform : group.transform;
            int layer = urbanSortie ? target.gameObject.layer : OrbitalLayer;
            EmitFlightBlast(parent, target.position, layer, boss ? 2f : 1f);
            var effect = Resources.Load<GameObject>("WorldAdditions/invasion-explosion");
            if (!effect) return;
            var instance = Instantiate(effect, target.position, Quaternion.identity, parent);
            instance.transform.localScale = Vector3.one * 2.9f;
            foreach (var child in instance.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = urbanSortie ? target.gameObject.layer : OrbitalLayer;
            foreach (var ps in instance.GetComponentsInChildren<ParticleSystem>()) if (!ps.isPlaying) ps.Play(false);
            Destroy(instance, 4f);
        }

        void EmitFlightBlast(Transform parent, Vector3 position, int layer, float scale)
        {
            if (!EnsureIncidentParticleMaterials()) return;
            var blast = new GameObject("Flight blast fire and smoke").transform;
            blast.gameObject.layer = layer;
            blast.SetParent(parent, false);
            blast.position = position;

            var fire = JetDamageEmitter(blast, "Fireball", position, 0f, new Color(1f,.53f,.12f,.96f),
                5.2f * scale, 1.3f, 8f * scale, false);
            var smoke = JetDamageEmitter(blast, "Rolling smoke", position, 0f,
                new Color(.49f,.42f,.39f,.72f), 6f * scale, urbanSortie ? 6f : 3.4f, 5f * scale, false);
            smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial = smokeMaterial;
            var growth = smoke.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .55f, 1f, 2.3f));
            var embers = JetDamageEmitter(blast, "Scattered embers", position, 0f, new Color(1f,.42f,.08f),
                .28f * scale, 1.45f, 24f * scale, true);
            Burst(fire, 22);
            Burst(smoke, 26);
            Burst(embers, 34);
            Destroy(blast.gameObject, urbanSortie ? 6.3f : 3.7f);

            static void Burst(ParticleSystem particles, int count)
            {
                var shape = particles.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = .7f;
                particles.Emit(count);
            }
        }

        void BeginReturn()
        {
            SetCockpitMode(false);
            if (alternateLanding)
            {
                pads[0] = alternatePads[0];
                pads[1] = alternatePads[1];
                if (landingBoardingMarker) landingBoardingMarker.position = InterceptorBoardingPoint(pads[0]);
            }
            leadJet.SetParent(group.transform, true);
            mayJet.SetParent(group.transform, true);
            SetRenderLayer(leadJet, group.layer);
            SetRenderLayer(mayJet, group.layer);
            if (enemyJet) enemyJet.gameObject.SetActive(false);
            enemyJet = null;
            EndOrbitalShot();

            PoseStreetFighters(1f);
            TrackStreetFighters(1f, true);
            PlayEnemySound(SciFiSoundBank.Get(SciFiSoundBank.Cue.Landing),leadJet.position,.45f,1f,.08f);
            SetPhase(Phase.Landing);
        }

        void TickReturn(float elapsed)
        {
            float travel = 1f - Mathf.Clamp01(elapsed / LandingDuration);
            PoseStreetFighters(travel);
            TrackStreetFighters(travel, true);
            if (elapsed < LandingDuration + .55f) return;

            var playerExit = InterceptorBoardingPoint(pads[0]);
            var companionExit = Ground(playerExit + Vector3.forward * 1.7f);
            if (may) may.SetPositionAndRotation(companionExit, Quaternion.LookRotation(playerExit - companionExit));
            MovePlayer(playerExit, Quaternion.Euler(0f, RunwayYaw, 0f));
            ReleaseCamera();
            SetPhase(Phase.Debrief);
        }

        static void SetRenderLayer(Transform root, int layer)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = layer;
        }

        void DrawAtmosphereTransition()
        {
            float elapsed = Time.unscaledTime - since;
            float opacity = phase switch
            {
                Phase.Launching => Mathf.InverseLerp(LaunchDuration - ReturnHaze, LaunchDuration, elapsed),
                Phase.Dogfight or Phase.Landing => 1f - Mathf.InverseLerp(0f, ReturnHaze, elapsed),
                Phase.OrbitCruise => 0f,
                _ => 0f
            };
            if (opacity <= 0f) return;
            var savedColor = GUI.color;
            GUI.color = new Color(.83f, .60f, .49f, Mathf.SmoothStep(0f, 1f, opacity));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = savedColor;
        }

        bool DrawDogfight()
        {
            if (phase == Phase.OrbitCruise)
            {
                GUI.Box(new Rect(Screen.width * .5f - 242f, Screen.height - 96f, 484f, 60f),
                    "ORBIT CLEAR · " + (alternateLanding ? "Meridian auxiliary apron" : "Meridian departure strip") +
                    "\nE / X Land · Tab / Y Select site · F5 / R3 Switch view");
                DrawPhaseCard("ORBIT CLEAR", "Maxime is holding formation", 2.4f);
                return true;
            }
            if (phase != Phase.Dogfight) return false;
            float w = Screen.width, h = Screen.height;
            caption ??= new GUIStyle(GUI.skin.box) { wordWrap = true, alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            if (fighterDestroyed)
            {
                GUI.Box(new Rect(w * .29f, h * .35f, w * .42f, 125f),
                    ShadowsEscortActive && shadowsKaiHull <= 0f ? "KAI'S INTERCEPTOR LOST\nR / A · Retry this sortie" :
                        "INTERCEPTOR LOST\nR / A · Retry this sortie", caption);
                return true;
            }
            string theater = ShadowsEscortActive
                ? (urbanSortie ? "NEW EDEN ESCAPE" : "KRON'S ORBITAL PATROL") + $" · KAI HULL {Mathf.CeilToInt(shadowsKaiHull)}%"
                : urbanSortie ? "GLASS MERIDIAN AIR DEFENSE" : "ORBITAL INTERCEPT";
            GUI.Box(new Rect(w * .26f, 38, w * .48f, 61),
                $"{theater}\nLeader {Mathf.CeilToInt(Mathf.Max(0f, enemyHull) / (urbanSortie ? 310f : CommanderHull) * 100f)}% · {ActiveEscortCount()} {(urbanSortie ? "strike jets" : "escorts")} remaining", caption);
            GUI.Box(new Rect(22, h - 136, 210, 48), "HULL " + Mathf.CeilToInt(ownHull / FighterHull * 100f) + "%  ·  SHIELD " + Mathf.CeilToInt(flightShield / FlightShieldMax * 100f) + "%", caption);
            GUI.Box(new Rect(w * .14f, h - 75, w * .72f, 50),
                $"Mouse / right stick / WASD · Steer   |   Click / RT Fire · Q / RB Roll · X / B U-turn · F5 / R3 {ViewLabel}", caption);
            if (cinema && enemyHull > 0f) DrawFlightReticle(w, h);
            else if (cinema) GUI.Label(new Rect(w * .5f - 16f, h * .5f - 16f, 32f, 32f), "+", caption);
            foreach (var plane in airSquad)
            {
                if (plane.Hull <= 0f || !plane.Ship) continue;
                Vector3 marker = cinema.WorldToScreenPoint(plane.Ship.position + Vector3.up * 2.4f);
                if (marker.z <= 0f || marker.x < 18f || marker.x > w - 18f || marker.y < 78f || marker.y > h - 105f) continue;
                GUI.Label(new Rect(marker.x - 15f, h - marker.y - 13f, 30f, 26f), "◇", caption);
            }
            if (cinema && focusJet && focusJet.gameObject.activeInHierarchy)
            {
                Vector3 targetPoint = focusJet == enemyJet ? EnemyFlightCenter : focusJet.position;
                var screen = cinema.WorldToScreenPoint(targetPoint);
                var local = cinema.transform.InverseTransformPoint(targetPoint);
                bool visible = screen.z > 0f && screen.x > 44f && screen.x < w - 44f &&
                    screen.y > 90f && screen.y < h - 109f;
                float x = Mathf.Clamp(screen.x, 62f, w - 62f);
                float y = Mathf.Clamp(h - screen.y, 109f, h - 90f);
                string arrow = "";
                if (!visible)
                {
                    if (local.z <= 0f || Mathf.Abs(local.x) >= Mathf.Abs(local.y))
                    {
                        x = local.x < 0f ? 62f : w - 62f;
                        arrow = local.x < 0f ? "◀ " : "▶ ";
                        if (local.z <= 0f) y = h * .48f;
                    }
                    else
                    {
                        y = local.y > 0f ? 109f : h - 90f;
                        arrow = local.y > 0f ? "▲ " : "▼ ";
                    }
                }
                GUI.Box(new Rect(x - 55, y - 23, 110, 39),
                    $"{arrow}{Vector3.Distance(leadJet.position, targetPoint):0} m", caption);
            }
            return true;
        }
    }
}
