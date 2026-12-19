using System.Collections;
using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    public sealed partial class OrbitalPrisonWalkthrough
    {
        public GameObject PrisonHandsPrefab;
        public AnimationClip PrisonCoverPose;
        public AudioClip PrisonScore;

        const string CarrierInteriorPath = "Assets/ShipInterior.unity";
        const float RescueCarrierLength = 255f;
        const string CarrierArrivalLine = "Kai: We're clear. Everyone made it aboard.";
        const string PrisonBriefing = "Dr. Voss: Kai is being held aboard an orbital prison above Earth. Board the prison ship, free Kai, and bring back anyone else you can.";
        const string PrisonBriefingReply = "Maximus: Understood. Maxime and I will bring them home.";
        const string CarrierKaiLine = "Kai: Thanks for getting us out, Maximus. I copied files from the prison network. Dr. Voss has the private key. Take me to her and she can decrypt them.";
        const string CarrierKaiWitness = "Kai: The guards tortured these people. All they wanted was to be free. Earth is tearing itself apart, and we need to get as many people out as we can.";
        const string CarrierKaiLead = "Kai: Captain Kron leads the pirates. I heard a rumor he's hiding underground on Earth's Moon. If Voss can open these files, we might find out where.";
        bool carrierBriefed, carrierBriefing, landingAtVoss;
        const string CarrierDetaineeLine = "Detainee: I thought we'd never see the stars again. Thank you for coming back for us.";
        const string PrisonMusicPreference = "FAH.OrbitalPrisonMusicEnabled";
        internal static bool PrisonMusicEnabled
        {
            get => PlayerPrefs.GetInt(PrisonMusicPreference, 1) != 0;
            set => PlayerPrefs.SetInt(PrisonMusicPreference, value ? 1 : 0);
        }

        AudioSource prisonScoreSource;

        enum PrisonSection { Intake, Detention, Observation, Isolation }
        enum SecurityKind { Guard, Camera, Turret }

        sealed class Security
        {
            public SecurityKind Kind;
            public PrisonSection Section;
            public Transform Body, Sensor;
            public Light Signal, MuzzleFlash;
            public LineRenderer Tracer;
            public bool Warned;
            public AudioSource Audio;
            public Vector3 Facing;
            public float NextShot, SeenFor, FlashUntil, NextNegotiation;
            public bool Destroyed, PatrolForward = true;
            public bool Defected;
            public float PatrolStart, PatrolEnd, AlertUntil;
            public Vector3 LastKnown;
            public PenalColonyActor Motion;
            public InvasionCombatMotion Combat;
        }

        readonly List<Security> prisonSecurity = new();
        readonly HashSet<PrisonSection> prisonKeys = new();
        readonly Dictionary<PrisonSection, Transform> availablePrisonKeys = new();
        readonly Dictionary<Material, Material> prisonArmor = new();
        PenalColonyCast prisonCast;
        Transform prisonObjects, intakeGate, kai, kaiGate, kaiReader;
        GameObject prisonMaximus;
        readonly Dictionary<Transform, PrisonSection> prisonCellGates = new();
        readonly HashSet<Transform> openingPrisonGates = new();
        readonly List<Transform> evacuees = new();
        bool extractionReady, extractionComplete, extractionShot;
        Transform extractionMaxime, rescueDock;
        readonly List<Coroutine> boardingCoroutines = new();
        readonly Dictionary<string, Material> rescueCarrierMaterials = new();
        float retryDepartureAfter;
        Material orbitalEarth, orbitalMoon, orbitalSky;
        readonly List<GameObject> prisonFilmHudLayers = new();
        MainHubPlayerShield prisonFilmShield;
        bool prisonFilmShieldWasVisible;
        float gameplayFieldOfView;
        readonly List<Material> prisonWardrobeMaterials = new();
        int boardingRemaining;
        static readonly Vector3 RescueHatch = new(0, 0, -30.8f);
        WeaponController audibleWeapon;
        readonly RaycastHit[] prisonSightHits = new RaycastHit[16];
        Material bars, warning, safe, ceramic, stains, eyeWhite, eyeDark, posterPaper;
        readonly List<Transform> prisonPosterPickups = new();
        readonly List<Material> prisonPinUps = new();
        AudioSource prisonAlarm;
        bool prisonAlarmPaused, prisonVoicePaused;
        AudioSource prisonVoice;
        CompanionAudioLipSync prisonMouth;
        readonly Dictionary<GameObject, Avatar> prisonAvatars = new();
        Material prisonTextDepth, cameraLens, turretStripe, tracerMaterial;
        AudioClip prisonLatch;
        float alarmUntil, noticeUntil;
        string prisonNotice;
        bool kaiFreed, scanning;
        readonly List<(Transform Actor, Transform Anchor)> detainees = new();
        float nextDetaineeCall, nextGuardCall;
        bool cellBlockWarningPlayed;
        const string GuardCellWarning = "Guard: Hey, what the fuck are you doing? Sleep motherfucker! Anyone making any sound is getting fucking killed tonight. Shut the fuck up!";
        const string GuardChallenge = "Guard: Put your weapons down motherfucker, you're getting killed.";
        const string GuardLastWords = "Guard: This motherfucker got me... shit, I'm... gonna die... Oh... God...";
        string overheadDialogue;
        float overheadUntil;
        Color warmSignal = new(1f, .20f, .065f);

        void BuildPrisonEncounters(bool startIntro = true)
        {
            var prison = System.Array.Find(gameObject.scene.GetRootGameObjects(),
                root => root.name.StartsWith("Orbital Prison |"));
            if (!prison) return;
            var atrium = prison.transform.Find("03 Detention atrium | three levels");
            var isolation = prison.transform.Find("04 Isolation and Kai");
            if (!atrium || !isolation) return;

            prisonObjects = PrisonObject("Prison encounter dressing", prison.transform, Vector3.zero);
            DressPrisonOrbit(prison.transform.Find("01 Docking bay"));
            prisonCast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            PreparePrisonMaximus();
            prisonLatch = Resources.Load<AudioClip>("FAHSoundFX/PrisonLatch");
            MountPrisonSigns(prison.transform);
            cameraLens = PrisonMaterial("Camera optic", new Color(.22f, .8f, .90f), true);
            turretStripe = PrisonMaterial("Turret marking", new Color(.93f, .55f, .17f));
            var tracerShader = Shader.Find("Sprites/Default");
            if (tracerShader) tracerMaterial = new Material(tracerShader) { name = "Prison tracer" };
            bars = PrisonMaterial("Dark steel", new Color(.14f, .16f, .15f));
            FitPrisonGlazing(atrium, isolation);
            DressLowerDetentionPipes(atrium);
            warning = PrisonMaterial("Live security", warmSignal, true);
            safe = PrisonMaterial("Access granted", new Color(.2f, .8f, .45f), true);
            ceramic = PrisonMaterial("Stained ceramic", new Color(.49f, .45f, .35f));
            stains = PrisonMaterial("Mineral deposits", new Color(.20f, .14f, .085f));
            eyeWhite = PrisonMaterial("Eye scan prop", new Color(.78f, .71f, .60f));
            eyeDark = PrisonMaterial("Eye iris", new Color(.14f, .22f, .28f));


            var collection = ShipPosterCollection.Ensure(player, campaignSession, standalone: !campaignSession);
            var alternatePrints = new List<(ShipPosterCollection.Design Design, Material Paper)>();
            (ShipPosterCollection.Design Design, Material Paper) shoreLeave = default;
            foreach (var design in ShipPosterCollection.Catalog)
            {
                var art = collection.TextureFor(design);
                if (!art) continue;
                var paper = PrisonPosterMaterial(design.Title, art);
                if (design.Id == "shore-leave")
                {
                    posterPaper = paper;
                    shoreLeave = (design, paper);
                }
                else
                {
                    prisonPinUps.Add(paper);
                    alternatePrints.Add((design, paper));
                }
            }
            var intakeWall = prison.transform.Find("02 Intake and power control/Starboard hull");
            if (intakeWall && intakeWall.TryGetComponent<BoxCollider>(out var wall))
                for (int i = 0; i < alternatePrints.Count; i++)
                {
                    var print = alternatePrints[i];
                    var sheet = PrisonShape(prisonObjects, print.Paper.name, PrimitiveType.Quad,
                        Vector3.zero, new Vector3(.64f, .96f, 1f), print.Paper);
                    Vector3 onWall = wall.center + new Vector3(-wall.size.x * .5f - .04f, -.34f, -.8f + i * 1.45f);
                    sheet.SetPositionAndRotation(intakeWall.TransformPoint(onWall),
                        Quaternion.LookRotation(intakeWall.right, intakeWall.up));
                    RegisterPrisonPoster(sheet, collection, print.Design);
                }
            if (alternatePrints.Count > 0)
            {
                var print = alternatePrints[0];
                var hallPoster = PrisonShape(prisonObjects, print.Paper.name, PrimitiveType.Quad,
                    new Vector3(3.38f, -2.05f, 35.80f), new Vector3(.66f, .99f, 1f), print.Paper);
                RegisterPrisonPoster(hallPoster, collection, print.Design);
            }

            prisonAlarm = prisonObjects.gameObject.AddComponent<AudioSource>();
            prisonAlarm.playOnAwake = false;
            prisonAlarm.spatialBlend = 0f;
            prisonAlarm.volume = .42f;
            prisonAlarm.loop = true;
            prisonAlarm.clip = Resources.Load<AudioClip>("FAHSoundFX/OrbitalPrisonAlarm");
            prisonVoice = PrisonObject("Prison dialogue", prisonObjects, Vector3.zero).gameObject.AddComponent<AudioSource>();
            prisonVoice.playOnAwake = false;
            prisonVoice.spatialBlend = 0f;
            prisonVoice.volume = .88f;
            if (PrisonScore)
            {
                prisonScoreSource = PrisonObject("Orbital Prison score", prisonObjects, Vector3.zero)
                    .gameObject.AddComponent<AudioSource>();
                prisonScoreSource.playOnAwake = false;
                prisonScoreSource.loop = true;
                prisonScoreSource.spatialBlend = 0f;
                prisonScoreSource.volume = 0f;
                prisonScoreSource.clip = PrisonScore;
            }

            var cells = new List<Transform>();
            foreach (Transform child in atrium)
                if (child.name.StartsWith("General population |") || child.name.StartsWith("Observation cell |"))
                    cells.Add(child);
            cells.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            for (int i = 0; i < cells.Count; i++)
            {
                var cell = cells[i];
                var lintel = cell.Find("Cell lintel");
                if (!lintel) continue;
                Vector3 lintelPoint = lintel.position - missionOrigin;
                float sign = Mathf.Sign(lintelPoint.x);
                float y = lintelPoint.y - 2.74f;
                float z = lintelPoint.z;
                var section = y > 2f ? PrisonSection.Observation : PrisonSection.Detention;
                string number = (section == PrisonSection.Observation ? "O-" : "D-") + (i % 8 + 1).ToString("00");
                var gate = PrisonGate("Cell " + number, new Vector3(lintelPoint.x, y, z),
                    Quaternion.Euler(0, 90 * sign, 0), 1.36f, 2.60f);
                prisonCellGates.Add(gate, section);
                InstallCellSecurity(gate, 1.36f, 2.60f);
                var lockMark = PrisonObject(number + " lock", gate, new Vector3(.66f, 1.32f, -.16f));
                BuildPrisonTablet(lockMark);
                var lockLamp = PrisonShape(lockMark, "Lock indicator", PrimitiveType.Cube, new Vector3(.085f, .15f, -.072f),
                    new Vector3(.033f, .033f, .019f), warning);
                PrisonText(number, new Vector3(lintelPoint.x - .14f * sign, y + 2.74f, z),
                    Quaternion.Euler(0, 90 * sign, 0), .052f, Color.white);
                bool opened = false;
                input.RegisterContextInteraction(lockMark, lockMark, "Unlock cell " + number, 2.5f, 55,
                    () => gate && gate.gameObject.activeSelf && !opened && !scanning, () =>
                    {
                        if (!ValidateCellAccess(gate, section)) return;
                        opened = true;
                        lockLamp.GetComponent<Renderer>().sharedMaterial = safe;
                        OpenPrisonGate(gate);
                    }, useOnPress: true);

                PrisonToilet(new Vector3(10.02f * sign, y, z - 1.58f), 180f);
                var cellPoster = i % 4 == 1 ? shoreLeave :
                    i % 4 == 3 && alternatePrints.Count > 0 ? alternatePrints[i / 4 % alternatePrints.Count] : default;
                if (cellPoster.Paper)
                {
                    var sheet = PrisonShape(prisonObjects, cellPoster.Paper.name, PrimitiveType.Quad,
                        new Vector3(11.745f * sign, y + 1.65f, z - .35f),
                        new Vector3(.43f, .65f, 1f), cellPoster.Paper);
                    sheet.rotation = Quaternion.Euler(0, 90 * sign, 0) * Quaternion.Euler(0, 0, 5f * sign);
                    RegisterPrisonPoster(sheet, collection, cellPoster.Design);
                }
                if (i % 3 == 0)
                    PrisonText(i % 2 == 0 ? "THE BULKHEAD BREATHES" : "///// ///// ///",
                        new Vector3(11.766f * sign, y + 1.79f, z + .55f),
                        Quaternion.Euler(0, 90 * sign, 0), .046f, new Color(.57f, .46f, .31f));
                if (i % 2 == 0)
                {
                    var captive = PrisonHuman("Detainee " + number,
                        new Vector3(10.03f * sign, y, z + .46f), Quaternion.LookRotation(Vector3.left * sign), false, resident: i / 2);
                    var talk = PrisonObject("Detainee conversation", prisonObjects,
                        new Vector3((Mathf.Abs(lintelPoint.x) - .29f) * sign, y + 1.54f, z + .45f));
                    detainees.Add((captive, talk));
                    if (captive) captiveGates[captive] = gate;
                    input.RegisterContextInteraction(talk, talk, "Talk to detainee " + number, 2.5f, 44,
                        () => captive && !scanning, () => PrisonDialogue(section == PrisonSection.Observation
                            ? "Detainee: I saw them take Kai down the center ramp. Look for K-07."
                            : "Detainee: Kai’s reader checks the isolation guard’s eye. The keycard alone won’t open it.", actor: captive),
                        useOnPress: true);
                }
            }

            intakeGate = PrisonGate("Intake security gate", new Vector3(0, 0, 7.7f), Quaternion.identity, 3.78f, 3f);
            weapons.OnSwitchedToWeapon += TrackPrisonWeapon;
            kaiGate = PrisonGate("K-07 isolation gate", new Vector3(0, -4, 47.8f), Quaternion.identity, 1.98f, 2.65f);
            InstallCellSecurity(kaiGate, 1.98f, 2.65f);
            kaiReader = isolation.Find("Biometric reader placeholder");
            if (!kaiReader) kaiReader = PrisonObject("K-07 scanner", prisonObjects, new Vector3(1.48f, -2.55f, 47.5f));
            if (kaiReader.TryGetComponent<Renderer>(out var readerFace)) readerFace.enabled = false;
            BuildPrisonTablet(kaiReader);
            input.RegisterContextInteraction(kaiReader, kaiReader, "Scan guard eye at K-07", 2.65f, 70,
                () => !kaiFreed && !scanning, BeginKaiScan, useOnPress: true);

            var kaiPosition = new Vector3(-1, -4, 50.7f);
            kai = PrisonHuman("Kai", kaiPosition, Quaternion.LookRotation(Vector3.back), false, true);
            PrisonToilet(new Vector3(4.7f, -4, 51.51f), 0f);

            SpawnPrisonSecurity(SecurityKind.Guard, new Vector3(-3.3f, 0, 5.85f), Vector3.back, PrisonSection.Intake);
            SpawnPrisonSecurity(SecurityKind.Guard, new Vector3(-6.3f, 0, 21.3f), Vector3.back, PrisonSection.Detention);
            SpawnPrisonSecurity(SecurityKind.Guard, new Vector3(-6.24f, 4, 32.2f), Vector3.right, PrisonSection.Observation);
            SpawnPrisonSecurity(SecurityKind.Guard, new Vector3(-3.3f, -4, 43.8f), Vector3.back, PrisonSection.Isolation);
            SpawnPrisonSecurity(SecurityKind.Camera, new Vector3(1.7f, 2.95f, 6.8f), new Vector3(-.15f, -.20f, -1f));
            SpawnPrisonSecurity(SecurityKind.Camera, new Vector3(-3.25f, 5.7f, 35.6f), new Vector3(.17f, -.18f, -1f));
            SpawnPrisonSecurity(SecurityKind.Camera, new Vector3(-2.2f, -1.05f, 46.6f), new Vector3(.2f, -.14f, -1f));
            SpawnPrisonSecurity(SecurityKind.Turret, new Vector3(3.2f, 2.45f, 7.55f), new Vector3(-.18f, -.13f, -1f));
            SpawnPrisonSecurity(SecurityKind.Turret, new Vector3(-2.35f, -.52f, 35.55f), new Vector3(.22f, -.2f, -1f));
            SpawnPrisonSecurity(SecurityKind.Turret, new Vector3(2.95f, -1.16f, 47.2f), new Vector3(-.26f, -.15f, -1f));

            var console = prison.transform.Find("02 Intake and power control/Blackout console placeholder");
            InstallSecurityTerminal(console);
            var backup = PrisonObject("Detention security terminal", prisonObjects, new Vector3(3.55f, 1.34f, 12.15f));
            backup.rotation = Quaternion.Euler(0, -90, 0);
            BuildPrisonTablet(backup);
            InstallSecurityTerminal(backup);
            BuildPrisonGuidance();
            if (FieldTerminal.Instance && FieldTerminal.Instance.PrisonPreviewMenu)
                FieldTerminal.Instance.Locations = new[]
                {
                    new FieldTerminal.Location { Name = "Docking bay", Point = transform },
                    new FieldTerminal.Location { Name = "Detention", Point = atrium.Find("D.B. / ISOLATION") },
                    new FieldTerminal.Location { Name = "Kai · K-07", Point = kaiReader }
                };
            if (startIntro) StartCoroutine(PlayPrisonArrival());
        }

        void DressLowerDetentionPipes(Transform atrium)
        {
            var pipes = PrisonObject("Lower detention service pipes", atrium, Vector3.zero);
            var joints = PrisonMaterial("Brushed pipe couplings", new Color(.37f, .41f, .43f));
            var shader = Shader.Find("FarAwayHome/Effects/Soft Flow");
            Material steam = null;
            if (shader)
            {
                steam = new Material(shader) { name = "Lower detention vent steam" };
                steam.SetFloat("_Steam", 1f);
                steam.SetFloat("_DestinationBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                steam.SetColor("_Tint", new Color(.69f, .79f, .83f, .38f));
                prisonWardrobeMaterials.Add(steam);
            }
            prisonWardrobeMaterials.Add(joints);

            foreach (int side in new[] { -1, 1 })
            {
                foreach (float height in new[] { -1.35f, -1.68f })
                {
                    PrisonShape(pipes, "Wall service pipe", PrimitiveType.Cylinder,
                        new Vector3(side * 6.7f, height, 35.64f), new Vector3(.20f, 2.85f, .20f), bars)
                        .localRotation = Quaternion.Euler(0, 0, 90);
                    foreach (float x in new[] { 4f, 6.6f, 9.4f })
                        PrisonShape(pipes, "Pipe coupling", PrimitiveType.Cylinder,
                            new Vector3(side * x, height, 35.64f), new Vector3(.30f, .07f, .30f), joints)
                            .localRotation = Quaternion.Euler(0, 0, 90);
                }
            }

            PrisonShape(pipes, "Pressure relief nozzle", PrimitiveType.Cylinder,
                new Vector3(5.1f, -1.68f, 35.45f), new Vector3(.19f, .15f, .19f), joints)
                .localRotation = Quaternion.Euler(90, 0, 0);
            if (!steam) return;

            var outlet = PrisonObject("Pressure relief steam", pipes, new Vector3(5.1f, -1.68f, 35.28f));
            outlet.localRotation = Quaternion.LookRotation(new Vector3(0, .35f, -1));
            var vapour = outlet.gameObject.AddComponent<ParticleSystem>();
            vapour.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = vapour.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.5f, .95f);
            main.startSize = new ParticleSystem.MinMaxCurve(.20f, .43f);
            main.maxParticles = 24;
            var emission = vapour.emission;
            emission.rateOverTime = 8f;
            var shape = vapour.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = .065f;
            var fade = vapour.colorOverLifetime;
            fade.enabled = true;
            fade.color = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                alphaKeys = new[] { new GradientAlphaKey(.1f, 0), new GradientAlphaKey(.8f, .2f), new GradientAlphaKey(0, 1) }
            };
            var renderer = vapour.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = steam;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
                { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV });
            vapour.Play();
        }

        void FitPrisonGlazing(Transform atrium, Transform isolation)
        {
            var glass = PrisonMaterial("Armored observation glazing", new Color(.22f, .52f, .64f, .24f));
            glass.SetFloat("_Surface", 1f);
            glass.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0f);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            glass.SetOverrideTag("RenderType", "Transparent");
            prisonWardrobeMaterials.Add(glass);
            foreach (var section in new[] { atrium, isolation })
            {
                foreach (var rail in section.GetComponentsInChildren<BoxCollider>())
                {
                    if (rail.name != "Handrail" && rail.name != "Crossbridge handrail") continue;
                    Bounds bounds = rail.bounds;
                    if (bounds.size.y > .18f) continue;
                    var size = new Vector3(Mathf.Max(.065f, bounds.size.x - .035f), .89f,
                        Mathf.Max(.065f, bounds.size.z - .035f));
                    var pane = PrisonShape(prisonObjects, "Laminated safety glass", PrimitiveType.Cube,
                        prisonObjects.InverseTransformPoint(bounds.center - Vector3.up * .49f), size, glass);
                    pane.GetComponent<Collider>().enabled = true;
                }
            }

            var deck = atrium.Find("Lower detention deck");
            if (!deck || !deck.TryGetComponent<BoxCollider>(out var floor)) return;
            Bounds deckBounds = floor.bounds;
            const float rampClearanceWidth = 7.4f;
            float sideWidth = (deckBounds.size.x - rampClearanceWidth) * .5f;
            if (sideWidth <= 0f) return;
            float edge = deckBounds.min.z + .08f;
            float center = deckBounds.center.x;
            FitLowerPane(center, rampClearanceWidth, 2.67f);
            foreach (int side in new[] { -1, 1 })
            {
                float inner = center + side * rampClearanceWidth * .5f;
                for (int panel = 0; panel < 3; panel++)
                    FitLowerPane(inner + side * (panel + .5f) * sideWidth / 3f, sideWidth / 3f, 3.68f);
            }

            void FitLowerPane(float x, float width, float height)
            {
                Vector3 world = new(x, deckBounds.max.y + height * .5f, edge);
                var pane = PrisonShape(prisonObjects, "Lower detention safety glazing", PrimitiveType.Cube,
                    prisonObjects.InverseTransformPoint(world), new Vector3(width + .025f, height, .085f), glass);
                pane.GetComponent<Collider>().enabled = true;
                PrisonShape(pane, "Glazing top frame", PrimitiveType.Cube, new Vector3(0, .494f, 0),
                    new Vector3(1, .023f, 1.35f), bars);
                PrisonShape(pane, "Glazing mullion", PrimitiveType.Cube, new Vector3(-.493f, 0, 0),
                    new Vector3(.027f, 1, 1.35f), bars);
            }
        }

        void SpawnPrisonSecurity(SecurityKind kind, Vector3 position, Vector3 direction, PrisonSection section = default)
        {
            var rotation = Quaternion.LookRotation(direction);
            var body = kind == SecurityKind.Guard
                ? PrisonHuman(section + " key guard", position, rotation, true)
                : PrisonObject("Destructible " + kind, prisonObjects, position);
            body.rotation = rotation;
            bool guard = kind == SecurityKind.Guard;
            var sensor = PrisonObject("Sensor", body, guard ? new Vector3(0, 1.46f, .38f) : new Vector3(0, 0, .35f));
            var hitbox = body.gameObject.AddComponent<BoxCollider>();
            hitbox.center = guard ? new Vector3(0, .90f, 0) : Vector3.zero;
            hitbox.size = guard ? new Vector3(.66f, 1.8f, .56f) : new Vector3(.68f, .38f, .66f);
            var health = body.gameObject.AddComponent<Health>();
            health.MaxHealth = guard ? 72 : kind == SecurityKind.Turret ? 53 : 30;
            body.gameObject.AddComponent<Damageable>();
            if (campaignSession)
            {
                var securityActor = body.gameObject.AddComponent<Actor>();
                securityActor.Affiliation = player.TryGetComponent<Actor>(out var friendly) && friendly.Affiliation == 1 ? 2 : 1;
                securityActor.AimPoint = sensor;
                health.OnDie += () => Destroy(securityActor);
            }
            var unit = new Security { Kind = kind, Section = section, Body = body, Sensor = sensor, Facing = direction.normalized };
            if (guard)
            {
                (unit.PatrolStart, unit.PatrolEnd) = section switch
                {
                    PrisonSection.Intake => (4.8f, 6.7f),
                    PrisonSection.Detention => (16.6f, 28.7f),
                    PrisonSection.Observation => (23.6f, 34.6f),
                    _ => (38.4f, 45.25f)
                };
                unit.Motion = body.GetComponent<PenalColonyActor>();
                unit.Combat = body.GetComponent<InvasionCombatMotion>();
                RegisterGuardNegotiation(unit);
                health.OnDamaged += (_, source) =>
                {
                    if (source && source.transform.IsChildOf(player.transform))
                    {
                        AlertPrisonGuard(unit, player.transform.position);
                        if (unit.Combat) unit.Combat.Flinch();
                    }
                };
            }
            if (!guard)
            {
                bool camera = kind == SecurityKind.Camera;
                PrisonShape(body, camera ? "Camera body" : "Turret base", PrimitiveType.Cube, Vector3.zero,
                    camera ? new Vector3(.38f, .27f, .46f) : new Vector3(.63f, .36f, .57f), bars);
                if (camera)
                {
                    PrisonShape(body, "Machined lens collar", PrimitiveType.Cylinder,
                        new Vector3(0, 0, .224f), new Vector3(.24f, .027f, .24f), ceramic)
                        .localRotation = Quaternion.Euler(90f, 0, 0);
                    PrisonShape(body, "Camera weather hood", PrimitiveType.Cube,
                        new Vector3(0, .126f, .080f), new Vector3(.43f, .06f, .52f), bars);
                    PrisonShape(body, "Cyan camera lens", PrimitiveType.Sphere, new Vector3(0, 0, .24f),
                        new Vector3(.20f, .17f, .13f), cameraLens);
                    PrisonShape(body, "Camera mounting arm", PrimitiveType.Cube, new Vector3(0, .20f, -.22f),
                        new Vector3(.11f, .36f, .20f), bars);
                }
                else
                {
                    PrisonShape(body, "Turret traverse joint", PrimitiveType.Cylinder,
                        new Vector3(0, -.19f, 0), new Vector3(.50f, .08f, .50f), ceramic);
                    foreach (float x in new[] { -.14f, .14f })
                    {
                        var barrel = PrisonShape(body, "Turret barrel", PrimitiveType.Cylinder,
                            new Vector3(x, 0, .40f), new Vector3(.095f, .26f, .095f), bars);
                        barrel.localRotation = Quaternion.Euler(90f, 0, 0);
                        PrisonShape(body, "Hazard stripe", PrimitiveType.Cube, new Vector3(x, .13f, .284f),
                            new Vector3(.12f, .075f, .015f), turretStripe);
                    }
                }
                unit.Signal = sensor.gameObject.AddComponent<Light>();
                unit.Signal.type = LightType.Spot;
                unit.Signal.color = camera ? new Color(.25f, .83f, 1f) : warmSignal;
                unit.Signal.range = camera ? 9f : 4f;
                unit.Signal.spotAngle = 52f;
                unit.Signal.intensity = camera ? 2.6f : .85f;
                DressSecurityHousing(body, camera);
            }
            if (kind != SecurityKind.Camera)
            {
                unit.Audio = body.gameObject.AddComponent<AudioSource>();
                unit.Audio.spatialBlend = 1f;
                unit.Audio.maxDistance = 32f;
                var muzzle = PrisonObject("Muzzle flash", sensor, Vector3.forward * .18f);
                unit.MuzzleFlash = muzzle.gameObject.AddComponent<Light>();
                unit.MuzzleFlash.type = LightType.Point;
                unit.MuzzleFlash.color = new Color(1f, .52f, .19f);
                unit.MuzzleFlash.intensity = 4;
                unit.MuzzleFlash.range = 2.8f;
                unit.MuzzleFlash.enabled = false;
                if (tracerMaterial)
                {
                    unit.Tracer = sensor.gameObject.AddComponent<LineRenderer>();
                    unit.Tracer.sharedMaterial = tracerMaterial;
                    unit.Tracer.positionCount = 2;
                    unit.Tracer.startWidth = .026f;
                    unit.Tracer.endWidth = .006f;
                    unit.Tracer.startColor = new Color(1f, .75f, .32f);
                    unit.Tracer.endColor = new Color(1f, .25f, .04f, .4f);
                    unit.Tracer.enabled = false;
                }
            }
            if (kind == SecurityKind.Camera)
                health.OnDamaged += (_, source) =>
                {
                    if (!camerasOffline && source && source.transform.IsChildOf(player.transform))
                        RaisePrisonAlarm("Security camera tampered with. Guards alerted.");
                };
            prisonSecurity.Add(unit);
            health.OnDie += () =>
            {
                unit.Destroyed = true;
                if (unit.Defected) return;
                if (unit.MuzzleFlash) unit.MuzzleFlash.enabled = false;
                if (unit.Tracer) unit.Tracer.enabled = false;
                if (!guard) { body.gameObject.SetActive(false); return; }
                hitbox.enabled = false;
                Vector3 drop = body.position;
                PrisonCorpseContact.Prepare(body);
                if (unit.Combat) unit.Combat.Fall();
                else
                {
                    if (unit.Motion) Destroy(unit.Motion);
                    foreach (var animator in body.GetComponentsInChildren<Animator>(true))
                        animator.enabled = false;
                    StartCoroutine(FallPrisonGuard(body, body.position));
                }
                DropPrisonKey(section, drop);
                if (player && (player.transform.position - drop).sqrMagnitude <= 18f * 18f)
                    PrisonDialogue(GuardLastWords, actor: body, recording: "GuardLastWords");
            };
        }

        void DropPrisonKey(PrisonSection section, Vector3 position)
        {
            var pickup = PrisonObject(section + " keycard", prisonObjects, position - missionOrigin + new Vector3(.25f, .25f, -.35f));
            availablePrisonKeys[section] = pickup;
            PrisonShape(pickup, "Keycard", PrimitiveType.Cube, Vector3.zero, new Vector3(.23f, .075f, .14f), safe);
            input.RegisterContextInteraction(pickup, pickup,
                section == PrisonSection.Isolation ? "Recover isolation key and guard eye" : "Take " + section + " key",
                2.4f, 71, () => !prisonKeys.Contains(section) && !scanning,
                () =>
                {
                    prisonKeys.Add(section);
                    if (section == PrisonSection.Isolation) eyeRecovered = true;
                    availablePrisonKeys.Remove(section);
                    pickup.gameObject.SetActive(false);
                    if (section == PrisonSection.Intake)
                    {
                        if (intakeGate) OpenPrisonGate(intakeGate);
                        PrisonNote("Intake key acquired. Detention checkpoint opening.");
                        return;
                    }
                    PrisonNote(section == PrisonSection.Isolation
                        ? "Isolation key and biometric sample recovered."
                        : section + " key acquired. Use it at the cell locks.");
                }, requiresFocus: false, useOnPress: true);
        }

        void UpdatePrisonSecurity()
        {
            if (!prisonObjects || scanning || extractionComplete || negotiatingGuard != null) return;
            if (TryStartPrisonDeparture()) return;
            bool alarmActive = Time.time < alarmUntil;
            if (!alarmActive && prisonAlarm.isPlaying) prisonAlarm.Stop();
            Vector3 target = player.PlayerCamera.transform.position;
            TickPrisonDetainees();
            foreach (var unit in prisonSecurity)
            {
                if (unit.Destroyed || unit.Defected) continue;
                bool online = !PrisonSecurityStoodDown && !SecurityDeviceOffline(unit);
                if (unit.MuzzleFlash) unit.MuzzleFlash.enabled = online && Time.time < unit.FlashUntil;
                if (unit.Tracer) unit.Tracer.enabled = online && Time.time < unit.FlashUntil;
                if (!online) continue;
                if (PinprickCompression.IsCompressing(unit.Body.gameObject)) continue;
                bool guard = unit.Kind == SecurityKind.Guard;
                if (unit.Kind == SecurityKind.Camera)
                {
                    Vector3 sweep = Quaternion.AngleAxis(Mathf.Sin(Time.time * 1.05f) * 29f, Vector3.up) * unit.Facing;
                    unit.Body.rotation = Quaternion.LookRotation(sweep);
                }
                Vector3 ray = target - unit.Sensor.position;
                float distance = ray.magnitude;
                Vector3 aim = ray.normalized;
                bool alerted = guard && (alarmActive || Time.time < unit.AlertUntil);
                float range = guard ? (alerted ? 23f : 15f) : 20f;
                if (MainPower && !MainPower.activeSelf) range *= guard ? .67f : .76f;
                float closeRange = guard ? 5f : unit.Kind == SecurityKind.Turret ? 7f : 5.5f;
                bool inView = distance <= range &&
                    (alerted || distance < closeRange || Vector3.Dot(unit.Body.forward, aim) > .52f);
                Vector3 shotTarget = target;
                bool sees = inView && ClearPrisonSight(unit, aim, distance);
                if (inView && !sees)
                {
                    shotTarget = player.transform.position + Vector3.up * .94f;
                    Vector3 bodyRay = shotTarget - unit.Sensor.position;
                    sees = ClearPrisonSight(unit, bodyRay.normalized, bodyRay.magnitude);
                    if (sees) aim = bodyRay.normalized;
                    else
                    {
                        shotTarget = target + player.PlayerCamera.transform.right * .24f - Vector3.up * .32f;
                        bodyRay = shotTarget - unit.Sensor.position;
                        sees = ClearPrisonSight(unit, bodyRay.normalized, bodyRay.magnitude);
                        if (sees) aim = bodyRay.normalized;
                    }
                }
                if (guard)
                {
                    if (sees || alarmActive) AlertPrisonGuard(unit, player.transform.position);
                    if (!sees && !cellBlockWarningPlayed && unit.Section == PrisonSection.Detention &&
                        distance < 20f && player.transform.position.z >= 8.3f && Time.time >= nextGuardCall &&
                        (!prisonVoice || !prisonVoice.isPlaying))
                    {
                        cellBlockWarningPlayed = true;
                        nextGuardCall = Time.time + 3f;
                        PrisonDialogue(GuardCellWarning, actor: unit.Body, recording: "GuardCellWarning");
                    }
                    if (sees && !unit.Warned && Time.time >= nextGuardCall &&
                        (!prisonVoice || !prisonVoice.isPlaying))
                    {
                        unit.Warned = true;
                        nextGuardCall = Time.time + 3f;
                        PrisonDialogue(GuardChallenge, actor: unit.Body, recording: "GuardChallenge");
                    }
                    TickPrisonGuard(unit, sees, distance);
                }
                if (unit.Kind == SecurityKind.Camera && unit.Signal)
                    unit.Signal.color = sees || alarmActive ? warmSignal : new Color(.25f, .83f, 1f);
                if (unit.Kind == SecurityKind.Turret)
                {
                    Quaternion aimRotation = Quaternion.LookRotation(sees ? aim : unit.Facing);
                    unit.Body.rotation = Quaternion.RotateTowards(unit.Body.rotation, aimRotation, 170f * Time.deltaTime);
                }
                if (!sees)
                {
                    unit.SeenFor = 0f;
                    continue;
                }

                unit.SeenFor += Time.deltaTime;
                if (unit.Kind == SecurityKind.Camera)
                {
                    if (unit.SeenFor >= .26f)
                    {
                        RaisePrisonAlarm("Security alarm. Guards alerted.");
                    }
                    continue;
                }
                if (unit.SeenFor < .16f || Time.time < unit.NextShot) continue;
                unit.NextShot = Time.time + (guard ? 1.05f : .78f);
                unit.FlashUntil = Time.time + .095f;
                if (unit.Tracer)
                {
                    unit.Tracer.SetPosition(0, unit.Sensor.position);
                    unit.Tracer.SetPosition(1, shotTarget);
                    unit.Tracer.enabled = true;
                }
                unit.MuzzleFlash.enabled = true;
                if (unit.Combat) unit.Combat.Fire();
                if (Carbine && Carbine.ShootSfx) unit.Audio.PlayOneShot(Carbine.ShootSfx, .52f);
                player.GetComponent<Health>().TakeDamage(guard ? 12f : 15f, unit.Body.gameObject);
                if (player.IsDead) return;
            }
        }

        void TrackPrisonWeapon(WeaponController equipped)
        {
            if (audibleWeapon) audibleWeapon.OnShootProcessed -= OnPrisonWeaponFired;
            audibleWeapon = equipped;
            if (audibleWeapon) audibleWeapon.OnShootProcessed += OnPrisonWeaponFired;
        }

        void OnPrisonWeaponFired()
        {
            Vector3 position = player.transform.position;
            foreach (var unit in prisonSecurity)
                if (unit.Kind == SecurityKind.Guard && !unit.Destroyed && !unit.Defected &&
                    Mathf.Abs(unit.Body.position.y - position.y) < 2.8f &&
                    (unit.Body.position - position).sqrMagnitude < 18f * 18f)
                    AlertPrisonGuard(unit, position);
        }

        static void AlertPrisonGuard(Security unit, Vector3 position)
        {
            unit.LastKnown = position;
            unit.AlertUntil = Time.time + 6f;
        }

        void TickPrisonGuard(Security unit, bool seesPlayer, float distance)
        {
            bool searching = Time.time < unit.AlertUntil;
            Vector3 current = unit.Body.position;
            float targetZ = searching
                ? Mathf.Clamp(unit.LastKnown.z, unit.PatrolStart, unit.PatrolEnd)
                : unit.PatrolForward ? unit.PatrolEnd : unit.PatrolStart;
            if (!searching && Mathf.Abs(targetZ - current.z) < .10f)
            {
                unit.PatrolForward = !unit.PatrolForward;
                targetZ = unit.PatrolForward ? unit.PatrolEnd : unit.PatrolStart;
            }

            // Follow the authored aisle, stopping short of the player during combat.
            Vector3 next = current;
            if ((!seesPlayer || distance > 4f) &&
                (current - player.transform.position).sqrMagnitude > 1.3f * 1.3f)
                next.z = Mathf.MoveTowards(current.z, targetZ, (searching ? 2f : 1.25f) * Time.deltaTime);

            Vector3 facing = seesPlayer || (searching && Mathf.Abs(next.z - current.z) < .002f)
                ? unit.LastKnown - current : next - current;
            facing.y = 0f;
            if (facing.sqrMagnitude > .000001f)
                unit.Body.rotation = Quaternion.RotateTowards(unit.Body.rotation, Quaternion.LookRotation(facing),
                    (searching ? 540f : 300f) * Time.deltaTime);

            if (unit.Combat && Mathf.Abs(next.z - current.z) > .001f)
                unit.Combat.Step(InvasionCombatMotion.Pose.Walk);
            if (unit.Motion)
                unit.Motion.SetLocomotion(Mathf.Abs(next.z - current.z) / Mathf.Max(.0001f, Time.deltaTime));
            // Authored patrol height is a starting point. Follow the actual deck through the aisle.
            if (CityStreet.LocalGround(unit.Body, next, .85f, .65f, out var deck)) next.y = deck.y;
            unit.Body.position = next;
        }

        bool ClearPrisonSight(Security unit, Vector3 aim, float distance)
        {
            int count = Physics.RaycastNonAlloc(unit.Sensor.position, aim, prisonSightHits, Mathf.Max(0f, distance - .08f),
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = prisonSightHits[i].transform;
                if (hit && !hit.IsChildOf(unit.Body) && !hit.IsChildOf(player.transform)) return false;
            }
            return count < prisonSightHits.Length;
        }

        void LateUpdate()
        {
            bool paused = Time.timeScale <= 0f || FieldTerminal.CapturesInput;
            UpdatePrisonScore(paused);
            if (prisonAlarm && paused && prisonAlarm.isPlaying)
            {
                prisonAlarm.Pause();
                prisonAlarmPaused = true;
            }
            else if (prisonAlarm && !paused && prisonAlarmPaused)
            {
                prisonAlarmPaused = false;
                if (Time.time < alarmUntil) prisonAlarm.UnPause();
                else prisonAlarm.Stop();
            }
            if (paused && prisonVoice && prisonVoice.isPlaying)
            {
                prisonVoice.Pause();
                prisonVoicePaused = true;
            }
            else if (prisonVoice && !paused && prisonVoicePaused)
            {
                prisonVoicePaused = false;
                prisonVoice.UnPause();
            }
        }

        void UpdatePrisonScore(bool paused)
        {
            if (!prisonScoreSource) return;
            bool play = PrisonMusicEnabled && !extractionComplete;
            float target = !play || paused ? 0f : prisonVoice && prisonVoice.isPlaying ? .065f : .24f;
            if (play && !paused && !prisonScoreSource.isPlaying) prisonScoreSource.Play();
            prisonScoreSource.volume = Mathf.MoveTowards(prisonScoreSource.volume, target, Time.unscaledDeltaTime * .24f);
            if (!play && prisonScoreSource.isPlaying && prisonScoreSource.volume <= 0f) prisonScoreSource.Stop();
        }

        void RaisePrisonAlarm(string message)
        {
            bool firstAlert = Time.time >= alarmUntil;
            alarmUntil = Time.time + 16f;
            if (firstAlert)
            {
                if (MainPower) MainPower.SetActive(false);
                if (ReviewLight)
                {
                    ReviewLight.color = new Color(.72f, .86f, 1f);
                    ReviewLight.intensity = 1.65f;
                    ReviewLight.range = 14f;
                    ReviewLight.enabled = true;
                }
                PrisonNote(message + " Main power cut. Tactical light active.");
            }
            if (!prisonAlarmPaused && !prisonAlarm.isPlaying && prisonAlarm.clip) prisonAlarm.Play();
        }

        void TickPrisonDetainees()
        {
            if (extractionReady) return;
            foreach (var entry in detainees)
            {
                if (!entry.Actor) continue;
                Vector3 look = player.transform.position - entry.Actor.position;
                if (look.sqrMagnitude > 6f * 6f || Mathf.Abs(look.y) > 1.7f) continue;
                look.y = 0f;
                if (look.sqrMagnitude > .01f)
                    entry.Actor.rotation = Quaternion.RotateTowards(entry.Actor.rotation, Quaternion.LookRotation(look),
                        140f * Time.deltaTime);
                if (Time.time >= nextDetaineeCall && (!prisonVoice || !prisonVoice.isPlaying))
                {
                    nextDetaineeCall = Time.time + 24f;
                    PrisonDialogue("Detainee: You're here for Kai? He's in isolation. Keep your head down.", actor: entry.Actor);
                }
            }
        }

        float PrisonDialogue(string message, float seconds = 4f, Transform actor = null, string recording = null)
        {
            overheadDialogue = message;
            string voiceKey = recording ?? MaximeVoice.Key(message);
            var clip = Resources.Load<AudioClip>("OrbitalPrisonVoiceEleven/" + voiceKey);
            if (!clip) clip = Resources.Load<AudioClip>("OrbitalPrisonVoice/" + voiceKey);
            if (clip && prisonVoice)
            {
                if (prisonMouth) prisonMouth.StopVoice();
                prisonMouth = null;
                if (actor)
                {
                    prisonMouth = actor.GetComponentInChildren<CompanionAudioLipSync>();
                    if (!prisonMouth) prisonMouth = actor.gameObject.AddComponent<CompanionAudioLipSync>();
                    prisonMouth.enabled = true;
                }
                prisonVoice.Stop();
                prisonVoicePaused = false;
                prisonVoice.clip = clip;
                prisonVoice.Play();
                if (prisonMouth) prisonMouth.NotifyVoiceStarted(prisonVoice, clip);
                seconds = Mathf.Max(seconds, clip.length + .10f);
            }
            overheadUntil = Time.unscaledTime + seconds;
            return seconds;
        }

        IEnumerator PlayPrisonArrival()
        {
            if (!player || !prisonObjects) yield break;
            BeginPrisonFilm(54f);
            var view = player.PlayerCamera.transform;
            var savedPosition = view.localPosition;
            var savedRotation = view.localRotation;
            var cursor = Cursor.lockState;
            bool cursorVisible = Cursor.visible;
            bool weaponView = weapons.WeaponCamera && weapons.WeaponCamera.enabled;
            bool weaponInput = weapons.enabled;
            var maxime = PrisonObject("Maxime · boarding sequence", prisonObjects, new Vector3(4.4f, 0, -26.1f));
            var boardingFill = PrisonObject("Boarding portrait fill", maxime, new Vector3(.35f, 1.8f, 1.5f)).gameObject.AddComponent<Light>();
            boardingFill.type = LightType.Point;
            boardingFill.color = new Color(.78f, .86f, 1f);
            boardingFill.range = 4f;
            boardingFill.intensity = 1.7f;
            var model = prisonCast && prisonCast.Mara ? Instantiate(prisonCast.Mara, maxime, false) : null;
            PenalColonyActor motion = null;
            Animator maximeRig = null;
            UnityEngine.Playables.PlayableGraph cover = default;
            if (model)
            {
                foreach (var col in model.GetComponentsInChildren<Collider>()) col.enabled = false;
                var rig = model.GetComponentInChildren<Animator>();
                maximeRig = rig;
                if (rig && rig.isHuman)
                {
                    motion = maxime.gameObject.AddComponent<PenalColonyActor>();
                    motion.Bind(rig, prisonCast.CivilianIdle, prisonCast.CivilianWalk, prisonCast.Footstep, groundFeet: true);
                    motion.FootstepVolume = .18f;
                }
            }
            try
            {
                player.enabled = false;
                weapons.enabled = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = false;
                if (weapons.WeaponCamera) weapons.WeaponCamera.enabled = false;
                yield return PlayPrisonApproach(view);
                if (skipArrival) yield break;
                yield return PrisonArrivalShot(view, PrisonPoint(new Vector3(-9.4f, 5.9f, -28)),
                    PrisonPoint(new Vector3(-7.3f, 5.0f, -25)), PrisonPoint(new Vector3(0, 1.5f, -16)), 1.85f);
                if (skipArrival) yield break;
                if (motion) motion.SetLocomotion(1.2f);
                Vector3 boardingStart = maxime.position;
                Vector3 boardingEnd = PrisonPoint(new Vector3(5.2f, 0, -23.15f));
                yield return PrisonArrivalShot(view, boardingStart + new Vector3(2.35f, 1.42f, 3.25f),
                    boardingEnd + new Vector3(2.15f, 1.48f, 2.8f), boardingStart + Vector3.up * 1.13f,
                    2.55f, maxime, boardingEnd, trackActor: true);
                if(skipArrival)yield break;
                if (motion) motion.Hold();
                yield return PrisonArrivalShot(view,PrisonPoint(new Vector3(3.35f,1.2f,-20.4f)),
                    PrisonPoint(new Vector3(3.5f,1.45f,-21.5f)),maxime.position+Vector3.up*1.25f,1.35f);
                if (PrisonCoverPose && PrisonCoverPose.isHumanMotion && maximeRig && maximeRig.isHuman)
                {
                    if (motion) Destroy(motion);
                    cover = UnityEngine.Playables.PlayableGraph.Create("Maxime takes cover");
                    var pose = UnityEngine.Animations.AnimationClipPlayable.Create(cover, PrisonCoverPose);
                    pose.SetTime(Mathf.Max(0, PrisonCoverPose.length - .04f));
                    pose.SetSpeed(0);
                    UnityEngine.Animations.AnimationPlayableOutput.Create(cover, "Cover pose", maximeRig)
                        .SetSourcePlayable(pose);
                    cover.Play();
                    cover.Evaluate(0);
                }
                if (skipArrival) yield break;
                var head = maximeRig && maximeRig.isHuman ? maximeRig.GetBoneTransform(HumanBodyBones.Head) : null;
                float height = head ? Mathf.Max(2.05f, head.position.y - maxime.position.y + .26f) : 2.05f;
                Vector3 dockFraming = maxime.position + Vector3.up * (height * .5f);
                float halfFov = player.PlayerCamera.fieldOfView * Mathf.Deg2Rad * .5f;
                float framingDistance = height / (1.35f * Mathf.Tan(halfFov) *
                    Mathf.Min(1f, player.PlayerCamera.aspect));
                Vector3 dockLens = dockFraming + new Vector3(.24f, .11f, 1f).normalized * framingDistance;
                float watch = PrisonDialogue("Maxime: Max, this is a maximum-security prison. I'll guard the ship. Find Kai and bring him back here.", 6.5f, maxime, "MaximeDockWatch");
                yield return PrisonArrivalShot(view, dockLens + Vector3.forward * .2f, dockLens, dockFraming, watch);
                if (skipArrival) yield break;
                float reply = PrisonDialogue("Maximus: Understood. I'll see you soon.", 2.3f, recording: "MaximusDockReply");
                yield return PrisonArrivalShot(view, dockLens, dockLens, dockFraming, reply);
                if (skipArrival) yield break;
                yield return PrisonArrivalShot(view, PrisonPoint(new Vector3(.35f, 2.48f, 3.7f)),
                    PrisonPoint(new Vector3(.58f, 2.60f, 4.65f)), PrisonPoint(new Vector3(2.53f, 2.65f, 7.07f)), 1.55f);
                if (skipArrival) yield break;
                if (detainees.Count > 0)
                {
                    Vector3 barsView = detainees[0].Anchor.position;
                    Vector3 side = barsView.x < missionOrigin.x ? Vector3.right : Vector3.left;
                    yield return PrisonArrivalShot(view, barsView + side * 2.25f + Vector3.back,
                        barsView + side * 1.65f, detainees[0].Actor.position + Vector3.up * 1.38f, 1.65f);
                }
                if (skipArrival) yield break;
                yield return PrisonArrivalShot(view, PrisonPoint(new Vector3(1.75f, 1.65f, 12.8f)),
                    PrisonPoint(new Vector3(.3f, 1.65f, 16.3f)), PrisonPoint(new Vector3(0, -.5f, 34f)), 1.8f);
            }
            finally
            {
                if (cover.IsValid()) cover.Destroy();
                if (maxime) Destroy(maxime.gameObject);
                view.SetLocalPositionAndRotation(savedPosition, savedRotation);
                if (weapons.WeaponCamera) weapons.WeaponCamera.enabled = weaponView;
                Cursor.lockState = cursor;
                Cursor.visible = cursorVisible;
                weapons.enabled = weaponInput;
                player.enabled = true;
                FinishPrisonFilm();
                if (player && gameObject.scene.isLoaded)
                {
                    if (campaignSession)
                    {
                        PlayerPrefs.SetInt(CarrierSuiteConversation.BriefingKey, 1);
                        PlayerPrefs.Save();
                    }
                    if (campaignMaxime) campaignMaxime.gameObject.SetActive(false);
                    EnsurePrisonAlly();
                }
            }
        }

        bool skipArrival;

        void PreparePrisonMaximus()
        {
            var prefab = CarrierSuiteConversation.ResolveMaximusAvatar(player);
            if (!prefab) return;
            prisonMaximus = Instantiate(prefab, prisonObjects, false);
            prisonMaximus.name = "Maximus · cinematic avatar";
            PreparePrisonFilmModel(prisonMaximus);
            MaximusDialogueIdle.Attach(prisonMaximus);
            ParkPrisonMaximus();
        }

        void ParkPrisonMaximus()
        {
            if (!prisonMaximus || !prisonObjects) return;
            prisonMaximus.transform.SetParent(prisonObjects, false);
            prisonMaximus.transform.SetLocalPositionAndRotation(new Vector3(1500, 1300, -1800), Quaternion.identity);
            var rig = prisonMaximus.GetComponentInChildren<Animator>(true);
            if (rig) rig.enabled = true;
        }

        static Animator CinematicHumanRig(GameObject actor)
        {
            if (!actor) return null;
            foreach (var rig in actor.GetComponentsInChildren<Animator>(true))
                if (rig.avatar && rig.avatar.isValid && rig.isHuman) return rig;
            return null;
        }

        IEnumerator PlayPrisonApproach(Transform view)
        {
            var stage = PrisonObject("Orbital approach set", prisonObjects, new Vector3(0, 1450, -2350));
            LightPrisonExterior(stage);
            var earth = PlaceOrbitalBody(stage, "Earth limb on approach", new Vector3(-122, -198, 420), 332, orbitalEarth);
            var moon = PlaceOrbitalBody(stage, "Moon on approach", new Vector3(100, 19, 330), 96, orbitalMoon);
            if (moon && earth) moon.gameObject.AddComponent<PrisonMoonOrbit>().Bind(earth);
            BuildOrbitalTraffic(stage,earth,moon);
            var fighter = PlayerJet.LoadPrefab();
            var cockpit = Resources.Load<GameObject>("WorldAdditions/invasion-wasp-cockpit");
            var center = stage.position;
            var maximsCockpit = BuildPrisonPilotSet(stage, cockpit, prisonMaximus, false);
            var maximesCockpit = BuildPrisonPilotSet(stage, cockpit,
                prisonCast ? prisonCast.Mara : null, true);
            Camera camera = view.GetComponent<Camera>();
            float oldFov = camera.fieldOfView;
            float oldNear = camera.nearClipPlane;
            try
            {
                if (fighter)
                {
                    var lead = Instantiate(fighter, stage, false);
                    var wing = Instantiate(fighter, stage, false);
                    PreparePrisonFilmModel(lead);
                    PreparePrisonFilmModel(wing);
                    lead.transform.localPosition = new Vector3(-7f, -2f, -52f);
                    wing.transform.localPosition = new Vector3(8f, -1.3f, -56f);
                    StartCoroutine(PrisonFormationFlight(wing.transform,wing.transform.position,center+new Vector3(8,1,145),11.5f,1.6f));
                    StartCoroutine(PrisonFormationFlight(lead.transform,lead.transform.position,center+new Vector3(-7,-1,154),11.5f,0f));
                    yield return PrisonArrivalShot(view, center + new Vector3(-32, 13, -84), center + new Vector3(-24, 9, -58),
                        center + new Vector3(4, 2, 28), 3.1f);
                    if(skipArrival)yield break;
                    yield return PrisonArrivalShot(view,center+new Vector3(32,9,-2),center+new Vector3(27,4,36),center+new Vector3(0,0,55),2.6f);
                    if(skipArrival)yield break;
                    yield return PrisonArrivalShot(view,center+new Vector3(-17,-9,45),center+new Vector3(-23,-5,95),center+new Vector3(0,4,110),2.7f);
                }
                if (skipArrival) yield break;

                if (campaignSession)
                {
                    // Establish the rescue assignment over comms before cutting into the cockpits.
                    var briefingAngle = center + new Vector3(-24, 9, -58);
                    var briefingFocus = center + new Vector3(4, 2, 28);
                    float briefing = PrisonDialogue(PrisonBriefing, 5f);
                    yield return PrisonArrivalShot(view, briefingAngle, briefingAngle + new Vector3(4, 1, 7),
                        briefingFocus, briefing);
                    if (skipArrival) yield break;
                    camera.fieldOfView = 43f;
                    yield return PrisonPilotShot(view, maximsCockpit, false,
                        PrisonBriefingReply, 2.6f);
                    if (skipArrival) yield break;
                }

                camera.fieldOfView = 43;
                camera.nearClipPlane = .035f;
                yield return PrisonPilotShot(view, maximesCockpit, true,
                    "Maxime: I see the docking lights. Let's get aboard.", 3f, "MaximeDocking");
                if (skipArrival) yield break;
                yield return PrisonPilotShot(view, maximsCockpit, false,
                    "Maximus: We have to be careful. Let's go!", 2.45f);
            }
            finally
            {
                camera.fieldOfView = oldFov;
                camera.nearClipPlane = oldNear;
                if (stage) Destroy(stage.gameObject);
            }
        }

        (Transform Set, GameObject Pilot) BuildPrisonPilotSet(Transform stage, GameObject cockpit,
            GameObject pilot, bool isMaxime)
        {
            var set = PrisonObject(isMaxime ? "Maxime's interceptor interior" : "Maximus's interceptor interior",
                stage, new Vector3(isMaxime ? 190f : 170f, 0, 0));
            var backdrop=PrisonObject("Moving exterior beyond cockpit",set,new Vector3(12,1,-70));
            var backEarth=PlaceOrbitalBody(backdrop,"Earth behind cockpit",new Vector3(-7,-8,-24),35,orbitalEarth);
            var backMoon=PlaceOrbitalBody(backdrop,"Moon behind cockpit",new Vector3(18,9,-36),11,orbitalMoon);
            BuildOrbitalTraffic(backdrop,backEarth,backMoon,true);
            backdrop.gameObject.AddComponent<PrisonCockpitParallax>().Bind();
            if (cockpit)
            {
                var shell = Instantiate(cockpit, set, false);
                PreparePrisonFilmModel(shell);
                shell.transform.localPosition = Vector3.up * 1.04f;
            }
            var portrait = isMaxime && pilot ? Instantiate(pilot, set, false) : pilot;
            if (portrait && isMaxime)
            {
                PreparePrisonFilmModel(portrait);
            }
            var light = PrisonObject("Instrument fill", set, new Vector3(.35f, 2.05f, .8f)).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(.53f, .78f, 1f);
            light.intensity = isMaxime ? 1.4f : .52f;
            light.range = 4;
            var rim = PrisonObject("Instrument rim", set, new Vector3(-.6f, 1.9f, -.3f)).gameObject.AddComponent<Light>();
            rim.type = LightType.Point;
            rim.color = new Color(1f, .52f, .23f);
            rim.intensity = isMaxime ? .9f : .42f;
            rim.range = 3;
            // Each portrait has its own nearby planets. Only its active set should be rendered.
            set.gameObject.SetActive(false);
            return (set, portrait);
        }

        IEnumerator PrisonPilotShot(Transform view, (Transform Set, GameObject Pilot) cockpit, bool isMaxime,
            string line, float duration, string recording = null)
        {
            var (set, portrait) = cockpit;
            set.gameObject.SetActive(true);
            if (portrait && !isMaxime)
            {
                // UMA builds its skinned model and humanoid avatar asynchronously. The same
                // already-generated character is reused for every Maximus shot in the mission.
                float until = Time.unscaledTime + 5f;
                while (!CinematicHumanRig(portrait) && Time.unscaledTime < until && !skipArrival) yield return null;
                portrait.transform.SetParent(set, false);
                portrait.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                PreparePrisonFilmModel(portrait);
            }
            var parallax=set.GetComponentInChildren<PrisonCockpitParallax>(true);
            if(parallax)parallax.enabled=true;
            var sunTransform = set.parent.Find("Orbital sunlight");
            var sun = sunTransform ? sunTransform.GetComponent<Light>() : null;
            float sunIntensity = sun ? sun.intensity : 0f;
            if (sun) sun.intensity = isMaxime ? 1.2f : .55f;
            try
            {
                duration = PrisonDialogue(line, duration, portrait ? portrait.transform : null, recording);
                Vector3 headrest = set.position + Vector3.up * 1.67f;
                Transform head = null;
                float elapsed = 0;
                while (elapsed < duration && !skipArrival)
                {
                    if (portrait && !head)
                    {
                        var rig = portrait.GetComponentInChildren<Animator>();
                        if (rig && rig.avatar && rig.isHuman) head = rig.GetBoneTransform(HumanBodyBones.Head);
                    }
                    if (head) portrait.transform.position += headrest - head.position;
                    Vector3 eyes = headrest + Vector3.up * .05f;
                    Vector3 lens = eyes + new Vector3((isMaxime ? -1f : 1f) * Mathf.Lerp(.34f, .22f, elapsed / duration), .035f, .88f);
                    view.SetPositionAndRotation(lens, Quaternion.LookRotation(eyes - lens));
                    if (PrisonSkipPressed()) skipArrival = true;
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            finally
            {
                if(parallax)parallax.enabled=false;
                if (sun) sun.intensity = sunIntensity;
                if (!isMaxime) ParkPrisonMaximus();
                if (set) set.gameObject.SetActive(false);
                if (skipArrival && prisonVoice) prisonVoice.Stop();
            }
        }

        static void PreparePrisonFilmModel(GameObject model)
        {
            foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true))
                if (script && script.GetType().Namespace?.StartsWith("UMA", System.StringComparison.Ordinal) != true)
                    script.enabled = false;
            foreach (var col in model.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (var animator in model.GetComponentsInChildren<Animator>(true))
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.updateWhenOffscreen = true;
                skin.forceRenderingOff = false;
            }
            foreach (var sceneCamera in model.GetComponentsInChildren<Camera>(true)) sceneCamera.enabled = false;
            foreach (var listener in model.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            foreach (var source in model.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
            foreach (var body in model.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }
        }

        static bool PrisonSkipPressed() =>
            UnityEngine.InputSystem.Keyboard.current?.spaceKey.wasPressedThisFrame == true ||
            UnityEngine.InputSystem.Gamepad.current?.buttonSouth.wasPressedThisFrame == true;

        IEnumerator PrisonArrivalShot(Transform camera, Vector3 start, Vector3 end, Vector3 focus, float duration,
            Transform actor = null, Vector3 destination = default, bool faceTravel = true, bool trackActor = false)
        {
            Vector3 actorStart = actor ? actor.position : Vector3.zero;
            if (actor && faceTravel && (destination - actorStart).sqrMagnitude > .001f)
                actor.rotation = Quaternion.LookRotation(destination - actorStart);
            float elapsed = 0;
            while (elapsed < duration)
            {
                if (PrisonSkipPressed())
                {
                    skipArrival = true;
                    yield break;
                }
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Vector3 at = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t));
                if (actor) actor.position = Vector3.Lerp(actorStart, destination, t);
                Vector3 lookAt = trackActor && actor ? focus + actor.position - actorStart : focus;
                camera.SetPositionAndRotation(at, Quaternion.LookRotation(lookAt - at));
                yield return null;
            }
        }

        void BeginKaiScan()
        {
            if (!ValidateCellAccess(kaiGate, PrisonSection.Isolation)) return;
            if (biometricOverride && !eyeRecovered)
            {
                kaiFreed = true;
                OpenPrisonGate(kaiGate);
                BeginPrisonEvacuation();
                return;
            }
            StartCoroutine(PlayKaiScan());
        }

        IEnumerator PlayKaiScan()
        {
            BeginPrisonFilm(48f);
            var view = player.PlayerCamera.transform;
            var savedPosition = view.localPosition;
            var savedRotation = view.localRotation;
            bool weaponView = weapons.WeaponCamera && weapons.WeaponCamera.enabled;
            bool weaponInput = weapons.enabled;
            var cursor = Cursor.lockState;
            bool cursorVisible = Cursor.visible;
            FarAwayHomeRealHands hands = null;
            GameObject scanMaximus = null;
            Transform scanHead = null;
            CompanionRinseMotion.Limb scanArm = null;
            LineRenderer scanBeam = null;
            if(prisonMaximus)
            {
                scanMaximus=prisonMaximus;
                float readyUntil=Time.unscaledTime+5f;
                while (!CinematicHumanRig(scanMaximus) && Time.unscaledTime<readyUntil) yield return null;
                PreparePrisonFilmModel(scanMaximus);
                var scanRig=CinematicHumanRig(scanMaximus);
                if(scanRig && scanRig.avatar && scanRig.avatar.isValid && scanRig.isHuman)
                {
                    if(!scanRig.hasTransformHierarchy)AnimatorUtility.DeoptimizeTransformHierarchy(scanRig.gameObject);
                    scanRig.enabled=true;
                    scanRig.Rebind();
                    scanRig.Update(0f);
                    if (prisonCast && prisonCast.CivilianIdle) prisonCast.CivilianIdle.SampleAnimation(scanMaximus, 0f);
                    scanHead=scanRig.GetBoneTransform(HumanBodyBones.Head);
                    scanArm=new CompanionRinseMotion.Limb(scanRig,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand);
                    scanRig.enabled=false;
                }
                if(!scanHead || scanArm==null || !scanArm.End.Bone)
                {
                    ParkPrisonMaximus();scanMaximus=null;
                }
            }
            if (!scanMaximus && PrisonHandsPrefab)
            {
                var stage = PrisonObject("Maximus scan hands", view, Vector3.zero);
                hands = stage.gameObject.AddComponent<FarAwayHomeRealHands>();
                hands.CharacterPrefab = PrisonHandsPrefab;
                hands.InteractionOnly = true;
                hands.SuitColor = new Color(.21f, .22f, .20f);
                hands.EnsureInitialized();
            }
            var eye = PrisonShape(prisonObjects, "Guard eye · scan shot", PrimitiveType.Sphere, Vector3.zero,
                Vector3.one * .047f, eyeWhite);
            PrisonShape(eye, "Iris", PrimitiveType.Sphere, new Vector3(0, 0, .43f),
                new Vector3(.53f, .53f, .25f), eyeDark);
            var scanner = PrisonObject("Scan light", kaiReader, new Vector3(0, 0, -.16f)).gameObject.AddComponent<Light>();
            scanner.type = LightType.Point;
            scanner.color = new Color(.17f, .75f, 1f);
            scanner.range = 1.6f;
            scanner.intensity = 4;
            bool nightVision = ReviewLight && ReviewLight.enabled;
            var portraitLight = PrisonObject("Kai · portrait light", view, Vector3.up * .32f).gameObject.AddComponent<Light>();
            portraitLight.type = LightType.Point;
            portraitLight.color = new Color(.78f, .87f, 1f);
            portraitLight.range = 4f;
            portraitLight.intensity = 0f;
            try
            {
                player.enabled = false;
                weapons.enabled = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = false;
                if (weapons.WeaponCamera) weapons.WeaponCamera.enabled = false;
                if (ReviewLight) ReviewLight.enabled = false;
                Vector3 reader = kaiReader.position + Vector3.back * .16f;
                Vector3 wide = reader + new Vector3(-.72f, .08f, -.71f);
                Vector3 close = reader + new Vector3(-.38f, .12f, -.56f);
                Vector3 cradle = reader + new Vector3(-.015f, -.03f, -.09f);
                Vector3 held = reader + new Vector3(-.11f, -.05f, -.54f);
                if(scanMaximus)
                {
                    scanMaximus.transform.rotation=Quaternion.LookRotation(Vector3.forward);
                    scanMaximus.transform.position += reader + new Vector3(-.10f, .13f, -.75f) - scanHead.position;
                    held = scanHead.position + new Vector3(.13f, -.10f, .25f);
                    wide = reader + new Vector3(1.38f, .08f, -.58f);
                    close = reader + new Vector3(1.10f, .11f, -.47f);
                    portraitLight.intensity = .75f;
                }
                float scanDuration=PrisonDialogue("Maximus: Let's hope this still reads.", 3.4f, scanMaximus?scanMaximus.transform:null);
                scanBeam=PrisonObject("Biometric scan ray",kaiReader,Vector3.zero).gameObject.AddComponent<LineRenderer>();
                scanBeam.sharedMaterial=cameraLens;scanBeam.startWidth=.008f;scanBeam.endWidth=.004f;scanBeam.positionCount=2;scanBeam.enabled=false;
                float elapsed = 0f;
                scanner.intensity = .45f;
                while (elapsed < Mathf.Max(3.4f,scanDuration))
                {
                    elapsed += Time.unscaledDeltaTime;
                    Vector3 lens = Vector3.Lerp(wide, close, Mathf.SmoothStep(0f, 1f, elapsed / 2.3f));
                    Vector3 scanFocus = scanMaximus ? Vector3.Lerp(scanHead.position, reader, .48f) + Vector3.down * .14f :
                        Vector3.Lerp(held, reader, Mathf.SmoothStep(0f, 1f, elapsed / 1.8f));
                    view.SetPositionAndRotation(lens, Quaternion.LookRotation(scanFocus - lens));
                    eye.position = Vector3.Lerp(held, scanMaximus?reader+Vector3.back*.26f:cradle, Mathf.SmoothStep(0f, 1f, (elapsed - .38f) / 1.25f));
                    eye.rotation = Quaternion.LookRotation(Vector3.Slerp(lens - eye.position, Vector3.forward,
                        Mathf.SmoothStep(0f, 1f, (elapsed - .65f) / 1.05f)));
                    if(scanMaximus && scanArm!=null)
                    {
                        scanArm.Restore();
                        var grip = Vector3.up*.042f+Vector3.forward*.02f;
                        scanArm.Reach(eye.position-grip,
                            Vector3.down+Vector3.right*.45f,true);
                        eye.position = scanArm.End.Bone.position + grip;
                        scanBeam.enabled=elapsed>1.3f;
                        if(scanBeam.enabled){scanBeam.SetPosition(0,reader);scanBeam.SetPosition(1,eye.position);}
                    }
                    else if (hands)
                    {
                        Vector3 right = eye.position - view.up * .043f - view.forward * .026f;
                        Vector3 left = reader - view.right * .16f - view.up * .14f;
                        hands.PoseGrabInteraction(left, right, false, true);
                    }
                    if (elapsed > 1.72f) scanner.intensity = .7f + Mathf.PingPong(elapsed * 3f, .8f);
                    yield return null;
                }
                if (hands) hands.HideInteraction();
                if(scanMaximus)ParkPrisonMaximus();
                Destroy(scanBeam.gameObject);
                eye.gameObject.SetActive(false);
                scanner.color = new Color(.23f,.78f,1f);
                kaiFreed = true;
                OpenPrisonGate(kaiGate);
                yield return new WaitForSecondsRealtime(.42f);

                scanner.intensity = 0f;
                if (ReviewLight) ReviewLight.enabled = false;
                portraitLight.intensity = 2.2f;
                var rig = kai.GetComponentInChildren<Animator>();
                var head = rig && rig.isHuman ? rig.GetBoneTransform(HumanBodyBones.Head) : null;
                Vector3 wideReveal = PrisonPoint(new Vector3(.35f, -2.35f, 44.25f));
                Vector3 kaiMark = PrisonPoint(new Vector3(0, -4, 46.5f));
                var motion = kai.GetComponent<PenalColonyActor>();
                if (motion) motion.SetLocomotion(2.5f);
                var path = new[] { PrisonPoint(new Vector3(0, -4, 48.5f)), kaiMark };
                foreach (var mark in path)
                {
                    while ((kai.position - mark).sqrMagnitude > .0001f)
                    {
                        Vector3 delta = mark - kai.position;
                        kai.rotation = Quaternion.LookRotation(delta);
                        kai.position = Vector3.MoveTowards(kai.position, mark, 2.5f * Time.unscaledDeltaTime);
                        view.SetPositionAndRotation(wideReveal,
                            Quaternion.LookRotation(kai.position + Vector3.up * 1.16f - wideReveal));
                        yield return null;
                    }
                }
                if (motion) motion.Hold();

                // Frame the speaking actor from the open corridor side of the door.
                Vector3 portrait = kaiMark + new Vector3(.57f, 1.54f, -1.90f);
                kai.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(portrait - kai.position, Vector3.up));
                Vector3 face = head ? head.position + Vector3.up * .035f : kai.position + Vector3.up * 1.56f;
                Vector3 focus = face - Vector3.up * .20f;
                view.SetPositionAndRotation(portrait, Quaternion.LookRotation(focus - portrait));
                float line = PrisonDialogue(
                    "Kai: Voss sent you? I copied the prison's transfer records before they locked me up. Let's get the others out.",
                    5f, kai);
                yield return new WaitForSecondsRealtime(line);
                float thanks = PrisonDialogue("Kai: Thanks for coming back for me, Maximus. Let's get out of here.", 3f, kai);
                yield return new WaitForSecondsRealtime(thanks);
                BeginPrisonEvacuation();
            }
            finally
            {
                if (scanBeam) Destroy(scanBeam.gameObject);
                if (scanMaximus) ParkPrisonMaximus();
                if (hands) Destroy(hands.gameObject);
                if (ReviewLight) ReviewLight.enabled = nightVision;
                Destroy(portraitLight.gameObject);
                if (kai && kai.TryGetComponent<PenalColonyActor>(out var motion)) motion.Hold();
                Destroy(eye.gameObject);
                Destroy(scanner.gameObject);
                view.SetLocalPositionAndRotation(savedPosition, savedRotation);
                if (weapons.WeaponCamera) weapons.WeaponCamera.enabled = weaponView;
                Cursor.lockState = cursor;
                Cursor.visible = cursorVisible;
                weapons.enabled = weaponInput;
                player.enabled = true;
                FinishPrisonFilm();
            }
        }

        void EnsurePrisonAlly()
        {
            if (extractionMaxime || !prisonObjects) return;
            extractionMaxime = PrisonObject("Maxime · extraction", prisonObjects, new Vector3(3.35f, 0, -23.15f));
            extractionMaxime.rotation = Quaternion.LookRotation(Vector3.forward);
            if (prisonCast && prisonCast.Mara)
            {
                var model = Instantiate(prisonCast.Mara, extractionMaxime, false);
                PreparePrisonFilmModel(model);
                var rig = model.GetComponentInChildren<Animator>();
                if (rig && rig.isHuman)
                {
                    extractionMaxime.gameObject.AddComponent<PenalColonyActor>().Bind(rig,
                        prisonCast.CivilianIdle, prisonCast.CivilianWalk, prisonCast.Footstep);
                    var hand = rig.GetBoneTransform(HumanBodyBones.RightHand);
                    if (hand && Sidearm && Sidearm.WeaponRoot)
                    {
                        var mount = PrisonObject("Ally sidearm grip", hand, Vector3.zero);
                        var scale = hand.lossyScale;
                        mount.localScale = new Vector3(1f / Mathf.Max(.0001f, Mathf.Abs(scale.x)),
                            1f / Mathf.Max(.0001f, Mathf.Abs(scale.y)), 1f / Mathf.Max(.0001f, Mathf.Abs(scale.z)));
                        mount.localPosition = hand.InverseTransformVector(hand.rotation * new Vector3(.02f, -.04f, .08f));
                        var weapon = Instantiate(Sidearm.WeaponRoot, mount, false);
                        weapon.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                        PreparePrisonFilmModel(weapon);
                        foreach (var visual in weapon.GetComponentsInChildren<Transform>(true))
                            visual.gameObject.layer = 0;
                        weapon.SetActive(true);
                    }
                }
            }
            var allyHealth = extractionMaxime.gameObject.AddComponent<Health>();
            allyHealth.MaxHealth = 500f;
            allyHealth.Restore(allyHealth.MaxHealth);
            var allyShield = extractionMaxime.gameObject.AddComponent<MainHubPlayerShield>();
            allyShield.IsAlly = true;
            allyShield.ShowStatusHUD = false;
        }

        void BeginPrisonEvacuation()
        {
            if (extractionReady) return;
            extractionReady = true;
            StartPrisonEvacuationRoutes();

            if (campaignMaxime) campaignMaxime.gameObject.SetActive(false);
            EnsurePrisonAlly();
            rescueDock = BuildRescueDock();
            PrisonDialogue(RecruitedGuardMask != 0 && AllOccupiedCellsOpen()
                ? "Maxime: The cells are open. Bring Kai, the prisoners, and our new recruits to the dock."
                : "Maxime: That's Kai. I'll guide everyone from the open cells back to the dock.", 5f, extractionMaxime);
        }

        bool AllOccupiedCellsOpen()
        {
            foreach (var gate in captiveGates.Values)
                if (gate && gate.gameObject.activeSelf) return false;
            return true;
        }

        void StartPrisonEvacuationRoutes()
        {
            const float speed = 2.25f;
            var routes = new List<(Transform Actor, List<Vector3> Waypoints, float DistanceToMerge)>();
            foreach (var entry in detainees)
                if (entry.Actor && (!captiveGates.TryGetValue(entry.Actor, out var gate) || !gate.gameObject.activeSelf) &&
                    evacuationStarted.Add(entry.Actor)) routes.Add(PlanPrisonEvacuation(entry.Actor));
            if (kai && !kaiGate.gameObject.activeSelf && evacuationStarted.Add(kai)) routes.Add(PlanPrisonEvacuation(kai));
            foreach (var guard in prisonSecurity)
                if (guard.Defected && guard.Body && evacuationStarted.Add(guard.Body)) routes.Add(PlanPrisonEvacuation(guard.Body));

            routes.Sort((left, right) => left.DistanceToMerge.CompareTo(right.DistanceToMerge));
            float nextMerge = .65f;
            foreach (var route in routes)
            {
                if (route.Actor.TryGetComponent<PenalColonyActor>(out var motion) && motion.HasFooting)
                    StartCoroutine(GroundPrisonDetainee(route.Actor, route.Actor, motion, recenterVisual: false));
                float travelTime = route.DistanceToMerge / speed;
                float mergeTime = Mathf.Max(nextMerge, .65f + travelTime);
                StartCoroutine(EvacuatePrisoner(route.Actor, route.Waypoints, speed, mergeTime - travelTime));
                nextMerge = mergeTime + .85f;
            }
        }

        (Transform Actor, List<Vector3> Waypoints, float DistanceToMerge) PlanPrisonEvacuation(Transform actor)
        {
            var route = new List<Vector3>();
            var start = actor.position - missionOrigin;
            bool lowerGuard = prisonSecurity.Exists(guard => guard.Defected && guard.Body == actor &&
                guard.Section == PrisonSection.Isolation);
            if (actor == kai || lowerGuard)
            {
                route.Add(new Vector3(0, -4, start.z));
                if (start.z > 46.5f) route.Add(new Vector3(0, -4, 46.5f));
                route.Add(new Vector3(0, -4, 33.25f));
                route.Add(new Vector3(0, -4, 32.2f));
                route.Add(new Vector3(0, 0, 19));
            }
            else if (prisonSecurity.Exists(guard => guard.Defected && guard.Body == actor &&
                guard.Section == PrisonSection.Intake))
                route.Add(new Vector3(.20f, 0, start.z));
            else
            {
                float side = Mathf.Sign(start.x);
                float y = start.y;
                float z = start.z - .46f;
                route.Add(new Vector3(start.x, y, z));
                route.Add(new Vector3(6.7f * side, y, z));
                if (y > 2f)
                {
                    if (side < 0f)
                    {
                        route.Add(new Vector3(-6.7f, 4, 34.15f));
                        route.Add(new Vector3(6.7f, 4, 34.15f));
                    }
                    route.Add(new Vector3(6.7f, 4, 21.75f));
                    route.Add(new Vector3(3.75f, 4, 21.75f));
                    route.Add(new Vector3(3.75f, 4, 20.5f));
                    route.Add(new Vector3(3.75f, 0, 10.5f));
                }
                else route.Add(new Vector3(6.7f * side, 0, 12f));
            }
            route.Add(new Vector3(.20f, 0, 9.2f));
            float distanceToMerge = Vector3.Distance(start, route[0]);
            for (int i = 1; i < route.Count; i++)
                distanceToMerge += Vector3.Distance(route[i - 1], route[i]);
            route.Add(new Vector3(.20f, 0, -5.9f));
            route.Add(new Vector3(5.48f, 0, -8.15f));
            route.Add(new Vector3(5.48f, 0, -21.2f));
            Vector3 berth = PrisonBerthPosition(PrisonBerth(actor));
            route.Add(new Vector3(5.35f, 0, berth.z));
            route.Add(berth);
            for (int i = 0; i < route.Count; i++) route[i] = PrisonPoint(route[i]);
            return (actor, route, distanceToMerge);
        }

        IEnumerator EvacuatePrisoner(Transform actor, List<Vector3> route, float speed, float delay)
        {
            yield return new WaitForSeconds(delay);
            yield return MovePrisonActor(actor, route, speed);
            if (actor) evacuees.Add(actor);
        }

        static IEnumerator MovePrisonActor(Transform actor, IEnumerable<Vector3> waypoints, float speed)
        {
            var motion = actor ? actor.GetComponent<PenalColonyActor>() : null;
            var combat = actor ? actor.GetComponent<InvasionCombatMotion>() : null;
            if (motion) motion.SetLocomotion(speed);
            foreach (var target in waypoints)
            {
                while (actor && (actor.position - target).sqrMagnitude > .002f)
                {
                    Vector3 flat = Vector3.ProjectOnPlane(target - actor.position, Vector3.up);
                    // A grounded actor may be a few centimetres above the authored waypoint.
                    // Repeatedly snapping to the same floor height must not stall evacuation.
                    if (flat.sqrMagnitude <= .002f && Mathf.Abs(target.y - actor.position.y) < .15f) break;
                    if (flat.sqrMagnitude > .001f)
                        actor.rotation = Quaternion.RotateTowards(actor.rotation, Quaternion.LookRotation(flat),
                            580f * Time.deltaTime);
                    var next = Vector3.MoveTowards(actor.position, target, speed * Time.deltaTime);
                    if (CityStreet.LocalGround(actor, next, .12f, .22f, out var floor) &&
                        Mathf.Abs(floor.y - next.y) < .14f)
                        next.y = floor.y;
                    actor.position = next;
                    if (combat) combat.Step(InvasionCombatMotion.Pose.Walk);
                    yield return null;
                }
            }
            if (motion) motion.Hold();
        }

        IEnumerator PlayPrisonDeparture()
        {
            extractionShot = true;
            BeginPrisonFilm(51f);
            var view = player.PlayerCamera.transform;
            var oldPosition = view.localPosition;
            var oldRotation = view.localRotation;
            var oldCursor = Cursor.lockState;
            bool oldVisible = Cursor.visible;
            bool oldWeapon = weapons.enabled;
            bool oldWeaponView = weapons.WeaponCamera && weapons.WeaponCamera.enabled;
            Transform exterior = null;
            var boardingShutter = rescueDock;
            var boardMaximus = PrisonObject("Maximus · extraction", boardingShutter, Vector3.zero);
            boardMaximus.position = PrisonPoint(new Vector3(6.7f, 0, -22.8f));
            if (prisonMaximus)
            {
                var model = prisonMaximus;
                model.transform.SetParent(boardMaximus, false);
                model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                PreparePrisonFilmModel(model);
                var rig = CinematicHumanRig(model);
                if (rig && rig.isHuman && prisonCast)
                    boardMaximus.gameObject.AddComponent<PenalColonyActor>().Bind(rig,
                        prisonCast.CivilianIdle, prisonCast.CivilianWalk, prisonCast.Footstep);
            }
            try
            {
                player.enabled = false;
                weapons.enabled = false;
                if (weapons.WeaponCamera) weapons.WeaponCamera.enabled = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = false;
                if (prisonAlarm) prisonAlarm.Stop();
                alarmUntil = 0f;
                skipArrival = false;
                PrisonDialogue("Maxime: That's everyone. Get aboard.", 3f, extractionMaxime);
                boardingRemaining = 0;
                var boardingQueue = evacuees.FindAll(actor => actor);
                boardingQueue.Sort((left, right) =>
                {
                    int a = PrisonBerth(left), b = PrisonBerth(right);
                    int row = (b / 2).CompareTo(a / 2);
                    return row != 0 ? row : (a % 2).CompareTo(b % 2);
                });
                if (extractionMaxime) boardingQueue.Add(extractionMaxime);
                boardingQueue.Add(boardMaximus);
                var boarding = StartCoroutine(BoardPrisonGroup(boardingQueue));

                Vector3 hatch = PrisonPoint(RescueHatch);
                yield return PrisonArrivalShot(view, hatch + new Vector3(5.3f, 2.0f, 7.6f),
                    hatch + new Vector3(3.4f, 1.85f, 4.7f), hatch + new Vector3(0, 1.45f, -.9f), 3.6f);
                if (!skipArrival)
                {
                    var exteriorHull = boardingShutter.Find("Maximus's docked carrier");
                    if (exteriorHull) exteriorHull.gameObject.SetActive(false);
                    Vector3 inside = hatch + new Vector3(.93f, 1.65f, -9.35f);
                    view.SetPositionAndRotation(inside, Quaternion.LookRotation(hatch + Vector3.up * 1.3f - inside));
                    while (boardingRemaining > 0 && !skipArrival)
                    {
                        if (PrisonSkipPressed()) skipArrival = true;
                        yield return null;
                    }
                    if (!skipArrival)
                        yield return PrisonArrivalShot(view, inside, inside + new Vector3(-.2f, .05f, -.45f),
                            hatch + new Vector3(.25f, 1.25f, -2.35f), 1.25f);
                }
                if (!skipArrival)
                {
                    exterior = PrisonObject("Carrier departure set", prisonObjects, new Vector3(0, 1450, -3650));
                    LightPrisonExterior(exterior);
                    var earth = PlaceOrbitalBody(exterior, "Earth limb on departure", new Vector3(294, -277, -105), 390, orbitalEarth);
                    var moon = PlaceOrbitalBody(exterior, "Moon on departure", new Vector3(210, -40, 114), 105, orbitalMoon);
                    if (moon && earth) moon.gameObject.AddComponent<PrisonMoonOrbit>().Bind(earth);
                    BuildOrbitalTraffic(exterior,earth,moon);
                    var prisonHull = BuildPrisonRescueHull(PrisonObject("Prison exterior", exterior, new Vector3(116f, 10f, 150f)));
                    if (prisonHull) prisonHull.localScale *= .52f;
                    var flight = PrisonObject("Maximus's carrier departure", exterior, new Vector3(-76f, -13f, 41f));
                    var carrier = BuildPrisonRescueHull(flight);
                    if (carrier)
                    {
                        if (MarsInvasion.TryGetModelBounds(carrier, out var bounds))
                            carrier.localPosition = -Vector3.Scale(bounds.center, carrier.localScale);
                        Vector3 focus = exterior.position + new Vector3(-58f, -3f, 14f);
                        yield return PrisonArrivalShot(view, exterior.position + new Vector3(-292f, 65f, -45f),
                            exterior.position + new Vector3(-271f, 52f, -92f), focus, 4.15f, flight,
                            exterior.position + new Vector3(-86f, -7f, -75f));
                        if (!skipArrival)
                        {
                            player.PlayerCamera.fieldOfView = 43f;
                            yield return PrisonArrivalShot(view, exterior.position + new Vector3(-225f, 39f, -165f),
                                exterior.position + new Vector3(-218f, 32f, -184f), exterior.position + new Vector3(-74f, -6f, -105f),
                                2.65f, flight, exterior.position + new Vector3(-96f, -2f, -220f));
                        }
                    }
                }
                StopCoroutine(boarding);
                foreach (var passenger in boardingCoroutines) StopCoroutine(passenger);
                boardingCoroutines.Clear();
                yield return TransferPrisonRescueToCarrier();
            }
            finally
            {
                if (extractionComplete && boardingShutter) Destroy(boardingShutter.gameObject);
                if (!extractionComplete && boardingShutter)
                {
                    var carrier = boardingShutter.Find("Maximus's docked carrier");
                    if (carrier) carrier.gameObject.SetActive(true);
                    for (int i = 0; i < evacuees.Count; i++)
                    {
                        var survivor = evacuees[i];
                        if (!survivor) continue;
                        survivor.position = PrisonPoint(PrisonBerthPosition(PrisonBerth(survivor)));
                        survivor.gameObject.SetActive(true);
                        if (survivor.TryGetComponent<PenalColonyActor>(out var motion)) motion.Hold();
                    }
                    if (extractionMaxime)
                    {
                        extractionMaxime.position = PrisonPoint(new Vector3(3.35f, 0, -23.15f));
                        extractionMaxime.gameObject.SetActive(true);
                        if (extractionMaxime.TryGetComponent<PenalColonyActor>(out var motion)) motion.Hold();
                    }
                }
                if (!extractionComplete) ParkPrisonMaximus();
                if (boardMaximus) Destroy(boardMaximus.gameObject);
                if (exterior) Destroy(exterior.gameObject);
                view.SetLocalPositionAndRotation(oldPosition, extractionComplete ? Quaternion.identity : oldRotation);
                Cursor.lockState = oldCursor;
                Cursor.visible = oldVisible;
                if (weapons.WeaponCamera) weapons.WeaponCamera.enabled = oldWeaponView;
                weapons.enabled = oldWeapon;
                player.enabled = true;
                FinishPrisonFilm();
                extractionShot = false;
            }
        }

        IEnumerator RestoreRescueCarrier()
        {
            yield return null;
            foreach (var captive in detainees)
                if (captive.Actor) evacuees.Add(captive.Actor);
            if (kai) evacuees.Add(kai);
            foreach (var guard in prisonSecurity)
                if (guard.Defected && guard.Body) evacuees.Add(guard.Body);
            if (!campaignMaxime) EnsurePrisonAlly();
            yield return TransferPrisonRescueToCarrier(replayingCheckpoint: true);
            if (!extractionComplete)
            {
                evacuees.Clear();
                StartCoroutine(PlayPrisonArrival());
            }
        }

        IEnumerator TransferPrisonRescueToCarrier(bool replayingCheckpoint = false)
        {
            var prisonScene = gameObject.scene;
            var carrierScene = SceneManager.GetSceneByPath(CarrierInteriorPath);
            bool alreadyLoaded = carrierScene.isLoaded;
            if (!alreadyLoaded && SceneUtility.GetBuildIndexByScenePath(CarrierInteriorPath) >= 0)
            {
                var load = SceneManager.LoadSceneAsync(CarrierInteriorPath, LoadSceneMode.Additive);
                if (load != null) yield return load;
                carrierScene = SceneManager.GetSceneByPath(CarrierInteriorPath);
            }

            var ship = carrierScene.isLoaded
                ? System.Array.Find(carrierScene.GetRootGameObjects(), root => root.name == "Ship Interior")
                : null;
            var helm = ship ? ship.transform.Find("Helm") : null;
            if (!helm || !SceneManager.SetActiveScene(carrierScene))
            {
                if (!alreadyLoaded && carrierScene.isLoaded) SceneManager.UnloadSceneAsync(carrierScene);
                retryDepartureAfter = Time.unscaledTime + 12f;
                PrisonNote("Carrier deck unavailable. Return to the dock to retry boarding.");
                yield break;
            }

            extractionComplete = true;
            var terminal = FieldTerminal.Instance;
            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            if (eventSystem) TransferPrisonRoot(eventSystem.gameObject, prisonScene, carrierScene);
            TransferPrisonRoot(gameplayManager, prisonScene, carrierScene);
            TransferPrisonRoot(gameplayHud, prisonScene, carrierScene);
            TransferPrisonRoot(player.gameObject, prisonScene, carrierScene);
            TransferPrisonRoot(gameObject, prisonScene, carrierScene);
            if (prisonVoice)
            {
                TransferPrisonRoot(prisonVoice.gameObject, prisonScene, carrierScene);
                prisonVoice.transform.SetParent(transform, false);
            }

            var deck = ship.transform;
            // Keep the center aisle and the door through the bridge bulkhead clear.
            transform.SetPositionAndRotation(helm.TransformPoint(new Vector3(0, 0, -3.4f)), helm.rotation);
            ResetToDock();
            var survivors = PrisonObject("Orbital Prison survivors", deck, Vector3.zero);
            int berth = 0;
            foreach (var actor in evacuees)
            {
                if (!actor || actor == kai) continue;
                float side = berth % 2 == 0 ? -1f : 1f;
                PlacePrisonSurvivor(actor, survivors, helm, new Vector3(side * 4f, -.10f, -.1f - (berth / 2) * 1.05f));
                berth++;
            }
            PlacePrisonSurvivor(kai, survivors, helm, new Vector3(-.8f, -.10f, -.9f));
            if (campaignMaxime)
            {
                Vector3 mark = helm.TransformPoint(new Vector3(1.05f, -.10f, -1.05f));
                campaignMaxime.gameObject.SetActive(true);
                campaignMaxime.ArriveWithPlayer(mark, Quaternion.LookRotation(Vector3.ProjectOnPlane(
                    player.transform.position - mark, Vector3.up)));
            }
            else PlacePrisonSurvivor(extractionMaxime, survivors, helm, new Vector3(1.05f, -.10f, -1.05f));
            if (kai)
            {
                var talk = PrisonObject("Talk to Kai", kai, Vector3.up * 1.35f);
                input.RegisterContextInteraction(talk, talk, "Talk to Kai", 2.7f, 60,
                    () => !scanning && !carrierBriefing && prisonVoice && !prisonVoice.isPlaying,
                    () => StartCoroutine(PlayCarrierKaiBriefing()), useOnPress: true);
            }
            // The second detainee uses the Valentine rig and the matching female recording.
            if (detainees.Count > 1)
                RegisterCarrierSurvivorDialogue(detainees[1].Actor, "Talk to released detainee", CarrierDetaineeLine);

            if (ReviewLight) ReviewLight.enabled = false;
            foreach (var camera in ship.GetComponentsInChildren<Camera>())
                if (camera.targetTexture == null && camera.targetDisplay == 0)
                {
                    camera.enabled = false;
                    if (camera.TryGetComponent<AudioListener>(out var listener)) listener.enabled = false;
                }
            if (!ship.TryGetComponent<CarrierViewport>(out var viewport)) viewport = ship.AddComponent<CarrierViewport>();
            viewport.Connect(player.PlayerCamera);
            rescueViewport = viewport;
            CarrierSharedShower.Install(deck);
            CarrierChartHolograms.Install(deck);
            CarrierRecreation.InstallOnShip(deck, player);
            ShipPosterCollection.Ensure(player, campaignSession, standalone: !campaignSession).Board(deck);
            if (!deck.GetComponentInChildren<CarrierPrivateSuite>(true)) CarrierPrivateSuite.Install(deck, player);

            if (terminal && terminal.PrisonPreviewMenu)
                terminal.Locations = new[]
                {
                    new FieldTerminal.Location { Name = "Carrier bridge", Point = transform },
                    new FieldTerminal.Location { Name = "Boarding airlock", Point = deck.Find("Boarding Airlock/Inbound arrival") }
                };

            if (campaignSession)
            {
                PlayerPrefs.SetInt(CarrierSuiteConversation.BriefingKey, 1);
                input.RegisterContextInteraction(helm, helm, "Land at Dr. Voss's base", 2.4f, 66,
                    () => carrierBriefed && !scanning && !landingAtVoss, campaignSession.ReturnFromPrisonCarrier, requiresFocus: false, useOnPress: true);
                campaignSession.SaveNow();
            }
            Physics.SyncTransforms();
            if (!replayingCheckpoint) PrisonDialogue(CarrierArrivalLine, actor: kai);
            SceneManager.UnloadSceneAsync(prisonScene);
        }

        internal Transform CurrentPrisonObjective(out string label)
        {
            if (extractionComplete)
            {
                label = carrierBriefed ? "Land at Dr. Voss's base" : "Talk to Kai on the bridge";
                return carrierBriefed ? transform : kai;
            }
            if (kaiFreed)
            {
                foreach (var gate in captiveGates.Values)
                    if (gate && gate.gameObject.activeSelf && !openingPrisonGates.Contains(gate))
                    {
                        if (prisonCellGates.TryGetValue(gate, out var remainingSection) && !prisonKeys.Contains(remainingSection))
                        {
                            label = "Recover " + remainingSection + " credentials or use a security terminal";
                            if (availablePrisonKeys.TryGetValue(remainingSection, out var remainingKey) && remainingKey) return remainingKey;
                            foreach (var guard in prisonSecurity)
                                if (guard.Kind == SecurityKind.Guard && guard.Section == remainingSection && !guard.Destroyed && !guard.Defected) return guard.Body;
                        }
                        if (cellSecurity.TryGetValue(gate, out var remainingSecurity) && !remainingSecurity.Disabled)
                        {
                            label = "Disable the cell laser relay";
                            return remainingSecurity.Emitter;
                        }
                        label = "Release remaining detainees at their tablets";
                        return gate;
                    }
                label = "Return to the docking bay";
                return transform;
            }
            var section = prisonKeys.Contains(PrisonSection.Intake) ? PrisonSection.Isolation : PrisonSection.Intake;
            if (prisonKeys.Contains(PrisonSection.Isolation))
            {
                label = biometricOverride && !eyeRecovered ? "Override the K-07 tablet" : "Scan the guard’s eye at K-07";
                return kaiReader;
            }

            if ((RecruitedGuardMask & (1 << (int)PrisonSection.Intake)) != 0)
            {
                var cellGuard = prisonSecurity.Find(guard => guard.Kind == SecurityKind.Guard &&
                    (guard.Section is PrisonSection.Detention or PrisonSection.Observation) &&
                    !guard.Destroyed && !guard.Defected);
                if (cellGuard != null)
                {
                    label = "Persuade the " + cellGuard.Section.ToString().ToLowerInvariant() + " guard";
                    return cellGuard.Body;
                }
            }

            if (availablePrisonKeys.TryGetValue(section, out var key) && key)
            {
                label = section == PrisonSection.Intake ? "Recover the intake key" : "Recover the isolation key and biometric sample";
                return key;
            }
            label = section == PrisonSection.Intake ? "Persuade the intake guard or recover the key" : "Reach the K-07 guard";
            foreach (var guard in prisonSecurity)
                if (guard.Kind == SecurityKind.Guard && guard.Section == section && !guard.Destroyed) return guard.Body;
            return kaiReader;
        }

        internal Vector3 PrisonMapOrigin => missionOrigin;

        static void TransferPrisonRoot(GameObject item, Scene from, Scene to)
        {
            if (item && item.scene == from)
            {
                item.transform.SetParent(null, true);
                SceneManager.MoveGameObjectToScene(item, to);
            }
        }

        void PlacePrisonSurvivor(Transform actor, Transform survivors, Transform helm, Vector3 position)
        {
            if (!actor) return;
            TransferPrisonRoot(actor.gameObject, actor.gameObject.scene, survivors.gameObject.scene);
            actor.SetParent(survivors, true);
            position = helm.TransformPoint(position);
            if (CityStreet.LocalGround(actor, position, .40f, 1.25f, out var deckFloor))
                position = deckFloor;
            Vector3 look = Vector3.ProjectOnPlane(transform.position - position, Vector3.up);
            actor.SetPositionAndRotation(position, Quaternion.LookRotation(look));
            actor.gameObject.SetActive(true);
            if (actor.TryGetComponent<PenalColonyActor>(out var motion))
            {
                motion.Hold();
                if (motion.HasFooting)
                    StartCoroutine(GroundPrisonDetainee(actor, actor, motion, recenterVisual: false));
            }
        }

        internal bool CanLandAtVoss => carrierBriefed && !landingAtVoss && !scanning;

        internal IEnumerator PlayVossLanding(Vector3 pad, Scene mars)
        {
            if (landingAtVoss || !carrierBriefed || !player || !weapons) yield break;
            landingAtVoss = true;
            skipArrival = false;
            BeginPrisonFilm(50f);
            var view = player.PlayerCamera.transform;
            var localPosition = view.localPosition;
            var localRotation = view.localRotation;
            var camera = player.PlayerCamera;
            var sky = camera.GetComponent<Skybox>();
            bool skyEnabled = sky && sky.enabled;
            bool weaponView = weapons.WeaponCamera && weapons.WeaponCamera.enabled;
            bool playerEnabled = player.enabled;
            bool weaponsEnabled = weapons.enabled;
            var stage = new GameObject("Voss base landing sequence").transform;
            SceneManager.MoveGameObjectToScene(stage.gameObject, mars);
            SceneManager.SetActiveScene(mars);
            stage.position = pad;
            try
            {
                if (sky) sky.enabled = false;
                if (rescueViewport) rescueViewport.enabled = false;
                player.enabled = false;
                weapons.enabled = false;
                if (weapons.WeaponCamera) weapons.WeaponCamera.enabled = false;
                var flight = PrisonObject("Rescue carrier landing", stage, new Vector3(-125f, 31f, 0));
                flight.rotation = Quaternion.LookRotation(Vector3.right);
                var hull = BuildPrisonRescueHull(flight);
                float bottom = 2f;
                if (hull)
                {
                    hull.localScale *= .24f;
                    if (MarsInvasion.TryGetModelBounds(flight, out var bounds))
                    {
                        hull.localPosition -= new Vector3(bounds.center.x, 0, bounds.center.z);
                        bottom = -bounds.min.y;
                    }
                }
                Vector3 touchdown = pad + Vector3.up * (bottom + .15f);
                yield return PrisonArrivalShot(view, pad + new Vector3(-52, 18, -52),
                    pad + new Vector3(-38, 9, -38), pad + Vector3.up * 8f, 6.8f,
                    flight, touchdown, faceTravel: false);
                if (!skipArrival)
                    yield return PrisonArrivalShot(view, pad + new Vector3(-38, 9, -38),
                        pad + new Vector3(-30, 7, -31), pad + Vector3.up * 5f, 1.8f);
            }
            finally
            {
                view.SetLocalPositionAndRotation(localPosition, localRotation);
                if (sky) sky.enabled = skyEnabled;
                if (weapons.WeaponCamera) weapons.WeaponCamera.enabled = weaponView;
                player.enabled = playerEnabled;
                weapons.enabled = weaponsEnabled;
                FinishPrisonFilm();
                if (stage) Destroy(stage.gameObject);
            }
        }

        internal void DisembarkAtVoss(Scene mars, Vector3 arrival)
        {
            if (!mars.isLoaded) return;
            foreach (var root in mars.GetRootGameObjects())
                if (root.GetComponent<PrisonResettlement>()) Destroy(root);
            var settlement = new GameObject("Orbital Prison survivors on Mars");
            SceneManager.MoveGameObjectToScene(settlement, mars);
            var community = settlement.AddComponent<PrisonResettlement>();
            community.Own(prisonWardrobeMaterials, prisonAvatars.Values);
            community.Own(prisonArmor.Values, System.Array.Empty<Avatar>());
            prisonWardrobeMaterials.Clear();
            prisonAvatars.Clear();
            prisonArmor.Clear();
            int index = 0;
            foreach (var actor in evacuees)
            {
                if (!actor) continue;
                var mark = arrival + new Vector3((index % 4 - 1.5f) * 1.45f, 0f, 3f + index / 4 * 1.65f);
                if (!CityStreet.LocalGround(actor, mark, 2f, 4f, out var floor))
                    floor = new Vector3(mark.x, arrival.y, mark.z);
                TransferPrisonRoot(actor.gameObject, actor.gameObject.scene, mars);
                actor.SetParent(settlement.transform, true);
                actor.SetPositionAndRotation(floor, Quaternion.LookRotation(Vector3.back));
                community.RepairMaterials(actor.gameObject);
                community.Add(actor, actor == kai, index++, input, campaignSession, player.transform, IsPrisonRecruit(actor));
            }
        }

        IEnumerator PlayCarrierKaiBriefing()
        {
            carrierBriefing = true;
            yield return new WaitForSecondsRealtime(PrisonDialogue(CarrierKaiLine, 10f, kai, "KaiVossFiles"));
            yield return new WaitForSecondsRealtime(RecruitedGuardMask != 0
                ? PrisonDialogue("Kai: The guards who helped us are ready to answer for what happened. They want to make things right on Mars.", 7f, kai)
                : PrisonDialogue(CarrierKaiWitness, 10f, kai, "KaiWitness"));
            yield return new WaitForSecondsRealtime(PrisonDialogue(CarrierKaiLead, 9f, kai, "KaiLunarLead"));
            carrierBriefed = true;
            carrierBriefing = false;
        }

        void RegisterCarrierSurvivorDialogue(Transform actor, string label, string line)
        {
            if (!actor) return;
            var talk = PrisonObject(label, actor, Vector3.up * 1.35f);
            input.RegisterContextInteraction(talk, talk, label, 2.7f, 60,
                () => !scanning && prisonVoice && !prisonVoice.isPlaying,
                () => PrisonDialogue(line, actor: actor), useOnPress: true);
        }

        Transform BuildPrisonRescueHull(Transform parent)
        {
            var hull = MarsInvasion.BuildCarrierHull(parent, RescueCarrierLength, (shader, surface) =>
            {
                if (!rescueCarrierMaterials.TryGetValue(surface, out var material))
                {
                    material = MarsInvasion.CreateCarrierMetal(shader, surface);
                    rescueCarrierMaterials.Add(surface, material);
                }
                return material;
            });
            if (hull) PreparePrisonFilmModel(hull.gameObject);
            return hull;
        }

        bool TryStartPrisonDeparture()
        {
            if (!extractionReady || extractionComplete || extractionShot || !rescueDock || !player || player.IsDead ||
                Time.unscaledTime < retryDepartureAfter || Time.timeScale <= 0f || FieldTerminal.CapturesInput) return false;
            Vector3 at = player.transform.position - missionOrigin;
            if (Mathf.Abs(at.x) > 11.6f || Mathf.Abs(at.y) > 2f || at.z > -18.5f || at.z < -32.1f)
                return false;
            if (detainees.Exists(entry => entry.Actor && !evacuees.Contains(entry.Actor)) ||
                prisonSecurity.Exists(guard => guard.Defected && guard.Body && !evacuees.Contains(guard.Body)) ||
                (kai && !evacuees.Contains(kai))) return false;
            StartCoroutine(PlayPrisonDeparture());
            return true;
        }

        Transform BuildRescueDock()
        {
            var dock = PrisonObject("Docked rescue ship and boarding tunnel", prisonObjects, RescueHatch);
            // Keep the full-size carrier outside the prison hull, with its stern alongside the boarding tunnel.
            var flight = PrisonObject("Maximus's docked carrier", dock, new Vector3(0, 0, -8.55f));
            flight.localRotation = Quaternion.Euler(0, 180f, 0);
            var carrier = BuildPrisonRescueHull(flight);
            if (carrier && MarsInvasion.TryGetModelBounds(carrier, out var bounds))
            {
                Vector3 stern = new(bounds.center.x, bounds.center.y, bounds.min.z);
                carrier.localPosition = -Vector3.Scale(stern, carrier.localScale);
            }

            var hullPanels = PrisonMaterial("Carrier airlock · ceramic-coated metal", new Color(.21f, .30f, .39f));
            var deckPlating = PrisonMaterial("Carrier airlock · graphite deck", new Color(.13f, .18f, .22f));
            var cyan = PrisonMaterial("Carrier airlock · ice-blue guide lights", new Color(.23f, .69f, .96f), true);
            prisonWardrobeMaterials.AddRange(new[] { hullPanels, deckPlating, cyan });
            var corridor = PrisonObject("Carrier stern pressure corridor", dock, Vector3.zero);
            Box("Flush docking threshold", new(0, -.10f, .1f), new(3.3f, .18f, 1.25f), hullPanels);
            Box("Pressure corridor deck", new(0, -.15f, -4.95f), new(3.25f, .30f, 10.1f), deckPlating);
            Box("Armored roof", new(0, 3.10f, -5.03f), new(3.24f, .20f, 10f), bars);
            Box("Inner pressure door", new(0, 1.42f, -10.0f), new(3.1f, 2.85f, .20f), hullPanels);
            Box("Inner pressure door split", new(0, 1.42f, -9.87f), new(.032f, 2.83f, .035f), bars);

            foreach (float side in new[] { -1f, 1f })
            {
                Box("Outer pressure skin", new(side * 1.48f, 1.49f, -5f), new(.24f, 3f, 10f), bars);
                Box("Recessed service panels", new(side * 1.34f, 1.63f, -5f), new(.09f, 1.95f, 9.92f), hullPanels);
                Box("Continuous handrail", new(side * 1.25f, .95f, -5f), new(.09f, .078f, 9.8f), deckPlating);
                Box("Deck guide", new(side * 1.16f, .014f, -5f), new(.043f, .029f, 9.9f), cyan);
                Box("Docking clamp", new(side * 1.69f, .62f, -.03f), new(.37f, .58f, 1.38f), hullPanels);
                for (int i = 0; i < 4; i++)
                {
                    float z = -.16f - i * 2.7f;
                    Box("Pressure rib", new(side * 1.36f, 1.35f, z), new(.22f, 2.73f, .32f), deckPlating);
                    var bevel = Box("Chamfered shoulder", new(side * 1.18f, 2.74f, z),
                        new(.23f, .66f, .32f), deckPlating);
                    bevel.localRotation = Quaternion.Euler(0, 0, side * 42f);
                    Box("Rib guide light", new(side * 1.23f, 2.23f, z + .185f), new(.055f, .29f, .031f), cyan);
                }
            }

            for (int i = 0; i < 4; i++)
            {
                float z = -.16f - i * 2.7f;
                Box("Pressure header", new(0, 2.98f, z), new(2.22f, .21f, .32f), deckPlating);
                Box("Inset ceiling light", new(0, 2.86f, z), new(1.63f, .035f, .095f), cyan);
                var light = PrisonObject("Airlock light", corridor, new Vector3(0, 2.65f, z)).gameObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(.66f, .82f, 1f);
                light.range = 4.1f;
                light.intensity = 3.1f;
            }

            Transform Box(string name, Vector3 position, Vector3 dimensions, Material material) =>
                PrisonShape(corridor, name, PrimitiveType.Cube, position, dimensions, material);
            return dock;
        }

        int PrisonBerth(Transform actor) =>
            actor == kai ? detainees.Count : IsPrisonRecruit(actor)
                ? detainees.Count + 1 + (int)prisonSecurity.Find(guard => guard.Body == actor).Section
                : detainees.FindIndex(entry => entry.Actor == actor);

        static Vector3 PrisonBerthPosition(int berth) =>
            new(4.35f + (berth % 2) * 2f, 0, -23.8f - (berth / 2) * .87f);

        IEnumerator BoardPrisonGroup(List<Transform> queue)
        {
            Vector3 hatch = PrisonPoint(RescueHatch);
            boardingRemaining = queue.Count;
            foreach (var actor in queue)
            {
                boardingCoroutines.Add(StartCoroutine(BoardPrisonCarrier(actor, hatch)));
                // Release the next passenger once the aisle entry is clear.
                while (actor && actor.gameObject.activeSelf && actor.position.x > hatch.x + 2.6f)
                    yield return null;
            }
        }

        IEnumerator BoardPrisonCarrier(Transform actor, Vector3 hatch)
        {
            try
            {
                if (!actor || !extractionShot || extractionComplete) yield break;
                yield return MovePrisonActor(actor, new[]
                {
                    hatch + Vector3.forward * 1.4f,
                    hatch + Vector3.back * 9.18f
                }, 2.65f);
                if (actor) actor.gameObject.SetActive(false);
            }
            finally { boardingRemaining--; }
        }

        void DressPrisonOrbit(Transform dock)
        {
            var planetShader = Resources.Load<Shader>("ShadowsEarthOrbital");
            if (planetShader && dock)
            {
                var earth = dock.Find("Earth beyond the docking aperture");
                var renderer = earth ? earth.GetComponent<MeshRenderer>() : null;
                var earthMap = renderer && renderer.sharedMaterial
                    ? renderer.sharedMaterial.GetTexture("_EmissionMap") : null;
                if (earthMap)
                {
                    orbitalEarth = new Material(planetShader) { name = "Prison orbit · Earth" };
                    orbitalEarth.SetTexture("_BaseMap", earthMap);
                    orbitalEarth.SetFloat("_UseColorMap", 1f);
                    orbitalEarth.SetFloat("_Storms",1f);
                    renderer.sharedMaterial = orbitalEarth;
                    SpinPrisonPlanet(earth, 1f);
                }
                var moonMap = Resources.Load<Texture2D>("LunarAlbedo");
                if (moonMap)
                {
                    orbitalMoon = new Material(planetShader) { name = "Prison orbit · Moon" };
                    orbitalMoon.SetTexture("_BaseMap", moonMap);
                    orbitalMoon.SetFloat("_UseColorMap", 1f);
                    orbitalMoon.SetFloat("_Airglow", 0f);
                    orbitalMoon.SetFloat("_NightFill", .045f);
                    orbitalMoon.SetFloat("_DayGain", 1.55f);
                    orbitalMoon.SetVector("_Phase", new Vector4(-.07f, .82f, 0f, 0f));
                    var moon=PlaceOrbitalBody(dock, "Moon beyond the docking aperture", new Vector3(-37, 16, -196), 34, orbitalMoon);
                    BuildOrbitalTraffic(dock,earth,moon);
                }
            }

            var panorama = Resources.Load<Material>("WorldAdditions/invasion-galaxy-sky");
            if (!panorama || !panorama.shader.isSupported) return;
            orbitalSky = new Material(panorama) { name = "Prison orbit · dim star field" };
            orbitalSky.SetFloat("_Exposure", .32f);
            orbitalSky.SetFloat("_Rotation", 54f);
            var camera = player.PlayerCamera;
            if (!camera.TryGetComponent<Skybox>(out var sky)) sky = camera.gameObject.AddComponent<Skybox>();
            sky.material = orbitalSky;
            sky.enabled = true;
            camera.clearFlags = CameraClearFlags.Skybox;
        }

        Transform PlaceOrbitalBody(Transform parent, string name, Vector3 position, float diameter, Material material)
        {
            if (!material) return null;
            var body = PrisonShape(parent, name, PrimitiveType.Sphere, position, Vector3.one * diameter, material);
            body.localRotation = Quaternion.Euler(6f, 36f, -8f);
            SpinPrisonPlanet(body, name.StartsWith("Moon") ? .36f : 1f);
            var sphere = body.GetComponent<Renderer>();
            sphere.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sphere.receiveShadows = false;
            return body;
        }

        static void SpinPrisonPlanet(Transform body, float rate)
        {
            // The authored planet component lives in Assembly-CSharp.
            var type = System.Type.GetType("Rotating_Planet, Assembly-CSharp");
            var speed = type?.GetField("rotationSpeed");
            if (speed == null || !body) return;
            var component = body.GetComponent(type);
            if (!component) component = body.gameObject.AddComponent(type);
            speed.SetValue(component, rate);
        }

        void BeginPrisonFilm(float fov)
        {
            scanning = true;
            gameplayFieldOfView = player.PlayerCamera.fieldOfView;
            player.PlayerCamera.fieldOfView = fov;
            prisonFilmShield = player.GetComponent<MainHubPlayerShield>();
            if (prisonFilmShield)
            {
                prisonFilmShieldWasVisible = prisonFilmShield.ShowStatusHUD;
                prisonFilmShield.ShowStatusHUD = false;
            }

            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
            {
                var parent = canvas.transform;
                while (parent && parent.gameObject != gameplayHud &&
                    !parent.name.StartsWith("GameHUD", System.StringComparison.Ordinal)) parent = parent.parent;
                if (parent && canvas.gameObject.activeSelf && !prisonFilmHudLayers.Contains(canvas.gameObject))
                    prisonFilmHudLayers.Add(canvas.gameObject);
            }
            foreach (var layer in prisonFilmHudLayers)
                if (layer) layer.SetActive(false);
        }

        void FinishPrisonFilm()
        {
            foreach (var layer in prisonFilmHudLayers)
                if (layer) layer.SetActive(true);
            prisonFilmHudLayers.Clear();
            if (prisonFilmShield) prisonFilmShield.ShowStatusHUD = prisonFilmShieldWasVisible;
            prisonFilmShield = null;
            if (player) player.PlayerCamera.fieldOfView = gameplayFieldOfView;
            scanning = false;
        }

        static void LightPrisonExterior(Transform stage)
        {
            var key = PrisonObject("Orbital sunlight", stage, Vector3.zero).gameObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, .92f, .80f);
            key.intensity = 2.15f;
            key.transform.rotation = Quaternion.Euler(31f, -129f, 0f);
            var bounce = PrisonObject("Cool orbital bounce", stage, new Vector3(-105f, 36f, -60f))
                .gameObject.AddComponent<Light>();
            bounce.type = LightType.Point;
            bounce.color = new Color(.46f, .61f, .91f);
            bounce.range = 240f;
            bounce.intensity = 1.3f;
        }

        Transform PrisonHuman(string title, Vector3 position, Quaternion rotation, bool guard, bool isKai = false, int resident = 0)
        {
            var root = PrisonObject(title, prisonObjects, position);
            root.rotation = rotation;
            var prefab = guard ? (prisonCast ? prisonCast.Guard : null) :
                Resources.Load<GameObject>(isKai ? "HelixResidents/Gio" :
                    resident % 2 == 0 ? "WorldAdditions/invasion-civilian" : "HelixResidents/Valentine");
            if (!prefab)
            {
                PrisonShape(root, "Body", PrimitiveType.Capsule, Vector3.up * .82f,
                    new Vector3(.50f, .80f, .42f), bars);
                PrisonShape(root, "Head", PrimitiveType.Sphere, Vector3.up * 1.59f, Vector3.one * .25f, ceramic);
                return root;
            }

            var model = Instantiate(prefab, root, false);
            if (guard) PenalColonyCampaign.UseUrpArmor(model, prisonArmor);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            if (!guard)
            {
                var rig = model.GetComponentInChildren<Animator>();
                if (!rig) rig = model.AddComponent<Animator>();
                if (!rig.avatar || !rig.avatar.isValid || !rig.avatar.isHuman)
                {
                    if (!prisonAvatars.TryGetValue(prefab, out var avatar))
                    {
                        avatar = HelixResidentDialogue.BuildMakeHumanAvatar(model,
                            model.GetComponentsInChildren<Transform>(true));
                        prisonAvatars.Add(prefab, avatar);
                    }
                    if (avatar && avatar.isValid && avatar.isHuman) rig.avatar = avatar;
                }
                if (rig.isHuman)
                {
                    ResortHumanMotion.FitStandingRig(rig, model.transform);
                    if (isKai)
                        FAHPlayerSpacesuit.AttachOpenHelmet(model, new Color(.15f, .26f, .30f), new Color(.26f, .78f, .80f));
                    else
                        DressPrisonDetainee(model, rig, resident);
                }
                if (isKai) root.gameObject.AddComponent<CompanionAudioLipSync>();
            }
            if (guard)
            {
                var combat = InvasionCombatMotion.Attach(root.gameObject, model.transform);
                if (combat && combat.HasRig) return root;
                if (combat)
                {
                    combat.enabled = false;
                    Destroy(combat);
                }
            }

            PenalColonyActor motion = null;
            foreach (var rig in model.GetComponentsInChildren<Animator>(true))
            {
                if (!rig.isHuman || !prisonCast) continue;
                var idle = guard ? prisonCast.GuardIdle : prisonCast.CivilianIdle;
                var walk = guard ? prisonCast.GuardWalk : prisonCast.CivilianWalk;
                if (idle && walk)
                {
                    motion = root.gameObject.AddComponent<PenalColonyActor>();
                    motion.Bind(rig, idle, walk, prisonCast.Footstep, groundFeet: true);
                }
                break;
            }
            if (!guard) StartCoroutine(GroundPrisonDetainee(root, model.transform, motion));
            return root;
        }

        void DressPrisonDetainee(GameObject model, Animator rig, int resident)
        {
            switch (resident % 8)
            {
                case 0:
                    FAHPlayerSpacesuit.AttachOpenHelmet(model, new Color(.66f, .51f, .28f), new Color(.15f, .27f, .29f));
                    break;
                case 2:
                    FAHPlayerSpacesuit.AttachOpenHelmet(model, new Color(.26f, .33f, .39f), new Color(.82f, .49f, .16f));
                    break;
                case 3:
                    FAHPlayerSpacesuit.AttachOpenHelmet(model, new Color(.61f, .66f, .61f), new Color(.33f, .57f, .42f));
                    break;
                case 4:
                    FAHPlayerSpacesuit.AttachOpenHelmet(model, new Color(.40f, .31f, .39f), new Color(.67f, .52f, .65f));
                    break;
                case 6:
                    FAHPlayerSpacesuit.AttachOpenHelmet(model, new Color(.28f, .36f, .24f), new Color(.88f, .74f, .47f));
                    break;
                case 7:
                    FAHPlayerSpacesuit.AttachOpenHelmet(model, new Color(.52f, .34f, .28f), new Color(.78f, .62f, .45f));
                    break;
                default:
                    Color fabric = resident % 8 == 1 ? new Color(.90f, .62f, .37f) : new Color(.48f, .85f, .63f);
                    foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        var slots = renderer.sharedMaterials;
                        for (int i = 0; i < slots.Length; i++)
                        {
                            if (!slots[i] || !slots[i].name.Contains("casualsuit", System.StringComparison.OrdinalIgnoreCase))
                                continue;
                            slots[i] = new Material(slots[i]) { color = fabric };
                            prisonWardrobeMaterials.Add(slots[i]);
                        }
                        renderer.sharedMaterials = slots;
                    }
                    break;
            }

            if (resident % 8 is 3 or 6) return;
            var head = rig.GetBoneTransform(HumanBodyBones.Head);
            if (!head) return;
            bool visor = resident % 8 is 2 or 7;
            bool tinted = resident % 8 is 1 or 4;
            var frame = PrisonMaterial("Detainee eyewear · frame", tinted ? new Color(.08f, .05f, .07f) :
                new Color(.19f, .23f, .23f));
            prisonWardrobeMaterials.Add(frame);
            var lenses = PrisonMaterial("Detainee eyewear · tinted lens", visor ?
                new Color(.09f, .23f, .29f) : new Color(.05f, .055f, .08f));
            prisonWardrobeMaterials.Add(lenses);
            lenses.SetFloat("_Smoothness", .65f);
            var mount = PrisonObject(visor ? "Wearable VR visor" : tinted ? "Sunglasses" : "Glasses", head, Vector3.zero);
            if (visor)
            {
                Piece("Visor housing", new Vector3(0, 0, .003f), new Vector3(.157f, .047f, .035f), frame);
                Piece("Visor lens", new Vector3(0, .001f, .021f), new Vector3(.142f, .029f, .006f), lenses);
            }
            else
            {
                Piece("Bridge", new Vector3(0, .005f, .004f), new Vector3(.018f, .0045f, .006f), frame);
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = side * .038f;
                    Piece("Top rim", new Vector3(x, .014f, .004f), new Vector3(.053f, .0035f, .007f), frame);
                    Piece("Bottom rim", new Vector3(x, -.014f, .004f), new Vector3(.053f, .0035f, .007f), frame);
                    Piece("Inner rim", new Vector3(side * .013f, 0, .004f), new Vector3(.004f, .027f, .007f), frame);
                    Piece("Outer rim", new Vector3(side * .063f, 0, .004f), new Vector3(.004f, .027f, .007f), frame);
                    if (tinted) Piece("Lens", new Vector3(x, 0, .004f), new Vector3(.048f, .026f, .004f), lenses);
                }
            }
            foreach (float side in new[] { -1f, 1f })
                Piece("Temple", new Vector3(side * (visor ? .077f : .065f), .003f, -.035f),
                    new Vector3(.006f, .008f, .086f), frame);
            var fitting = mount.gameObject.AddComponent<HeadWearMount>();
            fitting.Bind(rig, head, false, Vector3.one);
            fitting.Fit();

            void Piece(string name, Vector3 at, Vector3 size, Material material) =>
                PrisonShape(mount, name, PrimitiveType.Cube, at, size, material);
        }

        static IEnumerator GroundPrisonDetainee(Transform root, Transform visual, PenalColonyActor motion,
            bool recenterVisual = true)
        {
            if (recenterVisual)
            {
                // Bind the imported avatar with its authored transform before removing its display offset.
                yield return null;
                yield return null;
                if (!visual) yield break;
                visual.localPosition = Vector3.ProjectOnPlane(visual.localPosition, Vector3.up);
            }
            // Sample the footwear after the idle pose and suit have settled.
            yield return new WaitForSeconds(.45f);
            if (!root || !visual) yield break;

            var sample = new Mesh { name = "Detainee grounding sample" };
            var points = new List<Vector3>();
            float lowest = float.PositiveInfinity;
            foreach (var renderer in visual.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!renderer.enabled || renderer.forceRenderingOff || !renderer.sharedMesh) continue;
                renderer.BakeMesh(sample);
                sample.GetVertices(points);
                foreach (var point in points)
                    lowest = Mathf.Min(lowest, renderer.transform.TransformPoint(point).y);
            }
            Destroy(sample);
            if (float.IsInfinity(lowest)) yield break;
            if ((!motion || !motion.CalibrateFooting(lowest)) && recenterVisual)
                visual.position += Vector3.up * (root.position.y + .012f - lowest);
        }

        Transform PrisonGate(string title, Vector3 floor, Quaternion rotation, float width, float height)
        {
            var gate = PrisonObject(title, prisonObjects, floor);
            gate.rotation = rotation;
            var barrier = gate.gameObject.AddComponent<BoxCollider>();
            barrier.center = Vector3.up * (height / 2);
            barrier.size = new Vector3(width, height, .16f);
            int barsAcross = Mathf.CeilToInt(width / .19f);
            for (int i = 0; i <= barsAcross; i++)
                PrisonShape(gate, "Door bar", PrimitiveType.Cube,
                    new Vector3(Mathf.Lerp(-width / 2, width / 2, (float)i / barsAcross), height / 2, 0),
                    new Vector3(.058f, height, .095f), bars);
            foreach (float y in new[] { .11f, .95f, height - .11f })
                PrisonShape(gate, "Door brace", PrimitiveType.Cube, new Vector3(0, y, 0),
                    new Vector3(width, .083f, .13f), bars);
            if(!title.StartsWith("Intake"))
            {
                foreach(float side in new[]{-1f,1f})
                {
                    PrisonShape(gate,"Armored guide rail",PrimitiveType.Cube,new Vector3(side*(width*.5f-.055f),height*.5f,0),
                        new Vector3(.11f,height,.19f),bars);
                    PrisonShape(gate,"Recessed luminous guide",PrimitiveType.Cube,new Vector3(side*(width*.5f-.055f),height*.61f,-.104f),
                        new Vector3(.026f,height*.62f,.018f),cameraLens);
                    var panel=PrisonShape(gate,"Angled kick armor",PrimitiveType.Cube,new Vector3(side*width*.24f,.33f,0),
                        new Vector3(width*.46f,.48f,.19f),bars);
                    PrisonShape(panel,"Inset maintenance strip",PrimitiveType.Cube,new Vector3(0,.27f,-.55f),
                        new Vector3(.85f,.09f,.12f),turretStripe);
                }
                PrisonShape(gate,"Pressure header",PrimitiveType.Cube,new Vector3(0,height-.15f,0),
                    new Vector3(width,.29f,.22f),bars);
            }
            return gate;
        }

        void OpenPrisonGate(Transform gate)
        {
            if (gate && cellSecurity.TryGetValue(gate, out var state)) DisableCellLaser(state);
            if (gate && gate.gameObject.activeSelf && openingPrisonGates.Add(gate)) StartCoroutine(RaisePrisonGate(gate));
        }

        IEnumerator RaisePrisonGate(Transform gate)
        {
            var barrier = gate.GetComponent<BoxCollider>();
            float height = barrier.size.y;
            Vector3 start = gate.position;
            if (prisonLatch) AudioSource.PlayClipAtPoint(prisonLatch, start, .58f);
            float elapsed = 0f;
            while (elapsed < .38f)
            {
                elapsed += Time.unscaledDeltaTime;
                gate.position = start + Vector3.up * (height * Mathf.SmoothStep(0f, 1f, elapsed / .38f));
                yield return null;
            }
            gate.gameObject.SetActive(false);
            openingPrisonGates.Remove(gate);
            if (extractionReady) StartPrisonEvacuationRoutes();
        }

        void PrisonToilet(Vector3 position, float yaw)
        {
            var toilet = PrisonObject("Dirty combination toilet", prisonObjects, position);
            toilet.rotation = Quaternion.Euler(0, yaw, 0);
            PrisonShape(toilet, "Base", PrimitiveType.Cylinder, new Vector3(0, .18f, 0), new Vector3(.34f, .18f, .38f), ceramic);
            PrisonShape(toilet, "Bowl", PrimitiveType.Sphere, new Vector3(0, .38f, -.03f), new Vector3(.46f, .20f, .54f), ceramic);
            PrisonShape(toilet, "Mineral ring", PrimitiveType.Cylinder, new Vector3(0, .477f, -.06f),
                new Vector3(.34f, .009f, .39f), stains);
            PrisonShape(toilet, "Cistern", PrimitiveType.Cube, new Vector3(0, .50f, .22f),
                new Vector3(.36f, .43f, .18f), ceramic);
        }

        void PrisonText(string title, Vector3 position, Quaternion rotation, float size, Color color)
        {
            var marker = PrisonObject(title, prisonObjects, position);
            marker.rotation = rotation;
            var text = marker.gameObject.AddComponent<TextMesh>();
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 52;
            text.characterSize = size;
            text.color = color;
            text.text = title;
            UsePrisonTextDepth(text);
        }

        IEnumerator FallPrisonGuard(Transform body, Vector3 floor)
        {
            Quaternion start = body.rotation;
            Quaternion down = start * Quaternion.Euler(-90f, 0, 0);
            float elapsed = 0f;
            while (elapsed < .30f)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / .30f);
                body.SetPositionAndRotation(floor + Vector3.up * (.24f * t), Quaternion.Slerp(start, down, t * t));
                yield return null;
            }
        }

        void MountPrisonSigns(Transform prison)
        {
            foreach (var sign in prison.GetComponentsInChildren<TextMesh>(true))
            {
                switch (sign.text)
                {
                    case "POWER CONTROL":
                        sign.transform.SetPositionAndRotation(PrisonPoint(new Vector3(-4.81f, 2.16f, 3.1f)), Quaternion.Euler(0, -90, 0));
                        sign.characterSize = .060f;
                        break;
                    case "INTAKE / 01":
                        sign.transform.position = PrisonPoint(new Vector3(0, 3.66f, -4.19f));
                        break;
                    case "DETENTION":
                        sign.transform.position = PrisonPoint(new Vector3(0, 3.54f, 7.81f));
                        break;
                    case "D.B. / ISOLATION":
                        sign.transform.position = PrisonPoint(new Vector3(-3.85f, -1.02f, 35.81f));
                        sign.characterSize = .057f;
                        break;
                    case "K-07 / ISOLATION":
                        sign.transform.position = PrisonPoint(new Vector3(0, -.62f, 47.61f));
                        break;
                }
                UsePrisonTextDepth(sign);
            }
        }

        void UsePrisonTextDepth(TextMesh text)
        {
            if (!text.font) return;
            if (!prisonTextDepth)
            {
                var shader = Shader.Find("Sprites/Default");
                if (!shader) return;
                prisonTextDepth = new Material(shader)
                {
                    name = "Prison wall lettering",
                    mainTexture = text.font.material.mainTexture
                };
            }
            text.GetComponent<MeshRenderer>().sharedMaterial = prisonTextDepth;
        }

        static Transform PrisonObject(string name, Transform parent, Vector3 localPosition)
        {
            var item = new GameObject(name).transform;
            item.SetParent(parent, false);
            item.localPosition = localPosition;
            return item;
        }

        Transform PrisonShape(Transform root, string name, PrimitiveType shape, Vector3 at, Vector3 size, Material material)
        {
            var item = GameObject.CreatePrimitive(shape);
            item.name = name;
            item.transform.SetParent(root, false);
            item.transform.localPosition = at;
            item.transform.localScale = size;
            item.GetComponent<Collider>().enabled = false;
            item.GetComponent<Renderer>().sharedMaterial = material;
            return item.transform;
        }

        static Material PrisonMaterial(string name, Color color, bool emissive = false)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color };
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 1.7f);
            }
            return material;
        }

        static Material PrisonPosterMaterial(string title, Texture2D texture)
        {
            var material = PrisonMaterial(title + " pin-up", new Color(.78f, .73f, .64f));
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Smoothness", .10f);
            return material;
        }

        void RegisterPrisonPoster(Transform sheet, ShipPosterCollection collection, ShipPosterCollection.Design design)
        {
            if (!collection || !input || collection.Has(design.Id)) return;
            var pickup = PrisonObject("Poster pickup", sheet, Vector3.zero);
            pickup.position = sheet.position - sheet.forward * .16f;
            prisonPosterPickups.Add(sheet);
            input.RegisterContextInteraction(sheet, pickup, "Collect " + design.Title + " poster", 3.2f, 57,
                () => !scanning && !extractionComplete && !collection.Has(design.Id),
                () =>
                {
                    if (!collection.Collect(design.Id)) return;
                    sheet.gameObject.SetActive(false);
                    PrisonNote(design.Title + " collected. Find it under Posters in the player menu.");
                }, useOnPress: true);
        }

        void PrisonNote(string message)
        {
            prisonNotice = message;
            noticeUntil = Time.unscaledTime + 4f;
        }

        void OnGUI()
        {
            if (!player) return;
            DrawNegotiationChoices();
            DrawSecurityTerminal();
            if (terminalOpen || negotiationChoice.HasValue) return;
            if (!scanning && !extractionComplete && input && !PhotoMode.IsActive)
                foreach (var sheet in prisonPosterPickups)
                    if (sheet && sheet.gameObject.activeInHierarchy && input.OwnsContextInteraction(sheet))
                    {
                        ReadableGameText.DrawNotice(input.BindingName(UnifiedControl.Interact, input.UsesGamepad)
                            + " · Collect " + sheet.name.Replace(" pin-up", "") + " poster", .76f);
                        break;
                    }
            float width = Screen.width, height = Screen.height;
            if (scanning)
            {
                float bar = height * .066f;
                Color previous = GUI.color;
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0, 0, width, bar), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0, height - bar, width, bar), Texture2D.whiteTexture);
                GUI.color = previous;
            }
            bool dialogue = Time.unscaledTime < overheadUntil;
            if (!dialogue && (scanning || Time.unscaledTime >= noticeUntil)) return;
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, fontSize = Mathf.Clamp(Screen.height / 48, 14, 26),
                fontStyle = FontStyle.Bold, wordWrap = true
            };
            var subtitle = new Rect(width * .12f, height * .832f, width * .76f, height * .096f);
            string caption = dialogue ? overheadDialogue : prisonNotice;
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(subtitle.position + Vector2.one * 1.5f, subtitle.size), caption, style);
            style.normal.textColor = Color.white;
            GUI.Label(subtitle, caption, style);
        }

        void DisposePrisonEncounters()
        {
            DisposeSecurityTerminal();
            DisposePrisonGuidance();
            if (weapons) weapons.OnSwitchedToWeapon -= TrackPrisonWeapon;
            TrackPrisonWeapon(null);
            foreach (var material in prisonArmor.Values) Destroy(material);
            foreach (var material in rescueCarrierMaterials.Values) Destroy(material);
            foreach (var material in prisonPinUps) Destroy(material);
            foreach (var material in prisonWardrobeMaterials) Destroy(material);
            foreach (var material in new[] { bars, warning, safe, ceramic, stains, eyeWhite, eyeDark, posterPaper })
                if (material) Destroy(material);

            foreach (var avatar in prisonAvatars.Values)
                if (avatar) Destroy(avatar);
            foreach (var material in new[] { prisonTextDepth, cameraLens, turretStripe, tracerMaterial, orbitalEarth, orbitalMoon, orbitalSky })
                if (material) Destroy(material);
        }
    }

    internal sealed class PrisonMoonOrbit : MonoBehaviour
    {
        Transform primary;

        internal void Bind(Transform center) => primary = center;

        void Update()
        {
            if (!primary) return;
            Vector3 offset = transform.position - primary.position;
            var orbitalTilt = Quaternion.Euler(5.1f, 0f, 0f) * Vector3.up;
            transform.position = primary.position + Quaternion.AngleAxis(.0366f * Time.deltaTime, orbitalTilt) * offset;
        }
    }

    internal sealed class PrisonResettlement : MonoBehaviour
    {
        static readonly string[] Accounts =
        {
            "I stopped counting the nights in isolation. Thank you and Maxime for giving me a future.",
            "They locked me up for trying to leave. Today I get to choose where I go. Thank you both.",
            "We shared what food we had through the bars. I'm going to look for the others when I get settled.",
            "I thought that docking alarm meant more guards. Then you and Maxime came through. I'll remember that."
        };
        readonly List<UnityEngine.Object> owned = new();
        readonly Dictionary<Material, Material> compatibleMaterials = new();

        internal void RepairMaterials(GameObject actor) =>
            MarsInvasion.RepairOutpostMaterials(actor, compatibleMaterials, material => owned.Add(material));

        internal void Own(IEnumerable<Material> materials, IEnumerable<Avatar> avatars)
        {
            owned.AddRange(materials);
            owned.AddRange(avatars);
        }

        internal void Add(Transform actor, bool isKai, int index, PlayerInputHandler input,
            FreeRoamSession session, Transform player, bool recruitedGuard)
        {
            string line = isKai ? "Kai: I'll take the files to Dr. Voss. Thank you for getting us home."
                : recruitedGuard ? "Mars recruit: I signed on for civilian protection. My first shift is at Voss's relief station."
                : Accounts[index % Accounts.Length];
            input.RegisterContextInteraction(actor, actor, isKai ? "Talk to Kai" : recruitedGuard ? "Talk to Mars recruit" : "Talk to survivor",
                2.8f, 60, () => actor && session, () => session.Notify(line), useOnPress: true);
            if (!isKai && !recruitedGuard) StartCoroutine(Settle(actor, index, player));
        }

        IEnumerator Settle(Transform actor, int index, Transform player)
        {
            var motion = actor.GetComponent<PenalColonyActor>();
            Vector3 home = actor.position;
            bool relocated = false;
            while (actor && player)
            {
                yield return new WaitForSeconds(3f + index * .35f);
                if (!actor || !player) yield break;
                if (!relocated && (player.position - home).sqrMagnitude > 100f * 100f)
                {
                    Vector3 district = CityStreet.Centers[index % CityStreet.Centers.Length];
                    Vector3 requested = district + new Vector3(index * 2.3f, 0, (index % 2) * 4f);
                    if (CityStreet.OpenPoint(requested, out var street) &&
                        (player.position - street).sqrMagnitude > 45f * 45f)
                    {
                        actor.position = home = street;
                        relocated = true;
                    }
                }
                var offset = Random.insideUnitCircle * 5f;
                Vector3 target = home + new Vector3(offset.x, 0, offset.y);
                float walkingUntil = Time.time + 5f;
                while (actor && Time.time < walkingUntil &&
                    Vector3.ProjectOnPlane(target - actor.position, Vector3.up).sqrMagnitude > .16f)
                {
                    if (!CityStreet.Step(actor, target, 1.25f * Time.deltaTime)) break;
                    if (motion) motion.SetLocomotion(1.25f);
                    yield return null;
                }
                if (motion) motion.Hold();
            }
        }

        void OnDestroy()
        {
            foreach (var asset in owned)
                if (asset) Destroy(asset);
        }
    }
}
