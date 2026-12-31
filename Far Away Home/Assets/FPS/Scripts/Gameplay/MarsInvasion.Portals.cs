using System;
using System.Collections.Generic;
using System.Linq;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        sealed class InvasionGate
        {
            internal string District;
            internal Transform Core, Ring;
            internal Health Health;
            internal bool Arrived, Closed;
        }

        readonly List<InvasionGate> gates = new(3);
        FAHHoverbike invasionBike;
        InvasionGate trackedGate;
        bool enteredInvasionBike;
        float nextGateCall, nextFollowPath;
        UnityEngine.AI.NavMeshPath mayFollowPath;
        Vector3 mayFollowPoint, portalCheckpoint;

        internal bool IsInvasionTransport(FAHHoverbike bike) => invasionBike == bike && phase == Phase.Portals ||
            ShadowsActive && shadowsStage == ShadowsStage.Travel && shadowsBike == bike;

        void BeginPortalCampaign()
        {
            EndMayCombatMotion();
            var transport = InvasionTransportAsset.LoadTandem();
            Vector3 road = SelectInvasionGround(battleStart + new Vector3(4f, 0f, -8f));
            if (transport)
            {
                invasionBike = Instantiate(transport, road + Vector3.up * transport.HoverHeight,
                    Quaternion.Euler(0f, 90f, 0f), group.transform);
                invasionBike.ConfigureInvasionBoarding(this, player.GetComponent<PlayerInputHandler>());
            }
            if (invasionBike && may)
                PlaceBrawler(may, SelectInvasionGround(road + new Vector3(-2.4f, 0f, 1.8f)), road);

            BuildGate("Logistics district", new Vector3(1110f, -5.9f, -108f));
            BuildGate("Meridian Commons", CityDistrictAmenities.MeridianCommonsPosition);
            BuildGate("Shore approach", new Vector3(1255f, -5.7f, -111f));
            SetPhase(Phase.Portals);
            Speak(null, "Maxime", invasionBike
                ? "Follow the breach beacon. Give me a clear shot from the side, or dismount and shoot the core."
                : "Follow the breach beacon on foot. Shoot each core, then clear the troops around it.", true);
        }

        Vector3 SelectInvasionGround(Vector3 desired)
        {
            if (CityStreet.OpenPoint(desired, out var point)) return point;
            for (int i = 1; i < 55; i++)
            {
                float angle = i * 2.399963f;
                float radius = 1.5f * Mathf.Sqrt(i);
                Vector3 nearby = desired + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (CityStreet.OpenPoint(nearby, out point)) return point;
            }
            return Ground(desired);
        }

        void BuildGate(string district, Vector3 desired)
        {
            if (!TryFindGateSite(desired, 44f, out var position) && !TryFindGateSite(battleStart, 92f, out position))
            {
                Debug.LogWarning($"Invasion: No clear street placement for the {district} gate.", this);
                return;
            }
            var root = new GameObject("Earth breach gate · " + district).transform;
            root.SetParent(group.transform);
            root.position = position;
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Portal power core";
            core.transform.SetParent(root, false);
            core.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            core.transform.localScale = Vector3.one * 2.2f;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var energy = shader ? new Material(shader) : null;
            if (energy)
            {
                energy.color = new Color(1f, .22f, .09f);
                portalMaterials.Add(energy);
                core.GetComponent<Renderer>().sharedMaterial = energy;
            }
            var power = core.AddComponent<Health>();
            power.MaxHealth = 160f;
            power.Restore(power.MaxHealth);
            core.AddComponent<Damageable>();
            var ring = new GameObject("Breach containment rings").transform;
            ring.SetParent(core.transform, false);
            for (int i = 0; i < 3; i++)
            {
                var line = new GameObject("Breach arc").AddComponent<LineRenderer>();
                line.transform.SetParent(ring, false);
                line.transform.localRotation = Quaternion.Euler(i * 48f, i * 62f, 0f);
                if (energy) line.sharedMaterial = energy;
                line.loop = true;
                line.useWorldSpace = false;
                line.startWidth = line.endWidth = .085f;
                line.positionCount = 40;
                for (int j = 0; j < line.positionCount; j++)
                {
                    float a = j * Mathf.PI * 2f / line.positionCount;
                    line.SetPosition(j, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (1.03f + i * .11f));
                }
            }
            var beacon = new GameObject("Breach location beacon").AddComponent<LineRenderer>();
            beacon.transform.SetParent(core.transform, false);
            beacon.useWorldSpace = false;
            if (energy) beacon.sharedMaterial = energy;
            beacon.startWidth = .25f;
            beacon.endWidth = .07f;
            beacon.positionCount = 2;
            beacon.SetPosition(0, Vector3.up * 1.9f);
            beacon.SetPosition(1, Vector3.up * 8f);

            var gate = new InvasionGate { District = district, Core = core.transform, Ring = ring, Health = power };
            gates.Add(gate);
            power.OnDie += () => CloseGate(gate);
        }

        bool TryFindGateSite(Vector3 center, float radius, out Vector3 position)
        {
            for (int i = 0; i < 180; i++)
            {
                float distance = radius * Mathf.Sqrt(i / 179f);
                float angle = i * 2.399963f;
                var requested = center + new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
                if (!CityStreet.OpenPoint(requested, out var floor) ||
                    gates.Any(gate => (gate.Core.position - floor).sqrMagnitude < 30f * 30f) ||
                    Physics.CheckCapsule(floor + Vector3.up * 1.3f, floor + Vector3.up * 3.4f, 1.2f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    Physics.Raycast(floor + Vector3.up * 3.45f, Vector3.up, 16f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                // Require a walkable firing position with a clear shot to the core.
                for (int lane = 0; lane < 8; lane++)
                {
                    var approach = floor + Quaternion.Euler(0f, lane * 45f, 0f) * Vector3.forward * 6f;
                    if (!CityStreet.OpenPoint(approach, out var foot) ||
                        Physics.Linecast(foot + Vector3.up * 1.45f, floor + Vector3.up * 2.25f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    position = floor;
                    return true;
                }
            }
            position = default;
            return false;
        }

        readonly List<Material> portalMaterials = new();

        void CloseGate(InvasionGate gate)
        {
            if (gate.Closed) return;
            gate.Closed = true;
            DeployGateSquad(gate);
            Vector3 away = Vector3.ProjectOnPlane(InvasionGroundPosition - gate.Core.position, Vector3.up).normalized;
            if (away.sqrMagnitude < .5f) away = Vector3.back;
            portalCheckpoint = SelectInvasionGround(gate.Core.parent.position + away * 17f);
            PodImpact(gate.Core.position);
            gate.Core.gameObject.SetActive(false);
            int remaining = gates.Count(entry => !entry.Closed);
            Announce(remaining > 0 ? $"{gate.District} gate down · {remaining} remaining" : "All gates down · Clear remaining enemy squads");
            if (remaining == 0)
                Speak(null, "Maxime", "The gates are closed, but Earth gunships are still over the city. Clear the ground squads and get to the strip.", true);
        }

        void DeployGateSquad(InvasionGate gate)
        {
            if (gate.Arrived) return;
            gate.Arrived = true;
            var combined = new List<Combatant>(attackers.Length + 5);
            combined.AddRange(attackers.Where(enemy => enemy.Alive));
            for (int i = 0; i < 5; i++)
            {
                var position = gate.Core.parent.position + Quaternion.Euler(0f, i * 72f, 0f) * Vector3.forward * (7f + i * .8f);
                var enemy = SpawnEnemy($"{gate.District} assault infantry {i + 1}", soldierModel,
                    SelectInvasionGround(position), 70f + i * 3f, 1.78f);
                enemy.NextShot = Time.time + 1.2f + i * .24f;
                combined.Add(enemy);
            }
            attackers = combined.ToArray();
        }

        Vector3 InvasionGroundPosition => invasionBike && invasionBike.IsDriving ? invasionBike.transform.position : player.transform.position;
        int GatesRemaining => gates.Count(gate => !gate.Closed);

        bool PortalObjective(out Transform point, out string label)
        {
            point = null;
            label = null;
            bool nearGate = gates.Any(gate => !gate.Closed &&
                (gate.Core.position - InvasionGroundPosition).sqrMagnitude <= 67f * 67f);
            if (GatesRemaining > 0 && !nearGate && invasionBike && !enteredInvasionBike && !invasionBike.IsDriving)
            {
                point = invasionBike.transform;
                label = "Board the " + invasionBike.VehicleLabel + " with Maxime";
                return true;
            }
            if (trackedGate != null && !trackedGate.Closed && (!nearGate ||
                (trackedGate.Core.position - InvasionGroundPosition).sqrMagnitude <= 67f * 67f))
            {
                point = trackedGate.Core;
                label = "Destroy the portal core · " + trackedGate.District;
                return true;
            }
            var at = InvasionGroundPosition;
            InvasionGate nearest = null;
            float best = float.MaxValue;
            foreach (var gate in gates)
            {
                if (gate.Closed) continue;
                float range = (gate.Core.position - at).sqrMagnitude;
                if (range >= best) continue;
                nearest = gate;
                best = range;
            }
            if (nearest != null)
            {
                trackedGate = nearest;
                point = nearest.Core;
                label = "Destroy the portal core · " + nearest.District;
                return true;
            }
            var threat = ClosestAssaultTarget(at);
            if (threat == null) return false;
            point = threat.Body.transform;
            label = "Clear remaining Earth forces";
            return true;
        }

        void TickPortalCampaign()
        {
            if (player.IsDead) return;
            var at = InvasionGroundPosition;
            if (invasionBike && invasionBike.IsDriving) enteredInvasionBike = true;
            foreach (var gate in gates)
            {
                if (gate.Closed) continue;
                gate.Ring.Rotate(28f * Time.deltaTime, 42f * Time.deltaTime, 0f, Space.Self);
                if ((gate.Core.position - at).sqrMagnitude < 67f * 67f) DeployGateSquad(gate);
            }

            RaiseResidentAlarm();
            TickStreetBattle();
            if (!MayInPickup && may)
            {
                BeginMayCombatMotion();
                if (!FollowInvasionPlayer(at))
                {
                    TickMayFootwork();
                    Support(may, true);
                }
            }
            TickAttackers(may);
            if (GatesRemaining > 0 || attackers.Any(enemy => enemy.Alive))
            {
                if (invasionBike && invasionBike.IsDriving && Time.time >= nextGateCall &&
                    gates.Any(gate => !gate.Closed && (gate.Core.position - at).sqrMagnitude < 24f * 24f))
                {
                    nextGateCall = Time.time + 24f;
                    Announce("Give Maxime a clear shot from the side, or dismount and hit the core yourself.");
                }
                return;
            }
            if (invasionBike && invasionBike.IsDriving)
            {
                if (Time.time >= nextGateCall)
                {
                    nextGateCall = Time.time + 5f;
                    Announce("Pull over and dismount to continue to the airstrip.");
                }
                return;
            }
            Announce("City gates closed · " + SurvivorReport() + " · Board the interceptor");
            PreparePursuit();
        }

        bool FollowInvasionPlayer(Vector3 at)
        {
            if (!enteredInvasionBike || (at - may.position).sqrMagnitude < 6.2f * 6.2f) return false;
            if (Time.time >= nextFollowPath)
            {
                nextFollowPath = Time.time + .66f;
                mayFollowPath ??= new UnityEngine.AI.NavMeshPath();
                mayFollowPoint = at - (at - may.position).normalized * 2.6f;
                if (UnityEngine.AI.NavMesh.SamplePosition(may.position, out var start, 3f, UnityEngine.AI.NavMesh.AllAreas) &&
                    UnityEngine.AI.NavMesh.SamplePosition(mayFollowPoint, out var end, 3f, UnityEngine.AI.NavMesh.AllAreas) &&
                    UnityEngine.AI.NavMesh.CalculatePath(start.position, end.position, UnityEngine.AI.NavMesh.AllAreas, mayFollowPath) &&
                    mayFollowPath.corners.Length > 1)
                    mayFollowPoint = mayFollowPath.corners[1];
            }
            if (CityStreet.Step(may, mayFollowPoint, 4.8f * Time.deltaTime))
                mayCombatMotion?.Step(InvasionCombatMotion.Pose.Run);
            return true;
        }

        void ReleasePortalCampaign()
        {
            foreach (var material in portalMaterials) if (material) Destroy(material);
            portalMaterials.Clear();
        }
    }
}
