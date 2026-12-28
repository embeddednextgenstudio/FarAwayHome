using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Mission 1 helicopter gunship: Maxime flies, Maximus shoots from the left door.
    internal sealed partial class MarsInvasion
    {
        enum HeliStep { Off, Climb, Cruise, Approach, Fight }

        const float HeliSpeed = 18f;
        HeliStep heliStep;
        Transform heli, heliRotor, heliTailRotor, heliGunnerSeat, heliPilotSeat;
        int heliSegment;
        Vector3 heliGoal;
        Quaternion heliHeading;
        Vector3 heliVelocity, heliLastVelocity, heliTilt;
        float heliYaw;
        readonly List<Object> heliAssets = new();

        bool BeginHelicopterAssault()
        {
            if (rooftopPositions.Count < 2 || !may || !player || player.IsDead) return false;
            BuildHelicopter(rooftopPositions[0] + new Vector3(-45f, 30f, 0f));
            if (!player.EnterPickupSeat(heliGunnerSeat, false))
            {
                Destroy(heli.gameObject);
                return false;
            }
            EndMayCombatMotion();
            heliPose = may.gameObject.AddComponent<HeliPilotPose>();
            MountTurret();
            mayLeapDuration = 0f;
            if (mayAI) mayAI.enabled = false;
            if (mayAgent) mayAgent.enabled = false;
            heliSegment = 0;
            attackers = System.Array.Empty<Combatant>();
            StartHeliSegment();
            HeliLine("Max, get on the door gun. I'll fly.");
            return true;
        }

        void StartHeliSegment()
        {
            Vector3 roof = rooftopPositions[heliSegment];
            heliGoal = FindHoverPoint(roof);
            Vector3 toRoof = Vector3.ProjectOnPlane(roof - heliGoal, Vector3.up).normalized;
            // Turn broadside so the open left door faces the target roof.
            heliHeading = Quaternion.LookRotation(Vector3.Cross(-toRoof, Vector3.up));

            var wave = new List<Combatant>();
            int count = 3 + heliSegment;
            for (int i = 0; i < count; i++)
            {
                Vector3 spot = roof + Quaternion.Euler(0f, i * 360f / count, 0f) * Vector3.forward * 2.5f;
                if (!TryRoofSurface(spot, out var ground) || Mathf.Abs(ground.y - roof.y) > .6f) ground = roof;
                var soldier = SpawnEnemy($"Earth roof gunner {heliSegment + 1}-{i + 1}", soldierModel, ground, 75f, 1.78f);
                soldier.Rooftop = true;
                MarkSoldier(soldier);
                wave.Add(soldier);
            }
            attackers = wave.ToArray();
            heliStep = HeliStep.Climb;
            Announce($"Rooftop {heliSegment + 1} of {rooftopPositions.Count}");
        }

        Vector3 FindHoverPoint(Vector3 roof)
        {
            for (int angle = 0; angle < 360; angle += 45)
            {
                Vector3 point = roof + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 18f + Vector3.up * 8f;
                if (!Physics.CheckSphere(point, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    !Physics.Linecast(point, roof + Vector3.up * 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    return point;
            }
            return new Vector3(roof.x, rooftopFlightFloor, roof.z - 18f);
        }

        // Returns true when every segment is cleared.
        bool TickHelicopter()
        {
            // Pause on death so the fight can't count as won; the game's death flow takes over.
            if (player.IsDead)
            {
                if (turretSounding) SetTurretSound(false);
                return false;
            }

            float spin = 1400f * Time.deltaTime;
            heliRotor.Rotate(0f, spin, 0f, Space.Self);
            heliTailRotor.Rotate(spin, 0f, 0f, Space.Self);

            Vector3 here = heli.position;
            float cruise = Mathf.Max(rooftopFlightFloor, heliGoal.y);
            switch (heliStep)
            {
                case HeliStep.Climb:
                    if (MoveHeli(new Vector3(here.x, cruise, here.z))) heliStep = HeliStep.Cruise;
                    break;
                case HeliStep.Cruise:
                    if (MoveHeli(new Vector3(heliGoal.x, cruise, heliGoal.z))) heliStep = HeliStep.Approach;
                    break;
                case HeliStep.Approach:
                    if (!MoveHeli(heliGoal)) break;
                    heliStep = HeliStep.Fight;
                    // Face straight out of the door at the soldiers.
                    player.transform.rotation = Quaternion.Euler(0f, heliGunnerSeat.eulerAngles.y, 0f);
                    foreach (var enemy in attackers) enemy.NextShot = Time.time + 2f;
                    HeliLine("Holding here. Take them out!");
                    break;
                case HeliStep.Fight:
                    Vector3 drift = new(Mathf.Sin(Time.time * .7f) * .4f, Mathf.Sin(Time.time * 1.6f) * .25f,
                        Mathf.Cos(Time.time * .5f) * .4f);
                    MoveHeli(heliGoal + drift);
                    TickAttackers(null);
                    break;
            }
            TiltHeli();
            TickTurret();
            may.SetPositionAndRotation(heliPilotSeat.position - heliPilotSeat.up * .42f, heliPilotSeat.rotation);

            bool anyAlive = false;
            foreach (var enemy in attackers)
            {
                if (enemy.Alive) anyAlive = true;
                else if (enemy.Body && enemy.Body.transform.Find("Target marker") is { } marker) Destroy(marker.gameObject);
            }
            if (anyAlive) return false;

            if (++heliSegment < rooftopPositions.Count)
            {
                HeliLine("Roof's clear. Moving to the next one.");
                StartHeliSegment();
                return false;
            }
            HeliLine("That's all of them. Setting down.");
            EndHelicopter();
            return true;
        }

        bool MoveHeli(Vector3 target)
        {
            heli.position = Vector3.SmoothDamp(heli.position, target, ref heliVelocity, 1.1f, HeliSpeed);
            return (heli.position - target).sqrMagnitude < 1f && heliVelocity.sqrMagnitude < 2f;
        }

        // Nose dips when speeding up, body banks into sideways movement, and yaw eases round.
        void TiltHeli()
        {
            float dt = Mathf.Max(Time.deltaTime, .0001f);
            Vector3 acceleration = (heliVelocity - heliLastVelocity) / dt;
            heliLastVelocity = heliVelocity;
            float wantedYaw = heliHeading.eulerAngles.y;
            Vector3 flat = Vector3.ProjectOnPlane(heliVelocity, Vector3.up);
            if (heliStep == HeliStep.Cruise && flat.sqrMagnitude > 16f) wantedYaw = Quaternion.LookRotation(flat).eulerAngles.y;
            heliYaw = Mathf.MoveTowardsAngle(heliYaw, wantedYaw, 50f * dt);

            var facing = Quaternion.Euler(0f, heliYaw, 0f);
            Vector3 local = Quaternion.Inverse(facing) * flat;
            Vector3 push = Quaternion.Inverse(facing) * acceleration;
            var wanted = new Vector3(Mathf.Clamp(local.z * .45f + push.z * .6f, -12f, 12f), 0f,
                Mathf.Clamp(-local.x * .5f - push.x * .8f, -12f, 12f));
            heliTilt = Vector3.Lerp(heliTilt, wanted, 1f - Mathf.Exp(-3f * dt));
            heli.rotation = facing * Quaternion.Euler(heliTilt.x, 0f, heliTilt.z);
        }

        void HeliLine(string line) => Speak(null, "Maxime", line, ally: true);

        bool HeliObjective(out Transform point, out string label)
        {
            point = rooftopBeacon;
            rooftopBeacon.position = rooftopPositions[Mathf.Min(heliSegment, rooftopPositions.Count - 1)];
            label = heliStep == HeliStep.Fight ? "Clear the rooftop from the door" : "Hold on while Maxime repositions";
            return point;
        }

        void EndHelicopter()
        {
            if (heliStep == HeliStep.Off) return;
            heliStep = HeliStep.Off;
            DismountTurret();
            if (heliPose) Destroy(heliPose);
            Vector3 roof = rooftopPositions[Mathf.Clamp(heliSegment, 0, rooftopPositions.Count - 1)];
            if (player) player.LeavePickupSeat(roof + Vector3.up * .1f);
            if (may)
            {
                Vector3 beside = roof + Vector3.right * 1.6f;
                may.position = TryRoofSurface(beside, out var ground) && Mathf.Abs(ground.y - roof.y) < .6f ? ground : roof;
                mayCoverAnchor = may.position;
                if (mayAgent) mayAgent.enabled = mayAgentEnabled;
                if (mayAI && mayAgent && mayAgent.isOnNavMesh) mayAI.enabled = mayAIEnabled;
            }
            if (heli) Destroy(heli.gameObject);
            foreach (var asset in heliAssets)
                if (asset) Destroy(asset);
            heliAssets.Clear();
        }

        // Uses Resources/WorldAdditions/meridian-helicopter if you add one, else a block-out.
        void BuildHelicopter(Vector3 start)
        {
            heli = new GameObject("Maxime's helicopter").transform;
            heli.SetParent(group.transform, false);
            heli.position = start;

            heliVelocity = heliLastVelocity = heliTilt = Vector3.zero;
            heliYaw = 0f;
            heliRotor = HeliNode("Main rotor", heli, new Vector3(0f, 3.25f, 0f));
            heliTailRotor = HeliNode("Tail rotor", heli, new Vector3(.3f, 1.9f, -7.2f));

            var model = Resources.Load<GameObject>("WorldAdditions/meridian-helicopter");
            if (model)
            {
                var body = Instantiate(model, heli, false);
                foreach (var c in body.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            }
            else BuildGunship();
            AddRotorSound();

            heliGunnerSeat = new GameObject("Door gunner seat").transform;
            heliGunnerSeat.SetParent(heli, false);
            heliGunnerSeat.localPosition = new Vector3(-1.05f, 0f, 0f);
            heliGunnerSeat.localRotation = Quaternion.Euler(0f, -90f, 0f);
            heliPilotSeat = new GameObject("Pilot seat").transform;
            heliPilotSeat.SetParent(heli, false);
            heliPilotSeat.localPosition = new Vector3(.45f, 0f, 2.1f);
        }

        void BuildGunship()
        {
            var paint = HeliMaterial(Color.white, .55f, .6f);
            ApplyHullTexture(paint);
            var glow = HeliMaterial(new Color(.1f, .8f, 1f), 0f, .5f);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(.1f, 1.6f, 2.2f));
            for (int side = -1; side <= 1; side += 2)
            {
                HeliShape(PrimitiveType.Cube, heli, new Vector3(side * 1.37f, .25f, -.2f), new Vector3(.03f, .05f, 3.2f), glow);
                HeliShape(PrimitiveType.Cube, heli, new Vector3(side * .4f, 1.75f, -4.7f), new Vector3(.03f, .05f, 3f), glow);
                HeliShape(PrimitiveType.Cylinder, heli, new Vector3(side * 2f, .25f, -1.58f), new Vector3(.34f, .03f, .34f), glow)
                    .localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            var dark = HeliMaterial(new Color(.04f, .045f, .05f), .5f, .3f);
            var glass = HeliMaterial(new Color(.03f, .12f, .17f), .9f, .95f);
            var accent = HeliMaterial(new Color(.75f, .3f, .08f), .4f, .5f);

            // Each section is (z, half width, half height, centre height).
            Loft("Cockpit glass", glass, false, new Vector4(4.3f, .08f, .08f, .7f), new Vector4(3.7f, .7f, .65f, .85f),
                new Vector4(2.8f, 1.15f, 1.15f, 1.15f), new Vector4(2f, 1.3f, 1.4f, 1.25f));
            Loft("Cabin", paint, true, new Vector4(2f, 1.3f, 1.4f, 1.25f), new Vector4(1f, 1.35f, 1.45f, 1.3f),
                new Vector4(-1.2f, 1.35f, 1.45f, 1.3f), new Vector4(-2f, 1.1f, 1.2f, 1.4f));
            Loft("Tail boom", paint, false, new Vector4(-2f, 1.1f, 1.2f, 1.4f), new Vector4(-3.2f, .45f, .5f, 1.75f),
                new Vector4(-7.2f, .18f, .2f, 1.9f));
            Loft("Engine housing", dark, false, new Vector4(1.3f, .1f, .1f, 2.75f), new Vector4(.6f, .75f, .4f, 2.8f),
                new Vector4(-1.4f, .65f, .38f, 2.75f), new Vector4(-2.4f, .1f, .1f, 2.4f));

            HeliShape(PrimitiveType.Cube, heli, new Vector3(0f, 2.7f, -7.3f), new Vector3(.12f, 1.7f, .7f), paint);
            HeliShape(PrimitiveType.Cube, heli, new Vector3(0f, 1.9f, -6.2f), new Vector3(2.4f, .08f, .55f), paint);
            HeliShape(PrimitiveType.Cube, heli, new Vector3(0f, 3.4f, -7.3f), new Vector3(.14f, .25f, .72f), accent);
            // Pilot seat for Maxime.
            HeliShape(PrimitiveType.Cube, heli, new Vector3(.45f, .45f, 2f), new Vector3(.55f, .12f, .5f), dark);
            HeliShape(PrimitiveType.Cube, heli, new Vector3(.45f, .9f, 1.72f), new Vector3(.55f, .9f, .1f), dark);
            HeliShape(PrimitiveType.Cylinder, heli, new Vector3(0f, 3.05f, 0f), new Vector3(.22f, .25f, .22f), dark);

            for (int side = -1; side <= 1; side += 2)
            {
                var skid = HeliShape(PrimitiveType.Capsule, heli, new Vector3(side * 1.35f, -.85f, .3f), new Vector3(.16f, 2.4f, .16f), dark);
                skid.localRotation = Quaternion.Euler(90f, 0f, 0f);
                for (int end = -1; end <= 1; end += 2)
                {
                    var strut = HeliShape(PrimitiveType.Cylinder, heli, new Vector3(side * 1.1f, -.45f, end * 1.2f), new Vector3(.11f, .48f, .11f), dark);
                    strut.localRotation = Quaternion.Euler(0f, 0f, side * 32f);
                }
                HeliShape(PrimitiveType.Cube, heli, new Vector3(side * 1.6f, .45f, -.9f), new Vector3(.9f, .1f, .6f), paint);
                var pod = HeliShape(PrimitiveType.Cylinder, heli, new Vector3(side * 2f, .25f, -.8f), new Vector3(.45f, .75f, .45f), dark);
                pod.localRotation = Quaternion.Euler(90f, 0f, 0f);
                HeliLamp(new Vector3(side * 2.05f, .5f, -.8f), side < 0 ? Color.red : Color.green, LightType.Point, 4f);
            }

            for (int i = 0; i < 4; i++)
            {
                var arm = HeliNode("Blade", heliRotor, Vector3.zero);
                arm.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
                HeliShape(PrimitiveType.Cube, arm, new Vector3(0f, 0f, 2.9f), new Vector3(.32f, .04f, 5.6f), dark);
                HeliShape(PrimitiveType.Cube, arm, new Vector3(0f, 0f, 5.85f), new Vector3(.33f, .045f, .3f), accent);
            }
            for (int i = 0; i < 2; i++)
            {
                var blade = HeliShape(PrimitiveType.Cube, heliTailRotor, Vector3.zero, new Vector3(.04f, 1.7f, .14f), dark);
                blade.localRotation = Quaternion.Euler(i * 90f, 0f, 0f);
            }
            HeliLamp(new Vector3(0f, -.2f, 3.4f), new Color(.85f, .93f, 1f), LightType.Spot, 45f);
            HeliLamp(new Vector3(0f, 2.2f, .5f), new Color(1f, .35f, .2f), LightType.Point, 3f);
        }

        // Smooth hull built from elliptical cross-sections, visible from inside and outside.
        void Loft(string name, Material material, bool openLeftDoor, params Vector4[] sections)
        {
            const int sides = 24;
            var points = new Vector3[sections.Length * (sides + 1)];
            for (int s = 0; s < sections.Length; s++)
            for (int i = 0; i <= sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Vector4 c = sections[s];
                points[s * (sides + 1) + i] = new Vector3(Mathf.Cos(angle) * c.y,
                    Mathf.Max(-.15f, c.w + Mathf.Sin(angle) * c.z), c.x);
            }
            var outer = new List<int>();
            for (int s = 0; s < sections.Length - 1; s++)
            for (int i = 0; i < sides; i++)
            {
                // Leave the left wall open for the door gunner.
                if (openLeftDoor && s == 1 && Mathf.Cos((i + .5f) * Mathf.PI * 2f / sides) < -.6f) continue;
                int a = s * (sides + 1) + i, b = a + sides + 1;
                outer.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            // A second set of vertices with reversed winding lights the inside correctly.
            var vertices = new List<Vector3>(points);
            vertices.AddRange(points);
            var triangles = new List<int>(outer);
            for (int i = 0; i < outer.Count; i += 3)
                triangles.AddRange(new[] { outer[i] + points.Length, outer[i + 2] + points.Length, outer[i + 1] + points.Length });

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            var uvs = new List<Vector2>(vertices.Count);
            for (int i = 0; i < vertices.Count; i++)
                uvs.Add(new Vector2(i % points.Length % (sides + 1) * 3f / sides, vertices[i].z / 2.5f));
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            heliAssets.Add(mesh);
            var part = HeliNode(name, heli, Vector3.zero).gameObject;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        Material HeliMaterial(Color color, float metallic, float smoothness)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            heliAssets.Add(material);
            return material;
        }

        static Transform HeliNode(string name, Transform parent, Vector3 position)
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            node.localPosition = position;
            return node;
        }

        static Transform HeliShape(PrimitiveType type, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(type);
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            part.GetComponent<Renderer>().sharedMaterial = material;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            return part.transform;
        }

        void HeliLamp(Vector3 position, Color color, LightType type, float range)
        {
            var node = HeliNode("Lamp", heli, position);
            node.localRotation = Quaternion.Euler(25f, 0f, 0f);
            var lamp = node.gameObject.AddComponent<Light>();
            lamp.type = type;
            lamp.color = color;
            lamp.range = range;
            lamp.intensity = type == LightType.Spot ? 40f : 3f;
            lamp.spotAngle = 45f;
        }

        // Synthesised blade thump plus turbine whine, so no audio file is needed.
        void AddRotorSound()
        {
            const int rate = 22050;
            var data = new float[rate];
            var random = new System.Random(7);
            float noise = 0f;
            for (int i = 0; i < rate; i++)
            {
                float t = i / (float)rate;
                float thump = Mathf.Pow(.5f + .5f * Mathf.Cos(2f * Mathf.PI * 18f * t), 6f);
                noise = Mathf.Lerp(noise, (float)random.NextDouble() * 2f - 1f, .12f);
                data[i] = thump * (noise * .9f + Mathf.Sin(2f * Mathf.PI * 72f * t) * .35f) +
                          Mathf.Sin(2f * Mathf.PI * 620f * t) * .03f;
            }
            var clip = AudioClip.Create("Rotor loop", rate, 1, rate, false);
            clip.SetData(data, 0);
            heliAssets.Add(clip);
            var source = heli.gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = .45f;
            source.spatialBlend = .6f;
            source.minDistance = 8f;
            source.Play();
        }
    }
}
