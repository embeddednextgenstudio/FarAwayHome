using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;
using FarAwayHome.Gameplay;

namespace FarAwayHome.SpaceTravel
{
    public sealed partial class FAHSpaceTravelManager
    {
        const float OrbitHeight = 1200f;
        public bool Aboard { get; private set; }
        public bool AtHelm { get; private set; }
        public static bool InteractPressed => Keyboard.current?.eKey.wasPressedThisFrame == true || Gamepad.current?.buttonWest.wasPressedThisFrame == true;
        public static bool NavigationPressed => Keyboard.current?.nKey.wasPressedThisFrame == true ||
            Gamepad.current?.dpad.up.wasPressedThisFrame == true;
        public static bool DeckPressed => Keyboard.current?.fKey.wasPressedThisFrame == true || Gamepad.current?.buttonNorth.wasPressedThisFrame == true;
        Transform pilotStation;
        float keelHeight, speed;
        ShipPassenger watch;
        Transform watchSeat;
        AudioSource engine, shipEffects;
        float nextCannonSound;
        Renderer[] exteriorMeshes;
        bool[] exteriorMeshEnabled;
        Camera flightCamera, deckCamera;
        Material galaxy;
        bool cockpitView, secondDestination, deckWasEnabled, movementWasEnabled, weaponsWereEnabled;
        int deckMask;
        CameraClearFlags deckClear;
        int helmFrame;
        PlayerCharacterController movement;
        PlayerWeaponsManager weapons;
        GameObject cockpit;
        string plottedLanding;
        bool landAfterLaunch;
        StarMapCatalog navigationCatalog;
        FreeRoamSession navigationSession;
        FAHSpaceport Destination => secondDestination ? SecondSpaceport : FirstSpaceport;

        bool NavigationReady()
        {
            if (!Aboard || IsBusy || !Player || !ExteriorShip || !PlayerOnDeck()) return false;
            var actor = Player.GetComponent<PlayerCharacterController>();
            if (!actor || actor.IsDead) return false;
            if (!navigationSession) navigationSession = FindAnyObjectByType<FreeRoamSession>();
            return navigationSession && navigationSession.Player == actor && !navigationSession.OpeningInProgress;
        }

        public bool OpenNavigation()
        {
            var terminal = FieldTerminal.Instance;
            if (!terminal || !NavigationReady()) return false;
            return terminal.OpenShipNavigation(this, NavigationReady, PortId(CurrentPort), State == FlightState.InOrbit,
                plottedLanding, LandingBlock, PlotLanding, ConfirmNavigation);
        }

        string LandingBlock(string id)
        {
            if (!NavigationReady()) return "Navigation is unavailable in the current mission or flight state.";
            var port = NavigationPort(id);
            if (!port || !port.isActiveAndEnabled || !port.LandingAnchor || !port.PlayerArrival)
                return "This landing corridor has no active port.";
            return State == FlightState.Docked && port == CurrentPort ? "The Vesper is already docked here." : null;
        }

        FAHSpaceport NavigationPort(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            navigationCatalog ??= StarMapCatalog.Load();
            var site = navigationCatalog?.FindSite(id);
            if (site == null || site.scene != gameObject.scene.name || !Application.CanStreamedLevelBeLoaded(site.scene))
                return null;
            return id switch { "helix" => FirstSpaceport, "meridian" => SecondSpaceport, _ => null };
        }

        string PortId(FAHSpaceport port) => !port ? null : port == FirstSpaceport ? "helix" :
            port == SecondSpaceport ? "meridian" : null;

        void PlotLanding(string site)
        {
            if (string.IsNullOrEmpty(site))
            {
                plottedLanding = null;
                secondDestination = CurrentPort == FirstSpaceport;
                if (navigationSession) navigationSession.SaveNow();
                return;
            }
            if (LandingBlock(site) != null) return;
            plottedLanding = site;
            secondDestination = NavigationPort(site) == SecondSpaceport;
            navigationSession.SaveNow();
        }

        void ConfirmNavigation(string site)
        {
            if (LandingBlock(site) != null) return;
            PlotLanding(site);
            if (State == FlightState.InOrbit) Land(NavigationPort(site));
            else
            {
                landAfterLaunch = true;
                Launch();
                if (State != FlightState.Launching) landAfterLaunch = false;
            }
        }

