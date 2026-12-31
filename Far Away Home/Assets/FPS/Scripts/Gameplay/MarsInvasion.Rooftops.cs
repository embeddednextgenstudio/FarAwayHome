using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        sealed class Paratrooper
        {
            internal Combatant Soldier;
            internal Vector3 Start, Roof;
            internal Transform Canopy;
            internal float OpensAt;
        }

        readonly List<Paratrooper> rooftopDrops = new(6);
        readonly List<Vector3> rooftopPositions = new(3);
        Transform rooftopBeacon;
        Material parachuteFabric;
        bool rooftopStarted, rooftopJetsLaunched, rooftopSecured;
        float rooftopStartedAt, nextRoofAirSupport, nextRooftopComms, rooftopFinishAt, rooftopFlightFloor;
        int rooftopCommsIndex, rooftopUrgentIndex;
        bool rooftopVictorySpoken;
        Vector3 mayLeapFrom, mayLeapTo;
        float mayLeapStarted, mayLeapDuration;

        static readonly (string Key, string Speaker, string Caption)[] RooftopComms =
        {
            ("rooftop_comms_01", "Maximus", "We need to take them all out. This is bigger than I thought. They're here to take over Mars!"),
            ("rooftop_comms_02", "Maxime", "We'll do whatever it takes. We have no choice but to fight and defend our home."),
            ("rooftop_comms_03", "Maximus", "They're probably from Earth. What a damn mess. We can't afford to lose Meridian."),
            ("rooftop_comms_04", "Maximus", "Stay strong, Maxime. We're outnumbered, but we can make it if we stick together."),
            ("rooftop_comms_05", "Maxime", "Can't we have one day of peace? Why does it always come back to war?"),
            ("rooftop_comms_06", "Maximus", "Greed. Envy. We bring the worst of ourselves everywhere we go. Turns out leaving Earth didn't change that."),
            ("rooftop_comms_07", "Maxime", "What if we lose Meridian? They sent us to this goddamn planet to terraform it. Generations gave their lives to build a home here. Now the invaders are tearing it apart. How many times do we have to watch humans do this to each other?"),
            ("rooftop_comms_08", "Maximus", "Right now, we fight. Take out as many as you can. We'll talk when we're through this."),
            ("rooftop_comms_09", "Maxime", "Take cover! This is not a drill!"),
            ("rooftop_comms_10", "Maximus", "Damn right it isn't. Stay with me, Maxime. Don't give up."),
            ("rooftop_comms_11", "Maxime", "Shoot them down!"),
            ("rooftop_comms_12", "Maxime", "We can do this! Hell yeah!"),
        };

        bool BeginRooftopAssault()
        {
            if (!cityAssaultRoot || !FindAssaultRoofs()) return false;
            rooftopStarted = true;
            rooftopStartedAt = Time.time;
            rooftopFlightFloor = raidCenter.y + 42f;
            foreach (Vector3 roof in rooftopPositions) rooftopFlightFloor = Mathf.Max(rooftopFlightFloor, roof.y + 31f);
            foreach (Vector3 roof in rooftopPositions)
                PlaceCover(roof + Vector3.back * 2.8f, true, true);
            rooftopBeacon = Marker("Rooftop assault objective", rooftopPositions[0]);
            rooftopBeacon.SetParent(cityAssaultRoot, true);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader) parachuteFabric = new Material(shader) { color = new Color(.32f, .055f, .036f) };

            var soldiers = new Combatant[rooftopPositions.Count * 2];
            for (int i = 0; i < soldiers.Length; i++)
            {
                Vector3 roof = rooftopPositions[i / 2];
                Vector3 offset = Vector3.right * (i % 2 == 0 ? -1.6f : 1.6f);
                if (TryRoofSurface(roof + offset, out var spread) && Mathf.Abs(spread.y - roof.y) < .6f)
                    roof = spread;
                Vector3 entry = roof + new Vector3(-28f, 62f, (i % 2 == 0 ? -1f : 1f) * 13f);
                var soldier = SpawnEnemy($"Earth rooftop paratrooper {i + 1}", soldierModel, entry, 75f, 1.78f);
                soldier.Rooftop = true;
                soldier.Deploying = true;
                soldier.Body.SetActive(false);
                soldiers[i] = soldier;
                rooftopDrops.Add(new Paratrooper
                {
                    Soldier = soldier, Start = entry, Roof = roof, OpensAt = Time.time + .4f + i * .72f
                });
            }

            attackers = soldiers;
            Announce("Earth paratroopers inbound · Jetpack to the rooftops");
            return true;
        }

        bool FindAssaultRoofs()
        {
            rooftopPositions.Clear();
            var candidates = new List<Vector3>();
            for (int x = -24; x <= 174; x += 9)
            for (int z = -90; z <= 90; z += 9)
            {
                Vector3 sample = raidCenter + new Vector3(x, 0f, z);
                if (!TryRoofSurface(sample, out var roof) ||
                    !TryRoofSurface(sample + new Vector3(2f, 0f, 2f), out var edge) ||
                    Mathf.Abs(edge.y - roof.y) > .65f) continue;
                if (Physics.CheckCapsule(roof + Vector3.up * .55f, roof + Vector3.up * 1.65f,
                    .4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                candidates.Add(roof);
            }

            Vector3 from = raidCenter;
            for (int index = 0; index < 3; index++)
            {
                Vector3 choice = default;
                float best = float.PositiveInfinity;
                foreach (Vector3 candidate in candidates)
                {
                    Vector3 delta = candidate - from;
                    float horizontal = new Vector2(delta.x, delta.z).magnitude;
                    if ((index > 0 && (horizontal < 18f || horizontal > 66f || Mathf.Abs(delta.y) > 42f)) ||
                        (index == 0 && (horizontal > 90f || delta.y > 56f))) continue;
                    bool alreadySelected = rooftopPositions.Exists(previous =>
                        Vector3.ProjectOnPlane(previous - candidate, Vector3.up).sqrMagnitude < 19f * 19f);
                    if (alreadySelected) continue;
                    if (index > 0 && Mathf.Abs(delta.y) < 3f &&
                        TryRoofSurface(Vector3.Lerp(from, candidate, .5f), out var middle) &&
                        Mathf.Abs(middle.y - from.y) < 1.5f) continue;
                    float score = Mathf.Abs(horizontal - (index == 0 ? 20f : 39f)) + Mathf.Abs(delta.y) * .35f;
                    if (score >= best) continue;
                    best = score;
                    choice = candidate;
                }
                if (float.IsPositiveInfinity(best)) break;
                rooftopPositions.Add(choice);
                from = choice;
            }
            return rooftopPositions.Count >= 2;
        }

        bool TryRoofSurface(Vector3 sample, out Vector3 roof)
        {
            Vector3 above = new(sample.x, raidCenter.y + 110f, sample.z);
            if (Physics.Raycast(above, Vector3.down, out var hit, 105f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && hit.normal.y >= .8f && !hit.rigidbody &&
                !(hit.collider is TerrainCollider) && !hit.collider.GetComponentInParent<Damageable>())
            {
                roof = hit.point + Vector3.up * .055f;
                return true;
            }
            roof = default;
            return false;
        }

        void TickParatroopers()
        {
            foreach (var drop in rooftopDrops)
            {
                var soldier = drop.Soldier;
                if (!soldier.Deploying || !soldier.Alive || Time.time < drop.OpensAt) continue;
                if (!soldier.Body.activeSelf)
                {
                    soldier.Body.SetActive(true);
                    drop.Canopy = MakeParachute(soldier.Body.transform);
                }
                float descent = Mathf.Clamp01((Time.time - drop.OpensAt) / 5.2f);
                Vector3 drift = Vector3.forward * (Mathf.Sin(descent * Mathf.PI) * 3f);
                soldier.Body.transform.position = Vector3.Lerp(drop.Start, drop.Roof, descent) + drift;
                if (descent < 1f) continue;
                soldier.Deploying = false;
                soldier.NextShot = Time.time + .6f;
                if (drop.Canopy) Destroy(drop.Canopy.gameObject);
            }
        }

        Transform MakeParachute(Transform soldier)
        {
            var rig = new GameObject("Earth parafoil").transform;
            rig.SetParent(soldier, false);
            var fabric = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fabric.transform.SetParent(rig, false);
            fabric.transform.localPosition = Vector3.up * 4.65f;
            fabric.transform.localScale = new Vector3(7.7f, 1.25f, 4.3f);
            fabric.GetComponent<Collider>().enabled = false;
            if (parachuteFabric) fabric.GetComponent<Renderer>().sharedMaterial = parachuteFabric;
            for (int side = -1; side <= 1; side += 2)
            {
                var cord = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cord.GetComponent<Collider>().enabled = false;
                cord.transform.SetParent(rig, false);
                Vector3 bottom = new(side * .3f, 1.55f, 0f);
                Vector3 top = new(side * 3.2f, 4.54f, 0f);
                cord.transform.localPosition = (bottom + top) * .5f;
                cord.transform.localRotation = Quaternion.FromToRotation(Vector3.up, top - bottom);
                cord.transform.localScale = new Vector3(.04f, (top - bottom).magnitude * .5f, .04f);
                if (parachuteFabric) cord.GetComponent<Renderer>().sharedMaterial = parachuteFabric;
            }
            return rig;
        }

        bool TickRooftopAssault()
        {
            TickParatroopers();
            foreach (var drop in rooftopDrops)
                if (!drop.Soldier.Alive && drop.Canopy) Destroy(drop.Canopy.gameObject);

            bool bootsOnRoof = player.IsGrounded && TryRoofSurface(player.transform.position, out var roof) &&
                Mathf.Abs(player.transform.position.y - roof.y) < 1.65f;
            if (!rooftopJetsLaunched && ((bootsOnRoof && Time.time >= rooftopStartedAt + 5.5f) ||
                Time.time >= rooftopStartedAt + 23f))
            {
                rooftopJetsLaunched = true;
                var jet = Resources.Load<GameObject>("WorldAdditions/invasion-earth-gunship");
                if (!jet) jet = Resources.Load<GameObject>("WorldAdditions/invasion-earth-fighter");
                if (jet)
                    for (int i = 0; i < 3; i++) AddStreetVehicle(jet, true, i / 3f, rooftopWave: true);
                Announce("Earth jets diving on the rooftops · Use the Skybreaker");
            }

            TickRooftopComms();
            FollowMaximeAcrossRoofs();
            if (mayLeapDuration <= 0f)
            {
                if (NextRoofTrooper() != null) Support(may, true);
                SupportAgainstRoofJets();
            }
            TickAttackers(may);

            if (!rooftopJetsLaunched || NextRoofTrooper() != null ||
                streetVehicles.Exists(jet => jet.RooftopWave && jet.Body && jet.Body.gameObject.activeSelf)) return false;
            if (!rooftopSecured)
            {
                rooftopSecured = true;
                rooftopFinishAt = Time.time + 1.25f;
                Announce("Rooftops secured");
            }
            return Time.time >= rooftopFinishAt;
        }

        Combatant NextRoofTrooper()
        {
            Combatant closest = null;
            float best = float.PositiveInfinity;
            foreach (var drop in rooftopDrops)
            {
                if (!drop.Soldier.Alive) continue;
                float distance = (drop.Roof - player.transform.position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                closest = drop.Soldier;
            }
            return closest;
        }

        bool RooftopObjective(out Transform point, out string label)
        {
            point = rooftopBeacon;
            var troop = NextRoofTrooper();
            if (troop != null)
            {
                var drop = rooftopDrops.Find(candidate => candidate.Soldier == troop);
                rooftopBeacon.position = drop.Roof;
                label = "Jetpack to the rooftops · Clear Earth paratroopers";
                return true;
            }
            label = "Shoot down the rooftop strike jets";
            foreach (var jet in streetVehicles)
            {
                if (!jet.RooftopWave || !jet.Body || !jet.Body.gameObject.activeSelf) continue;
                point = jet.Body;
                return true;
            }
            label = "Hold the rooftops with Maxime";
            return point;
        }

        void FollowMaximeAcrossRoofs()
        {
            if (!may || MayInPickup) return;
            if (mayLeapDuration > 0f)
            {
                float t = Mathf.Clamp01((Time.time - mayLeapStarted) / mayLeapDuration);
                float height = Mathf.Max(mayLeapFrom.y, mayLeapTo.y) + 4f;
                Vector3 crossing = Vector3.Lerp(mayLeapFrom, mayLeapTo, Mathf.InverseLerp(.25f, .8f, t));
                crossing.y = t < .25f ? Mathf.Lerp(mayLeapFrom.y, height, t / .25f) :
                    Mathf.Lerp(height, mayLeapTo.y, Mathf.InverseLerp(.8f, 1f, t));
                may.position = crossing;
                if (t >= 1f)
                {
                    mayLeapDuration = 0f;
                    mayCoverAnchor = may.position;
                }
                return;
            }

            Vector3 playerFoot = player.transform.position;
            if (!player.IsGrounded || !TryRoofSurface(playerFoot, out var roof) ||
                Mathf.Abs(playerFoot.y - roof.y) > 1.65f || (roof - may.position).sqrMagnitude < 7f * 7f) return;
            Vector3 nearPlayer = roof - player.transform.forward * 2.7f;
            if (TryRoofSurface(nearPlayer, out var landing) && Mathf.Abs(landing.y - roof.y) < .75f)
                roof = landing;
            if (Physics.CheckCapsule(roof + Vector3.up * .55f, roof + Vector3.up * 1.6f,
                .28f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            float clearance = Mathf.Max(may.position.y, roof.y) + 5.2f;
            Vector3 aboveMay = new(may.position.x, clearance, may.position.z);
            Vector3 aboveRoof = new(roof.x, clearance, roof.z);
            if (!LineOfFire(may.position + Vector3.up * 1.2f, aboveMay, may, player.transform) ||
                !LineOfFire(aboveMay, aboveRoof, may, player.transform)) return;
            mayLeapFrom = may.position;
            mayLeapTo = roof;
            mayLeapStarted = Time.time;
            mayLeapDuration = Mathf.Clamp(Vector3.Distance(mayLeapFrom, roof) / 24f, .7f, 3.2f);
            Face(may, roof);
            mayCombatMotion?.Step(InvasionCombatMotion.Pose.Run);
        }

        void SupportAgainstRoofJets()
        {
            if (!may || Time.time < nextRoofAirSupport || !rooftopJetsLaunched) return;
            Vector3 muzzle = may.position + Vector3.up * 1.45f;
            nextRoofAirSupport = Time.time + .5f;
            foreach (var jet in streetVehicles)
            {
                if (!jet.RooftopWave || !jet.Body || !jet.Body.gameObject.activeSelf ||
                    (jet.Body.position - muzzle).sqrMagnitude > 145f * 145f ||
                    !LineOfFire(muzzle, jet.Body.position, may, jet.Body)) continue;
                Face(may, jet.Body.position);
                mayCombatMotion?.Fire();
                Beam(muzzle, jet.Body.position, true);
                jet.Body.GetComponent<Health>().TakeDamage(9f, may.gameObject);
                nextRoofAirSupport = Time.time + 2.25f;
                return;
            }
        }

        void TickRooftopComms()
        {
            float now = Time.unscaledTime;
            if (now < subtitleUntil || now < nextRooftopComms || FieldTerminal.CapturesInput || PhotoMode.IsActive) return;
            int cue;
            if (rooftopSecured && !rooftopVictorySpoken)
            {
                rooftopVictorySpoken = true;
                cue = 11;
            }
            else if (!rooftopStarted) return;
            else if (rooftopJetsLaunched && rooftopUrgentIndex < 3)
                cue = 8 + rooftopUrgentIndex++;
            else if (rooftopCommsIndex < 8)
                cue = rooftopCommsIndex++;
            else return;
            var line = RooftopComms[cue];
            var clip = Resources.Load<AudioClip>("InvasionDialogue/" + line.Key);
            Speak(null, line.Speaker, line.Caption, ally: line.Speaker == "Maxime", recordedTake: clip);
            nextRooftopComms = subtitleUntil + .6f;
        }
    }
}
