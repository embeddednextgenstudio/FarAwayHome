using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierHangarService : MonoBehaviour
    {
        sealed class RepairStation
        {
            public Transform worker, hand, tool, upperArm, leftHip, rightHip;
            public Quaternion armRest, leftRest, rightRest;
            public LineRenderer beam;
            public Light glow;
            public AudioSource audio;
            public ParticleSystem sparks;
            public float nextSpark;
            public Vector3 workPoint, feet;
            public float phase;
        }

        readonly List<RepairStation> stations = new();
        Material steam, beamMaterial, sparkMaterial, toolMaterial;
        bool shuttleParked;
        Transform shuttleHull;
        Collider benchSurface;
        bool engineeringDuty;
        CarrierCrewDialogue crewDialogue;
        readonly List<MeshCollider> weldSurfaces = new();
        Bounds shuttleBounds;
        Unity.FPS.Gameplay.PlayerCharacterController visitor;
        RepairStation talkingTo;
        float dialogueUntil;
        int dialogueIndex;

        internal void Install(int renderLayer, Material pipeMaterial)
        {
            var soft = Shader.Find("FarAwayHome/Effects/Soft Flow");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (soft)
            {
                steam = new Material(soft);
                steam.SetFloat("_Steam", 1f);
                steam.SetFloat("_DestinationBlend", (float)BlendMode.OneMinusSrcAlpha);
                steam.SetColor("_Tint", new Color(.69f, .79f, .83f, .54f));
                foreach (int side in new[] { -1, 1 })
                {
                    AddPipe(new Vector3(side * 24.9f, 4.2f, -23f), side, renderLayer, pipeMaterial);
                    AddPipe(new Vector3(side * 24.9f, 4.2f, 20f), side, renderLayer, pipeMaterial);
                }
            }

            if (!unlit) return;
            toolMaterial = new Material(unlit) { color = new Color(.30f, .52f, .63f) };
            var arc = Shader.Find("FarAwayHome/Effects/Welding Arc");
            beamMaterial = arc ? new Material(arc) : new Material(unlit) { color = new Color(.35f, 1.8f, 2.8f) };
            if (soft)
            {
                sparkMaterial = new Material(soft);
                sparkMaterial.SetFloat("_Steam", 1f);
                sparkMaterial.SetColor("_Tint", new Color(2.4f, 1.18f, .34f, 1f));
            }

            var robot = Resources.Load<GameObject>("CarrierHangar/ServiceRobot");
            AddWorker(robot, "Starboard maintenance robot", new Vector3(9.7f, 0f, 7.3f),
                new Vector3(2.4f, 1.1f, 5.3f), 0f, renderLayer);
            AddWorker(robot, "Port maintenance robot", new Vector3(-9.1f, 0f, 1.1f),
                new Vector3(-2.2f, 1.0f, 2.6f), 1.8f, renderLayer);
            AddWorker(robot, "Aft maintenance robot", new Vector3(5.2f, 0f, -10.4f),
                new Vector3(1.7f, 1.1f, -4.7f), 3.2f, renderLayer);
            if (stations.Count > 0)
            {
                crewDialogue = gameObject.AddComponent<CarrierCrewDialogue>();
                crewDialogue.Install(stations.ConvertAll(station => station.worker).ToArray());
            }

        }

        internal void StartCrewVisit(FreeOrbitAsteroids shuttle, bool damage)
        {
            if (crewDialogue) crewDialogue.BeginVisit(shuttle, damage);
            else if (shuttle) shuttle.EndCarrierShieldService(false);
        }

        internal void InstallEngineering()
        {
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (!unlit) return;
            toolMaterial = new Material(unlit) { color = new Color(.30f, .52f, .63f) };
            var arc = Shader.Find("FarAwayHome/Effects/Welding Arc");
            beamMaterial = new Material(arc ? arc : unlit);
            foreach (Transform item in transform)
            {
                if (item.name != "Avionics rack" || item.localPosition.x < 1f) continue;
                benchSurface = item.GetComponentInChildren<Collider>();
                if (benchSurface) break;
            }
            if (!benchSurface) return;
            engineeringDuty = true;
            shuttleParked = true;
            var robot = Resources.Load<GameObject>("CarrierHangar/ServiceRobot");
            var point = transform.InverseTransformPoint(benchSurface.bounds.center);
            AddWorker(robot, "Engineering service robot", point + new Vector3(.3f, -point.y, 1.8f), point, 0f, 0);
        }

        internal void SetShuttleParked(bool parked, Transform hull)
        {
            shuttleParked = parked;
            if (!parked && crewDialogue) crewDialogue.EndVisit();
            foreach (var mesh in weldSurfaces)
            {
                if (!mesh) continue;
                mesh.enabled = false;
                Destroy(mesh.gameObject);
            }
            weldSurfaces.Clear();
            if (!parked || !hull) return;

            shuttleHull = hull;
            bool first = true;
            foreach (var filter in hull.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh || filter.name == "Soft ion exhaust" || !filter.TryGetComponent<Renderer>(out var visual) || !visual.enabled)
                    continue;
                if (first) { shuttleBounds = visual.bounds; first = false; }
                else shuttleBounds.Encapsulate(visual.bounds);
                var contact = new GameObject("Welding surface " + filter.name);
                contact.layer = 2;
                contact.transform.SetParent(filter.transform, false);
                var mesh = contact.AddComponent<MeshCollider>();
                mesh.sharedMesh = filter.sharedMesh;
                weldSurfaces.Add(mesh);
            }
            Physics.SyncTransforms();
        }

        bool TryWeld(Vector3 grip, Vector3 aim, out Vector3 point)
        {
            point = Vector3.zero;
            if (benchSurface)
            {
                if (!benchSurface.Raycast(new Ray(grip, (aim - grip).normalized), out var benchContact, 8f)) return false;
                point = benchContact.point;
                return true;
            }
            if (!shuttleHull || weldSurfaces.Count == 0) return false;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Vector3 target = attempt == 0 ? aim : shuttleBounds.center;
                var ray = new Ray(grip, (target - grip).normalized);
                float best = 30f;
                bool hitHull = false;
                foreach (var mesh in weldSurfaces)
                {
                    if (!mesh || !mesh.Raycast(ray, out var contact, best)) continue;
                    best = contact.distance;
                    point = contact.point;
                    hitHull = true;
                }
                if (hitHull) return true;
            }
            return false;
        }

        void AddPipe(Vector3 at, int side, int layer, Material metal)
        {
            var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stand.name = "Pressure return pipe";
            stand.layer = layer;
            stand.transform.SetParent(transform, false);
            stand.transform.localPosition = at - Vector3.up * 1.45f;
            var feed = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            feed.name = "Wall feed and mounting flange";
            feed.layer = layer;
            feed.transform.SetParent(transform, false);
            feed.transform.SetLocalPositionAndRotation(at + Vector3.right * (side * 1.05f), Quaternion.Euler(0, 0, 90f));
            feed.transform.localScale = new Vector3(.69f, 1.28f, .69f);
            feed.GetComponent<Renderer>().sharedMaterial = metal;
            feed.GetComponent<Collider>().enabled = false;
            stand.transform.localScale = new Vector3(.82f, 1.45f, .82f);
            stand.GetComponent<Renderer>().sharedMaterial = metal;
            stand.GetComponent<Collider>().enabled = false;

            var nozzle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            nozzle.name = "Steam outlet";
            nozzle.layer = layer;
            nozzle.transform.SetParent(transform, false);
            nozzle.transform.SetLocalPositionAndRotation(at + Vector3.left * (side * .42f),
                Quaternion.Euler(0, 0, 90f));
            nozzle.transform.localScale = new Vector3(1f, .54f, 1f);
            nozzle.GetComponent<Renderer>().sharedMaterial = metal;
            nozzle.GetComponent<Collider>().enabled = false;

            var source = new GameObject("Pressure relief steam");
            source.layer = layer;
            source.transform.SetParent(transform, false);
            Vector3 direction = new Vector3(-side, .42f, .15f).normalized;
            source.transform.SetLocalPositionAndRotation(at + Vector3.left * (side * .99f),
                Quaternion.LookRotation(direction));
            var vapour = source.AddComponent<ParticleSystem>();
            vapour.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = vapour.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(.4f, .91f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 63;
            var emission = vapour.emission;
            emission.rateOverTime = 16f;
            var shape = vapour.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = .17f;
            var size = vapour.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(2.4f, AnimationCurve.EaseInOut(0f, .28f, 1f, 1f));
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(.10f, 0), new GradientAlphaKey(.68f, .23f), new GradientAlphaKey(0f, 1) });
            var fade = vapour.colorOverLifetime;
            fade.enabled = true;
            fade.color = gradient;
            var renderer = vapour.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = steam;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
                { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV });
            vapour.Play();
        }

        void AddWorker(GameObject model, string name, Vector3 feet, Vector3 workPoint, float phase, int layer)
        {
            if (!model) return;
            var worker = new GameObject(name).transform;
            worker.SetParent(transform, false);
            var forward = workPoint - feet;
            forward.y = 0f;
            worker.SetLocalPositionAndRotation(feet, Quaternion.LookRotation(forward));
            var figure = Instantiate(model, worker, false);
            var renderers = figure.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Destroy(worker.gameObject); return; }
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                renderer.gameObject.layer = layer;
            }
            float scale = 1.8f / Mathf.Max(.1f, bounds.size.y);
            figure.transform.localScale *= scale;
            var origin = figure.transform.position;
            figure.transform.position -= (new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) - origin) * scale;

            Transform hand = null;
            var rig = figure.GetComponentInChildren<Animator>();
            if (rig && rig.avatar && rig.isHuman) hand = rig.GetBoneTransform(HumanBodyBones.RightHand);
            Transform upperArm = null, leftHip = null, rightHip = null;
            foreach (var joint in figure.GetComponentsInChildren<Transform>())
            {
                if (!hand && joint.name == "Hand0.R") hand = joint;
                if (joint.name == "Arm0.R") upperArm = joint;
                if (joint.name == "Leg0.L") leftHip = joint;
                if (joint.name == "Leg0.R") rightHip = joint;
            }
            var tool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tool.name = "Laser service wand";
            tool.layer = layer;
            tool.transform.SetParent(worker, false);
            tool.transform.localScale = new Vector3(.09f, .18f, .09f);
            tool.GetComponent<Renderer>().sharedMaterial = toolMaterial;
            tool.GetComponent<Collider>().enabled = false;
            var beam = new GameObject("Repair laser").AddComponent<LineRenderer>();
            beam.gameObject.layer = layer;
            beam.transform.SetParent(worker, false);
            beam.sharedMaterial = beamMaterial;
            beam.useWorldSpace = true;
            beam.startWidth = .089f;
            beam.endWidth = .045f;
            beam.shadowCastingMode = ShadowCastingMode.Off;
            beam.positionCount = 2;
            beam.enabled = false;
            var glow = new GameObject("Repair laser contact").AddComponent<Light>();
            glow.transform.SetParent(worker, false);
            glow.type = LightType.Point;
            glow.color = new Color(.17f, .8f, 1f);
            glow.range = 2.1f;
            glow.intensity = 4;
            glow.cullingMask = 1 << layer;
            glow.enabled = false;
            var audio = CarrierSound.Emitter(glow.gameObject, 21f);
            audio.clip = CarrierSound.Weld;
            audio.loop = true;
            audio.pitch = .92f + phase * .055f;
            audio.volume = .29f;
            var sparks = sparkMaterial ? CreateSparks(worker, layer) : null;
            stations.Add(new RepairStation { worker = worker, hand = hand, beam = beam, glow = glow, audio = audio, sparks = sparks,
                tool = tool.transform, workPoint = workPoint, feet = feet, phase = phase,
                upperArm = upperArm, leftHip = leftHip, rightHip = rightHip,
                armRest = upperArm ? upperArm.localRotation : Quaternion.identity,
                leftRest = leftHip ? leftHip.localRotation : Quaternion.identity,
                rightRest = rightHip ? rightHip.localRotation : Quaternion.identity });
        }

        ParticleSystem CreateSparks(Transform worker, int layer)
        {
            var obj = new GameObject("Weld contact sparks");
            obj.layer = layer;
            obj.transform.SetParent(worker, false);
            var system = obj.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.13f, .32f);
            main.startSize = new ParticleSystem.MinMaxCurve(.026f, .078f);
            main.gravityModifier = .54f;
            main.maxParticles = 50;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var renderer = obj.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = sparkMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.3f;
            renderer.velocityScale = .2f;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
                { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV });
            system.Play();
            return system;
        }

        void LateUpdate()
        {
            foreach (var station in stations)
            {
                float time = Time.time + station.phase * 4f;
                float cycle = Mathf.Repeat(time + 4f, 20f);
                float rest = Mathf.Min(Mathf.InverseLerp(4f, 8f, cycle), 1f - Mathf.InverseLerp(12f, 17f, cycle));
                var away = (station.feet - station.workPoint);
                away.y = 0f;
                away.Normalize();
                var foot = station.feet + away * (rest * (engineeringDuty ? 2.8f : 4.1f));
                bool walking = (station.worker.localPosition - foot).sqrMagnitude > .018f;
                station.worker.localPosition = Vector3.MoveTowards(station.worker.localPosition, foot, 1.28f * Time.deltaTime);
                var grip = station.hand ? station.hand.position : station.worker.TransformPoint(new Vector3(.25f, 1.08f, .46f));
                var desired = weldSurfaces.Count > 0 ? shuttleBounds.center + transform.TransformDirection(
                    new Vector3(Mathf.Sin(time * 1.6f) * .32f, Mathf.Sin(time * 2.1f) * .38f, Mathf.Cos(time * 1.3f) * 1.1f)) :
                    transform.TransformPoint(station.workPoint + (engineeringDuty ? new Vector3(.12f * Mathf.Sin(time*2f), .22f * Mathf.Sin(time*1.6f), 0f) : Vector3.zero));
                bool welding = shuttleParked && rest < .05f && Mathf.Repeat(time, 4.3f) < 2.65f;
                PoseRobot(station, desired, walking, welding, time);
                if (station.hand) grip = station.hand.position;
                var point = desired;
                welding = welding && TryWeld(grip, desired, out point);
                if (!welding) point = desired;
                station.beam.enabled = station.glow.enabled = welding;
                var direction = (point - grip).normalized;
                var facing = walking ? transform.TransformDirection(foot - station.worker.localPosition) :
                    welding ? point - station.worker.position :
                    rest > .7f ? transform.forward : desired - station.worker.position;
                facing.y = 0f;
                if (facing.sqrMagnitude > .03f)
                {
                    float tilt = rest > .7f ? 3f + Mathf.Sin(time * 2f) : Mathf.Sin(time * 9f) * 2.3f * (rest > .04f ? 1f : .25f);
                    var angle = Quaternion.LookRotation(facing) * Quaternion.Euler(tilt,0,0);
                    station.worker.rotation = Quaternion.RotateTowards(station.worker.rotation, angle, 150f * Time.deltaTime);
                }
                station.tool.SetPositionAndRotation(grip + direction * .11f,
                    Quaternion.FromToRotation(Vector3.up, direction));
                if (!welding)
                {
                    if (station.audio.isPlaying) station.audio.Stop();
                    continue;
                }
                if (!station.audio.isPlaying) station.audio.Play();
                if (station.sparks && time >= station.nextSpark)
                {
                    station.nextSpark = time + Random.Range(.048f, .10f);
                    for (int i = 0; i < 3; i++)
                    {
                        var spark = new ParticleSystem.EmitParams
                        {
                            position = point - direction * .055f,
                            velocity = -direction * Random.Range(1.3f, 3.6f) + Random.insideUnitSphere * 2.5f
                        };
                        station.sparks.Emit(spark, 1);
                    }
                }
                station.beam.SetPosition(0, grip + direction * .25f);
                station.beam.SetPosition(1, point);
                station.glow.transform.position = point;
                station.glow.intensity = 3.6f + Mathf.Sin(time * 38f) * 1.4f;
            }
        }

        static void PoseRobot(RepairStation station, Vector3 target, bool walking, bool welding, float time)
        {
            float stride = walking ? Mathf.Sin(time * 10f) * 17f : 0f;
            if (station.leftHip) station.leftHip.localRotation = station.leftRest * Quaternion.Euler(stride, 0f, 0f);
            if (station.rightHip) station.rightHip.localRotation = station.rightRest * Quaternion.Euler(-stride, 0f, 0f);
            if (!station.upperArm) return;
            station.upperArm.localRotation = station.armRest * Quaternion.Euler(-stride * .44f, 0f, 0f);
            if (!welding || !station.hand) return;
            var arm = station.upperArm;
            var reach = station.hand.position - arm.position;
            var desired = target - arm.position;
            if (reach.sqrMagnitude < .001f || desired.sqrMagnitude < .001f) return;
            var rotation = Quaternion.FromToRotation(reach, desired);
            arm.rotation = Quaternion.RotateTowards(Quaternion.identity, rotation, 48f) * arm.rotation;
        }

        void Update()
        {
            if (!visitor) visitor = FindAnyObjectByType<Unity.FPS.Gameplay.PlayerCharacterController>();
            talkingTo = null;
            if (!visitor || !shuttleParked || PhotoMode.IsActive || FieldTerminal.CapturesInput) return;
            float closest = 9f;
            foreach (var station in stations)
            {
                float distance = (visitor.transform.position - station.worker.position).sqrMagnitude;
                if (distance >= closest) continue;
                closest = distance;
                talkingTo = station;
            }
            if (talkingTo != null && (UnityEngine.InputSystem.Keyboard.current?.gKey.wasPressedThisFrame == true ||
                UnityEngine.InputSystem.Gamepad.current?.dpad.left.wasPressedThisFrame == true))
            {
                if (crewDialogue && crewDialogue.TryTalk()) return;
                dialogueIndex++;
                dialogueUntil = Time.unscaledTime + 5.2f;
            }
        }

        void OnGUI()
        {
            if (talkingTo == null) return;
            bool speaking = Time.unscaledTime < dialogueUntil;
            string line = (dialogueIndex % 4) switch
            {
                0 => "Docking left a hairline seam. The patch will hold through re-entry.",
                1 => "I'm checking the shuttle's heat shielding. The port side is already cleared.",
                2 => "Even robots take a break. My servos run cooler after a minute off duty.",
                _ => "Quiet shift so far. The crew keeps beating my lap time in the recreation room."
            };
            if (engineeringDuty && dialogueIndex % 4 == 1) line = "I am reseating the navigation power relay. Diagnostics are clear on the other racks.";
            ReadableGameText.DrawNotice(speaking ? "MAINTENANCE  ·  " + line : "G / D-pad Left · Talk to maintenance", .74f);
        }

        void OnDestroy()
        {
            if (steam) Destroy(steam);
            if (beamMaterial) Destroy(beamMaterial);
            if (sparkMaterial) Destroy(sparkMaterial);
            if (toolMaterial) Destroy(toolMaterial);
        }
    }
}