        static void InstallBridgeConsole(Transform bridge)
        {
            var source = Resources.Load<GameObject>("DylanBridgeConsole");
            var oldConsole = bridge.Find("Command Console");
            if (!source || !oldConsole) return;
            var console = Instantiate(source, bridge, false);
            console.name = "Flight consoles";
            Vector3 at = oldConsole.localPosition;
            console.transform.localPosition = new Vector3(at.x, 0f, at.z);
            if (oldConsole.TryGetComponent<Renderer>(out var placeholder)) placeholder.enabled = false;
            if (oldConsole.TryGetComponent<BoxCollider>(out var collision))
                collision.size = new Vector3(.68f,.91f,1.08f);
        }

        void RepairSceneBindings()
        {
            if (!InteriorRoot || !InteriorRoot.gameObject.scene.IsValid())
            {
                var interior = GameObject.Find("FAH Giant Spaceship - Generated");
                if (interior) InteriorRoot = interior.transform;
            }
            if (InteriorRoot)
            {
                // Keep the walkable deck fixed, including its world-space navigation data.
                Transform atrium = InteriorRoot.Find("Central Atrium");
                if (atrium && (!InteriorArrival || !InteriorArrival.IsChildOf(InteriorRoot)))
                    InteriorArrival = Anchor(atrium, "Vesper boarding arrival", Vector3.up);
                Transform bridge = InteriorRoot.Find("Command Bridge"), hangar = InteriorRoot.Find("Hangar");
                if (bridge)
                {
                    watchSeat=Anchor(bridge,"Navigator seat",new Vector3(3.2f,.55f,3.8f));
                    InstallBridgeConsole(bridge);
                    var seatModel = Resources.Load<GameObject>("DylanNavigatorChair");
                    if (seatModel)
                    {
                        var chair = Instantiate(seatModel, watchSeat, false);
                        // The original seat anchor controls the navigator's animation.
                        watchSeat.localPosition += Vector3.up * .12f;
                        chair.transform.localPosition = Vector3.down * watchSeat.localPosition.y;
                        chair.transform.localScale = Vector3.one * .8f;
                        var collision = chair.AddComponent<BoxCollider>();
                        collision.center = Vector3.up * .34f;
                        collision.size = new Vector3(.76f,.67f,.95f);
                    }
                    else
                    {
                        var chair = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        chair.name = "Navigator bench";
                        chair.transform.SetParent(watchSeat,false);
                        chair.transform.localPosition = Vector3.down * .25f;
                        chair.transform.localScale = new Vector3(.85f,.48f,.78f);
                        var deck = bridge.Find("Walkable Deck");
                        if (deck && deck.TryGetComponent<Renderer>(out var flooring))
                            chair.GetComponent<Renderer>().sharedMaterial = flooring.sharedMaterial;
                    }
                    watch=gameObject.AddComponent<ShipPassenger>();
                }
                if (bridge && !bridge.GetComponentInChildren<FAHShipBridgeConsole>())
                    Anchor(bridge, "Pilot station", new Vector3(0,1,3)).gameObject.AddComponent<FAHShipBridgeConsole>().TravelManager = this;
                if (bridge) pilotStation = bridge.GetComponentInChildren<FAHShipBridgeConsole>()?.transform;
                if (hangar && !hangar.GetComponentInChildren<FAHShipExit>())
                    Anchor(hangar, "Boarding airlock", new Vector3(0,1,-7)).gameObject.AddComponent<FAHShipExit>().TravelManager = this;
            }
            if (ExteriorShip && !ExteriorShip.gameObject.scene.IsValid())
                ExteriorShip = Instantiate(ExteriorShip, transform);
            if (!ExteriorShip) return;
            var parts = ExteriorShip.GetComponentsInChildren<Renderer>();
            if (parts.Length == 0) return;
            exteriorMeshes = parts;
            exteriorMeshEnabled = new bool[parts.Length];
            for (int i = 0; i < parts.Length; i++) exteriorMeshEnabled[i] = parts[i].enabled;
            var sounds = Resources.Load<GameObject>("WorldAdditions/spaceship-audio");
            var cue = sounds ? sounds.transform.Find("Interceptor") : null;
            var fallback = cue ? cue.GetComponent<AudioSource>() : null;
            var loop = SciFiSoundBank.Get(SciFiSoundBank.Cue.ShipHum, fallback ? fallback.clip : null);
            if (loop)
            {
                engine = ExteriorShip.gameObject.AddComponent<AudioSource>();
                engine.clip = loop;
                engine.playOnAwake = false;
                engine.loop = true;
                engine.spatialBlend = 0;
                engine.volume = .17f;
            }
            var bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            keelHeight = ExteriorShip.position.y - bounds.min.y;
            if (!ExteriorShip.GetComponentInChildren<Collider>())
            {
                var hull = ExteriorShip.gameObject.AddComponent<BoxCollider>();
                hull.center = ExteriorShip.InverseTransformPoint(bounds.center);
                hull.size = ExteriorShip.InverseTransformVector(bounds.size);
            }
            galaxy = Resources.Load<Material>("WorldAdditions/invasion-galaxy-sky");
        }

