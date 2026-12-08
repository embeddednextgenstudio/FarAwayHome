using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        sealed class ShadowsSentry
        {
            internal Combatant Soldier;
            internal Vector3 First, Second;
            internal bool ToSecond, Subdued;
            internal float NextShot;
        }

        readonly List<ShadowsSentry> shadowsSentries = new(6);
        float shadowsAlert, shadowsLastNoise, shadowsKaiHull;
        Transform shadowsTransitRoot, shadowsTransitShip, shadowsTransitPlanet;
        Vector3 shadowsTransitStart;
        GameObject shadowsAtmosphere;
        bool shadowsWaterRepaired, shadowsAudioReady, shadowsEarthApproach;
        float shadowsEarthApproachAt;

        void PrepareShadowsCombatAudio()
        {
            if (shadowsAudioReady) return;
            LoadEnemyAudio();
            shadowsAudioReady = true;
        }

        void StartShadowsTransit(bool returning)
        {
            PrepareShadowsCombatAudio();
            if (!returning && shadowsEarthRaiders != null)
                foreach (var raider in shadowsEarthRaiders)
                    if (raider.Body) raider.Body.SetActive(false);
            if (!cinema) TakeCamera();
            SetShadowsStage(returning ? ShadowsStage.MarsTransit : ShadowsStage.EarthTransit, null,
                returning ? "Return to Mars with Kai" : "Fly to Earth", returning ? 0 : 15, returning ? 0 : 17);
            if (shadowsTransitRoot) Destroy(shadowsTransitRoot.gameObject);
            shadowsTransitRoot = Marker(returning ? "Return to Mars" : "Earth approach", new Vector3(3800f, 2280f, -3600f));
            var asset = PlayerJet.LoadPrefab();
            if (asset)
            {
                shadowsTransitShip = Fighter(asset, shadowsTransitRoot, "Maximus's transit interceptor");
                AddShipEngine(shadowsTransitShip, shipEngine, .12f, .35f);
                Fighter(asset, shadowsTransitShip, "Maxime's interceptor").localPosition = new Vector3(-12f, 2f, -7f);
                if (returning)
                    Fighter(asset, shadowsTransitShip, "Kai's interceptor").localPosition = new Vector3(12f, 1.4f, -8f);
            }
            else shadowsTransitShip = ShadowsMarker(shadowsTransitRoot, "Interceptor camera anchor", Vector3.zero);

            if (returning)
            {
                var mars = Resources.Load<GameObject>("WorldAdditions/invasion-mars");
                if (mars)
                {
                    shadowsTransitPlanet = Instantiate(mars, shadowsTransitRoot, false).transform;
                    shadowsTransitPlanet.localPosition = new Vector3(12f, -44f, 151f);
                    shadowsTransitPlanet.localScale = Vector3.one * .174f;
                }
            }
            else
            {
                shadowsTransitPlanet = CreateShadowsOrbitalEarth(shadowsTransitRoot, new Vector3(14f, -31f, 141f), 92f);
            }
            AddStarField(shadowsTransitRoot, 245f);
            var light = new GameObject("Orbital key light").AddComponent<Light>();
            light.transform.SetParent(shadowsTransitRoot, false);
            light.transform.localRotation = Quaternion.Euler(27f, -34f, 0f);
            light.type = LightType.Directional;
            light.cullingMask = 1 << OrbitalLayer;
            light.intensity = 2.25f;
            light.color = new Color(.83f, .92f, 1f);
            SetRenderLayer(shadowsTransitRoot, OrbitalLayer);
            shadowsTransitStart = shadowsTransitRoot.position;
            SaveShadowsCameraSettings();
        }

        void SaveShadowsCameraSettings()
        {
            if (orbitalView) return;
            streetMask = cinema.cullingMask;
            streetClear = cinema.clearFlags;
            streetBackground = cinema.backgroundColor;
            streetFar = cinema.farClipPlane;
            streetFov = cinema.fieldOfView;
            orbitalView = true;
            cinema.cullingMask = 1 << OrbitalLayer;
            cinema.clearFlags = CameraClearFlags.SolidColor;
            cinema.backgroundColor = new Color(.007f, .01f, .024f);
            cinema.farClipPlane = 900f;
            cinema.fieldOfView = 60f;
            ApplySpaceSky();
        }

        void TickShadowsTransit(float elapsed, bool returning)
        {
            if (!cinema || !shadowsTransitShip) return;
            float fraction = Mathf.Clamp01(elapsed / 8.5f);
            var keys = Keyboard.current;
            float steer = (keys?.dKey.isPressed == true ? 1f : 0f) - (keys?.aKey.isPressed == true ? 1f : 0f) +
                (Gamepad.current?.rightStick.x.ReadValue() ?? 0f);
            float drift = Mathf.Clamp(steer, -1f, 1f) * 5.2f;
            Vector3 destination = shadowsTransitStart + new Vector3(drift, Mathf.Lerp(6f, -5f, fraction), fraction * 66f);
            shadowsTransitShip.position = Vector3.Lerp(shadowsTransitShip.position, destination,
                1f - Mathf.Exp(-Time.unscaledDeltaTime * 5f));
            shadowsTransitShip.rotation = Quaternion.Euler(0f, returning ? -2f : 2f, -drift * 2f);
            if (shadowsTransitPlanet) shadowsTransitPlanet.Rotate(Vector3.up, Time.unscaledDeltaTime * 3f, Space.World);
            var offset = Vector3.Lerp(new Vector3(-11f, 4.5f, -15f), new Vector3(-6f, 3f, -12f), fraction);
            var focus = shadowsTransitShip.position + Vector3.forward * 16f;
            if (shadowsTransitPlanet) focus = Vector3.Lerp(focus, shadowsTransitPlanet.position, .25f);
            cinema.transform.SetPositionAndRotation(shadowsTransitShip.position + offset,
                Quaternion.LookRotation(focus - shadowsTransitShip.position - offset));
        }

        void ClearShadowsTransit()
        {
            if (shadowsTransitRoot) Destroy(shadowsTransitRoot.gameObject);
            shadowsTransitRoot = shadowsTransitShip = shadowsTransitPlanet = null;
            ClearFreeOrbit();
            if (orbitalView) EndOrbitalShot();
            if (cinema) ReleaseCamera();
        }

        void StartShadowsEarthApproach()
        {
            EndOrbitalShot();
            if (shadowsTransitRoot) Destroy(shadowsTransitRoot.gameObject);
            ClearFreeOrbit();
            shadowsTransitRoot = null;
            shadowsTransitShip = shadowsTransitPlanet = null;
            shadowsEarthActive = true;
            ApplyShadowsEarthLighting();
            BuildShadowsEarth();
            var surface = SidonSurface.Ensure();
            if (surface && surface.Sky)
            {
                RenderSettings.skybox = surface.Sky;
                var sky = cinema.GetComponent<Skybox>() ?? cinema.gameObject.AddComponent<Skybox>();
                sky.material = surface.Sky;
                sky.enabled = true;
            }
            cinema.clearFlags = CameraClearFlags.Skybox;
            cinema.farClipPlane = 740f;
            cinema.fieldOfView = 52f;
            var interceptors = PlayerJet.LoadPrefab();
            if (interceptors)
            {
                shadowsTransitRoot = Marker("Canopy Landing approach", shadowsEarth.position);
                shadowsTransitShip = Fighter(interceptors, shadowsTransitRoot, "Maximus's interceptor");
                Fighter(interceptors, shadowsTransitShip, "Maxime's interceptor").localPosition = new Vector3(-8f, 1f, -4f);
                AddShipEngine(shadowsTransitShip, shipEngine, .24f, .8f);
            }
            shadowsEarthApproachAt = Time.unscaledTime;
            shadowsEarthApproach = true;
            TickShadowsEarthApproach();
        }

        bool TickShadowsEarthApproach()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - shadowsEarthApproachAt) / 5.2f);
            float easing = Mathf.SmoothStep(0f, 1f, t);
            Vector3 landing = shadowsEarth.position;
            Vector3 ship = landing + new Vector3(-6f * (1f - easing), Mathf.Lerp(55f, 3f, easing),
                Mathf.Lerp(-122f, -5f, easing));
            if (shadowsTransitShip)
                shadowsTransitShip.SetPositionAndRotation(ship, Quaternion.Euler(Mathf.Lerp(15f, 0f, easing), 0f, 0f));
            var cameraPosition = ship + Vector3.Lerp(new Vector3(24f, 13f, -28f), new Vector3(10f, 7f, -13f), easing);
            var focus = Vector3.Lerp(ship + Vector3.forward * 23f, landing + Vector3.forward * 34f, .55f);
            cinema.transform.SetPositionAndRotation(cameraPosition, Quaternion.LookRotation(focus - cameraPosition));
            return t >= 1f;
        }

        void EnterShadowsEarth()
        {
            shadowsEarthApproach = false;
            PrepareShadowsCombatAudio();
            ClearShadowsTransit();
            shadowsEarthActive = true;
            ApplyShadowsEarthLighting();
            BuildShadowsEarth();
            var surface = SidonSurface.Ensure();
            if (surface && surface.Sky) RenderSettings.skybox = surface.Sky;
            MovePlayer(shadowsEarth.position, Quaternion.identity);
            PlaceShadowsCompanion(shadowsEarth.position + Vector3.left * 2.4f, Vector3.forward);
            SetShadowsCheckpoint(shadowsEarth.position, Quaternion.identity);
            SaveShadowsCheckpoint(ShadowsStage.NewEden);
            SetShadowsStage(ShadowsStage.NewEden, shadowsMechanic, "Ask the New Eden mechanic about Kai");
            Announce("EARTH · NEW EDEN");
        }

        void RepairShadowsWaterPump()
        {
            shadowsWaterRepaired = true;
            Announce("Water pump restored · The market has running water");
        }

        void BeginShadowsInfiltration()
        {
            if (shadowsSentries.Count == 0)
            {
                Vector3[] routes =
                {
                    new(-13f, 0f, -4f), new(-4f, 0f, 2f), new(11f, 0f, 2f),
                    new(5f, 0f, 18f), new(-9f, 0f, 19f), new(9f, 0f, 25f)
                };
                for (int i = 0; i < routes.Length; i++)
                {
                    Vector3 first = shadowsDepot.position + routes[i];
                    var enemy = SpawnEnemy($"New Eden pirate sentry {i + 1}", soldierModel, first, 76f, 1.78f);
                    enemy.Body.transform.SetParent(shadowsEarthWorld.transform, true);
                    shadowsSentries.Add(new ShadowsSentry
                    {
                        Soldier = enemy, First = first,
                        Second = first + new Vector3(i % 2 == 0 ? 2f : -2f, 0f, i < 3 ? 5.3f : -4.4f),
                        ToSecond = true
                    });
                }
            }
            SetShadowsCheckpoint(shadowsDepot.position - Vector3.forward * 3.2f, Quaternion.identity);
            if (shadowsUsedCheckpoint)
            {
                MovePlayer(shadowsCheckpoint, shadowsFacing);
                PlaceShadowsCompanion(shadowsCheckpoint + Vector3.left * 2f, Vector3.forward);
                shadowsUsedCheckpoint = false;
            }
            SaveShadowsCheckpoint(ShadowsStage.Infiltration);
            SetShadowsStage(ShadowsStage.Infiltration, shadowsCell, "Find Kai's detention cell");
        }

        void RescueShadowsKai()
        {
            shadowsKaiFree = true;
            shadowsCell.gameObject.SetActive(false);
            SetShadowsStage(ShadowsStage.Rescue, shadowsData, "Recover Kai's encrypted module", 20, 21);
        }

        void TickShadowsGuards()
        {
            if (shadowsSentries.Count == 0) return;
            float now = Time.time;
            bool exposed = false;
            Vector3 playerAim = player.transform.position + Vector3.up * (player.IsCrouching ? .83f : 1.3f);
            var weapons = player.GetComponent<PlayerWeaponsManager>();
            if (weapons && weapons.LastFiredAt > shadowsLastNoise && (player.transform.position - shadowsDepot.position).sqrMagnitude < 58f * 58f)
            {
                shadowsLastNoise = weapons.LastFiredAt;
                shadowsAlert = 1f;
            }

            foreach (var guard in shadowsSentries)
            {
                var soldier = guard.Soldier;
                if (guard.Subdued || !soldier.Alive) continue;
                var body = soldier.Body.transform;
                Vector3 delta = playerAim - soldier.Aim;
                float range = player.IsCrouching ? 10f : 20f;
                bool visible = delta.sqrMagnitude < range * range &&
                    (delta.sqrMagnitude < 2.4f * 2.4f || Vector3.Dot(body.forward, delta.normalized) > .54f) &&
                    LineOfFire(soldier.Aim, playerAim, body, player.transform);
                exposed |= visible;
                if (visible && shadowsAlert >= .99f)
                {
                    Face(body, playerAim);
                    if (Time.time >= guard.NextShot)
                    {
                        guard.NextShot = now + 1.25f;
                        soldier.Motion?.Fire();
                        Beam(soldier.Aim, playerAim, false);
                        playerHealth?.TakeDamage(15f, soldier.Body);
                    }
                    continue;
                }
                if (visible)
                {
                    Face(body, playerAim);
                    continue;
                }
                Vector3 patrol = guard.ToSecond ? guard.Second : guard.First;
                if ((patrol - body.position).sqrMagnitude < .35f) guard.ToSecond = !guard.ToSecond;
                Vector3 next = Vector3.MoveTowards(body.position, patrol, 1.9f * Time.deltaTime);
                Vector3 step = next - body.position;
                if (step.sqrMagnitude < .00001f) continue;
                if (Physics.SphereCast(body.position + Vector3.up * .86f, .25f,
                    step.normalized, out _, step.magnitude + .1f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                {
                    guard.ToSecond = !guard.ToSecond;
                    continue;
                }
                Face(body, patrol);
                body.position = Ground(next);
                soldier.Motion?.Step(InvasionCombatMotion.Pose.Walk);
            }
            shadowsAlert = Mathf.Clamp01(shadowsAlert + (exposed ? Time.deltaTime * .95f : -Time.deltaTime * .34f));
        }

        ShadowsSentry FindShadowsTakedown()
        {
            if (shadowsAlert >= .7f) return null;
            foreach (var guard in shadowsSentries)
            {
                var enemy = guard.Soldier;
                if (guard.Subdued || !enemy.Alive) continue;
                Vector3 behind = player.transform.position - enemy.Body.transform.position;
                if (behind.sqrMagnitude < 2.8f * 2.8f &&
                    Vector3.Dot(behind.normalized, enemy.Body.transform.forward) < -.2f &&
                    LineOfFire(player.transform.position + Vector3.up, enemy.Aim, player.transform, enemy.Body.transform)) return guard;
            }
            return null;
        }

        void TrySubdueShadowsGuard()
        {
            var guard = FindShadowsTakedown();
            if (guard == null) return;
            guard.Subdued = true;
            guard.Soldier.Motion?.Fall();
            foreach (var collider in guard.Soldier.Body.GetComponentsInChildren<Collider>()) collider.enabled = false;
            Announce("Pirate guard subdued");
        }

        void ClearShadowsPursuit()
        {
            foreach (var guard in shadowsSentries) guard.NextShot = Time.time + 1.5f;
        }

        void BeginShadowsHangar()
        {
            if (cinema) ReleaseCamera();
            var entry = shadowsHangar.position - Vector3.forward * 12f;
            SetShadowsCheckpoint(entry, Quaternion.identity);
            if (shadowsUsedCheckpoint || !NearShadows(shadowsData, 6f))
            {
                MovePlayer(shadowsCheckpoint, shadowsFacing);
                PlaceShadowsCompanion(shadowsCheckpoint + Vector3.left * 2f, Vector3.forward);
                shadowsUsedCheckpoint = false;
                if (shadowsKai) shadowsKai.position = shadowsCheckpoint + Vector3.right * 2.4f;
            }
            SaveShadowsCheckpoint(ShadowsStage.Hangar);
            SetShadowsStage(ShadowsStage.Hangar, shadowsHangar, "Board the interceptors and escort Kai", 23, 24);
        }

        void BeginShadowsAirEscape()
        {
            humanFighterPrefab = PlayerJet.LoadPrefab();
            earthFighterPrefab = Resources.Load<GameObject>("WorldAdditions/invasion-earth-gunship");
            if (!earthFighterPrefab) earthFighterPrefab = Resources.Load<GameObject>("WorldAdditions/invasion-earth-fighter");
            if (!humanFighterPrefab || !earthFighterPrefab)
            {
                StartShadowsTransit(true);
                return;
            }

            TakeCamera();
            streetNear = cinema.nearClipPlane;
            shadowsAtmosphere = new GameObject("New Eden atmospheric pursuit");
            shadowsAtmosphere.transform.SetParent(group.transform, false);
            shadowsAtmosphere.transform.position = NewEdenOrigin;
            orbit = shadowsAtmosphere;
            leadJet = Fighter(humanFighterPrefab, orbit.transform, "Maximus's interceptor");
            mayJet = Fighter(humanFighterPrefab, orbit.transform, "Maxime's interceptor");
            shadowsKaiJet = Fighter(humanFighterPrefab, orbit.transform, "Kai's interceptor");
            enemyJet = Fighter(earthFighterPrefab, orbit.transform, "Pirate pursuit leader");
            AddShipEngine(leadJet, shipEngine, .14f, .55f);
            AddShipEngine(mayJet, shipEngine, .11f);
            AddShipEngine(shadowsKaiJet, shipEngine, .11f);

            urbanSortie = true;
            shadowsStage = ShadowsStage.Atmosphere;
            FitInterceptorView();
            ResetDogfight();
            SetPhase(Phase.Dogfight);
            SetShadowsDialogue(24, 26);
        }

        void ResetShadowsEscort()
        {
            if (!ShadowsActive || !shadowsKaiJet || !leadJet) return;
            shadowsKaiHull = 100f;
            shadowsKaiJet.gameObject.SetActive(true);
            shadowsKaiJet.SetLocalPositionAndRotation(leadJet.localPosition + new Vector3(-11f, 1.5f, 9f),
                leadJet.localRotation);
        }

        void TickShadowsEscort(float dt)
        {
            if (!ShadowsEscortActive || !shadowsKaiJet || !leadJet || shadowsKaiHull <= 0f) return;
            Vector3 formation = leadJet.position + leadJet.right * 12f + leadJet.forward * 13f - Vector3.up * 2f;
            shadowsKaiJet.position = Vector3.Lerp(shadowsKaiJet.position, formation, Mathf.Min(1f, dt * 2.4f));
            shadowsKaiJet.rotation = Quaternion.Slerp(shadowsKaiJet.rotation, leadJet.rotation, Mathf.Min(1f, dt * 4f));
            TickShadowsComms();
        }

        bool HitShadowsKai(FlightBolt bolt, Vector3 end)
        {
            if (!ShadowsEscortActive || !shadowsKaiJet || bolt.Friendly || bolt.Damage <= 0f ||
                !SegmentHits(bolt.Position, end, shadowsKaiJet.position + Vector3.up, 4.2f)) return false;
            shadowsKaiHull = Mathf.Max(0f, shadowsKaiHull - bolt.Damage);
            if (shadowsKaiHull <= 0f)
            {
                ExplodeFighter(shadowsKaiJet, false);
                shadowsKaiJet.gameObject.SetActive(false);
                fighterDestroyed = true;
                stumbleUntil = Time.unscaledTime + .8f;
            }
            return true;
        }

        void AdvanceShadowsAirEscape()
        {
            if (shadowsStage == ShadowsStage.Atmosphere)
            {
                urbanSortie = false;
                shadowsStage = ShadowsStage.Orbit;
                enemyJet.name = "Kron's orbital patrol cruiser";
                enemyJet.localScale *= 1.75f;
                BeginDogfight();
                EndFirstOrbitCloseup();
                shadowsKaiJet.SetParent(orbit.transform, false);
                SetRenderLayer(shadowsKaiJet, OrbitalLayer);
                ResetShadowsEscort();
                if (shadowsAtmosphere) Destroy(shadowsAtmosphere);
                shadowsAtmosphere = null;
                return;
            }

            urbanSortie = false;
            StopSurfaceCombatAudio();
            if (orbitalView) EndOrbitalShot();
            ClearFreeOrbit();
            StartShadowsTransit(true);
        }

        void ArriveShadowsDebrief()
        {
            BuildShadowsOutpost();
            ClearShadowsTransit();
            shadowsEarthActive = false;
            RestoreShadowsEarthLighting();
            UnloadShadowsEarth();
            shadowsKai = SpawnShadowsKai(shadowsMarsWorld.transform, Vector3.zero);
            Vector3 entry = shadowsVoss.position + Vector3.back * 5f;
            MovePlayer(entry, Quaternion.identity);
            PlaceShadowsCompanion(entry + Vector3.left * 2f, Vector3.forward);
            shadowsKai.SetPositionAndRotation(shadowsVoss.position + Vector3.forward * 2.1f, Quaternion.LookRotation(Vector3.back));
            SetShadowsCheckpoint(entry, Quaternion.identity);
            SaveShadowsCheckpoint(ShadowsStage.Debrief);
            SetShadowsStage(ShadowsStage.Debrief, shadowsVoss, "Debrief with Voss and Kai");
        }

        void BeginShadowsDebriefScene()
        {
            TakeCamera();
            SetShadowsStage(ShadowsStage.Debrief, shadowsVoss, "The man behind the war", 26, 29);
        }

        void ReleaseShadows()
        {
            ReleaseShadowsWingSeat();
            RestoreShadowsEarthLighting();
            UnloadShadowsEarth();
            if (shadowsJetpack) shadowsJetpack.ConsumeDuration = shadowsOriginalFlightFuel;
            foreach (var original in shadowsHiddenBaseSources)
                if (original) original.SetActive(true);
            shadowsHiddenBaseSources.Clear();
            if (ShadowsActive) ClearFreeOrbit();
            if (shadowsKaiAvatar) Destroy(shadowsKaiAvatar);
            if (shadowsVossAvatar) Destroy(shadowsVossAvatar);
            if (shadowsAllyThrusters) Destroy(shadowsAllyThrusters.gameObject);
            foreach (var material in shadowsMaterials)
                if (material) Destroy(material);
            shadowsMaterials.Clear();
            if (ShadowsActive && group) Destroy(group);
        }
    }
}
