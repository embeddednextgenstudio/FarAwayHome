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
        Transform carrierDeck, carrierHull, carrierBay, reactor, maxCarrierGun;
        Health reactorHealth;
        Vector3 carrierFlightStart, carrierWingStart, preBoardingRaidCenter;
        readonly List<Combatant> boardingTeam = new(4);
        readonly List<Material> carrierSurfaces = new();
        bool reactorDestroyed, maxLoadedRack;

        void BeginCarrierBoarding()
        {
            SetCockpitMode(false);
            var direction = Vector3.ProjectOnPlane(leadJet.forward, Vector3.up).normalized;
            if (direction.sqrMagnitude < .1f) direction = Vector3.forward;
            carrierFlightStart = leadJet.position;
            carrierWingStart = mayJet.position;
            var heading = Quaternion.LookRotation(direction);
            carrierBay = new GameObject("Earth carrier docking approach").transform;
            carrierBay.SetParent(orbit.transform);
            carrierBay.SetPositionAndRotation(leadJet.position + direction * 145f, heading);
            const float carrierLength = 136f;
            carrierHull = MakeCarrierHull(carrierBay, carrierLength);
            if (carrierHull)
            {
                // The jets reach the hangar mouth just aft of the exterior hull.
                carrierHull.localPosition = new Vector3(0f, -7f, 41f + carrierLength * .5f);
                SetRenderLayer(carrierHull, OrbitalLayer);
            }
            var dockingTrim = CarrierPaint("Docking guide lights", new Color(.25f, .78f, 1f), true);
            var dockingHull = CarrierPaint("Hangar aperture", new Color(.13f, .19f, .27f));
            var mouth = new GameObject("Carrier hangar mouth").transform;
            mouth.SetParent(carrierBay, false);
            mouth.localPosition = new Vector3(0f, 0f, 23f);
            Plate("Hangar floor", new Vector3(0f, -3.4f, 9f), new Vector3(28f, 2f, 24f), dockingHull, false, mouth);
            Plate("Hangar overhead", new Vector3(0f, 6.8f, 9f), new Vector3(28f, 2f, 24f), dockingHull, false, mouth);
            for (int side = -1; side <= 1; side += 2)
            {
                Plate("Hangar frame", new Vector3(side * 13.5f, 1.6f, 9f), new Vector3(2f, 11.4f, 24f), dockingHull, false, mouth);
                Plate("Docking guide", new Vector3(side * 12.4f, 1.6f, -.5f), new Vector3(.34f, 8f, .3f), dockingTrim, false, mouth);
            }
            SetRenderLayer(mouth, OrbitalLayer);
            SetPhase(Phase.Boarding);
            Speak(null, "Maxime", "The carrier is still powering the gates. Follow me into its hangar. Our boarding team is already inside.", true);
        }

        void TickCarrierBoarding(float elapsed)
        {
            float arrival = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 4.4f, elapsed));
            var heading = carrierBay.rotation;
            Vector3 port = carrierBay.TransformPoint(new Vector3(0f, 0f, 36f));
            leadJet.SetPositionAndRotation(Vector3.Lerp(carrierFlightStart, port - carrierBay.right * 5f, arrival), heading);
            mayJet.SetPositionAndRotation(Vector3.Lerp(carrierWingStart, port + carrierBay.right * 5f, arrival), heading);
            Vector3 flightCenter = Vector3.Lerp(leadJet.position, mayJet.position, .5f);
            Vector3 focus = flightCenter + heading * Vector3.forward * Mathf.Lerp(7f, 15f, arrival);
            SetStreetFlightCamera(focus, heading * Vector3.Lerp(new Vector3(-19f, 10f, -23f),
                new Vector3(-9f, 6f, -28f), arrival));
            if (arrival >= 1f) EnterCarrierDeck();
        }

        void EnterCarrierDeck()
        {
            preBoardingRaidCenter = raidCenter;
            carrierDeck = new GameObject("Earth carrier boarding deck").transform;
            carrierDeck.SetParent(group.transform);
            carrierDeck.position = new Vector3(battleStart.x + 1800f, 1870f, battleStart.z + 280f);
            raidCenter = carrierDeck.position;
            var hull = CarrierPaint("Carrier hull", new Color(.19f, .24f, .32f));
            var floor = CarrierPaint("Carrier floor", new Color(.24f, .28f, .35f));
            var blue = CarrierPaint("Flight deck light", new Color(.19f, .75f, 1f), true);
            var red = CarrierPaint("Reactor alert", new Color(1f, .26f, .08f), true);

            Plate("Flight deck", new Vector3(0f, -.35f, 7f), new Vector3(24f, .7f, 28f), floor);
            Plate("Hangar ceiling", new Vector3(0f, 10f, 7f), new Vector3(24f, .7f, 26f), hull);
            Plate("Hangar rear bulkhead", new Vector3(0f, 5f, -6f), new Vector3(24f, 10f, .8f), hull);
            DeckLight("Hangar floodlight", new Vector3(0f, 8.4f, 7f), new Color(.60f, .83f, 1f), 21f, 4.1f);
            for (int side = -1; side <= 1; side += 2)
            {
                Plate("Hangar wall", new Vector3(side * 12f, 5f, 7f), new Vector3(.8f, 10f, 26f), hull);
                Plate("Hangar forward bulkhead", new Vector3(side * 9.5f, 5f, 20f), new Vector3(5f, 10f, .8f), hull);
            }

            bool importedCorridor = BuildImportedCorridor(floor, hull, blue);
            for (int room = 0; room < 6; room++)
            {
                float z = 27f + room * 12f;
                Plate("Carrier passage deck", new Vector3(0f, -.35f, z), new Vector3(14f, .7f, 12f), floor, visible: !importedCorridor);
                Plate("Carrier passage ceiling", new Vector3(0f, 6.5f, z), new Vector3(14f, .6f, 12f), hull, visible: !importedCorridor);
                for (int side = -1; side <= 1; side += 2)
                {
                    Plate("Reinforced bulkhead", new Vector3(side * (importedCorridor ? 6.35f : 7f), 3.2f, z),
                        new Vector3(.62f, 6.4f, 12f), hull, visible: !importedCorridor);
                    if (importedCorridor) continue;
                    Plate("Conduit", new Vector3(side * 6.62f, 4.85f, z), new Vector3(.12f, .15f, 11f), blue, false);
                    Plate("Passage rib", new Vector3(side * 6.35f, 2.8f, z - 5.8f), new Vector3(.34f, 5.6f, .77f), hull);
                }
                Plate("Supply case", new Vector3(room % 2 == 0 ? -4.2f : 4.2f, .9f, z + 1f),
                    new Vector3(1.65f, 1.8f, 2.1f), hull);
                DeckLight("Passage lamp", new Vector3(0f, 5.8f, z),
                    room >= 4 ? new Color(1f, .58f, .43f) : new Color(.69f, .86f, 1f), 12f, 2.6f);
            }
            Plate("Reactor bulkhead", new Vector3(0f, 3.2f, 93f), new Vector3(14f, 6.4f, .9f), hull);
            Plate("Reactor platform", new Vector3(0f, .26f, 87f), new Vector3(5f, .52f, 4f), hull);
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Carrier reactor core";
            core.transform.SetParent(carrierDeck, false);
            core.transform.localPosition = new Vector3(0f, 2.35f, 87f);
            core.transform.localScale = new Vector3(3.3f, 3.9f, 3.3f);
            core.GetComponent<Renderer>().sharedMaterial = red;
            reactor = core.transform;
            reactorHealth = core.AddComponent<Health>();
            reactorHealth.MaxHealth = 225f;
            reactorHealth.Restore(225f);
            reactorHealth.Invincible = true;
            reactorHealth.OnDie += DestroyCarrierReactor;
            core.AddComponent<Damageable>();

            ParkJet(new Vector3(-6f, .4f, 8f));
            ParkJet(new Vector3(6f, .4f, 8f));
            var defenders = new List<Combatant>();
            for (int room = 0; room < 4; room++)
                for (int unit = 0; unit < 3; unit++)
                {
                    var position = new Vector3((unit - 1) * 3.2f, .05f, 34f + 13f * room + unit * .5f);
                    var guard = SpawnEnemy("Earth carrier guard", soldierModel,
                        carrierDeck.TransformPoint(position), 70f, 1.78f);
                    guard.Body.transform.SetParent(carrierDeck, true);
                    guard.RoamGoal = guard.Body.transform.position;
                    defenders.Add(guard);
                }
            attackers = defenders.ToArray();
            BuildCarrierMech(hull, floor, red, blue);
            carrierDeck.gameObject.AddComponent<EnemyShipAtmosphere>();
            var warning = CarrierPaint("Amber hazard strips", new Color(1f,.45f,.06f), true);
            for(int i=0;i<6;i++)
            {
                float z=27f+i*12f;
                for(int side=-1;side<=1;side+=2)
                {
                    Plate("Amber bulkhead marker",new Vector3(side*5.65f,2.7f,z),new Vector3(.12f,.25f,2.4f),warning,false);
                    Plate("Deck edge marker",new Vector3(side*2.7f,.045f,z),new Vector3(.12f,.035f,4f),warning,false);
                }
            }

            string[] names = { "Joy", "Lili", "Molly", "Spirit" };
            for (int i = 0; i < names.Length; i++)
            {
                var model = Resources.Load<GameObject>("CommunityCharacters/" + names[i]);
                if (!model) continue;
                var troop = SpawnEnemy(names[i] + " · Boarding team", model,
                    carrierDeck.TransformPoint(new Vector3((i % 2 == 0 ? -1f : 1f) * (2.6f + i * .6f), .05f, 17f + i * .8f)),
                    145f, 1.72f, friendly: true);
                troop.Body.transform.SetParent(carrierDeck, true);
                var shield = troop.Body.AddComponent<MainHubPlayerShield>();
                shield.ShowStatusHUD = false;
                shield.ShieldDuration = 2.9f;
                ArmBoarder(troop.Body.transform, i % 2 == 0 ? "Railstorm Sniper" : "Thunderforge Shotgun");
                boardingTeam.Add(troop);
            }

            CarrierSupplies(new Vector3(-4.4f, 1f, 25f), "Shotgun", blue);
            CarrierSupplies(new Vector3(4.4f, 1f, 53f), "Railstorm Sniper", blue);
            CarrierSupplies(new Vector3(-4.4f, 1f, 74f), "Sci-Fi Flamethrower", blue);
            foreach (var at in new[] { new Vector3(3.6f, 1f, 27f), new Vector3(-3.6f, 1f, 47f), new Vector3(3.6f, 1f, 68f) })
            {
                var pickup = PickupRoot("Medical kit · +125 health", at);
                pickup.AddComponent<HealthPickup>().HealAmount = 125f;
                Plate("Medkit cross", new Vector3(0f, 0f, 0f), new Vector3(.18f, .72f, .22f), blue, false, pickup.transform);
                Plate("Medkit cross", new Vector3(0f, 0f, 0f), new Vector3(.72f, .18f, .22f), blue, false, pickup.transform);
            }
            Physics.SyncTransforms();
            MovePlayer(CarrierCheckpoint(), Quaternion.identity);
            if (may) may.SetPositionAndRotation(CarrierCheckpoint() + Vector3.right * 2.2f, Quaternion.identity);
            ReleaseCamera();
            SetPhase(Phase.CarrierDeck);
            Speak(null, "Joy", "The reactor is behind the last defense line. Weapons and medkits are in the supply alcoves.", true);

            void ParkJet(Vector3 position)
            {
                var ship = Fighter(humanFighterPrefab, carrierDeck, "Docked interceptor");
                ship.localPosition = position;
                ship.localScale *= .82f;
                foreach (var part in ship.GetComponentsInChildren<Collider>(true)) part.enabled = false;
            }
        }

        Vector3 CarrierCheckpoint() => carrierDeck.TransformPoint(new Vector3(0f, .08f, 15f));

        void TickCarrierDeck()
        {
            if (player.IsDead) return;
            float z = carrierDeck.InverseTransformPoint(player.transform.position).z;
            if (!maxLoadedRack && z >= 24f && may)
            {
                maxLoadedRack = true;
                maxCarrierGun = ArmBoarder(may, "Thunderforge Shotgun");
                Speak(null, "Maxime", "I grabbed a scattergun. You take the next rack.", true);
            }

            if (may) TickBoarder(may, 4, null);
            for (int i = 0; i < boardingTeam.Count; i++)
                if (boardingTeam[i].Alive) TickBoarder(boardingTeam[i].Body.transform, i, boardingTeam[i]);

            if (reactorDestroyed)
            {
                if (z < 13f) LeaveCarrierDeck();
                return;
            }
            if (attackers.Any(enemy => enemy.Alive))
            {
                TickAttackers(may);
                return;
            }
            if (TickCarrierMech()) return;
            if (reactorHealth.Invincible)
            {
                reactorHealth.Invincible = false;
                Speak(null, "Maxime", "The mech is down. Shoot the exposed reactor.", true);
            }
        }

        void TickBoarder(Transform friend, int index, Combatant troop)
        {
            if (!friend || (troop != null && !troop.Alive)) return;
            float side = index % 2 == 0 ? -1f : 1f;
            Vector3 playerLocal = carrierDeck.InverseTransformPoint(player.transform.position);
            var goal = carrierDeck.TransformPoint(new Vector3(Mathf.Clamp(playerLocal.x + side * (1.65f + index * .32f), -5.75f, 5.75f),
                .05f, Mathf.Clamp(playerLocal.z - (index > 1 ? 4.1f : 1.8f), 12f, 83f)));
            if ((goal - friend.position).sqrMagnitude > 3.2f &&
                CityStreet.Step(friend, goal, Time.deltaTime * 4.4f))
                troop?.Motion?.Step(InvasionCombatMotion.Pose.Run);
            float ready = troop == null ? nextSupport : troop.NextShot;
            if (Time.time < ready || reactorDestroyed) return;
            if (troop == null) nextSupport = Time.time + .9f;
            else troop.NextShot = Time.time + 1.2f + index * .12f;
            var enemy = ClosestAssaultTarget(friend.position);
            bool fightingMech = enemy == null && MechFightActive;
            if (enemy == null && !fightingMech) return;
            Vector3 aim = fightingMech ? CarrierMechAim : enemy.Aim;
            Transform target = fightingMech ? carrierMech : enemy.Body.transform;
            if ((aim - friend.position).sqrMagnitude > 25f * 25f) return;
            Face(friend, aim);
            Vector3 muzzle = friend.position + Vector3.up * 1.35f + friend.forward * .5f;
            if (!LineOfFire(muzzle, aim, friend, target)) return;
            if (troop == null)
            {
                BeginMayCombatMotion();
                mayCombatMotion?.Fire();
            }
            else troop.Motion?.Fire();
            Beam(muzzle, aim, true);
            if (fightingMech)
                carrierMechHealth.TakeDamage(troop == null ? 9f : 6f, friend.gameObject);
            else enemy.Health.TakeDamage(troop == null && maxLoadedRack ? 20f : 12f, friend.gameObject);
        }

        void DestroyCarrierReactor()
        {
            reactorDestroyed = true;
            PodImpact(reactor.position);
            Burn(reactor.position, 2f, 30f);
            reactor.gameObject.SetActive(false);
            Speak(null, "Maxime", "Core is down. Everyone back to the hangar. We’re getting out.", true);
        }

        void LeaveCarrierDeck()
        {
            EndMayCombatMotion();
            TakeCamera();
            cinema.cullingMask = 1 << OrbitalLayer;
            cinema.clearFlags = CameraClearFlags.SolidColor;
            cinema.backgroundColor = new Color(.004f, .007f, .018f);
            cinema.farClipPlane = 1000f;
            if (carrierHull) ExplodeFighter(carrierHull, true);
            if (carrierHull) Destroy(carrierHull.gameObject, .5f);
            var departure = Quaternion.LookRotation(-carrierBay.forward);
            turnYaw = departure.eulerAngles.y;
            turnPitch = 0f;
            leadJet.SetPositionAndRotation(carrierBay.position + departure * Vector3.forward * 24f, departure);
            mayJet.SetPositionAndRotation(leadJet.position - departure * Vector3.right * 14f, departure);
            SetFlightCamera(departure);
            raidCenter = preBoardingRaidCenter;
            boardingTeam.Clear();
            if (maxCarrierGun) Destroy(maxCarrierGun.gameObject);
            maxCarrierGun = null;
            Destroy(carrierDeck.gameObject);
            carrierDeck = null;
            SetPhase(Phase.Victory);
        }

        bool CarrierObjective(out Transform point, out string label)
        {
            if (reactorDestroyed)
            {
                point = carrierDeck;
                label = "Return to the interceptors";
                return true;
            }
            var hostile = ClosestAssaultTarget(player.transform.position);
            if (hostile == null && carrierMechHealth && carrierMechHealth.CurrentHealth > 0f)
            {
                point = carrierMech;
                label = "Defeat the reactor guard mech";
                return true;
            }
            point = hostile != null ? hostile.Body.transform : reactor;
            label = hostile != null ? "Clear the carrier corridor" : "Destroy the exposed reactor core";
            return point;
        }

        void DeckLight(string label, Vector3 localPosition, Color color, float range, float intensity)
        {
            var lamp = new GameObject(label).AddComponent<Light>();
            lamp.transform.SetParent(carrierDeck, false);
            lamp.transform.localPosition = localPosition;
            lamp.type = LightType.Point;
            lamp.color = color;
            lamp.range = range;
            lamp.intensity = intensity;
            lamp.shadows = LightShadows.None;
        }

        Material CarrierPaint(string label, Color color, bool emissive = false)
        {
            var shader = Shader.Find(emissive ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            if (!shader) return null;
            var surface = new Material(shader) { name = label, color = color };
            carrierSurfaces.Add(surface);
            return surface;
        }

        void Plate(string label, Vector3 at, Vector3 size, Material paint, bool solid = true, Transform parent = null, bool visible = true)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = label;
            block.transform.SetParent(parent ? parent : carrierDeck, false);
            block.transform.localPosition = at;
            block.transform.localScale = size;
            var renderer = block.GetComponent<Renderer>();
            if (paint) renderer.sharedMaterial = paint;
            renderer.enabled = visible;
            if (!solid) block.GetComponent<Collider>().enabled = false;
        }

        GameObject PickupRoot(string label, Vector3 at)
        {
            var item = new GameObject(label);
            item.transform.SetParent(carrierDeck, false);
            item.transform.localPosition = at;
            item.AddComponent<SphereCollider>().radius = 1.15f;
            return item;
        }

        Transform CarrierSupplies(Vector3 at, string label, Material paint)
        {
            var session = GetComponent<FreeRoamSession>();
            var asset = session.WeaponCatalog.Select(entry => entry.Prefab).FirstOrDefault(weapon =>
                weapon && string.Equals(weapon.WeaponName, label, StringComparison.OrdinalIgnoreCase));
            if (!asset && label == "Railstorm Sniper")
                asset = session.WeaponCatalog.Select(entry => entry.Prefab).FirstOrDefault(weapon =>
                    weapon && weapon.WeaponName.IndexOf("rail", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!asset) return null;
            string display = FAHArmoryPresentation.DisplayName(label);
            var pickup = PickupRoot(display, at);
            pickup.AddComponent<WeaponPickup>().WeaponPrefab = asset;
            FAHArmoryPresentation.Build(pickup.transform, display);
            Plate("Armory crate", at - Vector3.up * .69f, new Vector3(1.8f, .6f, 1.4f), paint);
            return pickup.transform;
        }

        Transform ArmBoarder(Transform boarder, string weapon)
        {
            var animator = boarder.GetComponentInChildren<Animator>();
            var hand = animator && animator.isHuman && animator.avatar && animator.avatar.isValid
                ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            var grip = new GameObject(weapon).transform;
            grip.SetParent(hand ? hand : boarder, false);
            if (hand)
            {
                grip.localRotation = Quaternion.Inverse(hand.rotation) * boarder.rotation;
                grip.localScale = Vector3.one * (.84f / Mathf.Max(.001f, Mathf.Abs(hand.lossyScale.y)));
            }
            else grip.localPosition = new Vector3(.32f, 1.26f, .32f);
            FAHArmoryPresentation.Build(grip, weapon);
            return grip;
        }
    }
}