        static Transform Anchor(Transform parent, string label, Vector3 local)
        {
            var anchor = new GameObject(label).transform;
            anchor.SetParent(parent, false);
            anchor.localPosition = local;
            return anchor;
        }

        public void EngageHelm()
        {
            if (AtHelm || !Aboard || !ExteriorShip || !Player) return;
            movement = Player.GetComponent<PlayerCharacterController>();
            weapons = Player.GetComponent<PlayerWeaponsManager>();
            deckCamera = movement ? movement.PlayerCamera : Camera.main;
            if (!deckCamera) return;
            movementWasEnabled = movement && movement.enabled;
            weaponsWereEnabled = weapons && weapons.enabled;
            if (movement) movement.enabled = false;
            if (weapons) weapons.enabled = false;
            deckWasEnabled = deckCamera.enabled;
            var station = Anchor(ExteriorShip, "Vesper flight camera", Vector3.zero);
            flightCamera = station.gameObject.AddComponent<Camera>();
            flightCamera.CopyFrom(deckCamera);
            deckMask = flightCamera.cullingMask;
            deckClear = flightCamera.clearFlags;
            flightCamera.rect = new Rect(0,0,1,1);
            flightCamera.nearClipPlane = .05f;
            flightCamera.farClipPlane = 9000f;
            flightCamera.enabled = true;
            deckCamera.enabled = false;
            var sky = station.gameObject.AddComponent<Skybox>();
            sky.material = galaxy;
            var prefab = Resources.Load<GameObject>("WorldAdditions/invasion-wasp-cockpit");
            if (prefab)
            {
                cockpit = Instantiate(prefab, station, false);
                cockpit.transform.localPosition = Vector3.zero;
                foreach(var collider in cockpit.GetComponentsInChildren<Collider>()) collider.enabled = false;
            }
            cockpitView = false;
            AtHelm = true;
            if (engine) engine.Play();
            if (watch && Companion) watch.TakeWatch(Companion.GetComponent<MainHubFemaleSoldierCompanion>(),watchSeat);
            helmFrame = Time.frameCount;
            UpdateCamera();
        }

