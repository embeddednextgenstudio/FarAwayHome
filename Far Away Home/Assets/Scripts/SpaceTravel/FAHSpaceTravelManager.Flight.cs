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
        bool cockpitView, deckWasEnabled, movementWasEnabled, weaponsWereEnabled;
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
        FAHSpaceport sidonPort, relayPort, europaPort, approachPort, hologramArrival;
        Material europaIce, europaTrim;
        float hyperProgress = -1f;
        bool OverEuropa => europaPort && (approachPort ? approachPort == europaPort : CurrentPort == europaPort);
        SidonSurface sidon;
        FAHNavigationHolograms navigationHolograms;
        bool OverSidon => sidonPort && (approachPort ? approachPort==sidonPort : CurrentPort==sidonPort);
        internal bool HologramTargeted => navigationHolograms && navigationHolograms.IsTargeted;

        internal bool CanSelectHologram() => !AtHelm && Time.timeScale>0f && NavigationReady() &&
            !FieldTerminal.CapturesInput;

        internal string TravelFromHologram(string site)
        {
            var blocked=LandingBlock(site);
            if (blocked!=null) return blocked;
            hologramArrival=NavigationPort(site);
            if(!hologramArrival) return "This destination could not be opened.";
            ConfirmNavigation(site);
            if (!IsBusy)
            {
                hologramArrival=null;
                return "The Vesper could not start the route.";
            }
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
            return null;
        }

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
            if (id == EuropaDive.SiteId && !europaPort)
                return Resources.Load<Texture2D>("EuropaModels/EuropaIceColor") ? null : "Europa landing data is unavailable.";
            if (id==SidonSurface.SiteId && !sidonPort)
                return Resources.Load<Texture2D>("Sidon/AlienLandscape") ? null : "Earth landing data is unavailable.";
            if (id==OrbitalStationHub.SiteId && !relayPort)
                return Resources.Load<Material>("WorldAdditions/invasion-galaxy-sky") ? null : "Orbital docking data is unavailable.";
            var port = NavigationPort(id);
            if (!port || !port.isActiveAndEnabled || !port.LandingAnchor || !port.PlayerArrival)
                return "This landing corridor has no active port.";
            return State == FlightState.Docked && port == CurrentPort && port != europaPort ? "The Vesper is already docked here." : null;
        }

        FAHSpaceport NavigationPort(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            navigationCatalog ??= StarMapCatalog.Load();
            var site = navigationCatalog?.FindSite(id);
            if (site == null || site.scene != gameObject.scene.name || !Application.CanStreamedLevelBeLoaded(site.scene))
                return null;
            return id switch { "helix" => FirstSpaceport, "meridian" => SecondSpaceport,
                SidonSurface.SiteId => EnsureSidonPort(), OrbitalStationHub.SiteId => EnsureRelayPort(),
                EuropaDive.SiteId => EnsureEuropaPort(), _ => null };
        }

        bool DepartEarthByShip(Transform actor) =>
            Player == actor && sidonPort && CurrentPort == sidonPort && State == FlightState.Docked &&
            SidonSurface.Contains(actor.position);

        string SurfaceTravelBlock(Transform actor, string site)
        {
            if (Player != actor || !ExteriorShip || !InteriorArrival || IsBusy || Aboard ||
                State != FlightState.Docked || !CurrentPort)
                return "Board an available ship to plot a route.";
            var destination = NavigationPort(site);
            if (!destination) return "The destination is unavailable.";
            return destination == CurrentPort && destination != europaPort ? "You are already here." : null;
        }

        bool TravelFromSurface(Transform actor, string site)
        {
            if (SurfaceTravelBlock(actor, site) != null || !Board(CurrentPort)) return false;
            navigationSession = FindAnyObjectByType<FreeRoamSession>();
            var destination = NavigationPort(site);
            if (destination != europaPort) hologramArrival = destination;
            ConfirmNavigation(site);
            return IsBusy || (europaPort && CurrentPort == europaPort);
        }

        FAHSpaceport EnsureEuropaPort()
        {
            if (europaPort) return europaPort;
            var iceTexture = Resources.Load<Texture2D>("EuropaModels/EuropaIceColor");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!iceTexture || !shader) return null;
            europaIce = new Material(shader) { mainTexture = iceTexture, color = new Color(.67f, .83f, .95f) };
            europaTrim = new Material(shader) { color = new Color(.22f, .84f, 1f) };
            var sector = Anchor(transform, "Europa ice field", Vector3.zero);
            sector.SetPositionAndRotation(new Vector3(11000f, 0f, 6800f), Quaternion.identity);
            europaPort = CreateRemotePort(sector, "Europa Research Station", europaIce, europaTrim);
            PortPart(sector, "Ice sheet", new Vector3(0f, -1.6f, 0f), new Vector3(1800f, 2f, 1800f), europaIce);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f;
                PortPart(sector, "Ice ridge", new Vector3(Mathf.Cos(angle) * 112f, 4f, Mathf.Sin(angle) * 112f),
                    new Vector3(11f + i % 4 * 3f, 9f + i % 3 * 5f, 22f), europaIce);
            }
            return europaPort;
        }

        void BeginEuropaDive()
        {
            EuropaDive.LaunchFromOrbit(gameObject.scene, () =>
            {
                if (!this) return;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                Launch();
            });
        }

        FAHSpaceport EnsureSidonPort()
        {
            if (sidonPort) return sidonPort;
            sidon=SidonSurface.Ensure();
            if (!sidon) return null;
            sidonPort=CreateRemotePort(sidon.transform,"Canopy Landing · Earth",sidon.Deck,sidon.Accent);
            return sidonPort;
        }

        FAHSpaceport EnsureRelayPort()
        {
            if (relayPort) return relayPort;
            var relay=OrbitalStationHub.Ensure();
            if (!relay) return null;
            relayPort=CreateRemotePort(relay.transform,"Orbital Station Dock",relay.Deck,relay.Trim);
            return relayPort;
        }

        FAHSpaceport CreateRemotePort(Transform parent,string name,Material deck,Material trim)
        {
            var berth=Anchor(parent,name,Vector3.zero);
            var port=berth.gameObject.AddComponent<FAHSpaceport>();
            port.DisplayName=name;
            port.TravelManager=this;
            port.LandingAnchor=Anchor(berth,"Ship Landing Anchor",Vector3.zero);
            port.PlayerArrival=Anchor(berth,"Player Arrival",new Vector3(-13.2f,.1f,-4f));
            port.InteractionPoint=Anchor(berth,"Boarding Terminal",new Vector3(-14f,.8f,-6f));
            PortPart(berth,"Landing Pad",new Vector3(0,-.38f,0),new Vector3(40,.8f,34),deck);
            PortPart(berth,"Dock Light Strip",new Vector3(0,.028f,-12),new Vector3(12,.04f,.15f),trim);
            return port;
        }

        static void PortPart(Transform port,string label,Vector3 at,Vector3 size,Material material)
        {
            var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name=label;
            part.transform.SetParent(port,false);
            part.transform.localPosition=at;
            part.transform.localScale=size;
            part.GetComponent<Renderer>().sharedMaterial=material;
        }

        string PortId(FAHSpaceport port) => !port ? null : port == FirstSpaceport ? "helix" :
            port == SecondSpaceport ? "meridian" : port == sidonPort ? SidonSurface.SiteId :
            port == relayPort ? OrbitalStationHub.SiteId : port == europaPort ? EuropaDive.SiteId : null;

        int TravelSector(FAHSpaceport port) => !port ? 0 : port==sidonPort ? 1 : port==relayPort ? 2 : port==europaPort ? 3 : 0;

        void PlotLanding(string site)
        {
            if (string.IsNullOrEmpty(site))
            {
                plottedLanding = null;
                if (navigationSession) navigationSession.SaveNow();
                return;
            }
            if (LandingBlock(site) != null) return;
            var port = NavigationPort(site);
            if (!port) return;
            plottedLanding = site;
            if (navigationSession) navigationSession.SaveNow();
        }

        void ConfirmNavigation(string site)
        {
            if (LandingBlock(site) != null) return;
            PlotLanding(site);
            if (plottedLanding!=site) return;
            if (site == EuropaDive.SiteId && CurrentPort == europaPort && State == FlightState.Docked)
            {
                plottedLanding = null;
                hologramArrival = null;
                BeginEuropaDive();
                return;
            }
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
                    navigationHolograms=Anchor(bridge,"Destination holograms",new Vector3(0,0,.6f))
                        .gameObject.AddComponent<FAHNavigationHolograms>();
                    navigationHolograms.Configure(this);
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
            exteriorMeshes = InstallJetExterior(parts);
            exteriorMeshEnabled = new bool[exteriorMeshes.Length];
            for (int i = 0; i < exteriorMeshes.Length; i++) exteriorMeshEnabled[i] = exteriorMeshes[i].enabled;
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
            bool flyby = State == FlightState.Launching || State == FlightState.Landing || State == FlightState.Hypertravel;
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
            sky.material = ExteriorShip.position.y > 320f || OverEuropa ? galaxy : OverSidon && sidon ? sidon.Sky : null;
            sky.enabled=sky.material;
            bool closeToStation=relayPort && (approachPort==relayPort || (CurrentPort==relayPort &&
                (ExteriorShip.position-relayPort.TouchdownPoint).sqrMagnitude<800f*800f));
            SetOrbitalView(ExteriorShip.position.y > 440f && !closeToStation);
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
            FieldTerminal.DepartEarthByShip = DepartEarthByShip;
            FieldTerminal.SurfaceShipBlock = SurfaceTravelBlock;
            FieldTerminal.StartSurfaceShipRoute = TravelFromSurface;
            FreeRoamSession.CaptureShip += CaptureFlight;
            FreeRoamSession.RestoreShip += RestoreFlight;
        }

        void OnDisable()
        {
            if (FieldTerminal.StartSurfaceShipRoute == TravelFromSurface)
            {
                FieldTerminal.DepartEarthByShip = null;
                FieldTerminal.SurfaceShipBlock = null;
                FieldTerminal.StartSurfaceShipRoute = null;
            }
            FreeRoamSession.CaptureShip -= CaptureFlight;
            FreeRoamSession.RestoreShip -= RestoreFlight;
            var terminal = FieldTerminal.Instance;
            if (terminal) terminal.CloseShipNavigation(this);
            landAfterLaunch = false;
            approachPort = null;
            hologramArrival = null;
            ReleaseHelm();
            hyperProgress = -1f;
            EndOrbitalPatrol();
        }

        FreeRoamSession.ShipState CaptureFlight()
        {
            if (!ExteriorShip || !CurrentPort) return null;
            return new FreeRoamSession.ShipState { aboard=Aboard, inOrbit=State==FlightState.InOrbit,
                secondPort=CurrentPort==SecondSpaceport, position=ExteriorShip.position, rotation=ExteriorShip.rotation,
                plottedLanding=plottedLanding, portId=PortId(CurrentPort) };
        }

        void RestoreFlight(FreeRoamSession.ShipState snapshot)
        {
            approachPort = null;
            hologramArrival = null;
            CurrentPort = NavigationPort(snapshot.portId);
            if (!CurrentPort) CurrentPort = snapshot.secondPort ? SecondSpaceport : FirstSpaceport;
            if (!CurrentPort) CurrentPort = FirstSpaceport ? FirstSpaceport : SecondSpaceport;
            var savedPort = NavigationPort(snapshot.plottedLanding);
            plottedLanding = savedPort && savedPort.LandingAnchor && savedPort.PlayerArrival ? snapshot.plottedLanding : null;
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

        Renderer[] InstallJetExterior(Renderer[] previous)
        {
            var prefab = PlayerJet.LoadPrefab();
            if (!prefab)
            {
                Debug.LogError("Player jet prefab unavailable for orbital travel.", this);
                return previous;
            }

            // Keep the ship root and docking clearance for existing Free Roam saves.
            var jet = MakeOrbitVisual(prefab, "Player jet exterior", 14f, ExteriorShip);
            var meshes = jet.GetComponentsInChildren<Renderer>();
            if (meshes.Length == 0)
            {
                Destroy(jet.gameObject);
                Debug.LogError("Player jet prefab contains no active renderers.", this);
                return previous;
            }

            var bounds = meshes[0].bounds;
            foreach (var mesh in meshes)
            {
                bounds.Encapsulate(mesh.bounds);
                mesh.gameObject.layer = previous[0].gameObject.layer;
            }
            jet.position += Vector3.up * (ExteriorShip.position.y - bounds.min.y - keelHeight);
            foreach (var renderer in previous) renderer.enabled = false;
            return meshes;
        }

        IEnumerator Hypertravel()
        {
            State = FlightState.Hypertravel;
            PlayShipCue(SciFiSoundBank.Cue.Launch, .6f);
            Vector3 origin = ExteriorShip.position;
            Vector3 heading = ExteriorShip.forward;
            const float duration = 2.4f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                hyperProgress = t / duration;
                float displacement = hyperProgress * hyperProgress * hyperProgress * 12000f;
                ExteriorShip.position = origin + heading * displacement;
                ExteriorShip.position = new Vector3(ExteriorShip.position.x, Mathf.Max(origin.y, 900f), ExteriorShip.position.z);
                yield return null;
            }
            hyperProgress = -1f;
        }

        void DrawHypertravel()
        {
            var matrix = GUI.matrix;
            var tint = GUI.color;
            var center = new Vector2(Screen.width * .5f, Screen.height * .45f);
            float strength = Mathf.SmoothStep(0f, 1f, hyperProgress * 3f);
            float flash = Mathf.SmoothStep(0f, .9f, Mathf.InverseLerp(.82f, 1f, hyperProgress));
            for (int i = 0; i < 38; i++)
            {
                float radius = 65f + Mathf.Repeat(i * .317f + hyperProgress * (1f + strength), 1f) * Screen.width * .55f;
                GUI.color = new Color(.56f, .84f, 1f, strength * (.18f + i % 4 * .12f));
                GUIUtility.RotateAroundPivot(i * 137.508f, center);
                GUI.DrawTexture(new Rect(center.x + radius, center.y, 26f + radius * .22f * strength, 1f + strength * 2f),
                    Texture2D.whiteTexture);
                GUI.matrix = matrix;
            }
            GUI.color = new Color(.65f, .86f, 1f, flash);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = tint;
        }

        IEnumerator Approach(Vector3 end, Quaternion rotation, float durationScale = 1f)
        {
            Vector3 start = ExteriorShip.position;
            Quaternion initial = ExteriorShip.rotation;
            float duration = Mathf.Max(.1f, TransitionSeconds * durationScale);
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
            if (DeckPressed || NavigationPressed)
            {
                ReleaseHelm();
                if (navigationHolograms) MoveParty(navigationHolograms.Approach,navigationHolograms.transform.rotation);
                return;
            }
            if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.JoystickButton9)) cockpitView = !cockpitView;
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
            TickOrbitalPatrol();
        }

        void OnGUI()
        {
            if (FieldTerminal.Instance && FieldTerminal.Instance.ShipNavigationOpen) return;
            if (Aboard && !AtHelm)
            {
                if(HologramTargeted || FieldTerminal.CapturesInput) return;
                string cue=State==FlightState.Docked ? "Command Bridge · destination holograms  |  Hangar · disembark" :
                    "Command Bridge · destination holograms";
                GUI.Box(new Rect(20,24,440,34),cue);
                return;
            }
            if (!AtHelm || !flightCamera) return;
            if (hyperProgress >= 0f) DrawHypertravel();
            string status=IsBusy ? "VESPER-9  ·  "+State+(approachPort ? "  ·  "+approachPort.DisplayName : "") :
                "VESPER-9  ·  "+speed.ToString("F0")+" m/s  |  F / Y · Destination holograms";
            GUI.Box(new Rect(12,Screen.height-68,466,36),status);
            if (State == FlightState.InOrbit) DrawOrbitalPatrol();
            else if (State == FlightState.Landing && emergencyReturn)
                GUI.Box(new Rect(Screen.width * .5f - 135f, 20f, 270f, 34f), "Hull critical · Emergency descent");
        }
    }
}
