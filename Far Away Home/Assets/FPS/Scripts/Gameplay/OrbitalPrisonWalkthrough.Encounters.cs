using System.Collections;
using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.Playables;

namespace FarAwayHome.Gameplay
{
    public sealed partial class OrbitalPrisonWalkthrough
    {
        public GameObject PrisonHandsPrefab;
        public AnimationClip PrisonCoverPose;

        enum PrisonSection { Intake, Detention, Observation, Isolation }
        enum SecurityKind { Guard, Camera, Turret }

        sealed class Security
        {
            public SecurityKind Kind;
            public Transform Body, Sensor;
            public Light Signal, MuzzleFlash;
            public LineRenderer Tracer;
            public bool Warned;
            public AudioSource Audio;
            public Vector3 Facing;
            public float NextShot, SeenFor, FlashUntil;
            public bool Destroyed, PatrolForward = true;
            public float PatrolStart, PatrolEnd, AlertUntil;
            public Vector3 LastKnown;
            public PenalColonyActor Motion;
            public InvasionCombatMotion Combat;
        }

        readonly List<Security> prisonSecurity = new();
        readonly HashSet<PrisonSection> prisonKeys = new();
        readonly Dictionary<Material, Material> prisonArmor = new();
        PenalColonyCast prisonCast;
        Transform prisonObjects, intakeGate, kai, kaiGate, kaiReader;
        readonly List<Transform> prisonCellGates = new();
        readonly HashSet<Transform> openingPrisonGates = new();
        readonly List<Transform> evacuees = new();
        bool extractionReady, extractionComplete, extractionShot;
        Transform extractionMaxime, rescueDock;
        int boardingRemaining;
        static readonly Vector3 RescueHatch = new(0, 0, -30.8f);
        WeaponController audibleWeapon;
        readonly RaycastHit[] prisonSightHits = new RaycastHit[16];
        Material bars, warning, safe, ceramic, stains, eyeWhite, eyeDark, posterPaper;
        AudioSource prisonAlarm;
        bool prisonAlarmPaused;
        readonly Dictionary<GameObject, Avatar> prisonAvatars = new();
        Material prisonTextDepth, cameraLens, turretStripe, tracerMaterial;
        AudioClip prisonLatch;
        float alarmUntil, noticeUntil;
        string prisonNotice;
        bool kaiFreed, scanning;
        readonly List<(Transform Actor, Transform Anchor)> detainees = new();
        float nextDetaineeCall, nextGuardCall;
        string overheadDialogue;
        float overheadUntil;
        Color warmSignal = new(1f, .20f, .065f);

        void BuildPrisonEncounters()
        {
            var prison = System.Array.Find(gameObject.scene.GetRootGameObjects(),
                root => root.name.StartsWith("Orbital Prison |"));
            if (!prison) return;
            var atrium = prison.transform.Find("03 Detention atrium | three levels");
            var isolation = prison.transform.Find("04 Isolation and Kai");
            if (!atrium || !isolation) return;

            prisonObjects = PrisonObject("Prison encounter dressing", prison.transform, Vector3.zero);
            prisonCast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            prisonLatch = Resources.Load<AudioClip>("FAHSoundFX/PrisonLatch");
            MountPrisonSigns(prison.transform);
            cameraLens = PrisonMaterial("Camera optic", new Color(.22f, .8f, .90f), true);
            turretStripe = PrisonMaterial("Turret marking", new Color(.93f, .55f, .17f));
            var tracerShader = Shader.Find("Sprites/Default");
            if (tracerShader) tracerMaterial = new Material(tracerShader) { name = "Prison tracer" };
            bars = PrisonMaterial("Dark steel", new Color(.14f, .16f, .15f));
            warning = PrisonMaterial("Live security", warmSignal, true);
            safe = PrisonMaterial("Access granted", new Color(.2f, .8f, .45f), true);
            ceramic = PrisonMaterial("Stained ceramic", new Color(.49f, .45f, .35f));
            stains = PrisonMaterial("Mineral deposits", new Color(.20f, .14f, .085f));
            eyeWhite = PrisonMaterial("Eye scan prop", new Color(.78f, .71f, .60f));
            eyeDark = PrisonMaterial("Eye iris", new Color(.14f, .22f, .28f));


            var poster = Resources.Load<Texture2D>("OrbitalPrisonShoreLeave");
            if (poster)
            {
                posterPaper = PrisonMaterial("Shore Leave poster paper", new Color(.78f, .73f, .64f));
                posterPaper.SetTexture("_BaseMap", poster);
                posterPaper.SetFloat("_Smoothness", .10f);
            }

            prisonAlarm = prisonObjects.gameObject.AddComponent<AudioSource>();
            prisonAlarm.playOnAwake = false;
            prisonAlarm.spatialBlend = 0f;
            prisonAlarm.volume = .42f;
            prisonAlarm.loop = true;
            prisonAlarm.clip = Resources.Load<AudioClip>("FAHSoundFX/OrbitalPrisonAlarm");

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
                float sign = Mathf.Sign(lintel.position.x);
                float y = lintel.position.y - 2.74f;
                float z = lintel.position.z;
                var section = y > 2f ? PrisonSection.Observation : PrisonSection.Detention;
                string number = (section == PrisonSection.Observation ? "O-" : "D-") + (i % 8 + 1).ToString("00");
                var gate = PrisonGate("Cell " + number, new Vector3(lintel.position.x, y, z),
                    Quaternion.Euler(0, 90 * sign, 0), 1.36f, 2.60f);
                prisonCellGates.Add(gate);
                var lockMark = PrisonObject(number + " lock", gate, new Vector3(.66f, 1.32f, -.16f));
                var lockLamp = PrisonShape(lockMark, "Lock indicator", PrimitiveType.Cube, Vector3.zero,
                    new Vector3(.12f, .22f, .10f), warning);
                PrisonText(number, new Vector3(lintel.position.x - .14f * sign, y + 2.74f, z),
                    Quaternion.Euler(0, 90 * sign, 0), .052f, Color.white);
                bool opened = false;
                input.RegisterContextInteraction(lockMark, lockMark, "Unlock cell " + number, 2.5f, 55,
                    () => gate && gate.gameObject.activeSelf && !opened && !scanning, () =>
                    {
                        if (!prisonKeys.Contains(section)) { PrisonNote(section + " key required."); return; }
                        opened = true;
                        lockLamp.GetComponent<Renderer>().sharedMaterial = safe;
                        OpenPrisonGate(gate);
                    }, useOnPress: true);

                PrisonToilet(new Vector3(10.02f * sign, y, z - 1.58f), 180f);
                if (posterPaper && i % 4 == 1)
                {
                    var sheet = PrisonShape(prisonObjects, "Shore Leave pin-up", PrimitiveType.Quad,
                        new Vector3(11.745f * sign, y + 1.65f, z - .35f),
                        new Vector3(.43f, .65f, 1f), posterPaper);
                    sheet.rotation = Quaternion.Euler(0, 90 * sign, 0) * Quaternion.Euler(0, 0, 5f * sign);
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
                        new Vector3((Mathf.Abs(lintel.position.x) - .29f) * sign, y + 1.54f, z + .45f));
                    detainees.Add((captive, talk));
                    input.RegisterContextInteraction(talk, talk, "Talk to detainee " + number, 2.5f, 44,
                        () => captive && !scanning, () => PrisonDialogue(section == PrisonSection.Observation
                            ? "Detainee: I saw them take Kai down the center ramp. Look for K-07."
                            : "Detainee: Kai’s reader checks the isolation guard’s eye. The keycard alone won’t open it."),
                        useOnPress: true);
                }
            }

