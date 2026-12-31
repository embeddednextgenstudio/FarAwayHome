using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MoonMission
    {
        sealed class Interceptor
        {
            public Transform craft;
            public float hull = 90f;
            public float orbitOffset;
            public float nextAttack;
        }

        static Vector3 FlightOrigin => LunarOrigin + new Vector3(0, 500, -200);
        readonly List<Interceptor> interceptors = new();
        bool flyingMission, controllerWasEnabled, motorWasEnabled, weaponsWereEnabled, weaponViewWasEnabled, flightPaused;
        CharacterController flightMotor;
        PlayerWeaponsManager flightWeapons;
        int flightWeaponSlot;
        float flightCameraFar;
        float flightCameraNear, flightCameraFov;
        float shipHull, shipYaw, shipPitch, nextLaser, flightClock, lunarBank;
        float cinematicTime;
        bool flightIntro, flightLanding;
        Vector3 cinematicStart;
        Vector3 landingTarget;
        Vector3 flightPosition, cameraPosition;
        Quaternion cameraRotation;
        Transform patrolLead;
        Transform ship, wingKai, wingMaxime, beacon;
        GameObject cockpit;
        Renderer[] exterior;
        bool flightSocketVisible;

        Quaternion portHeading;
        bool pursuit;
        bool chaseFlight;
        PlayerJet.Steering flightSteering;
        internal static bool FlightToolsActive => InFlight && !current.flightIntro && !current.flightLanding && !current.modal;
        float returnWait;
        readonly List<Canvas> hiddenFlightHUD=new();
        void BeginFlight(Phase phase)
        {
            BeginSegment("Mission 03 · Lunar approach and flight");
            district.position = FlightOrigin;
            StartCockpitAudio();
            steel = MakeMaterial("Fighter steel", new Color(.30f,.39f,.48f));
            dark = MakeMaterial("Planet surface", phase == Phase.MarsLanding ? new Color(.55f,.19f,.095f) : new Color(.27f,.28f,.29f));
            cyan = MakeMaterial("Landing marker", new Color(.05f,.85f,.95f), true);
            amber = MakeMaterial("Hostile marking", new Color(.95f,.25f,.08f), true);
            var cast=Resources.Load<PenalColonyCast>("PenalColonyCast");
            if (cast) ApplySurface(steel,cast.SteelAlbedo,cast.SteelNormal,6);
            if (phase == Phase.MarsLanding)
            {
                var deck = MarsInvasion.MeridianDeck();
                if (!deck)
                {
                    Debug.LogWarning("Meridian deck unavailable. Returning to the Voss outpost.");
                    Enter(Phase.Debrief);
                    return;
                }
                portHeading = deck.transform.rotation;
                landingTarget = deck.bounds.center + Vector3.up * deck.bounds.extents.y +
                    portHeading * new Vector3(14,0,0);
                district.position = landingTarget;
            }
            else if (phase is Phase.Patrol or Phase.PatrolFight)
            {
                // Keep the entire lunar limb visible beyond the interception corridor.
                var moon = Block("Moon · customs approach", new Vector3(130,-92,920),
                    Vector3.one * 740, dark, PrimitiveType.Sphere);
                moon.GetComponent<Collider>().enabled = false;
                var map = Resources.Load<Texture2D>("LunarAlbedo");
                var shader = Resources.Load<Shader>("ShadowsEarthOrbital");
                if (map && shader)
                {
                    var rock = new Material(shader);
                    materials.Add(rock);
                    rock.SetTexture("_BaseMap", map);
                    rock.SetFloat("_UseColorMap", 1f);
                    rock.SetFloat("_Airglow", 0f);
                    rock.SetFloat("_NightFill", .045f);
                    rock.SetFloat("_DayGain", 1.55f);
                    moon.GetComponent<Renderer>().sharedMaterial = rock;
                }
                MakeEarth(new Vector3(-470,140,1100), 145f);
            }
            else
            {
                // Real cratered lunar surface under the formation and a properly shaded Earth.
                stone = LunarRegolith();
                BuildLunarTerrain(new Vector3(0,-170,300), 2400f, 150, new Vector2(900,0), false, stone, false);
                MakeEarth(new Vector3(-260,70,480), 220f);
                if (phase == Phase.Landing)
                {
                    for (int i = -2; i <= 2; i++)
                    {
                        float x = i * 36;
                        Block("Market pressure hull", new Vector3(x,-159,520), new Vector3(35,24,52), steel);
                        Block("Market gallery", new Vector3(x,-152,493), new Vector3(28,1.5f,2), cyan);
                        for(int bay=-2;bay<=2;bay++)
                            OrbitalAirlock.FitVisual(district,"Wall12",new Vector3(x+bay*6.9f,-160,493.8f),
                                new Vector3(6.8f,21,.5f),Quaternion.identity);
                        Block("Radiator cap",new Vector3(x,-146,520),new Vector3(26,2,38),steel);
                        Block("Communications mast",new Vector3(x+10,-139,509),new Vector3(.6f,14,.6f),steel);
                        Block("Approach warning",new Vector3(x+10,-132,509),Vector3.one,amber);
                    }
                    AddLunarTraffic(new Vector3(0,-102,540),95,3);
                }
            }
            if (phase != Phase.MarsLanding)
            {
            var sun = new GameObject("Lunar sunlight").AddComponent<Light>();
            sun.transform.SetParent(district, false);
            sun.transform.rotation = Quaternion.Euler(35,-35,0);
            sun.type = LightType.Directional;
            sun.intensity = 1.7f;
            }
            ship = Fighter("Maximus · fighter", Vector3.zero, steel);
            exterior = ship.GetComponentsInChildren<Renderer>(true);
            var cockpitPrefab = Resources.Load<GameObject>("WorldAdditions/invasion-wasp-cockpit");
            if (cockpitPrefab)
            {
                cockpit = Instantiate(cockpitPrefab,ship,false);
                cockpit.transform.localPosition = new Vector3(0,1.19f,.48f);
                foreach (var collider in cockpit.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                MarsInvasion.RepairOutpostMaterials(cockpit,convertedMaterials,materials.Add);
            }
            wingKai = Fighter("Kai · wingmate", new Vector3(7,0,-6), steel);
            wingMaxime = Fighter("Maxime · wingmate", new Vector3(-7,0,-6), steel);
            flightPosition = FlightOrigin;
            shipYaw = shipPitch = flightClock = nextLaser = lunarBank = 0f;
            shipHull = 150f;
            beacon = phase == Phase.MarsLanding ? null : BuildBeaconRing("Approach beacon", phase == Phase.Landing && checkpoint.highAlert ? new Vector3(35,-10,180) : new Vector3(0,0,180), 9f);
            if (phase == Phase.AirDefense) BuildDefenseRun();
            if (phase == Phase.Patrol)
            {
                beacon.gameObject.SetActive(false);
                patrolLead = Fighter("Lunar customs · patrol lead", new Vector3(44, 9, 86), amber, true);
            }
            if (phase == Phase.Landing)
            {
                var location = new Vector3(beacon.localPosition.x,-163,390);
                landingTarget = FlightOrigin + location + Vector3.up*.32f;
                var pad = Block("Arrival landing deck",location,new Vector3(70,.3f,70),steel,PrimitiveType.Cylinder);
                pad.GetComponent<Collider>().enabled = false;
                for (int i = 0; i < 10; i++)
                {
                    float angle = i*Mathf.PI*2/10;
                    var lamp = Block("Approach deck light",location+new Vector3(Mathf.Cos(angle)*33,.4f,Mathf.Sin(angle)*33),new Vector3(.65f,.2f,.65f),cyan);
                    lamp.GetComponent<Collider>().enabled = false;
                }
            }
            for (int i = 0; i < (phase == Phase.Escape ? 4 : phase == Phase.PatrolFight ? 3 : 0); i++)
            {
                float offset = i * 1.9f;
                var fighter = Fighter((phase == Phase.PatrolFight ? "Lunar patrol fighter " : "Kron interceptor ") + (i + 1),
                    new Vector3(Mathf.Sin(offset)*55,0,80 + i*12), amber,true);
                interceptors.Add(new Interceptor { craft = fighter, orbitOffset = offset, nextAttack = 5f+i });
            }
            player.GetComponent<InvasionTacticalCamera>()?.Suspend();
            controllerWasEnabled = player.enabled;
            flightMotor = player.GetComponent<CharacterController>();
            motorWasEnabled = flightMotor && flightMotor.enabled;
            flightWeapons = player.GetComponent<PlayerWeaponsManager>();
            weaponsWereEnabled = flightWeapons && flightWeapons.enabled;
            weaponViewWasEnabled = flightWeapons && flightWeapons.WeaponCamera && flightWeapons.WeaponCamera.enabled;
            flightWeaponSlot = flightWeapons ? flightWeapons.ActiveWeaponIndex : -1;
            flightCameraFar = player.PlayerCamera.farClipPlane;
            flightCameraNear = player.PlayerCamera.nearClipPlane;
            flightCameraFov = player.PlayerCamera.fieldOfView;
            player.PlayerCamera.farClipPlane = Mathf.Max(flightCameraFar,1000f);
            cameraPosition = player.PlayerCamera.transform.localPosition;
            cameraRotation = player.PlayerCamera.transform.localRotation;
            flightSocketVisible = flightWeapons && flightWeapons.WeaponParentSocket && flightWeapons.WeaponParentSocket.gameObject.activeSelf;
            if (flightSocketVisible) flightWeapons.WeaponParentSocket.gameObject.SetActive(false);
            if (flightWeapons)
            {
                flightWeapons.enabled = false;
                if (flightWeapons.WeaponCamera) flightWeapons.WeaponCamera.enabled = false;
            }
            if (flightMotor) flightMotor.enabled = false;
            player.enabled = false;
            pursuit=false;
            chaseFlight=false;
            HideMissionHud();
            flyingMission = true;
            flightSteering=default;
            PhotoMode.BeginMounted(player.PlayerCamera,player);
            flightIntro = phase is Phase.Patrol or Phase.Escape;
            if (phase == Phase.Escape) { lineIndex = -1; PrepareReturnShots(); }
            StartApproach(phase);
        }

        void HideMissionHud()
        {
            foreach (var canvas in FindObjectsByType<Canvas>())
            {
                if (!canvas.enabled || !canvas.isRootCanvas || canvas.renderMode==RenderMode.WorldSpace) continue;
                foreach (var item in canvas.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!item || item.GetType().Name is not ("JetpackCounter" or "Compass" or "WeaponHUDManager" or "StanceHUD")) continue;
                    hiddenFlightHUD.Add(canvas);
                    canvas.enabled=false;
                    break;
                }
            }
        }

        void StartApproach(Phase phase)
        {
            flightLanding = phase == Phase.MarsLanding;
            if (flightLanding)
            {
                // Use the east berth, clear of the Vesper and the passenger shelter.
                var bounds = new Bounds();
                bool first = true;
                foreach (var part in exterior)
                {
                    if (!part.enabled || part is not MeshRenderer) continue;
                    if (first) bounds = part.bounds; else bounds.Encapsulate(part.bounds);
                    first = false;
                }
                if (!first)
                {
                    float scale = Mathf.Min(1,7.5f/Mathf.Max(.01f,bounds.size.x),6f/Mathf.Max(.01f,bounds.size.z));
                    ship.localScale *= scale;
                    landingTarget -= portHeading * (new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)-ship.position)*scale;
                }
                flightPosition = landingTarget + portHeading * new Vector3(0,84,-128);
                ship.SetPositionAndRotation(flightPosition, portHeading);
                player.transform.SetPositionAndRotation(flightPosition,portHeading);
                SetCockpit(false);
                CreateTouchdownDust();
                var approachLight=new GameObject("Meridian berth floodlight").AddComponent<Light>();
                approachLight.transform.SetParent(district,false);
                approachLight.transform.position=landingTarget+portHeading*new Vector3(3,6,-3);
                approachLight.color=new Color(.83f,.93f,1f);
                approachLight.range=17;
                approachLight.intensity=36;
            }
            cinematicTime = 0f;
            cinematicStart = flightPosition;
            Say(phase == Phase.MarsLanding ? "MERIDIAN TOWER  Welcome home, Maximus. East berth cleared for touchdown." : phase == Phase.Patrol ? "Formation arriving at the Moon. Incoming security hail." : phase == Phase.Landing ? (checkpoint.highAlert ? "VOSS  Emergency service pad. Align with the outer docking beacon." : "VOSS  Civilian clearance granted. Align with the commercial docking beacon.") :
                phase == Phase.AirDefense ? "Air defense active. Destroy the amber relays to open the descent route." :
                phase == Phase.PatrolFight ? "KAI  Disable the patrol and reach the emergency landing beacon." :
                "MAXIME  Stay in formation. Clear Kron's interceptors and reach the escape corridor.");
            if (returnShot) { StopNarration(); subtitleUntil = 0; }
            PositionFlightCamera();
        }

        Transform Fighter(string title, Vector3 position, Material fallback, bool hostile = false)
        {
            var prefab = PlayerJet.LoadPrefab();
            if (!prefab && hostile) prefab = PlayerJet.LoadPrefab();
            if (prefab)
                {
                    var craft=DisplayModel(prefab,title,position,2.4f).transform;
                    if (hostile)
                    {
                        var light=craft.gameObject.AddComponent<Light>();
                        light.type=LightType.Point; light.color=new Color(1,.16f,.04f);
                        light.intensity=14; light.range=7;
                    }
                    return craft;
                }
            return Block(title, position, new Vector3(4,1,7), fallback);
        }

        AudioSource drive, guns, hullImpact, killCue;
        float nextHullCue;

        void StartCockpitAudio()
        {
            var bank = Resources.Load<GameObject>("WorldAdditions/spaceship-audio");
            if (!bank) return;
            AudioSource Channel(string cue, float gain, float cutoff)
            {
                var clip = bank.transform.Find(cue)?.GetComponent<AudioSource>()?.clip;
                if (!clip) return null;
                var node = new GameObject("Cockpit / " + cue);
                node.transform.SetParent(district,false);
                var source = node.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.clip = clip;
                source.spatialBlend = 0;
                source.priority = 48;
                source.volume = gain;
                node.AddComponent<AudioLowPassFilter>().cutoffFrequency = cutoff;
                return source;
            }
            // Structure-borne engine, cannon and impacts. Distant kills use a muted cockpit cue.
            drive = Channel("Interceptor",.18f,1800);
            guns = Channel("Cannon",.64f,6200);
            hullImpact = Channel("Explosion",.43f,1400);
            killCue = Channel("Explosion",.27f,950);
            nextHullCue = 0;
            if (drive) { drive.loop=true; drive.pitch=.78f; drive.Play(); }
        }

        readonly Vector3[] relaySites = {
            new(-14,6,205), new(15,-9,435), new(-6,11,665)
        };
        readonly Transform[] relayCores = new Transform[3];
        readonly Transform[] barriers = new Transform[3];
        int relayIndex, relayHits;
        float lockAt, bankAngle;
        Vector3 lockPoint;
        bool trackingShot;

        void BuildDefenseRun()
        {
            relayIndex=relayHits=0;
            bankAngle=0;
            trackingShot=false;
            lockAt=2;
            beacon.localPosition=Vector3.forward*805;
            var titanium=MakeMaterial("Lunar defense ceramic",new Color(.49f,.54f,.56f));
            var warning=MakeMaterial("Targeting array",new Color(1,.08f,.025f),true);
            // Separate culling bounds per span. No primitive physics on the flight lanes.
            for(int span=0; span<8; span++)
            {
                var rib=new Fittings(this,new Vector3(0,0,45+span*92));
                for(int face=0;face<8;face++)
                {
                    float angle=face*45;
                    Vector3 radial=Quaternion.Euler(0,0,angle)*Vector3.up;
                    Vector3 tangent=Vector3.Cross(radial,Vector3.forward);
                    if (face!=0 || span%3==1)
                    {
                        rib.Panel(dark,radial*34,new Vector3(28,2,92),angle);
                        for(int j=0;j<4;j++)
                            rib.Panel((j+face+span)%3==0?titanium:steel,radial*32.9f+Vector3.forward*(j*23-34.5f),
                                new Vector3(23,.65f,22.4f),angle);
                    }
                    for(int j=-1;j<=1;j++)
                    {
                        var basePoint=radial*32+Vector3.forward*(j*30);
                        rib.Panel(steel,basePoint,new Vector3(27,2,2.4f),angle);
                        rib.Panel(face%2==0?cyan:amber,basePoint-radial*1.1f,new Vector3(12,.21f,.54f),angle);
                    }
                    var conduit=radial*31+tangent*11;
                    rib.Tube(titanium,conduit-Vector3.forward*46,conduit+Vector3.forward*46,1.3f);
                    rib.Tube(dark,conduit-tangent*1.6f-Vector3.forward*46,conduit-tangent*1.6f+Vector3.forward*46,1);
                }
                rib.Finish("Orbital battery / span "+(span+1));
            }
            for(int i=0;i<relaySites.Length;i++)
            {
                var p=relaySites[i];
                var mount=new Fittings(this,p);
                for(int j=0;j<12;j++)
                {
                    float angle=j*30;
                    Vector3 r=Quaternion.Euler(0,0,angle)*Vector3.up;
                    mount.Panel(titanium,r*6,new Vector3(3,1.3f,4),angle);
                    mount.Panel(amber,r*5.8f-Vector3.forward*2.1f,new Vector3(2,.35f,.2f),angle);
                }
                mount.Finish("Fire control / "+i);
                var core=Block("Exposed capacitor",p,Vector3.one*9,amber,PrimitiveType.Sphere);
                core.GetComponent<Collider>().enabled=false;
                relayCores[i]=core;
                var curtain=new GameObject("Defense grid").transform;
                curtain.SetParent(district,false);
                curtain.localPosition=p;
                barriers[i]=curtain;
                for(int row=-5;row<=5;row++)
                {
                    Transform beam=Block("Interlock",new Vector3(0,row*5,p.z+4),
                        new Vector3(60,.24f,.24f),warning);
                    beam.GetComponent<Collider>().enabled=false;
                    beam.SetParent(curtain,true);
                }
            }
        }

        void FlyDefenseRun(Vector2 steer,Keyboard keys,Gamepad pad)
        {
            float dt=Time.deltaTime;
            flightClock+=dt;
            bool braking=keys?.leftCtrlKey.isPressed==true || pad?.leftShoulder.isPressed==true;
            bool boost=keys?.leftShiftKey.isPressed==true || pad?.leftTrigger.isPressed==true;
            float speed=braking?12:boost?52:32;
            Vector3 p=flightPosition-FlightOrigin;
            Vector2 lateral=Vector2.ClampMagnitude(new Vector2(p.x,p.y)+Vector2.ClampMagnitude(steer,1)*24*dt,22);
            p=new Vector3(lateral.x,lateral.y,p.z+speed*dt);
            bool active=relayIndex<relaySites.Length;
            Vector3 site=active?relaySites[relayIndex]:beacon.localPosition;
            // Keep the pilot in the attack window while a live grid blocks the tunnel.
            if(active) p.z=Mathf.Min(p.z,site.z-36);
            flightPosition=FlightOrigin+p;
            bankAngle=Mathf.Lerp(bankAngle,-steer.x*21,1-Mathf.Exp(-5*dt));
            ship.SetPositionAndRotation(flightPosition,Quaternion.Euler(0,0,bankAngle));
            PositionFlightCamera();
            // The camera is already aligned with the banking cockpit.
            wingKai.localPosition=new Vector3(p.x*.62f+8,p.y*.65f,p.z-12);
            wingMaxime.localPosition=new Vector3(p.x*.62f-8,p.y*.65f,p.z-12);
            if(drive) drive.pitch=Mathf.MoveTowards(drive.pitch,.7f+speed*.01f,dt);
            if(!active)
            {
                if(p.z>=site.z && lateral.magnitude<9) Enter(Phase.Landing);
                else if(p.z>=site.z-12 && lateral.magnitude>=9) flightPosition=FlightOrigin+new Vector3(p.x,p.y,site.z-12);
                return;
            }
            var delta=site-p;
            if(flightClock>=lockAt && delta.z<180)
            {
                if(!trackingShot)
                {
                    trackingShot=true;
                    lockPoint=p;
                    lockAt=flightClock+1.6f-relayIndex*.23f;
                }
                else
                {
                    trackingShot=false;
                    lockAt=flightClock+1.25f;
                    var strike=new Vector3(lockPoint.x,lockPoint.y,p.z);
                    HellraizerPulse.DrawArc(FlightOrigin+site,FlightOrigin+strike);
                    if((p-strike).sqrMagnitude<36)
                    {
                        if(hullImpact) hullImpact.Play();
                        shipHull-=30;
                        if(shipHull<=0) { RetryCheckpoint(); return; }
                    }
                }
            }
            bool fire=keys?.spaceKey.isPressed==true || Mouse.current?.leftButton.isPressed==true || pad?.rightTrigger.isPressed==true;
            if(!fire || flightClock<nextLaser) return;
            nextLaser=flightClock+.19f;
            if(guns) guns.Play();
            bool hit=delta.z<180 && delta.x*delta.x+delta.y*delta.y<=25;
            var end=hit?FlightOrigin+site:flightPosition+Vector3.forward*Mathf.Min(delta.z,180);
            HellraizerPulse.DrawArc(flightPosition+Vector3.down+Vector3.forward*2,end);
            if(!hit) return;
            FAHProceduralCombatFX.EmitSparks(end-Vector3.forward*4.6f,Vector3.back,amber.color,15,12);
            if(++relayHits<4+relayIndex) return;
            if(killCue) killCue.Play();
            relayCores[relayIndex].gameObject.SetActive(false);
            barriers[relayIndex].gameObject.SetActive(false);
            FAHProceduralCombatFX.EmitSparks(end,Vector3.back,amber.color,72,35);
            relayIndex++;
            relayHits=0;
            trackingShot=false;
            lockAt=flightClock+1.2f;
        }

        void DrawDefenseRun()
        {
            bool active=relayIndex<relaySites.Length;
            var target=active?relaySites[relayIndex]:beacon.localPosition;
            var delta=target-(flightPosition-FlightOrigin);
            var point=player.PlayerCamera.WorldToScreenPoint(FlightOrigin+target);
            string label=active?"RELAY "+(relayIndex+1)+"   "+relayHits+"/"+(4+relayIndex):"EXIT";
            GUI.Box(new Rect(18,100,380,100),"LUNAR DEFENSE   /   "+relayIndex+" of 3 offline\nHull "+shipHull+"   /   "+Mathf.RoundToInt(delta.z)+" m",panelStyle);
            GUI.Label(new Rect(24,205,600,60),"WASD / Right stick   Move    Space / RT   Fire\nCtrl / LB   Brake    Shift / LT   Boost",labelStyle);
            GUI.Label(new Rect(Mathf.Clamp(point.x-66,8,Screen.width-185),Mathf.Clamp(Screen.height-point.y-54,8,Screen.height-60),180,44),label,labelStyle);
            float x=Screen.width*.5f,y=Screen.height*.5f;
            GUI.Label(new Rect(x-7,y-14,35,35),"+",labelStyle);
            if(trackingShot)
            {
                var local=flightPosition-FlightOrigin;
                bool danger=new Vector2(local.x-lockPoint.x,local.y-lockPoint.y).sqrMagnitude<36;
                GUI.Box(new Rect(x-155,y+68,310,48),danger?"BREAK LOCK   /   "+(lockAt-flightClock).ToString("F1")+" s":"CLEAR OF FIRE",panelStyle);
            }
        }

        void UpdateFlight()
        {
            if (Time.timeScale <= 0f || player.IsDead || PlayerJet.PauseChangedFrame==Time.frameCount || PhotoMode.CapturesInput) return;
            var key = Keyboard.current; var pad = Gamepad.current;
            if (flightIntro || flightLanding)
            {
                UpdateFlightCinematic(key?.enterKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true);
                return;
            }
            if (key?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            {
                flightPaused = true;
                ShowModal("Flight paused. Returning to the title saves the current stable flight checkpoint.", "Resume flight", "Save and return to title");
                return;
            }
            Vector2 steer = pad != null ? pad.rightStick.ReadValue() : Vector2.zero;
            if (key != null)
            {
                steer.x += (key.dKey.isPressed || key.rightArrowKey.isPressed ? 1f : 0f) -
                    (key.aKey.isPressed || key.leftArrowKey.isPressed ? 1f : 0f);
                steer.y += (key.wKey.isPressed || key.upArrowKey.isPressed ? 1f : 0f) -
                    (key.sKey.isPressed || key.downArrowKey.isPressed ? 1f : 0f);
            }
            if (checkpoint.phase == Phase.AirDefense)
            {
                FlyDefenseRun(steer,key,pad);
                return;
            }
            if (key?.vKey.wasPressedThisFrame==true || pad?.buttonNorth.wasPressedThisFrame==true)
                chaseFlight=!chaseFlight;
            flightSteering.Turn(ref shipYaw,ref shipPitch,steer,
                Vector2.ClampMagnitude(Mouse.current?.delta.ReadValue() ?? Vector2.zero,120f),Time.deltaTime,65f);
            var facing = Quaternion.Euler(shipPitch,shipYaw,0);
            float throttle = key?.leftCtrlKey.isPressed == true || pad?.leftShoulder.isPressed == true ? 6f : key?.leftShiftKey.isPressed == true || pad?.leftTrigger.isPressed == true ? 43f : 24f;
            if (drive)
            {
                drive.pitch = Mathf.MoveTowards(drive.pitch,.69f+.012f*throttle,Time.deltaTime*.74f);
                drive.volume = Mathf.MoveTowards(drive.volume,.12f+.003f*throttle,Time.deltaTime*.32f);
            }
            flightSpeed = throttle;
            flightPosition += facing*Vector3.forward*throttle*Time.deltaTime;
            if ((flightPosition-FlightOrigin).magnitude > 320f)
            {
                var heading = Quaternion.LookRotation(FlightOrigin-flightPosition);
                facing = heading;
                shipYaw = heading.eulerAngles.y;
                shipPitch = heading.eulerAngles.x > 180f ? heading.eulerAngles.x-360f : heading.eulerAngles.x;
            }
            flightClock += Time.deltaTime;
            lunarBank=flightSteering.bank;
            var attitude=facing*Quaternion.AngleAxis(lunarBank,Vector3.forward);
            ship.SetPositionAndRotation(flightPosition, attitude);
            float follow=1-Mathf.Exp(-6*Time.deltaTime);
            void Formation(Transform wing,float flank)
            {
                var station=flightPosition+facing*new Vector3(flank*8,.42f*Mathf.Sin(flightClock*1.35f+flank),-7);
                wing.SetPositionAndRotation(Vector3.Lerp(wing.position,station,follow),Quaternion.Slerp(wing.rotation,attitude,follow));
            }
            Formation(wingKai,1);
            Formation(wingMaxime,-1);
            foreach (var enemy in interceptors)
            {
                if (!enemy.craft) continue;
                float angle = enemy.orbitOffset + flightClock*.22f;
                var orbit = FlightOrigin + new Vector3(Mathf.Sin(angle)*80, Mathf.Sin(angle*1.6f)*18, 90 + Mathf.Cos(angle)*65);
                var direction = orbit-enemy.craft.position;
                if (direction.sqrMagnitude > .5f) enemy.craft.rotation = Quaternion.LookRotation(direction);
                enemy.craft.position = Vector3.MoveTowards(enemy.craft.position,orbit,19*Time.deltaTime);
                if (enemy.nextAttack <= flightClock && Vector3.Distance(enemy.craft.position, flightPosition) < 110f)
                {
                    enemy.nextAttack = flightClock + 3.2f;
                    shipHull -= 5f;
                    if (hullImpact && flightClock >= nextHullCue)
                    {
                        nextHullCue = flightClock+.38f;
                        hullImpact.pitch=1.28f;
                        hullImpact.Play();
                    }
                    HellraizerPulse.DrawArc(enemy.craft.position,flightPosition);
                }
            }
            bool fire = Mouse.current?.leftButton.isPressed == true || key?.spaceKey.isPressed == true ||
                pad?.rightTrigger.isPressed == true;
            if (fire && flightClock >= nextLaser)
            {
                nextLaser = flightClock+.22f;
                if (guns)
                {
                    guns.pitch = 1.04f+.045f*Mathf.Sin(flightClock*13);
                    guns.Play();
                }
                Interceptor target = null;
                float best = .92f;
                foreach (var item in interceptors)
                {
                    if (!item.craft) continue;
                    Vector3 delta = item.craft.position-flightPosition;
                    if (delta.magnitude > 160f) continue;
                    float alignment = Vector3.Dot(delta.normalized, facing*Vector3.forward);
                    if (alignment <= best) continue;
                    best = alignment; target = item;
                }
                HellraizerPulse.DrawArc(flightPosition, target != null ? target.craft.position : flightPosition + facing*Vector3.forward*160f);
                if (target != null)
                {
                    target.hull -= 30f;
                    if (target.hull <= 0f)
                    {
                        if (killCue) { killCue.pitch=.89f; killCue.Play(); }
                        Destroy(target.craft.gameObject);
                        interceptors.Remove(target);
                    }
                }
            }
            if (!pursuit && checkpoint.phase==Phase.Escape && interceptors.Count==0 && shipHull>0)
            {
                pursuit=true;
                cinematicStart=flightPosition;
                cinematicTime=0;
                flightIntro=true;
                SetCockpit(false);
                for (int i=-1;i<=1;i++)
                {
                    var p=flightPosition-FlightOrigin+facing*new Vector3(24*i,i*7,100);
                    var craft=Fighter(i==0 ? "Kron command fighter" : "Escort",p,amber,true);
                    craft.LookAt(ship.position);
                    interceptors.Add(new Interceptor { craft=craft,hull=i==0 ? 150 : 60,
                        nextAttack=flightClock+3+i,orbitOffset=i*2 });
                }
                Say("KAI  Second flight coming head on. Break through the escorts and take down their leader!");
                return;
            }
            PositionFlightCamera();
            if (shipHull <= 0f) { RetryCheckpoint(); return; }
            if (interceptors.Count == 0 && Vector3.Distance(beacon.position, flightPosition) < 11f)
            {
                if (checkpoint.phase == Phase.Landing)
                {
                    flightLanding = true;
                    cinematicTime = 0;
                    cinematicStart = flightPosition;
                    CreateTouchdownDust();
                }
                else Enter(checkpoint.phase == Phase.PatrolFight ? Phase.AirDefense : Phase.MarsLanding);
            }
        }

        void CreateTouchdownDust()
        {
            var dust = new GameObject("Thruster landing dust").AddComponent<ParticleSystem>();
            dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            dust.transform.SetParent(district,false);
            dust.transform.position = landingTarget + Vector3.up*.05f;
            var main = dust.main;
            main.loop = false;
            main.duration = 3.5f;
            main.startDelay = checkpoint.phase == Phase.MarsLanding ? 6.35f : 3.9f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f,2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f,9f);
            main.startSize = new ParticleSystem.MinMaxCurve(.55f,1.8f);
            main.startColor = checkpoint.phase == Phase.MarsLanding ? new Color(.82f,.42f,.25f,.6f) : new Color(.76f,.75f,.72f,.55f);
            main.gravityModifier = .035f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.5f;
            shape.rotation = new Vector3(90,0,0);
            var emission = dust.emission;
            emission.rateOverTime = 60;
            var fade=dust.colorOverLifetime;
            fade.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.72f,.15f),new GradientAlphaKey(0,1)});
            fade.color=new ParticleSystem.MinMaxGradient(gradient);
            var vapor=Resources.Load<Material>("LunarVapor");
            if (!vapor) { Destroy(dust.gameObject); return; }
            dust.GetComponent<ParticleSystemRenderer>().sharedMaterial=vapor;
            dust.Play();
        }

        Transform[] returnCrew;
        Transform cabin;

        void PrepareReturnShots()
        {
            returnShot = true;
            returnWait=0;
            var mars = Block("Mars · return vector",new Vector3(150,145,720),Vector3.one*450,dark,PrimitiveType.Sphere);
            mars.GetComponent<Collider>().enabled = false;
            var texture = Resources.Load<Texture2D>("MarsTravel/MarsSurface");
            if (texture)
            {
                var surface = MakeMaterial("Mars · orbital view",Color.white);
                surface.SetTexture("_BaseMap",texture);
                mars.GetComponent<Renderer>().sharedMaterial = surface;
            }
            cabin = new GameObject("Return flight · crew").transform;
            cabin.SetParent(district,false);
            cabin.localPosition = new Vector3(0,40,-65);
            portraitLight=new GameObject("Return cabin · key").AddComponent<Light>();
            portraitLight.transform.SetParent(cabin,false);
            portraitLight.range=3.8f;
            portraitLight.intensity=2.4f;
            portraitLight.color=new Color(1f,.89f,.78f);
            BuildParty(true);
            var passenger = PlaceNaomi(Vector3.zero);
            returnCrew = new[] { passenger, max, StagePilot(cabin.position, Vector3.forward), kai };
            for (int i=0;i<returnCrew.Length;i++)
            {
                var actor = returnCrew[i];
                if (!actor) continue;
                actor.SetParent(cabin,false);
                actor.SetLocalPositionAndRotation(new Vector3(i*4,0,0),Quaternion.identity);
                var panel = Block("Cockpit bulkhead",Vector3.zero,new Vector3(3.9f,3.8f,.25f),dark);
                panel.SetParent(cabin,false);
                panel.localPosition = new Vector3(i*4,1.5f,-.8f);
                var strip = Block("Instrument light",Vector3.zero,new Vector3(.06f,2.4f,.12f),cyan);
                strip.SetParent(cabin,false);
                strip.localPosition = new Vector3(i*4-.85f,1.1f,-.62f);
                for(int side=-1;side<=1;side+=2)
                {
                    var rail=Block("Seat frame",Vector3.zero,new Vector3(.14f,2.4f,.18f),dark);
                    rail.SetParent(cabin,false);
                    rail.localPosition=new Vector3(i*4+side*.56f,1.2f,-.53f);
                    var trim=Block("Cabin rim",Vector3.zero,new Vector3(.024f,1.45f,.04f),amber);
                    trim.SetParent(cabin,false);
                    trim.localPosition=new Vector3(i*4+side*.52f,1.55f,-.42f);
                }
                var light = new GameObject("Instrument spill").AddComponent<Light>();
                light.transform.SetParent(cabin,false);
                light.transform.localPosition = new Vector3(i*4+.45f,2.1f,1.1f);
                light.range = 3;
                light.intensity = 1.65f;
                light.color = new Color(.56f,.76f,1);
            }
            dialogueActor = passenger;
            // Hold the opening exterior shot until the passenger's generated rig is visible.
            FrameShot(ship.position+new Vector3(8,3,-12),ship.position,48);
        }

        void ShowReturnShot()
        {
            if (lineIndex<0 && naomiAppearance && !naomiAppearance.Ready && returnWait<30f)
            {
                returnWait+=Time.unscaledDeltaTime;
                cinematicTime=0;
                return;
            }
            int index = lineIndex;
            if (index < 0 || (cinematicTime >= 1.8f && narration == null))
            {
                index++;
                cinematicTime = 0;
            }
            var actor = returnCrew[index];
            if (actor && (index!=0 || !naomiAppearance || naomiAppearance.Ready))
            {
                Vector3 face = Face(actor);
                // The four marks share a cabin axis. Animated shoulder bones can turn
                // independently, so they cannot define the camera side of the bulkhead.
                var facing=cabin.forward;
                float side = index==0 ? -.26f : index==1 ? .32f : index==2 ? -.16f : .19f;
                var eye=face+facing*(1.25f-.04f*Mathf.Min(cinematicTime,2f))+Vector3.Cross(Vector3.up,facing)*side;
                FrameShot(eye+Vector3.up*(index==2 ? .03f : -.06f),face-Vector3.up*.06f,35);
            }
            else FrameShot(ship.position+new Vector3(6,3,-8),ship.position,50);
            if (index==0) SceneLine(0,"NAOMI  Is that Mars?");
            if (index==1) SceneLine(1,"MAXIME  That’s home.");
            if (index==2) SceneLine(2,"MAXIMUS  Stay close. We’re almost clear.");
            if (index==3) SceneLine(3,"KAI  Contacts behind us. Here they come.");
        }

        void ClearReturnShots()
        {
            if (!returnShot) return;
            returnShot=false;
            portraitLight=null;
            StopNarration();
            subtitleUntil=0;
            dialogueActor=null;
            if (cabin) { cabin.gameObject.SetActive(false); Destroy(cabin.gameObject); }
            returnCrew=null;
            kai=max=null;
        }

        void UpdateFlightCinematic(bool skip)
        {
            // Do not strand an approach when the gameplay clock is slowed.
            if (Time.timeScale<=0 && !skip) return;
            cinematicTime += Time.unscaledDeltaTime;
            if (returnShot && !skip && (lineIndex < 3 || cinematicTime < 1.8f || narration != null))
            {
                ShowReturnShot();
                return;
            }
            if (returnShot)
            {
                ClearReturnShots();
                cinematicTime = 0;
            }
            if (checkpoint.phase == Phase.MarsLanding)
            {
                float u = skip ? 1f : Mathf.Clamp01(cinematicTime / 8.5f);
                float brake = Mathf.Pow(1-u, 3);
                float descent = (1-u)*(1-u);
                flightPosition = landingTarget + portHeading * new Vector3(0,84*descent,-128*brake);
                var rotation = portHeading * Quaternion.Euler(12*brake,0,-8*Mathf.Sin(u*Mathf.PI));
                ship.SetPositionAndRotation(flightPosition,rotation);
                wingKai.SetPositionAndRotation(flightPosition+portHeading*new Vector3(-16-25*u,6+u*u*50,8+u*u*180),
                    portHeading*Quaternion.Euler(-8*u,-14*u,-22*u));
                wingMaxime.SetPositionAndRotation(flightPosition+portHeading*new Vector3(16+42*u,4+u*u*34,-4+u*u*143),
                    portHeading*Quaternion.Euler(-5*u,19*u,28*u));
                player.transform.SetPositionAndRotation(flightPosition,portHeading);
                var view = player.PlayerCamera.transform;
                view.localPosition = Vector3.Lerp(new Vector3(5,5,-15),new Vector3(7,2,-6),Mathf.SmoothStep(0,1,u));
                view.localRotation = Quaternion.LookRotation(Vector3.forward*(5*brake)-view.localPosition);
                if (u >= 1) Enter(Phase.Debrief);
                return;
            }
            float duration = flightLanding ? 6.8f : pursuit ? 3f : 4.5f;
            float t = skip ? 1f : Mathf.Clamp01(cinematicTime/duration);
            float eased = Mathf.SmoothStep(0f,1f,t);
            if (flightLanding)
            {
                // Brake over the pad, level the wings and settle the last few metres vertically.
                float approach = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / .8f), 3f);
                flightPosition = Vector3.Lerp(cinematicStart, landingTarget, approach);
                flightPosition.y = Mathf.Lerp(cinematicStart.y, landingTarget.y, 1f - Mathf.Pow(1f - eased, 2f));
                ship.SetPositionAndRotation(flightPosition, Quaternion.Slerp(
                    Quaternion.Euler(shipPitch, shipYaw, 0), Quaternion.identity, Mathf.SmoothStep(0, 1, t * 2)));
            }
            else
            {
                flightPosition = cinematicStart + ship.forward * (28f * eased) +
                    Vector3.up * (checkpoint.phase == Phase.Escape ? 8f * eased : 0f);
                ship.position = flightPosition;
                if (patrolLead)
                {
                    patrolLead.localPosition = Vector3.Lerp(new Vector3(44,9,86), new Vector3(4,1,48), eased);
                    patrolLead.LookAt(ship.position);
                }
            }
            Vector3 wing = Vector3.Lerp(new Vector3(8,0,-7), new Vector3(16,0,0), flightLanding ? eased : 0f);
            wingKai.SetPositionAndRotation(flightPosition + ship.rotation * wing, ship.rotation);
            wing.x = -wing.x;
            wingMaxime.SetPositionAndRotation(flightPosition + ship.rotation * wing, ship.rotation);
            player.transform.SetPositionAndRotation(flightPosition,ship.rotation);
            SetCockpit(false);
            Vector3 offset;
            Vector3 focus=new Vector3(0,1,3);
            if (flightLanding)
                offset=t<.44f ? new Vector3(24-24*t,14,-31) :
                    t<.76f ? new Vector3(-28,5,12-22*t) : new Vector3(8,2.6f,-19+6*t);
            else if (pursuit)
            {
                offset=new Vector3(-11+15*t,4,36);
                focus=new Vector3(0,2,85);
            }
            else if (checkpoint.phase == Phase.Escape)
                offset = Vector3.Lerp(new Vector3(-18,3,-10),new Vector3(-6,2,-23),eased);
            else offset=t<.5f ? new Vector3(15,4,10-28*t) : new Vector3(-8,3,-22+10*t);
            player.PlayerCamera.transform.localPosition = offset;
            player.PlayerCamera.transform.localRotation = Quaternion.LookRotation(focus-offset);
            if (t < 1f) return;
            if (flightLanding)
            {
                flightLanding = false;
                bool lunar = checkpoint.phase == Phase.Landing;
                if (lunar && !FreeRoamSession.MissionThreeComplete) session.Reward(Milestone.Landing);
                Enter(lunar ? Phase.Surface : Phase.Debrief);
                if (lunar && !checkpoint.spaceportCleared) StartScene(SceneShot.Lobby);
                return;
            }
            flightIntro = false;
            PositionFlightCamera();
            if (checkpoint.phase == Phase.Patrol)
                ShowModal("PATROL LEAD  Unknown formation, identify yourselves. State your purpose or turn around.\n\nMAXIME  They have weapons locks. Your call, Maxim.",
                    "Lie — independent salvage crew", "Fight — clear the landing approach");
        }

        float flightSpeed = 24f;
        void PositionFlightCamera()
        {
            player.transform.SetPositionAndRotation(flightPosition, ship.rotation);
            SetCockpit(!flightIntro && !flightLanding && !chaseFlight);
            if (chaseFlight && !flightIntro && !flightLanding)
            {
                player.PlayerCamera.transform.localPosition=new Vector3(0,3.3f,-11f);
                player.PlayerCamera.transform.localRotation=Quaternion.LookRotation(new Vector3(0,-3.3f,64f));
                return;
            }
            player.PlayerCamera.transform.localPosition = cockpit && cockpit.activeSelf ? cockpit.transform.localPosition : new Vector3(0,1.19f,.48f);
            player.PlayerCamera.transform.localRotation = Quaternion.identity;
        }

        void SetCockpit(bool visible)
        {
            if (cockpit) cockpit.SetActive(visible);
            if (exterior != null) foreach (var renderer in exterior) if (renderer) renderer.enabled = !visible;
            player.PlayerCamera.nearClipPlane = visible ? .044f : flightCameraNear;
            float targetAngle = visible ? 72f + Mathf.Clamp((flightSpeed-24f)*.24f,-4f,5f) : 63f;
            player.PlayerCamera.fieldOfView = Mathf.Lerp(player.PlayerCamera.fieldOfView,targetAngle,1f-Mathf.Exp(-7f*Time.deltaTime));
        }

        void RestoreMissionHud()
        {
            foreach (var canvas in hiddenFlightHUD) if (canvas) canvas.enabled=true;
            hiddenFlightHUD.Clear();
        }

        void StopFlight()
        {
            if (!flyingMission) return;
            PhotoMode.EndMounted(player ? player.PlayerCamera : null);
            ClearReturnShots();
            RestoreMissionHud();
            flyingMission = false;
            flightPaused = false;
            flightIntro = flightLanding = false;
            interceptors.Clear();
            if (player)
            {
                player.enabled = controllerWasEnabled;
                if (flightMotor) flightMotor.enabled = motorWasEnabled;
                if (flightWeapons)
                {
                    if (flightSocketVisible && flightWeapons.WeaponParentSocket) flightWeapons.WeaponParentSocket.gameObject.SetActive(true);
                    flightWeapons.enabled = weaponsWereEnabled;
                    if (flightWeapons.WeaponCamera) flightWeapons.WeaponCamera.enabled = weaponViewWasEnabled;
                    if (weaponsWereEnabled) flightWeapons.RestoreAfterMissionTransfer(flightWeaponSlot);
                }
                player.PlayerCamera.farClipPlane = flightCameraFar;
                player.PlayerCamera.nearClipPlane = flightCameraNear;
                player.PlayerCamera.fieldOfView = flightCameraFov;
                player.PlayerCamera.transform.localPosition = cameraPosition;
                player.PlayerCamera.transform.localRotation = cameraRotation;
                player.CharacterVelocity = Vector3.zero;
            }
            flightSocketVisible = false;
            flightMotor = null;
            flightWeapons = null;
            patrolLead = null;
            cockpit = null;
            exterior = null;
        }

        void DrawFlightHud()
        {
            if (PhotoMode.IsActive || Time.timeScale<=0f) return;
            if (checkpoint.phase == Phase.AirDefense) { DrawDefenseRun(); return; }
            if (flightIntro || flightLanding)
            {
                GUI.Label(new Rect(Screen.width*.65f,Screen.height-50,Screen.width*.32f,40),"Enter / A · Skip cinematic",labelStyle);
                return;
            }
            string target = interceptors.Count == 0 ? "Fly through the cyan beacon" : "Disable interceptors · " + interceptors.Count + " remaining";
            GUI.Box(new Rect(18,110,410,105),"GHOSTS OF THE MOON  /  FORMATION\nHull " + Mathf.CeilToInt(shipHull) + " / 150\n" + target,panelStyle);
            GUI.Label(new Rect(22,225,475,78),"WASD / Right stick · Steer    Space / RT · Fire\nShift / LT · Boost    Ctrl / LB · Brake\nV / Y · Change view",labelStyle);
            var center = new Vector2(Screen.width/2f,Screen.height/2f);
            GUI.Label(new Rect(center.x-9,center.y-13,30,30),"+",labelStyle);
            if (beacon)
            {
                var point = player.PlayerCamera.WorldToScreenPoint(beacon.position);
                float distance = Vector3.Distance(beacon.position,flightPosition);
                if (point.z > 0 && point.x >= 0 && point.x <= Screen.width && point.y >= 0 && point.y <= Screen.height)
                    GUI.Label(new Rect(point.x-36,Screen.height-point.y-15,200,40),"BEACON " + Mathf.RoundToInt(distance)+" m",labelStyle);
                else
                {
                    var offset = ship.InverseTransformPoint(beacon.position);
                    float bearing = Mathf.Atan2(offset.x,offset.z)*Mathf.Rad2Deg;
                    GUI.Label(new Rect(center.x-180,center.y+70,360,45),"BEACON  " + Mathf.RoundToInt(distance) + " m · Turn " +
                        (bearing < 0 ? "left " : "right ") + Mathf.RoundToInt(Mathf.Abs(bearing)) + "°",labelStyle);
                }
            }
            if (Time.unscaledTime < subtitleUntil)
                GUI.Box(new Rect(Screen.width*.2f, Screen.height*.83f, Screen.width*.6f,72), subtitle, panelStyle);
            foreach (var item in interceptors)
            {
                if (!item.craft) continue;
                var point = player.PlayerCamera.WorldToScreenPoint(item.craft.position);
                if (point.z > 0) GUI.Label(new Rect(point.x-35,Screen.height-point.y-14,140,38),"◇ " + Mathf.CeilToInt(item.hull),labelStyle);
            }
        }
    }
}
