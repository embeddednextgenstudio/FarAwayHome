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
        WeaponController hiddenWeapon;

        Quaternion portHeading;
        bool pursuit;
        readonly List<Canvas> hiddenFlightHUD=new();
        void BeginFlight(Phase phase)
        {
            district = new GameObject("Mission 03 · Lunar approach and flight").transform;
            district.SetParent(transform, false);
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
            hiddenWeapon = flightWeapons ? flightWeapons.GetActiveWeapon() : null;
            if (hiddenWeapon) hiddenWeapon.ShowWeapon(false);
            if (flightWeapons)
            {
                flightWeapons.enabled = false;
                if (flightWeapons.WeaponCamera) flightWeapons.WeaponCamera.enabled = false;
            }
            if (flightMotor) flightMotor.enabled = false;
            player.enabled = false;
            pursuit=false;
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
            flyingMission = true;
            flightIntro = phase is Phase.Patrol or Phase.Escape;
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
            }
            cinematicTime = 0f;
            cinematicStart = flightPosition;
            Say(phase == Phase.MarsLanding ? "MERIDIAN TOWER  Welcome home, Maximus. East berth cleared for touchdown." : phase == Phase.Patrol ? "Formation arriving at the Moon. Incoming security hail." : phase == Phase.Landing ? (checkpoint.highAlert ? "VOSS  Emergency service pad. Align with the outer docking beacon." : "VOSS  Civilian clearance granted. Align with the commercial docking beacon.") :
                phase == Phase.PatrolFight ? "KAI  Disable the patrol and reach the emergency landing beacon." :
                "MAXIME  Stay in formation. Clear Kron's interceptors and reach the escape corridor.");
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

        void UpdateFlight()
        {
            if (Time.timeScale <= 0f || player.IsDead) return;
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
            shipYaw += Mathf.Clamp(steer.x,-1,1)*90f*Time.deltaTime;
            shipPitch = Mathf.Clamp(shipPitch - Mathf.Clamp(steer.y,-1,1)*70f*Time.deltaTime,-65f,65f);
            var facing = Quaternion.Euler(shipPitch,shipYaw,0);
            float throttle = key?.leftCtrlKey.isPressed == true || pad?.leftShoulder.isPressed == true ? 6f : key?.leftShiftKey.isPressed == true || pad?.leftTrigger.isPressed == true ? 43f : 24f;
            if (drive)
            {
                drive.pitch = Mathf.MoveTowards(drive.pitch,.69f+.012f*throttle,Time.deltaTime*.74f);
                drive.volume = Mathf.MoveTowards(drive.volume,.12f+.003f*throttle,Time.deltaTime*.32f);
            }
            flightPosition += facing*Vector3.forward*throttle*Time.deltaTime;
            if ((flightPosition-FlightOrigin).magnitude > 320f)
            {
                var heading = Quaternion.LookRotation(FlightOrigin-flightPosition);
                facing = heading;
                shipYaw = heading.eulerAngles.y;
                shipPitch = heading.eulerAngles.x > 180f ? heading.eulerAngles.x-360f : heading.eulerAngles.x;
            }
            flightClock += Time.deltaTime;
            lunarBank=Mathf.Lerp(lunarBank,-Mathf.Clamp(steer.x,-1,1)*24,1-Mathf.Exp(-7*Time.deltaTime));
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
                else Enter(checkpoint.phase == Phase.PatrolFight ? Phase.Landing : Phase.MarsLanding);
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
            main.startDelay = 3.9f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f,2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f,9f);
            main.startSize = new ParticleSystem.MinMaxCurve(.25f,.9f);
            main.startColor = checkpoint.phase == Phase.MarsLanding ? new Color(.82f,.42f,.25f,.6f) : new Color(.76f,.75f,.72f,.55f);
            main.gravityModifier = .035f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.5f;
            shape.rotation = new Vector3(90,0,0);
            var emission = dust.emission;
            emission.rateOverTime = 85;
            var vapor=Resources.Load<Material>("LunarVapor");
            if (!vapor) { Destroy(dust.gameObject); return; }
            dust.GetComponent<ParticleSystemRenderer>().sharedMaterial=vapor;
            dust.Play();
        }

        void UpdateFlightCinematic(bool skip)
        {
            // Do not strand an approach when the gameplay clock is slowed.
            if (Time.timeScale<=0 && !skip) return;
            cinematicTime += Time.unscaledDeltaTime;
            if (checkpoint.phase == Phase.MarsLanding)
            {
                float u = skip ? 1f : Mathf.Clamp01(cinematicTime / 8.5f);
                float brake = Mathf.Pow(1-u, 3);
                float descent = (1-u)*(1-u);
                flightPosition = landingTarget + portHeading * new Vector3(0,84*descent,-128*brake);
                var rotation = portHeading * Quaternion.Euler(12*brake,0,-8*Mathf.Sin(u*Mathf.PI));
                ship.SetPositionAndRotation(flightPosition,rotation);
                wingKai.SetPositionAndRotation(flightPosition+portHeading*new Vector3(-16,6+u*u*50,8+u*u*180),portHeading);
                wingMaxime.SetPositionAndRotation(flightPosition+portHeading*new Vector3(16,6+u*u*50,8+u*u*180),portHeading);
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
            else offset=t<.5f ? new Vector3(15,4,10-28*t) : new Vector3(-8,3,-22+10*t);
            player.PlayerCamera.transform.localPosition = offset;
            player.PlayerCamera.transform.localRotation = Quaternion.LookRotation(focus-offset);
            if (t < 1f) return;
            if (flightLanding)
            {
                flightLanding = false;
                Enter(checkpoint.phase == Phase.Landing ? Phase.Surface : Phase.Debrief);
                return;
            }
            flightIntro = false;
            PositionFlightCamera();
            if (checkpoint.phase == Phase.Patrol)
                ShowModal("PATROL LEAD  Unknown formation, identify yourselves. State your purpose or turn around.\n\nMAXIME  They have weapons locks. Your call, Maxim.",
                    "Lie — independent salvage crew", "Fight — clear the landing approach");
        }

        void PositionFlightCamera()
        {
            player.transform.SetPositionAndRotation(flightPosition, Quaternion.Euler(shipPitch,shipYaw,0));
            SetCockpit(!flightIntro && !flightLanding);
            player.PlayerCamera.transform.localPosition = cockpit && cockpit.activeSelf ? cockpit.transform.localPosition : new Vector3(0,1.19f,.48f);
            player.PlayerCamera.transform.localRotation = Quaternion.identity;
        }

        void SetCockpit(bool visible)
        {
            if (cockpit) cockpit.SetActive(visible);
            if (exterior != null) foreach (var renderer in exterior) if (renderer) renderer.enabled = !visible;
            player.PlayerCamera.nearClipPlane = visible ? .044f : flightCameraNear;
            player.PlayerCamera.fieldOfView = visible ? 72f : 63f;
        }

        void StopFlight()
        {
            if (!flyingMission) return;
            foreach (var canvas in hiddenFlightHUD) if (canvas) canvas.enabled=true;
            hiddenFlightHUD.Clear();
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
            hiddenWeapon = null;
            flightMotor = null;
            flightWeapons = null;
            patrolLead = null;
            cockpit = null;
            exterior = null;
        }

        void DrawFlightHud()
        {
            if (flightIntro || flightLanding)
            {
                GUI.Label(new Rect(Screen.width*.65f,Screen.height-50,Screen.width*.32f,40),"Enter / A · Skip cinematic",labelStyle);
                return;
            }
            string target = interceptors.Count == 0 ? "Fly through the cyan beacon" : "Disable interceptors · " + interceptors.Count + " remaining";
            GUI.Box(new Rect(18,110,410,105),"GHOSTS OF THE MOON  /  FORMATION\nHull " + Mathf.CeilToInt(shipHull) + " / 150\n" + target,panelStyle);
            GUI.Label(new Rect(22,225,475,55),"WASD / Right stick · Steer    Space / RT · Fire\nShift / LT · Boost    Ctrl / LB · Brake",labelStyle);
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
