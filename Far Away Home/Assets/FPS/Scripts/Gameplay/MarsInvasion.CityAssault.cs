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

        Material coverConcrete, coverSteel, gasRed, hazardPaint;

        void PlaceStreetCover()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) return;
            coverConcrete = new Material(shader) { color = new Color(.32f, .36f, .41f) };
            coverSteel = new Material(shader) { color = new Color(.095f, .12f, .15f) };
            gasRed = new Material(shader) { color = new Color(.88f, .075f, .035f) };
            hazardPaint = new Material(shader) { color = new Color(1f, .65f, .09f) };
            hazardPaint.EnableKeyword("_EMISSION");
            hazardPaint.SetColor("_EmissionColor", new Color(.67f, .31f, .035f));

            // Leave a clear lane down the avenue and a gap at either end of each block.
            PlaceCover(raidCenter + new Vector3(-12f, 0, 3f), false, false, true);
            PlaceCover(raidCenter + new Vector3(-9f, 0, -4.5f), false, true);
            PlaceCover(raidCenter + new Vector3(-5f, 0, 4f), false, true);
            PlaceCover(raidCenter + new Vector3(-3f, 0, -2f), false, false, true);
            PlaceCover(raidCenter + new Vector3(1.7f, 0, 6.7f), false, true, true);
            PlaceCover(raidCenter + new Vector3(5.5f, 0, -3f), false, true);
        }

        void ClearCoverMaterials()
        {
            foreach (var material in new[] { coverConcrete, coverSteel, gasRed, hazardPaint })
                if (material) Destroy(material);
            coverConcrete = coverSteel = gasRed = hazardPaint = null;
        }

        void PlaceCover(Vector3 anchor, bool rooftop, bool canister, bool tall = false)
        {
            if (!coverConcrete) return;
            Vector3 across = rooftop ? Vector3.right : Vector3.forward;
            Vector3 depth = rooftop ? Vector3.forward : Vector3.right;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                float offset = (attempt + 1) / 2 * (attempt % 2 == 0 ? 1f : -1f);
                Vector3 sample = anchor + across * offset;
                if (!CityStreet.LocalGround(cityAssaultRoot, sample, .45f, .48f, out var foot) ||
                    !CityStreet.LocalGround(cityAssaultRoot, sample + across * 1.25f, .25f, .25f, out _) ||
                    !CityStreet.LocalGround(cityAssaultRoot, sample - across * 1.25f, .25f, .25f, out _)) continue;
                float height = tall ? 1.95f : 1.14f;
                Vector3 half = rooftop ? new Vector3(1.38f, height * .5f, .45f) : new Vector3(.45f, height * .5f, 1.38f);
                if (Physics.CheckBox(foot + Vector3.up * (height * .5f + .08f), half, Quaternion.identity,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;

                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = "Meridian street cover";
                block.transform.SetParent(cityAssaultRoot, false);
                block.transform.SetPositionAndRotation(foot + Vector3.up * (height * .5f - .01f), Quaternion.LookRotation(depth));
                block.transform.localScale = new Vector3(2.6f, height, .76f);
                block.GetComponent<Renderer>().sharedMaterial = coverConcrete;
                CoverDetail(block.transform, PrimitiveType.Cube, Vector3.up * .43f,
                    new Vector3(1.01f, .11f, 1.02f), coverSteel);
                CoverDetail(block.transform, PrimitiveType.Cube, Vector3.up * .43f,
                    new Vector3(.72f, .038f, 1.025f), hazardPaint);
                if (canister && !PlaceGasCanister(foot + across * 1.95f + depth * .42f))
                    PlaceGasCanister(foot - across * 1.95f + depth * .42f);
                return;
            }
        }

        static void CoverDetail(Transform parent, PrimitiveType shape, Vector3 offset, Vector3 size, Material material)
        {
            var detail = GameObject.CreatePrimitive(shape);
            detail.transform.SetParent(parent, false);
            detail.transform.localPosition = offset;
            detail.transform.localScale = size;
            detail.GetComponent<Renderer>().sharedMaterial = material;
            var collider = detail.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
        }

        bool PlaceGasCanister(Vector3 sample)
        {
            if (!CityStreet.LocalGround(cityAssaultRoot, sample, .25f, .3f, out var foot) ||
                Physics.CheckCapsule(foot + Vector3.up * .4f, foot + Vector3.up * 1.05f, .36f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            var tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tank.name = "Pressurized gas canister";
            tank.transform.SetParent(cityAssaultRoot, false);
            tank.transform.position = foot + Vector3.up * .65f;
            tank.transform.localScale = new Vector3(.64f, .65f, .64f);
            tank.GetComponent<Renderer>().sharedMaterial = gasRed;
            CoverDetail(tank.transform, PrimitiveType.Cylinder, Vector3.up * .45f,
                new Vector3(1.04f, .13f, 1.04f), hazardPaint);
            CoverDetail(tank.transform, PrimitiveType.Cylinder, Vector3.up * 1.06f,
                new Vector3(.48f, .12f, .48f), coverSteel);
            CoverDetail(tank.transform, PrimitiveType.Cube, Vector3.up * 1.23f,
                new Vector3(.65f, .08f, .15f), hazardPaint);
            var health = tank.AddComponent<Health>();
            health.MaxHealth = 1f;
            health.Restore(health.MaxHealth);
            tank.AddComponent<Damageable>();
            health.OnDie += () =>
            {
                Vector3 point = tank.transform.position;
                tank.SetActive(false);
                Destroy(tank);
                EmitFlightBlast(cityAssaultRoot, point + Vector3.up * .55f, gameObject.layer, 1.65f);
                var flash = new GameObject("Canister flash").AddComponent<Light>();
                flash.transform.SetParent(cityAssaultRoot, false);
                flash.transform.position = point + Vector3.up * .75f;
                flash.type = LightType.Point;
                flash.color = new Color(1f, .52f, .18f);
                flash.range = 14f;
                flash.intensity = 9f;
                Destroy(flash.gameObject, .22f);
                PlayEnemySound(FAHRealisticSound.Clip("explosion"), point, .9f, 1f, surfaceRange: 80f);
                if (phase != Phase.Battle) return;
                battleEvents.Enqueue(new CanisterExplosionEvent(this, point, health.LastDamageSource));
                foreach (var enemy in attackers)
                {
                    if (!enemy.Alive || enemy.Friendly || !enemy.Body.activeInHierarchy ||
                        (enemy.Aim - point).sqrMagnitude > 100f) continue;
                    Vector3 feet = enemy.Body.transform.position;
                    if (!BlastReaches(point, enemy.Aim) && !BlastReaches(point, feet + Vector3.up * .5f) &&
                        !BlastReaches(point, feet + Vector3.up * 1.65f)) continue;
                    enemy.CanisterBlast = true;
                    enemy.Health.TakeDamage(enemy.Health.CurrentHealth, health.LastDamageSource);
                    enemy.CanisterBlast = false;
                }
                if (player && !player.IsDead && playerHealth &&
                    (player.transform.position - point).sqrMagnitude < 25f &&
                    BlastReaches(point, StreetTargetPoint(player.transform, HumanHitRegion.Body)))
                    playerHealth.TakeDamage(55f, tank);
            };
            return true;
        }

        static bool BlastReaches(Vector3 point, Vector3 target)
        {
            // Bodies and flying fragments must not shield the next soldier in the same blast.
            Vector3 delta = target - point;
            foreach (var hit in Physics.RaycastAll(point, delta.normalized, delta.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody || hit.collider.GetComponentInParent<Health>() ||
                    hit.collider.GetComponentInParent<Actor>()) continue;
                return false;
            }
            return true;
        }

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
            PlaceStreetCover();
            approachingMeridian = FindAssaultOverlook();
            if (approachingMeridian)
            {
                MovePlayer(assaultOverlook, assaultHeading);
                if (TryAssaultGround(assaultOverlook + Vector3.forward * 3f, out var wing))
                    may.SetPositionAndRotation(wing, assaultHeading);
            }

            var drone = Resources.Load<GameObject>("CommunityCharacters/assault-drone-concept_Original");
            if (!drone) drone = Resources.Load<GameObject>("WorldAdditions/invasion-recon-drone");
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

            var jet = Resources.Load<GameObject>("WorldAdditions/invasion-earth-fighter");
            if (!jet) jet = Resources.Load<GameObject>("WorldAdditions/invasion-earth-gunship");
            var hovercraft = InvasionTransportAsset.LoadTandem();
            if (jet)
                for (int i = 0; i < 4; i++) AddStreetVehicle(jet, true, i * .25f);
            if (hovercraft)
                for (int i = 0; i < 3; i++) AddStreetVehicle(hovercraft.gameObject, false, i * .333f);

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
            if (aircraft)
            {
                var visual = Instantiate(prefab, root.transform, false);
                foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
                foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                foreach (var body in visual.GetComponentsInChildren<Rigidbody>(true))
                {
                    body.isKinematic = true;
                    body.useGravity = false;
                    body.detectCollisions = false;
                }
            }
            else
            {
                var tandem = prefab.GetComponent<FAHHoverbike>();
                var shell = InvasionTransportAsset.BuildTandemShell(tandem, root.transform, "Earth tandem hovercraft hull");
                AddHovercraftRider(InvasionTransportAsset.CopySeat(tandem, tandem.DriverSeat, shell), "Earth hovercraft pilot");
                AddHovercraftRider(InvasionTransportAsset.CopySeat(tandem, tandem.PassengerSeat, shell), "Earth hovercraft gunner");
            }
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

        void AddHovercraftRider(VehicleSeatPose pose, string label)
        {
            if (!soldierModel || !pose.Seat) return;
            var rider = Instantiate(soldierModel, pose.Seat, false);
            rider.name = label;
            PenalColonyCampaign.UseUrpArmor(rider, infantryArmor);
            foreach (var collider in rider.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var body in rider.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.useGravity = false;
                body.detectCollisions = false;
            }
            rider.AddComponent<EnemyHovercraftSeat>().Bind(pose);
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
            if (approachingMeridian && jet.Offset==0f && !jet.RooftopWave)
            {
                var heading=assaultHeading*Vector3.forward;
                var side=assaultHeading*Vector3.right;
                float passTime=Mathf.Repeat(time,16f);
                if (passTime<5f)
                {
                    var pointOnPass=assaultOverlook+heading*(145f-passTime*48f)+side*16f+
                        Vector3.up*(24f+Mathf.Pow(passTime-2.8f,2f)*5f);
                    jet.Body.SetPositionAndRotation(pointOnPass,Quaternion.LookRotation(-heading+
                        Vector3.up*(passTime-2.8f)*.2f)*Quaternion.Euler(0,0,12f));
                    int run=Mathf.FloorToInt(time/16f);
                    if (passTime>1.3f && jet.Pass!=run)
                    {
                        jet.Pass=run;
                        for(int shot=0;shot<3;shot++)
                        {
                            var strikePoint=assaultOverlook+heading*(44f-shot*7f)+side*17f;
                            if (TryAssaultGround(strikePoint,out var ground))
                                StartCoroutine(StreetStrike(pointOnPass+jet.Body.forward*3.5f,ground,jet.Body.gameObject,false));
                        }
                    }
                    return;
                }
            }
            float circuit = time / 23f + jet.Offset;
            float angle = circuit * Mathf.PI * 2f;
            float x = Mathf.Cos(angle);
            float z = Mathf.Sin(angle);
            Vector3 center = raidCenter + new Vector3(18f, 0f, 1f);
            Vector3 point = center + new Vector3(x * 145f, 42f + 55f * x * x, z * 39f);
            if (Physics.Raycast(point+Vector3.up*160f,Vector3.down,out var roof,160f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && !roof.collider.GetComponentInParent<Damageable>())
                point.y=Mathf.Max(point.y,roof.point.y+12f);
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
            if (phase == Phase.Battle) AlertOpeningResidents(point, point, 24f, 4f);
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
            if (!target) return;
            Vector3 aim = StreetTargetPoint(target, HumanHitRegion.Body);
            if (!LineOfFire(muzzle, aim, craft.Body, target)) return;
            craft.FireAt = Time.time + 2.1f + craft.Offset;
            Beam(muzzle, aim, false, true);
            if (target == player.transform) playerHealth?.TakeDamage(18f, craft.Body.gameObject);
            else if (officer) officer.TakeDamage(24f, craft.Body.gameObject);
            else if (streetResidents.TryGetValue(target, out var resident))
            {
                resident.Health.TakeDamage(27f, craft.Body.gameObject);
                if (resident.Health.CurrentHealth <= 0f) LoseResident(target, resident);
            }
        }

        bool FollowAirbornePlayer()
        {
            var delta = player.transform.position-may.position;
            if (Mathf.Abs(delta.y)<5f && delta.sqrMagnitude<32f*32f) return false;
            var side = Quaternion.Euler(0,player.transform.eulerAngles.y,0)*Vector3.right;
            var target = player.transform.position-side*3f-Vector3.up*1.1f;
            if (Physics.Raycast(target+Vector3.up*2f,Vector3.down,out var deck,5f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && deck.normal.y>.65f)
                target=deck.point+Vector3.up*.08f;
            else if (player.IsGrounded) return false;
            var step=Vector3.MoveTowards(may.position,target,Time.deltaTime*36f)-may.position;
            if (step.sqrMagnitude<.01f) return true;
            if (!Physics.SphereCast(may.position+Vector3.up*.85f,.3f,step.normalized,out _,step.magnitude+.15f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                may.position+=step;
                mayCoverAnchor=may.position;
                mayHidingUntil=0f;
                Face(may,raidCenter);
            }
            return true;
        }

        void TickAssaultApproach()
        {
            if (!approachingMeridian || !may) return;
            if (FollowAirbornePlayer()) return;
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
            ClearCoverMaterials();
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
