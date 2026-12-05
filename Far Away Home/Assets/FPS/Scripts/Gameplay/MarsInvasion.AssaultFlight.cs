using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        sealed class AssaultJet
        {
            internal Transform Ship;
            internal float Hull, ShotAt, Offset;
        }

        readonly List<AssaultJet> airSquad = new(6);
        bool urbanSortie, flightLeaderLost;
        float nextCityStrike;
        int strikeIndex;
        CameraClearFlags urbanClear;
        Vector3 ascentFrom, ascentWing;
        Quaternion ascentOrientation;
        int strikeSequence;
        Transform focusJet;
        Transform citySortieImpacts;
        readonly Vector2[] urbanTargets = { new(43, -48), new(102, 4), new(154, -38), new(202, 12) };

        void BeginCitySortie()
        {
            urbanSortie = true;
            urbanClear = cinema.clearFlags;
            cinematicGroundOrigin = new GameObject("Glass Meridian air defense");
            cinematicGroundOrigin.transform.SetParent(group.transform, false);
            cinematicGroundOrigin.transform.position = new Vector3(1080f, -5.9f, -75f);
            citySortieImpacts = Marker("City sortie impact effects", cinematicGroundOrigin.transform.position);
            orbit = cinematicGroundOrigin;
            leadJet.SetParent(orbit.transform, true);
            mayJet.SetParent(orbit.transform, true);
            enemyJet.SetParent(orbit.transform, true);
            streetNear = cinema.nearClipPlane;
            FitInterceptorView();
            ResetDogfight();
            SetPhase(Phase.Dogfight);
            Speak(null, "Maxime", "Earth gunships are hitting the city. Cut off their attack runs. I’ll take the high side.", true);
        }

        GameObject cinematicGroundOrigin;

        void RestartAssaultFlight()
        {
            foreach (var aircraft in airSquad)
                if (aircraft.Ship) Destroy(aircraft.Ship.gameObject);
            airSquad.Clear();
            nextCityStrike = 4f;
            strikeIndex = 0;
            strikeSequence++;
            flightLeaderLost = false;
            focusJet = enemyJet;
            if (urbanSortie)
            {
                leadJet.localPosition = new Vector3(-43f, 80f, -34f);
                mayJet.localPosition = new Vector3(-52f, 83f, -44f);
                enemyJet.localPosition = new Vector3(51f, 82f, -31f);
            }

            int count = ShadowsActive ? (urbanSortie ? 3 : 4) : urbanSortie ? 4 : 6;
            for (int i = 0; i < count; i++)
            {
                var ship = Fighter(earthFighterPrefab, orbit.transform, $"Earth {(urbanSortie ? "strike jet" : "fleet escort")} {i + 1}");
                ship.localScale *= .68f;
                ship.localPosition = enemyJet.localPosition + new Vector3((i % 3 - 1) * 14f, (i / 3) * 7f, (i % 3 - 1) * 16f);
                ship.rotation = enemyJet.rotation;
                if (!urbanSortie) SetRenderLayer(ship, OrbitalLayer);
                airSquad.Add(new AssaultJet { Ship = ship, Hull = urbanSortie ? 62f : 79f, ShotAt = 2.5f + i * .6f, Offset = i * 1.31f });
            }
        }

        int ActiveEscortCount()
        {
            int count = 0;
            foreach (var plane in airSquad) if (plane.Hull > 0 && plane.Ship) count++;
            return count;
        }

        Vector3 SelectFlightAim(Vector3 muzzle)
        {
            var ray = cinema.ViewportPointToRay(new Vector3(.5f,.5f));
            float best = float.PositiveInfinity;
            Transform target = null;
            Vector3 aim = ray.direction;
            void Consider(Transform ship, Vector3 point, Vector3 motion)
            {
                if (!ship || !ship.gameObject.activeInHierarchy) return;
                Vector3 delta = point - muzzle;
                float angle = Vector3.Angle(leadJet.forward, delta);
                if (angle > 35f || delta.sqrMagnitude > 230f*230f) return;
                float score = angle + delta.magnitude*.035f - (ship == focusJet ? 4f : 0f);
                if (score >= best) return;
                best = score;
                target = ship;
                aim = (delta + motion * (delta.magnitude / Mathf.Max(BoltSpeed,420f))).normalized;
            }
            if (enemyHull > 0f) Consider(enemyJet,EnemyFlightCenter,enemyVelocity);
            foreach (var jet in airSquad)
                if (jet.Hull > 0f && jet.Ship)
                    Consider(jet.Ship,jet.Ship.position+Vector3.up,jet.Ship.forward*(urbanSortie?26f:31f));
            focusJet = target;
            return aim;
        }

        bool HitFlightEscort(FlightBolt bolt, Vector3 end)
        {
            foreach (var jet in airSquad)
            {
                if (!jet.Ship || jet.Hull <= 0f || !SegmentHits(bolt.Position, end, jet.Ship.position + Vector3.up, 4.4f)) continue;
                jet.Hull -= bolt.Damage;
                if (bolt.Damage > 0f) JetDamageImpact(jet.Ship, bolt.Position, end, jet.Hull / (urbanSortie ? 62f : 79f));
                if (bolt.PlayerShot) hitFlashUntil = Time.unscaledTime + .21f;
                if (jet.Hull <= 0f)
                {
                    ExplodeFighter(jet.Ship, false);
                    jet.Ship.gameObject.SetActive(false);
                }
                return true;
            }
            return false;
        }

        void TickAssaultJets(float dt)
        {
            foreach (var plane in airSquad)
            {
                if (!plane.Ship || plane.Hull <= 0f) continue;
                var ship = plane.Ship;
                float t = flightTime * (urbanSortie ? .32f : .48f) + plane.Offset;
                Vector3 center = urbanSortie ? new Vector3(83f, 79f, -10f) :
                    Vector3.ClampMagnitude(leadJet.localPosition + leadJet.forward * 31f, 155f);
                Vector3 route = center + new Vector3(Mathf.Cos(t) * 54f, Mathf.Sin(t * .85f) * (urbanSortie ? 4f : 19f), Mathf.Sin(t) * 51f);
                Vector3 course = route - ship.localPosition;
                if (course.sqrMagnitude > 1f)
                {
                    var heading = Quaternion.LookRotation(course);
                    float bank = Mathf.Clamp(Vector3.SignedAngle(ship.localRotation * Vector3.forward,
                        course, Vector3.up) * -.85f, -52f, 52f);
                    var banking = heading * Quaternion.Euler(0f, 0f, bank);
                    ship.localRotation = Quaternion.RotateTowards(ship.localRotation, banking, 105f * dt);
                    ship.localPosition += ship.localRotation * Vector3.forward * (urbanSortie ? 26f : 31f) * dt;
                }
                var quarry = ShadowsEscortActive && shadowsKaiJet && plane.Offset > 1f && plane.Offset < 4f
                    ? shadowsKaiJet : leadJet;
                var target = quarry.position - ship.position;
                if (flightTime < plane.ShotAt || target.sqrMagnitude > 110f * 110f) continue;
                plane.ShotAt = flightTime + 2.8f + plane.Offset * .19f;
                FireBolt(ship.position + ship.forward * 4f, target.normalized, false, 114f, 6f);
            }
            if (ShadowsActive || !urbanSortie || flightTime < nextCityStrike || ActiveEscortCount() == 0) return;
            nextCityStrike = flightTime + 5.5f;
            var strafe = airSquad.Find(plane => plane.Hull > 0f && plane.Ship);
            Vector3 targetGround = ChooseStrikePoint(strikeIndex++);
            Vector3 release = strafe.Ship.position;
            FireBolt(release, (targetGround - release).normalized, false, 155f, 0f);
            StartCoroutine(CityImpact(targetGround, Vector3.Distance(release, targetGround) / 155f, strikeSequence));
        }

        Vector3 ChooseStrikePoint(int index)
        {
            if ((index & 1) != 0)
            {
                float best = 240f * 240f;
                Transform target = null;
                foreach (var pair in streetResidents)
                {
                    if (!pair.Key || !pair.Key.gameObject.activeInHierarchy || pair.Value.Lost ||
                        CivilianEvacuation.IsSheltered(pair.Key)) continue;
                    float distance = (pair.Key.position - orbit.transform.position).sqrMagnitude;
                    if (distance >= best) continue;
                    best = distance;
                    target = pair.Key;
                }
                if (target) return Ground(target.position);
            }

            var offset = urbanTargets[index % urbanTargets.Length];
            Vector3 block = orbit.transform.position + new Vector3(offset.x, 0f, offset.y);
            Vector3 highest = block;
            for (int i = 0; i < 9; i++)
            {
                Vector3 sample = block + new Vector3((i % 3 - 1) * 11f, 0f, (i / 3 - 1) * 11f);
                if (Physics.Raycast(sample + Vector3.up * 65f, Vector3.down, out var roof, 125f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && roof.point.y > highest.y &&
                    !roof.transform.IsChildOf(orbit.transform)) highest = roof.point;
            }
            return highest;
        }

        System.Collections.IEnumerator CityImpact(Vector3 point, float delay, int sortie)
        {
            yield return new WaitForSeconds(delay);
            if (!urbanSortie || sortie != strikeSequence || fighterDestroyed || !citySortieImpacts) yield break;
            PodImpact(point);
            EmitFlightBlast(citySortieImpacts, point + Vector3.up, group.layer, 1.45f);
            Burn(point + Vector3.up * .12f, 2.8f, 23f, citySortieImpacts);
            var fx = Resources.Load<GameObject>("WorldAdditions/invasion-explosion");
            if (fx)
            {
                var blast = Instantiate(fx, point + Vector3.up * .3f, Quaternion.identity, citySortieImpacts);
                blast.transform.localScale = Vector3.one * 2.6f;
                Destroy(blast, 4.5f);
            }
            foreach (var pair in streetResidents)
            {
                var resident = pair.Key;
                var state = pair.Value;
                if (!resident || state.Lost || !resident.gameObject.activeInHierarchy ||
                    (resident.position - point).sqrMagnitude > 13f * 13f || CivilianEvacuation.IsSheltered(resident)) continue;
                float previous = state.Health.CurrentHealth;
                state.Health.TakeDamage(45f, enemyJet.gameObject);
                if (state.Health.CurrentHealth >= previous) continue;
                FAHHumanCombatImpact.EmitBlood(resident.position + Vector3.up, Vector3.up, 5);
                if (state.Health.CurrentHealth <= 0f) LoseResident(resident, state);
            }
        }

        void LeaveCitySortie()
        {
            urbanSortie = false;
            if (citySortieImpacts)
            {
                citySortieImpacts.gameObject.SetActive(false);
                Destroy(citySortieImpacts.gameObject);
                citySortieImpacts = null;
            }
            RetireStreetBattle();
            SetCockpitMode(false);
            if (waspCockpit) Destroy(waspCockpit);
            waspCockpit = null;
            ascentFrom = leadJet.position;
            ascentWing = mayJet.position;
            ascentOrientation = Quaternion.LookRotation(Vector3.up + leadJet.forward * .64f);
            SetPhase(Phase.Ascent);
            PlayEnemySound(SciFiSoundBank.Get(SciFiSoundBank.Cue.Orbit), leadJet.position, .36f, 1f, 0f);
            Speak(null, "Maxime", "Meridian is clear. Their carrier is pulling out. Stay with me. We can catch its escort in orbit.", true);
        }

        void TickInvasionAscent(float elapsed)
        {
            float climb = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 3.1f, elapsed));
            Vector3 drift = (ascentOrientation * Vector3.forward) * (climb * 185f);
            leadJet.SetPositionAndRotation(ascentFrom + drift, ascentOrientation);
            mayJet.SetPositionAndRotation(ascentWing + drift, ascentOrientation);
            SetStreetFlightCamera(leadJet.position, new Vector3(-19f, -5f + climb * 12f, -22f));
            if (climb < 1f) return;
            cinema.clearFlags = urbanClear;
            BeginDogfight();
            if (cinematicGroundOrigin) Destroy(cinematicGroundOrigin);
            cinematicGroundOrigin = null;
        }
    }
}