        void UpdateCamera()
        {
            bool flyby = State == FlightState.Launching || State == FlightState.Landing;
            bool inside = cockpitView && !flyby;
            if (flyby)
            {
                Vector3 focus = ExteriorShip.position + Vector3.up * 2.5f;
                Vector3 offset = ExteriorShip.right * 14f + Vector3.up * 6.5f - ExteriorShip.forward * 22f;
                foreach (var hit in Physics.RaycastAll(focus, offset.normalized, offset.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(ExteriorShip) && hit.distance > 2f &&
                        hit.distance < offset.magnitude)
                        offset = offset.normalized * Mathf.Max(2f, hit.distance - .35f);
                flightCamera.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
            }
            else
            {
                flightCamera.transform.localPosition = inside ? new Vector3(0,1.8f,3.8f) : new Vector3(0,5,-18);
                flightCamera.transform.localRotation = Quaternion.Euler(inside ? 0 : 7,0,0);
            }
            if (cockpit && cockpit.activeSelf != inside) cockpit.SetActive(inside);
            if (exteriorMeshes != null)
                for (int i=0; i<exteriorMeshes.Length; i++)
                    exteriorMeshes[i].enabled = !inside && exteriorMeshEnabled[i];
            if (engine) engine.pitch = .8f + Mathf.Abs(speed) / 300f;
            var sky = flightCamera.GetComponent<Skybox>();
            sky.enabled = galaxy && ExteriorShip.position.y > 320f;
            SetOrbitalView(ExteriorShip.position.y > 440f);
            PositionPlanet();
            flightCamera.clearFlags = sky.enabled ? CameraClearFlags.Skybox : deckClear;
        }

        void PlayShipCue(SciFiSoundBank.Cue cue,float volume)
        {
            var clip=SciFiSoundBank.Get(cue);
            if(!clip||!ExteriorShip)return;
            if(!shipEffects)shipEffects=SciFiSoundBank.Emitter(ExteriorShip.gameObject,8f,140f);
            shipEffects.spatialBlend=AtHelm?0f:1f;
            shipEffects.PlayOneShot(clip,volume);
        }

        void ReleaseHelm()
        {
            if (!AtHelm) return;
            AtHelm = false;
            SetOrbitalView(false);
            speed = 0;
            if (engine) engine.Stop();
            if (shipEffects) shipEffects.spatialBlend = 1f;
            if (watch) watch.EndWatch();
            if (exteriorMeshes != null)
                for (int i=0; i<exteriorMeshes.Length; i++) exteriorMeshes[i].enabled = exteriorMeshEnabled[i];
            if (flightCamera) { flightCamera.enabled = false; Destroy(flightCamera.gameObject); }
            if (deckCamera) deckCamera.enabled = deckWasEnabled;
            if (movement) movement.enabled = movementWasEnabled;
            if (weapons) weapons.enabled = weaponsWereEnabled;
        }

        void OnEnable()
        {
            FreeRoamSession.CaptureShip += CaptureFlight;
            FreeRoamSession.RestoreShip += RestoreFlight;
        }

        void OnDisable()
        {
            FreeRoamSession.CaptureShip -= CaptureFlight;
            FreeRoamSession.RestoreShip -= RestoreFlight;
            var terminal = FieldTerminal.Instance;
            if (terminal) terminal.CloseShipNavigation(this);
            landAfterLaunch = false;
            ReleaseHelm();
            EndOrbitalPatrol();
        }

        FreeRoamSession.ShipState CaptureFlight()
        {
            if (!ExteriorShip || !CurrentPort) return null;
            return new FreeRoamSession.ShipState { aboard=Aboard, inOrbit=State==FlightState.InOrbit,
                secondPort=CurrentPort==SecondSpaceport, position=ExteriorShip.position, rotation=ExteriorShip.rotation,
                plottedLanding=plottedLanding };
        }

        void RestoreFlight(FreeRoamSession.ShipState snapshot)
        {
            CurrentPort = snapshot.secondPort ? SecondSpaceport : FirstSpaceport;
            if (!CurrentPort) CurrentPort = FirstSpaceport ? FirstSpaceport : SecondSpaceport;
            var savedPort = NavigationPort(snapshot.plottedLanding);
            plottedLanding = savedPort && savedPort.LandingAnchor && savedPort.PlayerArrival ? snapshot.plottedLanding : null;
            secondDestination = savedPort ? savedPort == SecondSpaceport : CurrentPort == FirstSpaceport;
            landAfterLaunch = false;
            State = FlightState.Docked;
            // Recovery and mission starts can put the player outside despite an older aboard flag.
            Aboard = snapshot.aboard && PlayerOnDeck();
            if (Aboard) PrepareDeckNavigation();
            if (snapshot.inOrbit && Aboard && ExteriorShip)
            {
                State = FlightState.InOrbit;
                ExteriorShip.SetPositionAndRotation(snapshot.position,snapshot.rotation);
            }
            else PositionExteriorAtPort(CurrentPort);
        }

        bool PlayerOnDeck()
        {
            if (!Player || !InteriorRoot || !InteriorArrival) return false;
            Vector3 local = InteriorRoot.InverseTransformPoint(Player.position) -
                InteriorRoot.InverseTransformPoint(InteriorArrival.position);
            return Mathf.Abs(local.x) <= 52f && Mathf.Abs(local.z) <= 52f && Mathf.Abs(local.y) <= 10f;
        }

        IEnumerator Approach(Vector3 end, Quaternion rotation)
        {
            Vector3 start = ExteriorShip.position;
            Quaternion initial = ExteriorShip.rotation;
            float duration = Mathf.Max(.1f, TransitionSeconds);
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0, 1, t / duration);
                ExteriorShip.SetPositionAndRotation(Vector3.Lerp(start,end,u), Quaternion.Slerp(initial,rotation,u));
                yield return null;
            }
            ExteriorShip.SetPositionAndRotation(end, rotation);
            speed = 0;
        }

