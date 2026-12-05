using System.Collections.Generic;
using FarAwayHome.LivingWorld;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        const float AssaultRadius = 235f;
        float StreetAssaultRadius => phase == Phase.Portals ? 345f : AssaultRadius;
        static MarsInvasion streetDirector;
        readonly Dictionary<Transform, ProtectedResident> streetResidents = new();
        readonly List<GameObject> suppressedMaxime = new();
        float nextStreetRefresh;
        int residentsLost, residentsSeen;
        bool streetBattle;
        InvasionTacticalCamera tacticalCamera;

        sealed class ProtectedResident
        {
            internal Health Health;
            internal FAHHumanCombatImpact Impact;
            internal bool Lost, ShieldFitted, Armed, Pleaded;
            internal float NextDefense, DefendUntil;
            internal Transform Sidearm;
            internal Vector3 Muzzle;
        }

        static void RegisterStreetBattle(MarsInvasion director)
        {
            streetDirector = director;
            Health.IgnoreDamage = IgnoreFriendlyStreetDamage;
        }

        void UnregisterStreetBattle()
        {
            RetireStreetBattle();
            if (streetDirector != this) return;
            streetDirector = null;
            if (Health.IgnoreDamage == IgnoreFriendlyStreetDamage) Health.IgnoreDamage = null;
        }

        internal static bool StreetBattleAt(Vector3 position) => streetDirector && streetDirector.streetBattle &&
            (position - streetDirector.raidCenter).sqrMagnitude <= (streetDirector.StreetAssaultRadius + 30f) * (streetDirector.StreetAssaultRadius + 30f);

        static bool IgnoreFriendlyStreetDamage(Health target, GameObject source)
        {
            var director = streetDirector;
            if (!director || !target || !source) return false;
            if (director.phase == Phase.CarrierDeck)
            {
                bool targetIsBoarder = (director.may && target.transform.IsChildOf(director.may)) ||
                    director.boardingTeam.Exists(member => member.Health == target);
                return targetIsBoarder && director.player && source.transform.IsChildOf(director.player.transform);
            }
            if (!StreetBattleAt(target.transform.position)) return false;
            bool sourceIsPlayer = director.player && source.transform.IsChildOf(director.player.transform);
            bool sourceIsAlly = source.GetComponentInParent<MainHubFemaleSoldierCompanion>();
            bool targetIsAlly = target.GetComponentInParent<MainHubFemaleSoldierCompanion>();
            bool targetIsPolice = CitySecurityPatrol.IsHumanOfficer(target) ||
                (target.TryGetComponent<MainHubGuard>(out var guard) && guard.IsPolice);
            return (sourceIsPlayer || sourceIsAlly) && (targetIsPolice || targetIsAlly);
        }

        internal static Health AssaultThreat(Vector3 position, float range)
        {
            if (!StreetBattleAt(position)) return null;
            var enemy = streetDirector.ClosestAssaultTarget(position);
            return enemy != null && (enemy.Aim - position).sqrMagnitude < range * range ? enemy.Health : null;
        }

        Combatant ClosestAssaultTarget(Vector3 point)
        {
            Combatant closest = null;
            float distance = float.PositiveInfinity;
            if (attackers == null) return null;
            foreach (var enemy in attackers)
            {
                if (!enemy.Alive || !enemy.Body.activeInHierarchy) continue;
                float score = (enemy.Aim - point).sqrMagnitude;
                if (score < distance) { closest = enemy; distance = score; }
            }
            return closest;
        }

        void KeepSingleMaxime()
        {
            if (!may) return;
            foreach (var candidate in FindObjectsByType<MainHubFemaleSoldierCompanion>())
            {
                if (!candidate || candidate.transform == may || candidate.transform.IsChildOf(may) ||
                    may.IsChildOf(candidate.transform)) continue;
                var companion = candidate.GetComponent<CompanionBedSleep>();
                bool sameIdentity = candidate.name.StartsWith("MainHub_FemaleSoldier_Companion", System.StringComparison.OrdinalIgnoreCase) ||
                    (companion && string.Equals(companion.CompanionName, "Maxime", System.StringComparison.OrdinalIgnoreCase));
                if (!sameIdentity) continue;
                suppressedMaxime.Add(candidate.gameObject);
                candidate.gameObject.SetActive(false);
            }
        }

        void BeginStreetBattle()
        {
            streetResidents.Clear();
            residentsLost = residentsSeen = 0;
            nextStreetRefresh = 0f;
            streetBattle = true;
        }

        void RetireStreetBattle()
        {
            foreach (var state in streetResidents.Values)
                if (state.Sidearm) Destroy(state.Sidearm.gameObject);
            streetBattle = false;
            streetResidents.Clear();
            foreach (var duplicate in suppressedMaxime)
                if (duplicate) duplicate.SetActive(true);
            suppressedMaxime.Clear();
        }

        string SurvivorReport() => $"Residents alive {residentsSeen - residentsLost}/{residentsSeen}";

        void TickStreetBattle()
        {
            if (!streetBattle || Time.time < nextStreetRefresh) return;
            nextStreetRefresh = Time.time + 1.2f;
            if (phase == Phase.Battle) KeepSingleMaxime();
            foreach (var resident in FindObjectsByType<Social.SocialResidentActor>()) Track(resident);
            foreach (var resident in FindObjectsByType<MeridianStreetWalker>()) Track(resident);
            foreach (var resident in FindObjectsByType<MarsUmaCivilian>()) Track(resident);
            foreach (var resident in FindObjectsByType<FAHLivingWorldAgent>()) Track(resident);
            foreach (var pair in streetResidents)
                if (!pair.Value.Lost && pair.Value.Health && pair.Value.Health.CurrentHealth <= 0f)
                {
                    LoseResident(pair.Key, pair.Value);
                }

            foreach (var pair in streetResidents)
                TickResidentDefense(pair.Key, pair.Value);

            void Track(MonoBehaviour resident)
            {
                if (!resident || !resident.isActiveAndEnabled || streetResidents.Count >= 140) return;
                var at = resident.transform;
                if (streetResidents.ContainsKey(at) || (at.position - raidCenter).sqrMagnitude > StreetAssaultRadius * StreetAssaultRadius ||
                    resident.GetComponentInParent<MainHubFemaleSoldierCompanion>() ||
                    resident.GetComponentInParent<RecruitedCompanionOrigin>()) return;
                var health = resident.GetComponent<Health>();
                if (!health)
                {
                    health = resident.gameObject.AddComponent<Health>();
                    health.MaxHealth = 90f;
                    health.Restore(90f);
                }
                if (health.CurrentHealth <= 0f) return;
                if (!resident.GetComponent<Damageable>()) resident.gameObject.AddComponent<Damageable>();
                var state = new ProtectedResident
                {
                    Health = health,
                    Armed = (resident.GetEntityId().GetHashCode() & 7) == 0,
                    NextDefense = Time.time + Random.Range(.6f, 2f)
                };
                streetResidents.Add(at, state);
                residentsSeen++;
            }
        }

        void TickResidentDefense(Transform resident, ProtectedResident state)
        {
            if (!state.Armed || !resident || !resident.gameObject.activeInHierarchy) return;
            if (state.Lost)
            {
                if (state.Sidearm) state.Sidearm.gameObject.SetActive(false);
                return;
            }
            if (state.Sidearm && Time.time >= state.DefendUntil) state.Sidearm.gameObject.SetActive(false);
            if (Time.time < state.NextDefense || CivilianEvacuation.IsSheltered(resident)) return;
            var threat = ClosestAssaultTarget(resident.position);
            if (threat == null || (threat.Aim - resident.position).sqrMagnitude > 16f * 16f) return;
            state.NextDefense = Time.time + Random.Range(2.4f, 4f);

            var animator = resident.GetComponentInChildren<Animator>();
            if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid) return;
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (!hand) return;
            Vector3 direction = threat.Aim - hand.position;
            if (direction.sqrMagnitude < .25f) return;
            if (Physics.Linecast(hand.position + direction.normalized * .27f, threat.Aim, out var hit,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(threat.Body.transform)) return;

            if (!state.Sidearm)
            {
                var grip = new GameObject("Resident Emergency Sidearm").transform;
                grip.SetParent(hand, false);
                grip.localScale = Vector3.one * (.82f / Mathf.Max(.001f, Mathf.Abs(hand.lossyScale.y)));
                state.Sidearm = grip;
                state.Muzzle = FAHArmoryPresentation.Build(grip, "Thread Sidearm");
            }

            state.Sidearm.SetPositionAndRotation(hand.position, Quaternion.LookRotation(direction));
            state.Sidearm.gameObject.SetActive(true);
            state.DefendUntil = Time.time + .8f;
            Beam(state.Sidearm.TransformPoint(state.Muzzle), threat.Aim, true);
            threat.Health.TakeDamage(14f, resident.gameObject);
        }

        Transform SelectStreetTarget(Combatant enemy, int lane, Transform companion)
        {
            float nearest = 42f * 42f;
            Transform target = null;
            Vector3 origin = enemy.Body.transform.position;
            if (enemy.Rooftop)
            {
                if (companion && lane % 3 == 1 && (companion.position - origin).sqrMagnitude < 64f * 64f)
                    return companion;
                return player && !player.IsDead ? player.transform : null;
            }
            if (streetBattle && phase == Phase.Battle && lane % 4 == 0)
            {
                var officer = CitySecurityPatrol.ClosestAssaultOfficer(origin, 36f);
                if (officer) return officer.transform;
            }
            if (streetBattle && lane % 4 != 0)
            {
                foreach (var pair in streetResidents)
                {
                    if (!pair.Key || !pair.Key.gameObject.activeInHierarchy ||
                        !pair.Value.Health || pair.Value.Health.CurrentHealth <= 0f ||
                        CivilianEvacuation.IsSheltered(pair.Key)) continue;
                    float range = (pair.Key.position - origin).sqrMagnitude;
                    if (range < nearest) { nearest = range; target = pair.Key; }
                }
            }
            if (target) return target;
            if (phase == Phase.CarrierDeck && lane % 3 == 1)
            {
                foreach (var guard in boardingTeam)
                {
                    if (!guard.Alive) continue;
                    float range = (guard.Aim - origin).sqrMagnitude;
                    if (range < nearest) { nearest = range; target = guard.Body.transform; }
                }
                if (target) return target;
            }
            if (companion && lane % 4 == 2 && (companion.position - origin).sqrMagnitude < 45f * 45f) return companion;
            return player && !player.IsDead && (player.transform.position - origin).sqrMagnitude < 45f * 45f ?
                player.transform : null;
        }

        HumanHitRegion ChooseStreetRegion(Transform target)
        {
            if (!streetResidents.ContainsKey(target)) return HumanHitRegion.Body;
            float roll = Random.value;
            return roll < .14f ? HumanHitRegion.Head : roll < .23f ? HumanHitRegion.LeftArm :
                roll < .32f ? HumanHitRegion.RightArm : HumanHitRegion.Body;
        }

        Vector3 StreetTargetPoint(Transform target, HumanHitRegion region)
        {
            if (region == HumanHitRegion.Body) return target.position + Vector3.up * 1.2f;
            var animator = target.GetComponentInChildren<Animator>();
            if (animator && animator.isHuman && animator.avatar && animator.avatar.isValid)
            {
                var bone = animator.GetBoneTransform(region == HumanHitRegion.Head ? HumanBodyBones.Head :
                    region == HumanHitRegion.LeftArm ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                if (bone) return bone.position;
            }
            return target.position + Vector3.up * (region == HumanHitRegion.Head ? 1.58f : 1.2f);
        }

        void DamageStreetTarget(Transform target, Combatant enemy)
        {
            bool isResident = streetResidents.TryGetValue(target, out var resident);
            var health = isResident ? resident.Health : target.GetComponent<Health>();
            if (!health && !isResident) health = target.GetComponentInChildren<Health>();
            if (!health || health.CurrentHealth <= 0f) return;
            float hp = health.CurrentHealth;
            if (isResident && !resident.ShieldFitted)
            {
                resident.ShieldFitted = true;
                // Some civilians carry emergency shield gear.
                if ((target.GetEntityId().GetHashCode() & 3) == 0 && !target.GetComponent<MainHubPlayerShield>())
                {
                    var shield = target.gameObject.AddComponent<MainHubPlayerShield>();
                    shield.ShowStatusHUD = false;
                    shield.ShieldDuration = 3.2f;
                    shield.RechargeDuration = 18f;
                }
            }
            var region = enemy.AimedRegion;
            health.TakeDamage((enemy.Commander ? 28f : 17f) * FAHHumanCombatImpact.Multiplier(region), enemy.Body);
            if (hp <= health.CurrentHealth) return;
            Vector3 impact = StreetTargetPoint(target, region);
            var direction = (impact - enemy.Aim).normalized;
            if (!isResident)
            {
                FAHHumanCombatImpact.EmitBlood(impact, direction, 4);
                return;
            }
            bool fatal = health.CurrentHealth <= 0;
            ApplyResidentImpact(target, resident, region, impact, direction, fatal);
            if (fatal) LoseResident(target, resident);
        }

        static void ApplyResidentImpact(Transform target, ProtectedResident resident, HumanHitRegion region,
            Vector3 point, Vector3 direction, bool fatal)
        {
            if (!resident.Impact)
            {
                resident.Impact = target.GetComponent<FAHHumanCombatImpact>();
                if (!resident.Impact) resident.Impact = target.gameObject.AddComponent<FAHHumanCombatImpact>();
                resident.Impact.Configure(target.GetComponentInChildren<Animator>(), true, false, false);
            }
            resident.Impact.ShowHit(region, point, direction, fatal);
        }

        void LoseResident(Transform target, ProtectedResident resident)
        {
            if (resident.Lost) return;
            resident.Lost = true;
            residentsLost++;
            if (resident.Sidearm) resident.Sidearm.gameObject.SetActive(false);
            if (!target) return;
            foreach (var behaviour in target.GetComponents<MonoBehaviour>())
                if (behaviour is MarsUmaCivilian or MeridianStreetWalker or FAHLivingWorldAgent or Social.SocialResidentActor or PenalColonyActor)
                    behaviour.enabled = false;
            if (target.TryGetComponent<NavMeshAgent>(out var agent)) agent.enabled = false;
            var animator = target.GetComponentInChildren<Animator>();
            if (animator) animator.enabled = false;
            Vector3 floor = Ground(target.position);
            target.SetPositionAndRotation(floor, target.rotation * Quaternion.Euler(0f, 0f, -83f));
            float lowest = float.PositiveInfinity;
            foreach (var skin in target.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (skin.enabled && skin.sharedMesh)
                    lowest = Mathf.Min(lowest, skin.bounds.min.y);
            float correction = float.IsPositiveInfinity(lowest) ? .12f : Mathf.Clamp(floor.y + .035f - lowest, -.6f, .6f);
            target.position += Vector3.up * correction;
        }

        void PatrolAssaultRoute(Combatant enemy, int lane)
        {
            var body = enemy.Body.transform;
            if (enemy.RoamGoal == Vector3.zero || (body.position - enemy.RoamGoal).sqrMagnitude < 24f || Time.time >= enemy.RoamUntil)
            {
                enemy.RoamUntil = Time.time + 8f;
                for (int i = 0; i < 10; i++)
                {
                    float angle = (lane + enemy.RoamTurn++ + i) * 137.51f;
                    var forward = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                    var proposed = body.position + forward * (31f + (i % 3) * 16f);
                    if ((proposed - raidCenter).sqrMagnitude >= StreetAssaultRadius * StreetAssaultRadius ||
                        !CityStreet.OpenPoint(proposed, out var foot)) continue;
                    enemy.RoamGoal = foot;
                    break;
                }
            }
            if (enemy.RoamGoal == Vector3.zero) return;
            Face(body, AssaultRouteSteering(enemy, enemy.RoamGoal));
            AdvanceEnemy(enemy, enemy.RoamGoal, lane);
        }

        Vector3 AssaultRouteSteering(Combatant enemy, Vector3 target)
        {
            var position = enemy.Body.transform.position;
            if ((position - target).sqrMagnitude < 14f * 14f ||
                !Physics.Linecast(position + Vector3.up, target + Vector3.up, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return target;
            if (Time.time >= enemy.NextPath)
            {
                enemy.NextPath = Time.time + 1.1f;
                enemy.PathGoal = default;
                enemy.Path ??= new NavMeshPath();
                if (NavMesh.SamplePosition(position, out var a, 3f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(target, out var b, 4f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, enemy.Path) &&
                    enemy.Path.status == NavMeshPathStatus.PathComplete && !PrivateResidence.Crosses(enemy.Path))
                {
                    var corners = enemy.Path.corners;
                    if (corners.Length > 1) enemy.PathGoal = corners[1];
                }
            }
            return enemy.PathGoal != Vector3.zero && (position - enemy.PathGoal).sqrMagnitude > 2f ? enemy.PathGoal : target;
        }
    }
}
