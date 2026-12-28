using System.Collections.Generic;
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
                Vector3 point = roof + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 22f + Vector3.up * 9f;
                if (!Physics.CheckSphere(point, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    !Physics.Linecast(point, roof + Vector3.up * 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    return point;
            }
            return new Vector3(roof.x, rooftopFlightFloor, roof.z - 22f);
        }

        // Returns true when every segment is cleared.
        bool TickHelicopter()
        {
            // Pause on death so the fight can't count as won; the game's death flow takes over.
            if (player.IsDead) return false;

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
                    foreach (var enemy in attackers) enemy.NextShot = Time.time + 2f;
                    HeliLine("Holding here. Take them out!");
                    break;
                case HeliStep.Fight:
                    heli.position = heliGoal + Vector3.up * (Mathf.Sin(Time.time * 1.6f) * .35f);
                    TickAttackers(null);
                    break;
            }
            heli.rotation = Quaternion.RotateTowards(heli.rotation, heliHeading, 60f * Time.deltaTime);
            may.SetPositionAndRotation(heliPilotSeat.position, heliPilotSeat.rotation);

            foreach (var enemy in attackers)
                if (enemy.Alive) return false;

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
            heli.position = Vector3.MoveTowards(heli.position, target, HeliSpeed * Time.deltaTime);
            return (heli.position - target).sqrMagnitude < .05f;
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
        }

        // Uses Resources/WorldAdditions/meridian-helicopter if you add one, else a block-out.
        void BuildHelicopter(Vector3 start)
        {
            heli = new GameObject("Maxime's helicopter").transform;
            heli.SetParent(group.transform, false);
            heli.position = start;

            var model = Resources.Load<GameObject>("WorldAdditions/meridian-helicopter");
            if (model)
            {
                var body = Instantiate(model, heli, false);
                foreach (var c in body.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            }
            else
            {
                HeliPart("Floor", heli, new Vector3(0f, -.1f, 0f), new Vector3(2.4f, .2f, 4f));
                HeliPart("Roof", heli, new Vector3(0f, 2.5f, 0f), new Vector3(2.4f, .2f, 4f));
                HeliPart("Right wall", heli, new Vector3(1.15f, 1.2f, 0f), new Vector3(.1f, 2.4f, 4f));
                HeliPart("Nose", heli, new Vector3(0f, .5f, 2.4f), new Vector3(2.2f, 1f, 1f));
                HeliPart("Tail", heli, new Vector3(0f, 1.3f, -4.2f), new Vector3(.5f, .5f, 4.4f));
            }
            heliRotor = new GameObject("Main rotor").transform;
            heliRotor.SetParent(heli, false);
            heliRotor.localPosition = Vector3.up * 3f;
            heliTailRotor = new GameObject("Tail rotor").transform;
            heliTailRotor.SetParent(heli, false);
            heliTailRotor.localPosition = new Vector3(.4f, 1.4f, -6.2f);
            if (!model)
            {
                HeliPart("Blade A", heliRotor, Vector3.zero, new Vector3(9f, .05f, .3f));
                HeliPart("Blade B", heliRotor, Vector3.zero, new Vector3(.3f, .05f, 9f));
                HeliPart("Tail blade", heliTailRotor, Vector3.zero, new Vector3(.05f, 1.6f, .15f));
            }

            heliGunnerSeat = new GameObject("Door gunner seat").transform;
            heliGunnerSeat.SetParent(heli, false);
            heliGunnerSeat.localPosition = new Vector3(-.75f, 0f, 0f);
            heliGunnerSeat.localRotation = Quaternion.Euler(0f, -90f, 0f);
            heliPilotSeat = new GameObject("Pilot seat").transform;
            heliPilotSeat.SetParent(heli, false);
            heliPilotSeat.localPosition = new Vector3(.45f, 0f, 1.4f);
        }

        static void HeliPart(string name, Transform parent, Vector3 position, Vector3 size)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
        }
    }
}