            intakeGate = PrisonGate("Intake security gate", new Vector3(0, 0, 7.7f), Quaternion.identity, 3.78f, 3f);
            weapons.OnSwitchedToWeapon += TrackPrisonWeapon;
            kaiGate = PrisonGate("K-07 isolation gate", new Vector3(0, -4, 47.8f), Quaternion.identity, 1.98f, 2.65f);
            kaiReader = isolation.Find("Biometric reader placeholder");
            if (!kaiReader) kaiReader = PrisonObject("K-07 scanner", prisonObjects, new Vector3(1.48f, -2.55f, 47.5f));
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
            if (console && MainPower)
                input.RegisterContextInteraction(console, console, "Cut prison main power", 2.4f, 62,
                    () => MainPower.activeSelf && !scanning, () =>
                    {
                        MainPower.SetActive(false);
                        PrisonNote("Main power cut. Emergency lighting active.");
                    }, useOnPress: true);
            if (FieldTerminal.Instance && FieldTerminal.Instance.PrisonPreviewMenu)
                FieldTerminal.Instance.Locations = new[]
                {
                    new FieldTerminal.Location { Name = "Docking bay", Point = transform },
                    new FieldTerminal.Location { Name = "Detention", Point = atrium.Find("D.B. / ISOLATION") },
                    new FieldTerminal.Location { Name = "Kai · K-07", Point = kaiReader }
                };
            StartCoroutine(PlayPrisonArrival());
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
            var unit = new Security { Kind = kind, Body = body, Sensor = sensor, Facing = direction.normalized };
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
                    PrisonShape(body, "Cyan camera lens", PrimitiveType.Sphere, new Vector3(0, 0, .24f),
                        new Vector3(.20f, .17f, .13f), cameraLens);
                    PrisonShape(body, "Camera mounting arm", PrimitiveType.Cube, new Vector3(0, .20f, -.22f),
                        new Vector3(.11f, .36f, .20f), bars);
                }
                else
                {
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
                    if (source && source.transform.IsChildOf(player.transform))
                        RaisePrisonAlarm("Security camera tampered with. Guards alerted.");
                };
            prisonSecurity.Add(unit);
            health.OnDie += () =>
            {
                unit.Destroyed = true;
                if (unit.MuzzleFlash) unit.MuzzleFlash.enabled = false;
                if (unit.Tracer) unit.Tracer.enabled = false;
                if (!guard) { body.gameObject.SetActive(false); return; }
                hitbox.enabled = false;
                Vector3 drop = body.position;
                if (unit.Combat) unit.Combat.Fall();
                else
                {
                    if (unit.Motion) Destroy(unit.Motion);
                    foreach (var animator in body.GetComponentsInChildren<Animator>(true))
                        animator.enabled = false;
                    StartCoroutine(FallPrisonGuard(body, drop));
                }
                DropPrisonKey(section, drop);
            };
        }

        void DropPrisonKey(PrisonSection section, Vector3 position)
        {
            var pickup = PrisonObject(section + " keycard", prisonObjects, position + new Vector3(.25f, .25f, -.35f));
            PrisonShape(pickup, "Keycard", PrimitiveType.Cube, Vector3.zero, new Vector3(.23f, .075f, .14f), safe);
            input.RegisterContextInteraction(pickup, pickup,
                section == PrisonSection.Isolation ? "Recover isolation key and guard eye" : "Take " + section + " key",
                2.4f, 71, () => !prisonKeys.Contains(section) && !scanning,
                () =>
                {
                    prisonKeys.Add(section);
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
            if (!prisonObjects || scanning || extractionComplete) return;
            if (TryStartPrisonDeparture()) return;
            bool alarmActive = Time.time < alarmUntil;
            if (!alarmActive && prisonAlarm.isPlaying) prisonAlarm.Stop();
            Vector3 target = player.PlayerCamera.transform.position;
            TickPrisonDetainees();
            foreach (var unit in prisonSecurity)
            {
                if (unit.Destroyed) continue;
                if (unit.MuzzleFlash) unit.MuzzleFlash.enabled = Time.time < unit.FlashUntil;
                if (unit.Tracer) unit.Tracer.enabled = Time.time < unit.FlashUntil;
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
                    if (sees && !unit.Warned && Time.time >= nextGuardCall)
                    {
                        unit.Warned = true;
                        nextGuardCall = Time.time + 3f;
                        PrisonDialogue("Guard: Intruder! Keep him away from the cells.");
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
                if (unit.Kind == SecurityKind.Guard && !unit.Destroyed &&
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
            if (!prisonAlarm) return;
            bool paused = Time.timeScale <= 0f || FieldTerminal.CapturesInput;
            if (paused && prisonAlarm.isPlaying)
            {
                prisonAlarm.Pause();
                prisonAlarmPaused = true;
            }
            else if (!paused && prisonAlarmPaused)
            {
                prisonAlarmPaused = false;
                if (Time.time < alarmUntil) prisonAlarm.UnPause();
                else prisonAlarm.Stop();
            }
        }

        void RaisePrisonAlarm(string message)
        {
            alarmUntil = Time.time + 16f;
            if (prisonAlarmPaused || prisonAlarm.isPlaying) return;
            if (prisonAlarm.clip) prisonAlarm.Play();
            PrisonNote(message);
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
                if (Time.time >= nextDetaineeCall)
                {
                    nextDetaineeCall = Time.time + 24f;
                    PrisonDialogue("Detainee: You're here for Kai? He's in isolation. Keep your head down.");
                }
            }
        }

        void PrisonDialogue(string message, float seconds = 4f)
        {
            overheadDialogue = message;
            overheadUntil = Time.unscaledTime + seconds;
        }

        IEnumerator PlayPrisonArrival()
        {
            // Let the player and weapon cameras finish initializing before taking control.
            yield return null;
            if (!player || !prisonObjects) yield break;
            scanning = true;
            var view = player.PlayerCamera.transform;
            var savedPosition = view.localPosition;
            var savedRotation = view.localRotation;
            var cursor = Cursor.lockState;
            bool cursorVisible = Cursor.visible;
            bool weaponView = weapons.WeaponCamera && weapons.WeaponCamera.enabled;
            bool weaponInput = weapons.enabled;
            var maxime = PrisonObject("Maxime · boarding sequence", prisonObjects, new Vector3(4.4f, 0, -23.8f));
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
                    motion.Bind(rig, prisonCast.CivilianIdle, prisonCast.CivilianWalk, prisonCast.Footstep);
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
                yield return PrisonArrivalShot(view, new Vector3(-9.4f, 5.9f, -28), new Vector3(-7.3f, 5.0f, -25),
                    new Vector3(0, 1.5f, -16), 1.85f);
                if (skipArrival) yield break;
                if (motion) motion.SetLocomotion(2.4f);
                yield return PrisonArrivalShot(view, new Vector3(5.1f, 1.38f, -25.6f), new Vector3(6.7f, 1.28f, -21.2f),
                    new Vector3(8.15f, 1.23f, -15.0f), 2.55f, maxime, new Vector3(8.2f, 0, -14.65f));
                if (motion) motion.Hold();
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
                PrisonDialogue("Maxime: I'm behind the cargo. See that camera above the checkpoint?", 3.8f);
                yield return PrisonArrivalShot(view, new Vector3(6.8f, 1.1f, -14.9f), new Vector3(7.5f, 1.0f, -14.7f),
                    new Vector3(8.3f, 1.35f, -14.7f), 1.6f);
                if (skipArrival) yield break;
                yield return PrisonArrivalShot(view, new Vector3(.35f, 2.48f, 3.7f), new Vector3(.58f, 2.60f, 4.65f),
                    new Vector3(2.53f, 2.65f, 7.07f), 1.55f);
                if (skipArrival) yield break;
                if (detainees.Count > 0)
                {
                    Vector3 barsView = detainees[0].Anchor.position;
                    Vector3 side = barsView.x < 0 ? Vector3.right : Vector3.left;
                    yield return PrisonArrivalShot(view, barsView + side * 2.25f + Vector3.back,
                        barsView + side * 1.65f, detainees[0].Actor.position + Vector3.up * 1.38f, 1.65f);
                }
                if (skipArrival) yield break;
                yield return PrisonArrivalShot(view, new Vector3(1.75f, 1.65f, 12.8f), new Vector3(.3f, 1.65f, 16.3f),
                    new Vector3(0, -.5f, 34f), 1.8f);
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
                scanning = false;
            }
        }

        bool skipArrival;

        IEnumerator PlayPrisonApproach(Transform view)
        {
            var stage = PrisonObject("Orbital approach set", prisonObjects, new Vector3(0, 130, -260));
            LightPrisonExterior(stage);
            var fighter = Resources.Load<GameObject>("WorldAdditions/invasion-human-fighter");
            var carrier = Resources.Load<GameObject>("WorldAdditions/invasion-orbital-carrier");
            var cockpit = Resources.Load<GameObject>("WorldAdditions/invasion-wasp-cockpit");
            var pilotAsset = InvasionTransportAsset.LoadTandem();
            var center = stage.position;
            Camera camera = view.GetComponent<Camera>();
            float oldFov = camera.fieldOfView;
            float oldNear = camera.nearClipPlane;
            try
            {
                if (carrier)
                {
                    var prisonHull = Instantiate(carrier, stage, false);
                    prisonHull.name = "Prison carrier exterior";
                    prisonHull.transform.localPosition = new Vector3(0, 0, 72f);
                    PreparePrisonFilmModel(prisonHull);
                }

                if (fighter)
                {
                    var lead = Instantiate(fighter, stage, false);
                    var wing = Instantiate(fighter, stage, false);
                    PreparePrisonFilmModel(lead);
                    PreparePrisonFilmModel(wing);
                    lead.transform.localPosition = new Vector3(-7f, -2f, -52f);
                    wing.transform.localPosition = new Vector3(8f, -1.3f, -56f);
                    StartCoroutine(PrisonFlyIn(wing.transform, center + new Vector3(8, -1.3f, -24), 2.4f));
                    yield return PrisonArrivalShot(view, center + new Vector3(-39, 13, -65), center + new Vector3(-31, 12, -46),
                        center + new Vector3(0, 0, 24), 2.4f, lead.transform, center + new Vector3(-7f, -2f, -19f));
                }
                if (skipArrival) yield break;

                camera.fieldOfView = 43;
                camera.nearClipPlane = .035f;
                yield return PrisonPilotShot(view, stage, cockpit, prisonCast ? prisonCast.Mara : null,
                    "Maxime: Kai must be held here, we have to take out all the guards", 3.8f);
                if (skipArrival) yield break;
                yield return PrisonPilotShot(view, stage, cockpit, pilotAsset ? pilotAsset.MountedPlayerAvatar : null,
                    "Maximus: We have to be careful. Let's go!", 2.45f);
            }
            finally
            {
                camera.fieldOfView = oldFov;
                camera.nearClipPlane = oldNear;
                if (stage) Destroy(stage.gameObject);
            }
        }

        static IEnumerator PrisonFlyIn(Transform plane, Vector3 destination, float duration)
        {
            Vector3 start = plane.position;
            float elapsed = 0;
            while (plane && elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                plane.position = Vector3.Lerp(start, destination, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
        }

        IEnumerator PrisonPilotShot(Transform view, Transform stage, GameObject cockpit, GameObject pilot, string line,
            float duration)
        {
            var set = PrisonObject("Interceptor cockpit portrait", stage, new Vector3(170, 0, 0));
            if (cockpit)
            {
                var shell = Instantiate(cockpit, set, false);
                PreparePrisonFilmModel(shell);
                shell.transform.localPosition = Vector3.up * 1.04f;
            }
            var portrait = pilot ? Instantiate(pilot, set, false) : null;
            if (portrait) PreparePrisonFilmModel(portrait);
            var light = PrisonObject("Instrument fill", set, new Vector3(.35f, 2.05f, .8f)).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(.53f, .78f, 1f);
            light.intensity = 9;
            light.range = 4;
            var rim = PrisonObject("Instrument rim", set, new Vector3(-.6f, 1.9f, -.3f)).gameObject.AddComponent<Light>();
            rim.type = LightType.Point;
            rim.color = new Color(1f, .52f, .23f);
            rim.intensity = 6;
            rim.range = 3;
            try
            {
                PrisonDialogue(line, duration);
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
                    Vector3 lens = eyes + new Vector3(Mathf.Lerp(.34f, .22f, elapsed / duration), .035f, .78f);
                    view.SetPositionAndRotation(lens, Quaternion.LookRotation(eyes - lens));
                    if (PrisonSkipPressed()) skipArrival = true;
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            finally { if (set) Destroy(set.gameObject); }
        }

        static void PreparePrisonFilmModel(GameObject model)
        {
            foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true))
                if (script && script.GetType().Namespace?.StartsWith("UMA", System.StringComparison.Ordinal) != true)
                    script.enabled = false;
            foreach (var col in model.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (var animator in model.GetComponentsInChildren<Animator>(true))
                animator.applyRootMotion = false;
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
            Transform actor = null, Vector3 destination = default)
        {
            Vector3 actorStart = actor ? actor.position : Vector3.zero;
            if (actor && (destination - actorStart).sqrMagnitude > .001f)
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
                camera.SetPositionAndRotation(at, Quaternion.LookRotation(focus - at));
                yield return null;
            }
        }

        void BeginKaiScan()
        {
            if (!prisonKeys.Contains(PrisonSection.Isolation))
            {
                PrisonNote("Recover the isolation guard's key and eye first.");
                return;
            }
            StartCoroutine(PlayKaiScan());
        }

        IEnumerator PlayKaiScan()
        {
            scanning = true;
            var view = player.PlayerCamera.transform;
            var savedPosition = view.localPosition;
            var savedRotation = view.localRotation;
            bool weaponView = weapons.WeaponCamera && weapons.WeaponCamera.enabled;
            bool weaponInput = weapons.enabled;
            var cursor = Cursor.lockState;
            bool cursorVisible = Cursor.visible;
            FarAwayHomeRealHands hands = null;
            if (PrisonHandsPrefab)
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
            try
            {
                player.enabled = false;
                weapons.enabled = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = false;
                if (weapons.WeaponCamera) weapons.WeaponCamera.enabled = false;
                Vector3 reader = kaiReader.position + Vector3.back * .16f;
                Vector3 wide = reader + new Vector3(-.72f, .08f, -.71f);
                Vector3 close = reader + new Vector3(-.38f, .12f, -.56f);
                Vector3 cradle = reader + new Vector3(-.015f, -.03f, -.09f);
                Vector3 held = reader + new Vector3(-.43f, -.27f, -.37f);
                PrisonDialogue("Maximus: Let's hope this still reads.", 2.5f);
                float elapsed = 0f;
                scanner.intensity = .45f;
                while (elapsed < 3.4f)
                {
                    elapsed += Time.unscaledDeltaTime;
                    Vector3 lens = Vector3.Lerp(wide, close, Mathf.SmoothStep(0f, 1f, elapsed / 2.3f));
                    view.SetPositionAndRotation(lens, Quaternion.LookRotation(Vector3.Lerp(held, reader,
                        Mathf.SmoothStep(0f, 1f, elapsed / 1.8f)) - lens));
                    eye.position = Vector3.Lerp(held, cradle, Mathf.SmoothStep(0f, 1f, (elapsed - .38f) / 1.25f));
                    eye.rotation = Quaternion.LookRotation(Vector3.Slerp(lens - eye.position, Vector3.forward,
                        Mathf.SmoothStep(0f, 1f, (elapsed - .65f) / 1.05f)));
                    if (hands)
                    {
                        Vector3 right = eye.position - view.up * .043f - view.forward * .026f;
                        Vector3 release = right + view.right * .12f - view.up * .20f;
                        right = Vector3.Lerp(right, release, Mathf.SmoothStep(0f, 1f, (elapsed - 1.75f) / .70f));
                        Vector3 left = reader - view.right * .16f - view.up * .14f;
                        hands.PoseGrabInteraction(left, right, false, elapsed < 1.86f);
                    }
                    if (elapsed > 1.72f) scanner.intensity = 3 + Mathf.PingPong(elapsed * 8f, 4f);
                    yield return null;
                }
                if (hands) hands.HideInteraction();
                eye.gameObject.SetActive(false);
                scanner.color = Color.green;
                kaiFreed = true;
                OpenPrisonGate(kaiGate);
                yield return new WaitForSecondsRealtime(.42f);

                Vector3 reveal = new Vector3(1.48f, -2.37f, 46.75f);
                view.SetPositionAndRotation(reveal, Quaternion.LookRotation(kai.position + Vector3.up * 1.45f - reveal));
                var kaiVoice = Resources.Load<AudioClip>("InvasionDialogue/shadows_20");
                if (kaiVoice) AudioSource.PlayClipAtPoint(kaiVoice, kai.position + Vector3.up * 1.5f, .8f);
                PrisonDialogue("Kai: Voss sent you? Good timing. They moved my data to the records room. We need it before we go.",
                    kaiVoice ? kaiVoice.length : 5f);
                var motion = kai.GetComponent<PenalColonyActor>();
                if (motion) motion.SetLocomotion(2.5f);
                Vector3 outside = new Vector3(0, -4, 46.8f);
                Vector3 threshold = new Vector3(0, -4, 48.5f);
                while ((kai.position - outside).sqrMagnitude > .002f)
                {
                    Vector3 point = kai.position.z > 48.52f ? threshold : outside;
                    Vector3 delta = point - kai.position;
                    if (delta.sqrMagnitude > .001f) kai.rotation = Quaternion.LookRotation(delta);
                    kai.position = Vector3.MoveTowards(kai.position, point, 2.5f * Time.unscaledDeltaTime);
                    yield return null;
                }
                if (motion) motion.Hold();
                kai.rotation = Quaternion.LookRotation(new Vector3(1.48f, kai.position.y, 46.75f) - kai.position);
                yield return new WaitForSecondsRealtime(kaiVoice ? Mathf.Max(.15f, kaiVoice.length - 1.8f) : 1f);
                PrisonDialogue("Kai: Thanks for coming back for me, Maximus. Let's get out of here.");
                yield return new WaitForSecondsRealtime(2.55f);
                BeginPrisonEvacuation();
            }
            finally
            {
                if (hands) Destroy(hands.gameObject);
                if (kai && kai.TryGetComponent<PenalColonyActor>(out var motion)) motion.Hold();
                Destroy(eye.gameObject);
                Destroy(scanner.gameObject);
                view.SetLocalPositionAndRotation(savedPosition, savedRotation);
                if (weapons.WeaponCamera) weapons.WeaponCamera.enabled = weaponView;
                Cursor.lockState = cursor;
                Cursor.visible = cursorVisible;
                weapons.enabled = weaponInput;
                player.enabled = true;
                scanning = false;
            }
        }

        void BeginPrisonEvacuation()
        {
            if (extractionReady) return;
            extractionReady = true;
            foreach (var gate in prisonCellGates) OpenPrisonGate(gate);
            foreach (var entry in detainees)
                if (entry.Actor) StartCoroutine(EvacuatePrisoner(entry.Actor, false));
            if (kai) StartCoroutine(EvacuatePrisoner(kai, true));

            extractionMaxime = PrisonObject("Maxime · extraction", prisonObjects, new Vector3(5.2f, 0, -23.15f));
            extractionMaxime.rotation = Quaternion.LookRotation(Vector3.forward);
            if (prisonCast && prisonCast.Mara)
            {
                var model = Instantiate(prisonCast.Mara, extractionMaxime, false);
                PreparePrisonFilmModel(model);
                var rig = model.GetComponentInChildren<Animator>();
                if (rig && rig.isHuman)
                    extractionMaxime.gameObject.AddComponent<PenalColonyActor>().Bind(rig,
                        prisonCast.CivilianIdle, prisonCast.CivilianWalk, prisonCast.Footstep);
            }
            rescueDock = BuildRescueDock();
            PrisonDialogue("Maxime: I've opened the other cells. Bring everyone back to the dock.", 5f);
        }

        IEnumerator EvacuatePrisoner(Transform actor, bool isKai)
        {
            yield return new WaitForSeconds(.65f);
            var route = new List<Vector3>();
            var start = actor.position;
            if (isKai)
            {
                route.Add(new Vector3(0, -4, 33.25f));
                route.Add(new Vector3(0, -4, 32.2f));
                route.Add(new Vector3(0, 0, 19));
            }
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
            route.Add(new Vector3(.20f, 0, -5.9f));
            route.Add(new Vector3(5.48f, 0, -8.15f));
            route.Add(new Vector3(5.48f, 0, -21.2f));
            var index = isKai ? detainees.Count : detainees.FindIndex(entry => entry.Actor == actor);
            route.Add(new Vector3(4.65f + (index % 2) * 1.1f, 0, -23.8f - (index / 2) * .68f));
            yield return MovePrisonActor(actor, route, isKai ? 4.65f : 4.4f);
            if (actor) evacuees.Add(actor);
        }

        static IEnumerator MovePrisonActor(Transform actor, IEnumerable<Vector3> waypoints, float speed)
        {
            var motion = actor ? actor.GetComponent<PenalColonyActor>() : null;
            if (motion) motion.SetLocomotion(speed);
            foreach (var target in waypoints)
            {
                while (actor && (actor.position - target).sqrMagnitude > .002f)
                {
                    Vector3 flat = Vector3.ProjectOnPlane(target - actor.position, Vector3.up);
                    if (flat.sqrMagnitude > .001f)
                        actor.rotation = Quaternion.RotateTowards(actor.rotation, Quaternion.LookRotation(flat),
                            580f * Time.deltaTime);
                    actor.position = Vector3.MoveTowards(actor.position, target, speed * Time.deltaTime);
                    yield return null;
                }
            }
            if (motion) motion.Hold();
        }

        IEnumerator PlayPrisonDeparture()
        {
            extractionShot = true;
            scanning = true;
            var view = player.PlayerCamera.transform;
            var oldPosition = view.localPosition;
            var oldRotation = view.localRotation;
            var oldCursor = Cursor.lockState;
            bool oldVisible = Cursor.visible;
            bool oldWeapon = weapons.enabled;
            bool oldWeaponView = weapons.WeaponCamera && weapons.WeaponCamera.enabled;
            Transform exterior = null;
            var boardingShutter = rescueDock;
            var pilotAsset = InvasionTransportAsset.LoadTandem();
            var boardMaximus = PrisonObject("Maximus · extraction", boardingShutter, Vector3.zero);
            boardMaximus.position = new Vector3(6f, 0, -24.8f);
            if (pilotAsset && pilotAsset.MountedPlayerAvatar)
            {
                var model = Instantiate(pilotAsset.MountedPlayerAvatar, boardMaximus, false);
                PreparePrisonFilmModel(model);
                var rig = model.GetComponentInChildren<Animator>();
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
                PrisonDialogue("Maxime: That's everyone. Get aboard.", 3f);
                boardingRemaining = 0;
                for (int i = 0; i < evacuees.Count; i++)
                    QueueRescueBoarding(evacuees[i], i, i * .24f);
                QueueRescueBoarding(extractionMaxime, evacuees.Count, 1.35f);
                QueueRescueBoarding(boardMaximus, evacuees.Count + 1, 1.6f);

                yield return PrisonArrivalShot(view, new Vector3(8.9f, 2.4f, -23.8f), new Vector3(7.5f, 2.3f, -27.15f),
                    RescueHatch + new Vector3(1.35f, 1.4f, -.75f), 3.6f);
                if (!skipArrival)
                {
                    var exteriorHull = boardingShutter.Find("Rescue ship exterior");
                    if (exteriorHull) exteriorHull.gameObject.SetActive(false);
                    Vector3 inside = RescueHatch + new Vector3(1.0f, 1.67f, -5.8f);
                    view.SetPositionAndRotation(inside, Quaternion.LookRotation(RescueHatch + Vector3.up * 1.3f - inside));
                    while (boardingRemaining > 0 && !skipArrival)
                    {
                        if (PrisonSkipPressed()) skipArrival = true;
                        yield return null;
                    }
                    if (!skipArrival)
                        yield return PrisonArrivalShot(view, inside, inside + new Vector3(-.2f, .05f, -.45f),
                            RescueHatch + new Vector3(.25f, 1.25f, -2.35f), 1.25f);
                }
                if (!skipArrival)
                {
                    exterior = PrisonObject("Carrier departure set", prisonObjects, new Vector3(0, 145, -245));
                    LightPrisonExterior(exterior);
                    var hull = Resources.Load<GameObject>("WorldAdditions/invasion-orbital-carrier");
                    if (hull)
                    {
                        var prisonHull = Instantiate(hull, exterior, false);
                        PreparePrisonFilmModel(prisonHull);
                        prisonHull.transform.localPosition = new Vector3(35f, 5f, 78f);
                        var rescueShip = Instantiate(hull, exterior, false);
                        rescueShip.name = "Maximus's rescue carrier";
                        PreparePrisonFilmModel(rescueShip);
                        rescueShip.transform.localScale *= .72f;
                        rescueShip.transform.localPosition = new Vector3(-46f, -8f, 24f);
                        PrisonDialogue("Kai: We're clear. Everyone made it aboard.", 4.1f);
                        Vector3 focus = exterior.position + new Vector3(-42f, -3f, -25f);
                        yield return PrisonArrivalShot(view, exterior.position + new Vector3(-118f, 47f, -81f),
                            exterior.position + new Vector3(-105f, 36f, -104f), focus, 4.2f, rescueShip.transform,
                            exterior.position + new Vector3(-67f, -5f, -86f));
                    }
                }
                extractionComplete = true;
                PrisonNote("Orbital Prison extraction complete.");
            }
            finally
            {
                foreach (var survivor in evacuees)
                    if (survivor) survivor.gameObject.SetActive(false);
                if (extractionMaxime) extractionMaxime.gameObject.SetActive(false);
                if (boardingShutter) Destroy(boardingShutter.gameObject);
                if (exterior) Destroy(exterior.gameObject);
                view.SetLocalPositionAndRotation(oldPosition, oldRotation);
                Cursor.lockState = oldCursor;
                Cursor.visible = oldVisible;
                if (weapons.WeaponCamera) weapons.WeaponCamera.enabled = oldWeaponView;
                weapons.enabled = oldWeapon;
                player.enabled = true;
                scanning = false;
                extractionShot = false;
            }
        }

        bool TryStartPrisonDeparture()
        {
            if (!extractionReady || extractionShot || !rescueDock || !player || player.IsDead) return false;
            Vector3 at = player.transform.position;
            if (Mathf.Abs(at.x) > 11.6f || Mathf.Abs(at.y) > 2f || at.z > -18.5f || at.z < -32.1f)
                return false;
            if (detainees.Exists(entry => entry.Actor && !evacuees.Contains(entry.Actor)) ||
                (kai && !evacuees.Contains(kai))) return false;
            StartCoroutine(PlayPrisonDeparture());
            return true;
        }

        Transform BuildRescueDock()
        {
            var dock = PrisonObject("Docked rescue ship and boarding tunnel", prisonObjects, RescueHatch);
            var shuttle = Resources.Load<GameObject>("WorldAdditions/xr7-shuttle-visual");
            if (shuttle)
            {
                var hull = Instantiate(shuttle, dock, false);
                hull.name = "Rescue ship exterior";
                PreparePrisonFilmModel(hull);
                hull.transform.localRotation = Quaternion.Euler(0, 180f, 0);
                var renderers = hull.GetComponentsInChildren<Renderer>();
                Vector3 centerOffset = Vector3.zero;
                float hullDepth = 10f;
                if (renderers.Length > 0)
                {
                    Bounds bounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                    float scale = Mathf.Min(12f / Mathf.Max(.1f, bounds.size.x), 21f / Mathf.Max(.1f, bounds.size.z));
                    centerOffset = (bounds.center - hull.transform.position) * scale;
                    hullDepth = bounds.size.z * scale;
                    hull.transform.localScale *= scale;
                }
                hull.transform.localPosition = new Vector3(0, -.2f, -hullDepth * .5f - 2.25f) - centerOffset;
            }

            // The tunnel crosses the bay safety plane, then ends on an illuminated transport deck.
            PrisonShape(dock, "Boarding ramp", PrimitiveType.Cube, new Vector3(0, -.09f, -2.85f),
                new Vector3(2.44f, .16f, 6.1f), bars);
            PrisonShape(dock, "Tunnel roof", PrimitiveType.Cube, new Vector3(0, 2.97f, -3.1f),
                new Vector3(2.7f, .18f, 6.2f), bars);
            foreach (float side in new[] { -1f, 1f })
            {
                PrisonShape(dock, "Hatch jamb", PrimitiveType.Cube, new Vector3(side * 1.28f, 1.47f, 0),
                    new Vector3(.23f, 2.94f, .44f), bars);
                PrisonShape(dock, "Tunnel hull", PrimitiveType.Cube, new Vector3(side * 1.29f, 1.46f, -3.22f),
                    new Vector3(.14f, 2.94f, 6.1f), bars);
                PrisonShape(dock, "Ramp edge light", PrimitiveType.Cube, new Vector3(side * 1.07f, .025f, -1.02f),
                    new Vector3(.045f, .034f, 2f), safe);
            }
            PrisonShape(dock, "Rescue hatch lamp", PrimitiveType.Cube, new Vector3(0, 2.87f, .2f),
                new Vector3(2.35f, .10f, .27f), safe);
            var light = PrisonObject("Boarding light", dock, new Vector3(0, 2.53f, -1.7f)).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(.69f, .89f, 1f);
            light.range = 6.0f;
            light.intensity = 8.0f;
            return dock;
        }

        void QueueRescueBoarding(Transform actor, int index, float delay)
        {
            if (!actor) return;
            boardingRemaining++;
            StartCoroutine(BoardPrisonCarrier(actor, index, delay));
        }

        IEnumerator BoardPrisonCarrier(Transform actor, int index, float delay)
        {
            try
            {
                yield return new WaitForSecondsRealtime(delay);
                if (!actor || !extractionShot || extractionComplete) yield break;
                float side = index % 2 == 0 ? -.46f : .46f;
                yield return MovePrisonActor(actor, new[]
                {
                    RescueHatch + new Vector3(side, 0, 2.05f),
                    RescueHatch + new Vector3(side, 0, -.55f),
                    RescueHatch + new Vector3(side * 1.8f, 0, -2.6f - (index / 2) * .52f)
                }, 4.65f);
            }
            finally { boardingRemaining--; }
        }

        static void LightPrisonExterior(Transform stage)
        {
            var key = PrisonObject("Orbital sunlight", stage, Vector3.zero).gameObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(.70f, .83f, 1f);
            key.intensity = 1.8f;
            key.transform.rotation = Quaternion.Euler(38f, -35f, 0);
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
                if (rig.isHuman) ResortHumanMotion.FitStandingRig(rig, model.transform);
                if (isKai) root.gameObject.AddComponent<ShadowsGroundedVisual>().Bind(model.transform);
                else StartCoroutine(GroundPrisonDetainee(root, model.transform));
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

            foreach (var rig in model.GetComponentsInChildren<Animator>(true))
            {
                if (!rig.isHuman || !prisonCast) continue;
                var idle = guard ? prisonCast.GuardIdle : prisonCast.CivilianIdle;
                var walk = guard ? prisonCast.GuardWalk : prisonCast.CivilianWalk;
                if (idle && walk) root.gameObject.AddComponent<PenalColonyActor>().Bind(rig, idle, walk, guard ? prisonCast.Footstep : null);
                break;
            }
            return root;
        }

        static IEnumerator GroundPrisonDetainee(Transform root, Transform visual)
        {
            // Sample the skinned pose after the idle graph has evaluated, including shoes.
            yield return null;
            yield return new WaitForEndOfFrame();
            if (!root || !visual) yield break;

            var sample = new Mesh { name = "Detainee grounding sample" };
            var points = new List<Vector3>();
            float lowest = float.PositiveInfinity;
            foreach (var renderer in visual.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!renderer.enabled || !renderer.sharedMesh) continue;
                renderer.BakeMesh(sample);
                sample.GetVertices(points);
                foreach (var point in points)
                    lowest = Mathf.Min(lowest, renderer.transform.TransformPoint(point).y);
            }
            Destroy(sample);
            if (!float.IsInfinity(lowest)) visual.position += Vector3.up * (root.position.y + .012f - lowest);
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
            return gate;
        }

        void OpenPrisonGate(Transform gate)
        {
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
                        sign.transform.SetPositionAndRotation(new Vector3(-4.81f, 2.16f, 3.1f), Quaternion.Euler(0, -90, 0));
                        sign.characterSize = .060f;
                        break;
                    case "INTAKE / 01":
                        sign.transform.position = new Vector3(0, 3.66f, -4.19f);
                        break;
                    case "DETENTION":
                        sign.transform.position = new Vector3(0, 3.54f, 7.81f);
                        break;
                    case "D.B. / ISOLATION":
                        sign.transform.position = new Vector3(-3.85f, -1.02f, 35.81f);
                        sign.characterSize = .057f;
                        break;
                    case "K-07 / ISOLATION":
                        sign.transform.position = new Vector3(0, -.62f, 47.61f);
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

        void PrisonNote(string message)
        {
            prisonNotice = message;
            noticeUntil = Time.unscaledTime + 4f;
        }

        void OnGUI()
        {
            if (!player) return;
            bool dialogue = Time.unscaledTime < overheadUntil;
            if (!dialogue && Time.unscaledTime >= noticeUntil) return;
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, fontSize = Mathf.Clamp(Screen.height / 48, 14, 26),
                fontStyle = FontStyle.Bold, wordWrap = true
            };
            GUI.Label(new Rect(Screen.width * .15f, Screen.height * .83f, Screen.width * .7f, 54), dialogue ? overheadDialogue : prisonNotice, style);
        }

        void DisposePrisonEncounters()
        {
            if (weapons) weapons.OnSwitchedToWeapon -= TrackPrisonWeapon;
            TrackPrisonWeapon(null);
            foreach (var material in prisonArmor.Values) Destroy(material);
            foreach (var material in new[] { bars, warning, safe, ceramic, stains, eyeWhite, eyeDark, posterPaper })
                if (material) Destroy(material);

            foreach (var avatar in prisonAvatars.Values)
                if (avatar) Destroy(avatar);
            foreach (var material in new[] { prisonTextDepth, cameraLens, turretStripe, tracerMaterial })
                if (material) Destroy(material);
        }
    }
}