        void Update()
        {
            if (Aboard && !AtHelm && !IsBusy && !PlayerOnDeck())
            {
                Aboard = false;
                State = FlightState.Docked;
                PositionExteriorAtPort(CurrentPort);
            }
            if (!AtHelm || !flightCamera) return;
            UpdateCamera();
            if (State != FlightState.InOrbit || Time.timeScale <= 0 || helmFrame == Time.frameCount) return;
            if (FieldTerminal.CapturesInput) return;
            if (NavigationPressed && OpenNavigation()) return;
            if (DeckPressed) { ReleaseHelm(); return; }
            if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.JoystickButton9)) cockpitView = !cockpitView;
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.JoystickButton0)) secondDestination = !secondDestination;
            bool boost = Input.GetButton("Sprint");
            speed = Mathf.Clamp(speed + Input.GetAxis("Vertical") * 55f * Time.deltaTime, -28f, boost ? 270f : 125f);
            float roll = (Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.JoystickButton4) ? 1 : 0)
                - (Input.GetKey(KeyCode.R) || Input.GetKey(KeyCode.JoystickButton5) ? 1 : 0);
            ExteriorShip.Rotate(-Input.GetAxis("Mouse Y") * 2f - Input.GetAxis("Look Y") * 70f * Time.deltaTime,
                Input.GetAxis("Mouse X") * 2f + (Input.GetAxis("Look X") + Input.GetAxis("Horizontal")) * 70f * Time.deltaTime,
                roll * 85f * Time.deltaTime, Space.Self);
            var pos = ExteriorShip.position + ExteriorShip.forward * (speed * Time.deltaTime);
            pos.y = Mathf.Clamp(pos.y, 240f, 5200f);
            ExteriorShip.position = pos;
            if (InteractPressed && Destination)
            {
                Land(Destination);
                return;
            }
            TickOrbitalPatrol();
        }

        void OnGUI()
        {
            if (FieldTerminal.Instance && FieldTerminal.Instance.ShipNavigationOpen) return;
            if (Aboard && !AtHelm)
            {
                var station = State == FlightState.Docked ? InteriorRoot?.Find("Hangar") : null;
                string helm = pilotStation && Player ? Mathf.CeilToInt(Vector3.Distance(Player.position,pilotStation.position))+" m to pilot station" : "Command Bridge";
                GUI.Box(new Rect(20,24,470,36),station ? helm+"   |   Hangar airlock to disembark" : helm+"   |   E / X at the console to resume");
                return;
            }
            if (!AtHelm || !flightCamera || !Destination || !Destination.LandingAnchor) return;
            Vector3 waypoint = Destination.TouchdownPoint + Vector3.up * OrbitHeight;
            var screen = flightCamera.WorldToViewportPoint(waypoint);
            bool behind = screen.z < 0;
            float x = Mathf.Clamp(behind ? 1-screen.x : screen.x,.14f,.86f)*Screen.width;
            float y = Mathf.Clamp(behind ? screen.y : 1-screen.y,.12f,.78f)*Screen.height;
            GUI.Box(new Rect(x-90,y,180,28),Destination.DisplayName+"  "+Vector3.Distance(ExteriorShip.position,waypoint).ToString("F0")+" m");
            GUI.Box(new Rect(12,Screen.height-98,560,86),
                "VESPER-9    "+State+"    "+speed.ToString("F0")+" m/s    ALT "+ExteriorShip.position.y.ToString("F0")+" m\n"+
                "W/S or left stick: throttle   •   Mouse / right stick: steer   •   Q/R or bumpers: roll\n"+
                "C / R3: camera    F / Y: leave helm    Tab / A: destination    Sprint: boost\n"+
                "E / X: land at " + Destination.DisplayName + "    N / D-pad Up: star map    Click / RT: fire");
            if (State == FlightState.InOrbit) DrawOrbitalPatrol();
            else if (State == FlightState.Landing && emergencyReturn)
                GUI.Box(new Rect(Screen.width * .5f - 135f, 20f, 270f, 34f), "Hull critical · Emergency descent");
        }
    }
}
