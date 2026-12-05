using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        const int OpeningInfantry = 6;
        const float CityEntryDistance = 70f;
        const float StreetAircraftLockRange = 300f;
        const float StreetAircraftLockDot = .9848f;

        internal static Transform AcquireStreetAircraft(GameObject owner)
        {
            var director = streetDirector;
            if (!director || director.phase != Phase.Battle || !director.cityAssaultRoot ||
                !director.player || owner != director.player.gameObject) return null;
            return director.FindStreetAircraftInSight();
        }

        Transform FindStreetAircraftInSight()
        {
            if (!player.PlayerCamera) return null;
            var view = player.PlayerCamera.transform;
            Transform target = null;
            float best = StreetAircraftLockDot;
            foreach (var vehicle in streetVehicles)
            {
                if (!vehicle.Aircraft || !vehicle.Body || !vehicle.Body.gameObject.activeInHierarchy) continue;
                Vector3 aim = vehicle.Body.position + Vector3.up * .5f;
                Vector3 delta = aim - view.position;
                if (delta.sqrMagnitude > StreetAircraftLockRange * StreetAircraftLockRange) continue;
                float alignment = Vector3.Dot(view.forward, delta.normalized);
                if (alignment <= best || !LineOfFire(view.position, aim, player.transform, vehicle.Body)) continue;
                target = vehicle.Body;
                best = alignment;
            }
            return target;
        }

        void DrawStreetRocketStatus()
        {
            if (!cityAssaultRoot || Event.current.type != EventType.Repaint ||
                !player.TryGetComponent<PlayerWeaponsManager>(out var weapons)) return;
            var equipped = weapons.GetActiveWeapon();
            if (!equipped || equipped.ProjectilePrefab is not ProjectileStandard rocket ||
                rocket.StreetAircraftTurnRate <= 0f) return;
            if (streetVehicles.All(vehicle => !vehicle.Aircraft || !vehicle.Body ||
                !vehicle.Body.gameObject.activeInHierarchy)) return;

            string status = equipped.GetCurrentAmmo() == 0 ? "SKYBREAKER  ·  CYCLING"
                : FindStreetAircraftInSight() ? "SKYBREAKER  ·  AIR TARGET LOCKED"
                : "SKYBREAKER  ·  AIM AT AN EARTH JET";
            ReadableGameText.DrawNotice(status, .28f);
        }
        static readonly Vector3[] StrikeDistricts =
        {
            new(1078f, -6f, -94f), new(1125f, -6f, -120f), new(1185f, -6f, -73f),
            new(1240f, -6f, -106f), new(1280f, -6f, -55f), new(1140f, -6f, -44f)
        };

        sealed class StreetVehicle
        {
            internal Transform Body;
            internal bool Aircraft, RooftopWave;
            internal float Offset, FireAt, SpawnedAt;
            internal int Pass = -1;
        }

        readonly List<StreetVehicle> streetVehicles = new(7);
        readonly Vector3[] skylineImpacts = new Vector3[StrikeDistricts.Length];
        Transform cityAssaultRoot;
        Vector3 assaultOverlook;
        Quaternion assaultHeading;
        bool approachingMeridian;
        int cityWave, strikeDistrict, cityJetsDown;
        float assaultStarted, nextSkylineImpact, earliestWave, waveDropStarted;
        readonly List<Transform> reinforcementPods = new(4);

        bool FindAssaultOverlook()
        {
            Vector3 skyline = new(1150f, 19f, -82f);
            float best = float.NegativeInfinity;
            foreach (float distance in new[] { 270f, 235f, 200f, 165f })
            foreach (float side in new[] { -95f, -42f, 0f, 42f, 95f })
            {
                Vector3 candidate = Opening + new Vector3(-distance, 0f, side);
                if (!TryAssaultGround(candidate, out var foot) ||
                    !TryAssaultGround(candidate + Vector3.forward * 3f, out var wing) ||
                    Mathf.Abs(wing.y - foot.y) > 2f) continue;
                if (Physics.CheckCapsule(foot + Vector3.up * .45f, foot + Vector3.up * 1.65f,
                    .36f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                Vector3 eye = foot + Vector3.up * 1.7f;
                Vector3 bearing = skyline - eye;
                float obstruction = Physics.Raycast(eye, bearing.normalized, out var hit, bearing.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.distance : bearing.magnitude;
                if (obstruction < distance * .62f) continue;
                float score = distance + foot.y * 3f + obstruction * .25f - Mathf.Abs(side) * .15f;
                if (score <= best) continue;
                best = score;
                assaultOverlook = foot;
            }
            if (float.IsNegativeInfinity(best)) return false;
            assaultHeading = Quaternion.LookRotation(Vector3.ProjectOnPlane(skyline - assaultOverlook, Vector3.up));
            return true;
        }

        static bool TryAssaultGround(Vector3 point, out Vector3 foot)
        {
            if (Physics.Raycast(point + Vector3.up * 85f, Vector3.down, out var hit, 195f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y >= .72f &&
                !hit.rigidbody && !hit.collider.GetComponentInParent<Damageable>())
            {
                foot = hit.point + Vector3.up * .045f;
                return true;
            }
            foot = point;
            return false;
        }

        void PrepareCityAssault()
        {
            if (chapter != FreeRoamSession.MissionChapter.FullMission &&
                chapter != FreeRoamSession.MissionChapter.StreetBattle) return;
            cityAssaultRoot = Marker("Glass Meridian combined assault", raidCenter);
            approachingMeridian = FindAssaultOverlook();
            if (approachingMeridian)
            {
                MovePlayer(assaultOverlook, assaultHeading);
                if (TryAssaultGround(assaultOverlook + Vector3.forward * 3f, out var wing))
                    may.SetPositionAndRotation(wing, assaultHeading);
            }

            var drone = Resources.Load<GameObject>("WorldAdditions/invasion-recon-drone");
            if (drone)
            {
                var bots = new Combatant[4];
                for (int i = 0; i < bots.Length; i++)
                {
                    Vector3 entry = SelectInvasionGround(raidCenter + new Vector3(12f + i * 3f, 0f, -12f + i * 7f));
                    bots[i] = SpawnEnemy($"Earth assault bot {i + 1}", drone, entry, 55f, 1.65f, robot: true);
                }
                attackers = attackers.Concat(bots).ToArray();
            }

            var jet = Resources.Load<GameObject>("WorldAdditions/invasion-earth-gunship");
            if (!jet) jet = Resources.Load<GameObject>("WorldAdditions/invasion-earth-fighter");
            var hovercraft = Resources.Load<GameObject>("WorldAdditions/free-cyberpunk-hovercar");
            if (jet)
                for (int i = 0; i < 4; i++) AddStreetVehicle(jet, true, i * .25f);
            if (hovercraft)
                for (int i = 0; i < 3; i++) AddStreetVehicle(hovercraft, false, i * .333f);

            for (int i = 0; i < skylineImpacts.Length; i++)
            {
                var point = StrikeDistricts[i];
                skylineImpacts[i] = Physics.Raycast(point + Vector3.up * 90f, Vector3.down, out var roof, 130f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? roof.point : point;
            }
            assaultStarted = Time.time;
            earliestWave = float.PositiveInfinity;
            nextSkylineImpact = 0f;
            strikeDistrict = cityWave = cityJetsDown = 0;
            TickCityAssault();
        }

        void AddStreetVehicle(GameObject prefab, bool aircraft, float offset, bool rooftopWave = false)
        {
            var root = new GameObject(aircraft ? "Earth strike jet" : "Earth attack hovercraft");
            root.transform.SetParent(cityAssaultRoot, false);
            var visual = Instantiate(prefab, root.transform, false);
            if (!aircraft) visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var body in visual.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.useGravity = false;
                body.detectCollisions = false;
            }
            if (!aircraft) AddHovercraftRider(root.transform);
            var hitbox = root.AddComponent<BoxCollider>();
            hitbox.center = Vector3.up * .5f;
            hitbox.size = aircraft ? new Vector3(7f, 3f, 7f) : new Vector3(3.2f, 2.2f, 5f);
            var health = root.AddComponent<Health>();
            health.MaxHealth = aircraft ? 44f : 88f;
            health.Restore(health.MaxHealth);
            root.AddComponent<Damageable>();
            health.OnDie += () =>
            {
                Vector3 point = root.transform.position;
                if (aircraft) cityJetsDown++;
                PlayEnemySound(shipExplosion ? shipExplosion : commanderDeath, point, .9f, .9f, surfaceRange: 175f);
                EmitFlightBlast(cityAssaultRoot, point, root.layer, aircraft ? 1.4f : .85f);
                root.SetActive(false);
            };
            AddShipEngine(root.transform, shipEngine, aircraft ? .28f : .18f);

            var vehicle = new StreetVehicle
            {
                Body = root.transform, Aircraft = aircraft, Offset = offset,
                RooftopWave = rooftopWave, SpawnedAt = Time.time
            };
            streetVehicles.Add(vehicle);
            if (rooftopWave) FlyStreetJet(vehicle, Time.time - assaultStarted);
        }

        void AddHovercraftRider(Transform craft)
        {
            if (!soldierModel) return;
            var rider = Instantiate(soldierModel, craft, false);
            rider.name = "Earth hovercraft gunner";
            rider.transform.localPosition = new Vector3(0f, .75f, -.55f);
            PenalColonyCampaign.UseUrpArmor(rider, infantryArmor);
            foreach (var collider in rider.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var body in rider.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.useGravity = false;
                body.detectCollisions = false;
            }
            var rig = rider.GetComponentInChildren<Animator>(true);
            if (!rig || !rig.isHuman) return;
            var seat = new GameObject("Earth hovercraft gunner seat").transform;
            seat.SetParent(craft, false);
            seat.localPosition = rider.transform.localPosition;
            new MountedVehicleCrew().ApplyPose(rig, rider.transform, new VehicleSeatPose
            {
                Seat = seat, Lean = 13f, LeftHand = new(-.30f, -.04f, .43f),
                RightHand = new(.29f, -.04f, .43f), LeftFoot = new(-.34f, -.64f, .12f),
                RightFoot = new(.34f, -.64f, .12f)
            });
        }

        void TickCityAssault()
        {
            if (!cityAssaultRoot) return;
            float time = Time.time - assaultStarted;
            if (Time.time >= nextSkylineImpact)
            {
                nextSkylineImpact = Time.time + (phase == Phase.Cutscene ? .95f : approachingMeridian ? 1.55f : 4.8f);
                int district = strikeDistrict++ % skylineImpacts.Length;
                // The opening barrage hits several districts even before the first aircraft comes into range.
                if (strikeDistrict <= skylineImpacts.Length || streetVehicles.Exists(v =>
                    v.Aircraft && v.Body && v.Body.gameObject.activeSelf))
                {
                    Vector3 target = skylineImpacts[district];
                    Vector3 entry = target + new Vector3(90f + (district % 3) * 55f, 160f, (district - 3) * 36f);
                    StartCoroutine(StreetStrike(entry, target, null, strikeDistrict <= skylineImpacts.Length));
                }
            }

            foreach (var vehicle in streetVehicles)
            {
                if (!vehicle.Body || !vehicle.Body.gameObject.activeSelf) continue;
                if (vehicle.Aircraft) FlyStreetJet(vehicle, time);
                else DriveStreetHovercraft(vehicle, time);
            }
        }

        void FlyStreetJet(StreetVehicle jet, float time)
        {
            float circuit = time / 23f + jet.Offset;
            float angle = circuit * Mathf.PI * 2f;
            float x = Mathf.Cos(angle);
            float z = Mathf.Sin(angle);
            Vector3 center = raidCenter + new Vector3(18f, 0f, 1f);
            Vector3 point = center + new Vector3(x * 145f, 23f + 42f * x * x, z * 39f);
            Vector3 course = new(-z * 145f, -84f * x * z, x * 39f);
            if (jet.RooftopWave)
            {
                float approach = Mathf.Clamp01((Time.time - jet.SpawnedAt - jet.Offset * 2f) / 4.5f);
                float aboveRoof = Mathf.Max(0f, rooftopFlightFloor - point.y);
                point += Vector3.up * (aboveRoof + 195f * (1f - approach)) +
                    new Vector3(75f, 0f, -44f) * (1f - approach);
                course += Vector3.down * (approach < 1f ? 130f : 0f);
            }
            jet.Body.SetPositionAndRotation(point, Quaternion.LookRotation(course) * Quaternion.Euler(0f, 0f, -19f));
            int pass = Mathf.FloorToInt(circuit * 2f);
            if (pass == jet.Pass || Mathf.Abs(x) > .27f || (jet.RooftopWave && Time.time < jet.SpawnedAt + 5.8f)) return;
            jet.Pass = pass;
            Vector3 target = skylineImpacts[(pass + Mathf.RoundToInt(jet.Offset * 4f)) % skylineImpacts.Length];
            if (phase == Phase.Battle && !approachingMeridian && !squadArrivalRoot && pass % 3 == 1)
            {
                var resident = NearestExposedResident(raidCenter, 65f);
                if (resident) target = resident.position;
            }
            StartCoroutine(StreetStrike(point + jet.Body.forward * 3.5f, target, jet.Body.gameObject, false));
        }

        IEnumerator StreetStrike(Vector3 start, Vector3 target, GameObject source, bool ignite)
        {
            var owner = cityAssaultRoot;
            if (!beamMaterial)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader) beamMaterial = new Material(shader);
            }
            LineRenderer streak = null;
            if (beamMaterial)
            {
                var effect = new GameObject("Incoming Earth strike");
                effect.transform.SetParent(owner, false);
                streak = effect.AddComponent<LineRenderer>();
                streak.sharedMaterial = beamMaterial;
                streak.startColor = new Color(1f, .31f, .075f, .20f);
                streak.endColor = new Color(1f, .81f, .34f, 1f);
                streak.startWidth = .16f;
                streak.endWidth = source ? .44f : 1.15f;
                streak.positionCount = 2;
            }

            float started = Time.time;
            float duration = Mathf.Clamp(Vector3.Distance(start, target) / 160f, .55f, 1.9f);
            while (owner && owner == cityAssaultRoot)
            {
                float progress = Mathf.Clamp01((Time.time - started) / duration);
                if (streak)
                {
                    streak.SetPosition(0, Vector3.Lerp(start, target, Mathf.Max(0f, progress - .26f)));
                    streak.SetPosition(1, Vector3.Lerp(start, target, progress));
                }
                if (progress >= 1f) break;
                yield return null;
            }

            if (streak) Destroy(streak.gameObject);
            if (owner && owner == cityAssaultRoot) StrikeCity(target, source, ignite);
        }

        void StrikeCity(Vector3 point, GameObject source, bool ignite)
        {
            EmitFlightBlast(cityAssaultRoot, point + Vector3.up, cityAssaultRoot.gameObject.layer,
                source ? 1.45f : 2.7f);
            if (ignite) Burn(point + Vector3.up * .2f, 4.2f, 14f, cityAssaultRoot);
            PlayEnemySound(shipExplosion ? shipExplosion : commanderDeath, point, .85f, .66f, surfaceRange: 425f);
            if (!source || phase != Phase.Battle || approachingMeridian || squadArrivalRoot) return;
            foreach (var pair in streetResidents)
            {
                var resident = pair.Key;
                var state = pair.Value;
                if (!resident || state.Lost || !state.Health || !resident.gameObject.activeInHierarchy ||
                    (resident.position - point).sqrMagnitude > 11f * 11f || CivilianEvacuation.IsSheltered(resident)) continue;
                state.Health.TakeDamage(38f, source);
                if (state.Health.CurrentHealth <= 0f) LoseResident(resident, state);
            }
            var officer = CitySecurityPatrol.ClosestAssaultOfficer(point, 11f);
            if (officer) officer.TakeDamage(38f, source);
        }

        Transform NearestExposedResident(Vector3 point, float range)
        {
            Transform best = null;
            float distance = range * range;
            foreach (var pair in streetResidents)
            {
                if (!pair.Key || !pair.Key.gameObject.activeInHierarchy || pair.Value.Lost ||
                    !pair.Value.Health || pair.Value.Health.CurrentHealth <= 0f ||
                    CivilianEvacuation.IsSheltered(pair.Key)) continue;
                float score = (pair.Key.position - point).sqrMagnitude;
                if (score >= distance) continue;
                best = pair.Key;
                distance = score;
            }
            return best;
        }

        void DriveStreetHovercraft(StreetVehicle craft, float time)
        {
            float angle = (time / 15f + craft.Offset) * Mathf.PI * 2f;
            Vector3 course = new(-Mathf.Sin(angle) * 28f, 0f, Mathf.Cos(angle) * 16f);
            Vector3 lane = raidCenter + new Vector3(7f + Mathf.Cos(angle) * 28f, 0f, Mathf.Sin(angle) * 16f);
            var previous = craft.Body.position;
            if (previous == raidCenter)
            {
                previous = SelectInvasionGround(lane) + Vector3.up * 1.1f;
                craft.Body.SetPositionAndRotation(previous, Quaternion.LookRotation(course));
            }
            if (TryAssaultGround(lane, out var road) && Mathf.Abs(road.y - raidCenter.y) < 3f)
            {
                Vector3 next = road + Vector3.up * 1.1f;
                next = Vector3.MoveTowards(previous, next, 20f * Time.deltaTime);
                Vector3 travel = next - previous;
                if (travel.sqrMagnitude < .0001f || !Physics.SphereCast(previous,
                    .63f, travel.normalized, out _, travel.magnitude, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                    craft.Body.SetPositionAndRotation(next, Quaternion.LookRotation(course));
            }
            if (Time.time < craft.FireAt || phase != Phase.Battle || approachingMeridian || squadArrivalRoot) return;
            craft.FireAt = Time.time + .22f;
            Vector3 muzzle = craft.Body.position + Vector3.up * 1f + craft.Body.forward * 2.7f;
            var officer = CitySecurityPatrol.ClosestAssaultOfficer(muzzle, 34f);
            var target = officer ? officer.transform : NearestExposedResident(muzzle, 32f);
            if (!target && (player.transform.position - muzzle).sqrMagnitude < 34f * 34f) target = player.transform;
            if (!target || !LineOfFire(muzzle, target.position + Vector3.up, craft.Body, target)) return;
            craft.FireAt = Time.time + 2.1f + craft.Offset;
            Beam(muzzle, target.position + Vector3.up, false, true);
            if (target == player.transform) playerHealth?.TakeDamage(18f, craft.Body.gameObject);
            else if (officer) officer.TakeDamage(24f, craft.Body.gameObject);
            else if (streetResidents.TryGetValue(target, out var resident))
            {
                resident.Health.TakeDamage(27f, craft.Body.gameObject);
                if (resident.Health.CurrentHealth <= 0f) LoseResident(target, resident);
            }
        }

        void TickAssaultApproach()
        {
            if (!approachingMeridian || !may) return;
            Vector3 toPlayer = Vector3.ProjectOnPlane(player.transform.position - may.position, Vector3.up);
            if (toPlayer.sqrMagnitude > 4f * 4f)
            {
                Vector3 next = may.position + toPlayer.normalized * Mathf.Min(toPlayer.magnitude - 3f, 6.5f * Time.deltaTime);
                if (CityStreet.LocalGround(may, next, .64f, .7f, out var foot))
                {
                    Face(may, player.transform.position);
                    may.position = foot;
                    mayCombatMotion?.Step(InvasionCombatMotion.Pose.Run);
                }
                else if (toPlayer.sqrMagnitude > 32f * 32f)
                {
                    Vector3 besidePlayer = player.transform.position - toPlayer.normalized * 4f;
                    if (CityStreet.OpenPoint(besidePlayer, out var clear))
                    {
                        may.position = clear;
                        Face(may, raidCenter);
                    }
                }
            }
            else Face(may, raidCenter);
        }

        void TickCityWaves()
        {
            if (!cityAssaultRoot) return;
            if (approachingMeridian)
            {
                if ((player.transform.position - raidCenter).sqrMagnitude > CityEntryDistance * CityEntryDistance) return;
                approachingMeridian = false;
                mayCoverAnchor = may.position;
                earliestWave = Time.time + 12f;
            }
            if (float.IsPositiveInfinity(earliestWave)) earliestWave = Time.time + 12f;
            if (Time.time < earliestWave || cityWave >= 2) return;

            int start = cityWave == 0 ? OpeningInfantry : 10;
            int end = cityWave == 0 ? Mathf.Min(10, attackers.Length) : attackers.Length;
            if (start >= end) { cityWave++; return; }
            if (reinforcementPods.Count == 0)
            {
                int active = attackers.Count(enemy => enemy.Alive && enemy.Body.activeSelf);
                if (active > 2 && Time.time < earliestWave + 25f) return;
                waveDropStarted = Time.time;
                for (int i = start; i < end; i++)
                {
                    var pod = MakePod(cityAssaultRoot, .83f);
                    pod.SetPositionAndRotation(attackers[i].Body.transform.position + Vector3.up * 57f,
                        Quaternion.Euler(0f, -90f, -9f));
                    reinforcementPods.Add(pod);
                }
                Announce(cityWave == 0 ? "Earth reinforcement pods inbound" : "Assault bot drop inbound");
            }

            float descent = Time.time - waveDropStarted;
            for (int i = 0; i < reinforcementPods.Count; i++)
            {
                var pod = reinforcementPods[i];
                float progress = Mathf.Clamp01((descent - i * .16f) / 2.2f);
                pod.position = attackers[start + i].Body.transform.position +
                    new Vector3(8f, 57f, 0f) * Mathf.Pow(1f - progress, 1.65f);
            }
            if (descent < 2.2f + (reinforcementPods.Count - 1) * .16f) return;

            foreach (var pod in reinforcementPods)
            {
                OpenImportedPod(pod);
                PodImpact(pod.position);
                Destroy(pod.gameObject, 12f);
            }
            reinforcementPods.Clear();
            cityWave++;
            earliestWave = Time.time + 13f;
            for (int i = start; i < end; i++)
            {
                var enemy = attackers[i];
                enemy.Body.SetActive(true);
                enemy.NextShot = Time.time + .6f + (i - start) * .22f;
            }
            Announce(cityWave == 1 ? "Earth infantry reinforcements" : "Earth assault bots entering the avenue");
        }

        void StopCityAssault()
        {
            if (cityAssaultRoot)
            {
                cityAssaultRoot.gameObject.SetActive(false);
                Destroy(cityAssaultRoot.gameObject);
            }
            cityAssaultRoot = null;
            streetVehicles.Clear();
            reinforcementPods.Clear();
            approachingMeridian = false;
            rooftopStarted = false;
            rooftopDrops.Clear();
            rooftopPositions.Clear();
            if (parachuteFabric) Destroy(parachuteFabric);
        }
    }
}
