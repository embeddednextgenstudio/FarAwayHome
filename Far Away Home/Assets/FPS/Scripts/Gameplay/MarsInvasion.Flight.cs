using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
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
        class FlightBolt
        {
            internal LineRenderer Line;
            internal Vector3 Position, Direction;
            internal float Speed, Damage, Expires;
            internal bool Friendly, PlayerShot;
        }

        Transform freeJet;
        GameObject freeOrbit;
        Vector3 freeEntry;
        int freeSurfaceMask, freeJetLayer;
        CameraClearFlags freeSurfaceClear;
        Color freeSurfaceColor;
        float freeSurfaceFar;
        const float FreeSpaceAltitude=650f;
        bool freeInSpace;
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
            if(!director||!director.TryCallFreeJet())
                FindAnyObjectByType<FreeRoamSession>()?.Notify("Fighter unavailable. Return to open ground in free roam.");
        }
        bool TryCallFreeJet()
        {
            if(mission||phase!=Phase.Patrol||group||freeJet||CapturesInput||!player||!player.isActiveAndEnabled||
                player.IsDead||player.IsSwimming||player.PickupSeat||player.transform.position.y>180f||
                SidonSurface.Contains(player.transform.position)||OrbitalStationHub.Contains(player.transform.position))return false;
            var cc=player.GetComponent<CharacterController>();
            if(!cc||!cc.enabled)return false;
            var asset=Resources.Load<GameObject>("WorldAdditions/invasion-artifacts-fighter");
            if(!asset)asset=Resources.Load<GameObject>("WorldAdditions/invasion-human-fighter");
            if(!asset)return false;
            freeJetOrigin=player.transform.position;freeJetFacing=player.transform.rotation;
            if(Physics.Raycast(freeJetOrigin+Vector3.up*2f,Vector3.up,100f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            freeJet=Fighter(asset,transform,"Free roam interceptor");
            freeJetLayer=freeJet.gameObject.layer;
            foreach(var collider in freeJet.GetComponentsInChildren<Collider>())collider.enabled=false;
            foreach(var rb in freeJet.GetComponentsInChildren<Rigidbody>()){rb.isKinematic=true;rb.useGravity=false;}
            freeJetYaw=player.transform.eulerAngles.y;freeJetPitch=0;freeJetSpeed=0;freeJetStart=Time.unscaledTime;
            freeJet.SetPositionAndRotation(freeJetOrigin+Vector3.up*75f,Quaternion.Euler(0,freeJetYaw,0));
            AddShipEngine(freeJet,shipEngine,.14f,.55f);
            TakeCamera();
            cinema.farClipPlane=Mathf.Max(cinema.farClipPlane,2500f);
            freeSurfaceMask=cinema.cullingMask;freeSurfaceClear=cinema.clearFlags;
            freeSurfaceColor=cinema.backgroundColor;freeSurfaceFar=cinema.farClipPlane;
            TickFreeJet();
            return true;
        }
        void TickFreeJet()
        {
            if(!freeJet||!cinema)return;
            if(player.IsDead){EndFreeJet();return;}
            if(freeTransition!=0){TickFreeTransition();return;}
            var keys=Keyboard.current;var pad=Gamepad.current;
            if(Time.unscaledTime-freeJetStart>.5f&&(keys?.eKey.wasPressedThisFrame==true||pad?.buttonWest.wasPressedThisFrame==true||player.IsDead)){
                if(freeInSpace&&!player.IsDead){BeginFreeTransition(-1);return;}
                EndFreeJet();return;
            }
            if(Time.timeScale<=0f||PhotoMode.IsActive)return;
            float dt=Mathf.Min(.05f,Time.deltaTime);
            var steer=pad!=null?pad.rightStick.ReadValue():Vector2.zero;
            if(keys!=null){
                steer.x+=(keys.dKey.isPressed?1:0)-(keys.aKey.isPressed?1:0);
                steer.y+=(keys.wKey.isPressed?1:0)-(keys.sKey.isPressed?1:0);
            }
            var mouse=Mouse.current!=null?Vector2.ClampMagnitude(Mouse.current.delta.ReadValue(),120f):Vector2.zero;
            freeJetYaw+=Mathf.Clamp(steer.x,-1,1)*100f*dt+mouse.x*.11f;
            freeJetPitch=Mathf.Clamp(freeJetPitch-Mathf.Clamp(steer.y,-1,1)*76f*dt-mouse.y*.1f,-65f,65f);
            bool boost=keys?.leftShiftKey.isPressed==true||pad?.leftShoulder.isPressed==true;
            bool brake=keys?.leftCtrlKey.isPressed==true||pad?.leftTrigger.ReadValue()>.35f;
            freeJetSpeed=Mathf.MoveTowards(freeJetSpeed,brake?12f:boost?110f:55f,65f*dt);
            var heading=Quaternion.Euler(freeJetPitch,freeJetYaw,0);
            Vector3 next=freeJet.position+heading*Vector3.forward*freeJetSpeed*dt;
            if(!freeInSpace&&Physics.Raycast(next+Vector3.up*500f,Vector3.down,out var ground,1000f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                next.y=Mathf.Max(next.y,ground.point.y+15f);
            if(!freeInSpace&&next.y>=freeJetOrigin.y+FreeSpaceAltitude){
                freeJet.position=next;BeginFreeTransition(1);return;
            }
            if(freeInSpace){
                if(next.y<freeOrbit.transform.position.y-95f){BeginFreeTransition(-1);return;}
                Vector3 offset=next-freeOrbit.transform.position;
                if(offset.magnitude>420f){
                    next=freeOrbit.transform.position+Vector3.ClampMagnitude(offset,420f);
                    freeJetYaw=Quaternion.LookRotation(-offset).eulerAngles.y;freeJetPitch=0;
                }
            }
            freeJet.SetPositionAndRotation(next,heading*Quaternion.Euler(0,0,-Mathf.Clamp(steer.x,-1,1)*22f));
            Vector3 cameraPoint=next-heading*Vector3.forward*16f+Vector3.up*6.3f;
            cinema.transform.SetPositionAndRotation(cameraPoint,Quaternion.LookRotation(next+heading*Vector3.forward*42f-cameraPoint));
        }
        void BeginFreeTransition(int direction)
        {
            freeTransition=direction;freeTransitionAt=Time.unscaledTime;
            freeTransitionOrigin=freeJet.position;freeTransitionSwitched=false;
            freeTransitionFov=cinema.fieldOfView;
        }
        void TickFreeTransition()
        {
            float t=Mathf.Clamp01((Time.unscaledTime-freeTransitionAt)/8f);
            bool ascent=freeTransition>0;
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
            Vector3 offset=Vector3.Lerp(side,chase,blend);
            cinema.transform.SetPositionAndRotation(freeJet.position+offset,Quaternion.LookRotation(Vector3.Lerp(-offset,heading*Vector3.forward*42f-offset,blend)));
            cinema.fieldOfView=Mathf.Lerp(freeTransitionFov+12f*Mathf.Sin(t*Mathf.PI),freeTransitionFov,blend);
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
        void EnterFreeJetOrbit(Vector3 entry)
        {
            freeEntry=entry;freeInSpace=true;
            freeOrbit=new GameObject("Free roam Mars orbit");
            freeOrbit.transform.position=new Vector3(entry.x,2850f,entry.z);
            var asset=Resources.Load<GameObject>("WorldAdditions/invasion-mars");
            if(asset){
                var planet=Instantiate(asset,freeOrbit.transform,false);
                planet.transform.localPosition=new Vector3(0,-170f,375f);
                planet.transform.localScale=Vector3.one*.23f;
            }
            AddStarField(freeOrbit.transform,680f);
            SetRenderLayer(freeOrbit.transform,OrbitalLayer);
            var light=new GameObject("Free orbit sunlight").AddComponent<Light>();
            light.transform.SetParent(freeOrbit.transform,false);
            light.type=LightType.Directional;light.intensity=2.6f;light.cullingMask=1<<OrbitalLayer;
            light.transform.localRotation=Quaternion.Euler(32,-43,0);
            SetRenderLayer(freeJet,OrbitalLayer);
            freeJet.position=freeOrbit.transform.position;
            freeJetPitch=0;
            cinema.cullingMask=1<<OrbitalLayer;cinema.clearFlags=CameraClearFlags.SolidColor;
            cinema.backgroundColor=new Color(.004f,.007f,.018f);cinema.farClipPlane=1000f;
            cinema.transform.SetPositionAndRotation(freeJet.position-freeJet.forward*16f+Vector3.up*6.3f,freeJet.rotation);
        }
        void ReturnFreeJetToMars()
        {
            freeInSpace=false;
            if(freeOrbit)Destroy(freeOrbit);freeOrbit=null;
            SetRenderLayer(freeJet,freeJetLayer);
            cinema.cullingMask=freeSurfaceMask;cinema.clearFlags=freeSurfaceClear;
            cinema.backgroundColor=freeSurfaceColor;cinema.farClipPlane=freeSurfaceFar;
            freeJet.position=freeEntry-Vector3.up*100f;freeJetPitch=25f;
            freeJet.rotation=Quaternion.Euler(freeJetPitch,freeJetYaw,0);
            cinema.transform.SetPositionAndRotation(freeJet.position-freeJet.forward*16f+Vector3.up*6.3f,freeJet.rotation);
        }
        void EndFreeJet()
        {
            freeTransition=0;
            if(freeOrbit)Destroy(freeOrbit);freeOrbit=null;freeInSpace=false;
            if(freeJet)Destroy(freeJet.gameObject);
            freeJet=null;
            ReleaseCamera();
            // Return to the verified boarding position rather than risk landing inside a roof.
            var session=GetComponent<FreeRoamSession>();
            if(session&&player&&!player.IsDead)session.TravelOnMars(freeJetOrigin,freeJetFacing);
        }
        void DrawFreeJet()
        {
            if(freeTransition!=0){DrawFreeTransition();return;}
            GUI.Box(new Rect(Screen.width*.25f,20f,Screen.width*.5f,52f),
                $"{(freeInSpace ? "MARS ORBIT" : "MARS ATMOSPHERE")}  |  {freeJetSpeed*3.6f:0} km/h  |  {(freeInSpace ? "SPACE FLIGHT" : $"ALT {freeJet.position.y-freeJetOrigin.y:0} m")}");
            GUI.Box(new Rect(Screen.width*.2f,Screen.height-65f,Screen.width*.6f,45f),
                freeInSpace ? "Explore orbit · Descend or E / X: re-enter Mars" : "Climb to 650 m: enter space · Shift / LB: boost · Ctrl / LT: brake · E / X: exit flight");
        }

        void PreparePursuit()
        {
            EndMayCombatMotion();
            humanFighterPrefab = Resources.Load<GameObject>("WorldAdditions/invasion-artifacts-fighter");
            if (!humanFighterPrefab) humanFighterPrefab = Resources.Load<GameObject>("WorldAdditions/invasion-human-fighter");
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
            var globeAsset = Resources.Load<GameObject>("WorldAdditions/invasion-mars");
            if (globeAsset)
            {
                var planet = Instantiate(globeAsset, orbit.transform, false);
                planet.transform.localPosition = Quaternion.Euler(0f, RunwayYaw, 0f) * new Vector3(135, -114, 375);
                planet.transform.localScale = Vector3.one * .23f;
                planet.transform.localRotation = Quaternion.Euler(13, 135, 17);
            }
            leadJet.SetParent(orbit.transform, true);
            mayJet.SetParent(orbit.transform, true);
            enemyJet.SetParent(orbit.transform, true);
            AddStarField(orbit.transform, 680f);
            SetRenderLayer(orbit.transform, OrbitalLayer);
            var light = new GameObject("Sunlight above Mars").AddComponent<Light>();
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
        }

        void ResetDogfight()
        {
            ClearBolts();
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
            SetFlightCamera(arrivalHeading);
        }

        void TickDogfight()
        {
            if (!cinema || PhotoMode.IsActive || FieldTerminal.CapturesInput || Time.timeScale <= 0f) return;
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (fighterDestroyed)
            {
                if (Time.unscaledTime >= stumbleUntil &&
                    (keys?.rKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)) ResetDogfight();
                return;
            }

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
            turnYaw += Mathf.Clamp(steer.x, -1f, 1f) * 100f * dt + m.x * .11f;
            turnPitch = Mathf.Clamp(turnPitch - Mathf.Clamp(steer.y, -1f, 1f) * 76f * dt - m.y * .1f, -74f, 74f);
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
            leadJet.rotation = heading * Quaternion.Euler(0f, 0f, Mathf.Clamp(-steer.x * 16f - m.x * .08f, -24, 24) + (flightTime-rollAt < .65f ? rollDirection*360f*Mathf.SmoothStep(0,1,(flightTime-rollAt)/.65f) : 0f));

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
            if (!pursuitLinePlayed && t > .85f && Time.unscaledTime >= subtitleUntil)
            {
                pursuitLinePlayed = true;
                Speak("norman_give_up", "Commander", "You have no chance. Give up.");
            }
            else if (!finalThreatPlayed && enemyHull < CommanderHull * .5f && Time.unscaledTime >= subtitleUntil)
            {
                finalThreatPlayed = true;
                Speak("norman_final", "Commander", "I'll kill you all.");
            }
            SelectFlightAim(leadJet.position);
            bool shoot = mouse?.leftButton.isPressed == true || keys?.spaceKey.isPressed == true || pad?.rightTrigger.ReadValue() > .35f;
            if (shoot && t >= ownFire)
            {
                ownFire = t + .14f;
                var launch = leadJet.position + leadJet.forward * 4.9f + leadJet.up * .66f;
                FireBolt(launch, SelectFlightAim(launch), true, Mathf.Max(BoltSpeed, 420f), 24f, playerShot: true);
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
            if (urbanSortie) TickStreetBattle();
            TickBolts(dt);

            if (enemyHull <= 0f && !flightLeaderLost)
            {
                flightLeaderLost = true;
                ExplodeFighter(enemyJet, true);
                enemyJet.gameObject.SetActive(false);
            }
            if (enemyHull <= 0f && ActiveEscortCount() == 0)
            {
                ClearBolts();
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
                return;
            }
            var cameraPoint = leadJet.position - (heading * Vector3.forward) * 16f + Vector3.up * 6.3f;
            var view = Quaternion.LookRotation(leadJet.position + heading * Vector3.forward * 42f - cameraPoint);
            cinema.transform.SetPositionAndRotation(cameraPoint, view);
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
            PlayEnemySound(shipCannon, position, playerShot ? .23f : .14f, friendly ? 1.15f : .84f, playerShot ? .15f : 1f);
            var pulse = new GameObject(friendly ? "Interceptor cannon pulse" : "Earth fighter cannon pulse");
            pulse.layer = urbanSortie ? 0 : OrbitalLayer;
            pulse.transform.SetParent(orbit.transform, false);
            var line = pulse.AddComponent<LineRenderer>();
            if (!flightBeam)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader) flightBeam = new Material(shader);
            }
            if (flightBeam) line.sharedMaterial = flightBeam;
            line.startColor = line.endColor = friendly ? new Color(.3f, .89f, 1f) : new Color(1f, .25f, .05f);
            line.startWidth = friendly ? .65f : .55f;
            line.numCapVertices = 4;
            line.endWidth = .04f;
            line.positionCount = 2;
            line.SetPosition(0, position);
            line.SetPosition(1, position);
            bolts.Add(new FlightBolt { Line = line, Position = position, Direction = direction, Speed = speed,
                Expires = flightTime + 1.65f, Friendly = friendly, PlayerShot = playerShot, Damage = damage });
            PlayEnemySound(friendly ? soldierShot : commanderShot, position, .54f, friendly ? 1.27f : .8f);
        }

        void TickBolts(float dt)
        {
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var bolt = bolts[i];
                var next = bolt.Position + bolt.Direction * bolt.Speed * dt;
                bool escortHit = bolt.Friendly && HitFlightEscort(bolt, next);
                bool hit = bolt.Friendly ? escortHit || (enemyHull > 0f && EnemyHullHit(bolt.Position, next)) :
                    SegmentHits(bolt.Position, next, leadJet.position + Vector3.up, 6.1f);
                if (hit)
                {
                    if (bolt.Friendly && !escortHit)
                    {
                        enemyHull -= bolt.Damage;
                        if (bolt.PlayerShot) hitFlashUntil = Time.unscaledTime + .21f;
                    }
                    else if (!bolt.Friendly && bolt.Damage > 0f && flightTime-rollAt >= .65f)
                    {
                        float absorbed = Mathf.Min(flightShield,bolt.Damage);
                        flightShield -= absorbed; ownHull -= bolt.Damage-absorbed; lastDamage = flightTime;
                    }
                    if (bolt.Damage > 0f) FlightSparks(next, bolt.Friendly);
                }
                if (hit || flightTime >= bolt.Expires)
                {
                    if (bolt.Line) Destroy(bolt.Line.gameObject);
                    bolts.RemoveAt(i);
                }
                else
                {
                    bolt.Position = next;
                    bolt.Line.SetPosition(0, next);
                    bolt.Line.SetPosition(1, next - bolt.Direction * (bolt.PlayerShot ? 15f : 8f));
                }
            }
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
            foreach (var bolt in bolts) if (bolt.Line) Destroy(bolt.Line.gameObject);
            bolts.Clear();
        }

        void ExplodeFighter(Transform target, bool boss)
        {
            PlayEnemySound(shipExplosion ? shipExplosion : boss ? commanderDeath : soldierDeath,
                target.position, .64f, boss ? .84f : 1f, .45f);
            var effect = Resources.Load<GameObject>("WorldAdditions/invasion-explosion");
            if (!effect) return;
            var instance = Instantiate(effect, target.position, Quaternion.identity, orbit.transform);
            instance.transform.localScale = Vector3.one * 2.9f;
            foreach (var child in instance.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = urbanSortie ? target.gameObject.layer : OrbitalLayer;
            foreach (var ps in instance.GetComponentsInChildren<ParticleSystem>()) if (!ps.isPlaying) ps.Play(false);
            Destroy(instance, 4f);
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
                    "INTERCEPTOR LOST\nR / A  ·  Retry this sortie", caption);
                return true;
            }
            string theater = urbanSortie ? "GLASS MERIDIAN AIR DEFENSE" : "ORBITAL INTERCEPT";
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
