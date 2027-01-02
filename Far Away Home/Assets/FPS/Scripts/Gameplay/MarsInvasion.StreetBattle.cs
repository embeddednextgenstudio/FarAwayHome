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
        float nextHelpCall;
        bool streetBattle;
        InvasionTacticalCamera tacticalCamera;

        enum ResidentSide { Neutral, Defenders, Pirates }

        sealed class ProtectedResident
        {
            internal Health Health;
            internal CivilianMedicalResponse Response;
            internal FAHHumanCombatImpact Impact;
            internal bool Lost, ShieldFitted, Armed, Pleaded;
            internal ResidentSide Side;
            internal float NextDefense;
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

        internal static bool RaidTrafficAt(Vector3 position) => streetDirector && streetDirector.streetBattle &&
            (position-streetDirector.raidCenter).sqrMagnitude < 380f*380f;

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

        internal static Health AssaultThreat(Transform observer, float range)
        {
            if (!observer || !StreetBattleAt(observer.position) || streetDirector.attackers == null) return null;
            Vector3 eye = observer.position + Vector3.up * 1.48f;
            Health nearest = null;
            float best = range * range;
            foreach (var enemy in streetDirector.attackers)
            {
                if (!enemy.Alive || enemy.Friendly || enemy.Deploying || !enemy.Body.activeInHierarchy) continue;
                Vector3 delta = enemy.Aim - eye;
                if (delta.sqrMagnitude >= best || Vector3.Dot(delta.normalized, observer.forward) < -.12f ||
                    !LineOfFire(eye, enemy.Aim, observer, enemy.Body.transform)) continue;
                best = delta.sqrMagnitude;
                nearest = enemy.Health;
            }
            return nearest;
        }

        Combatant ClosestAssaultTarget(Vector3 point, Combatant[] force = null)
        {
            Combatant closest = null;
            float distance = float.PositiveInfinity;
            force ??= attackers;
            if (force == null) return null;
            foreach (var enemy in force)
            {
                if (enemy == null || !enemy.Alive || !enemy.Body.activeInHierarchy) continue;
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
            ClearResidentDefense();
            residentsLost = residentsSeen = 0;
            nextStreetRefresh = 0f;
            streetBattle = true;
        }

        void RetireStreetBattle()
        {
            ClearResidentDefense();
            streetBattle = false;
            foreach (var duplicate in suppressedMaxime)
                if (duplicate) duplicate.SetActive(true);
            suppressedMaxime.Clear();
        }

        void ClearResidentDefense()
        {
            foreach (var state in streetResidents.Values)
            {
                if (state.Response) state.Response.LowerSidearm();
                if (state.Sidearm) Destroy(state.Sidearm.gameObject);
            }
            streetResidents.Clear();
        }

        internal static bool ResidentTakingSide(Transform resident) =>
            streetDirector && streetDirector.streetResidents.TryGetValue(resident, out var state) &&
            state.Side != ResidentSide.Neutral && state.Health && state.Health.CurrentHealth > 0f;

        string SurvivorReport() => $"Residents alive {residentsSeen - residentsLost}/{residentsSeen}";

        void TickStreetBattle()
        {
            if (!streetBattle || Time.time < nextStreetRefresh) return;
            nextStreetRefresh = Time.time + 1.2f;
            if (phase == Phase.Battle) KeepSingleMaxime();
            TickRaidResidents(raidCenter, StreetAssaultRadius, attackers, true);
        }

        void TickRaidResidents(Vector3 center, float radius, Combatant[] force, bool street)
        {
            if (ClosestAssaultTarget(center, force) == null)
            {
                if (!street) ClearResidentDefense();
                return;
            }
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
            {
                var state = pair.Value;
                if (!pair.Key || !state.Response) continue;
                float trust = state.Response.Trust;
                state.Side = trust >= 12f ? ResidentSide.Defenders : trust <= -20f ? ResidentSide.Pirates : ResidentSide.Neutral;
                TickResidentDefense(pair.Key, state, force);
            }

            void Track(MonoBehaviour resident)
            {
                if (!resident || !resident.isActiveAndEnabled || streetResidents.Count >= 140) return;
                var at = resident.transform;
                if (streetResidents.ContainsKey(at) || (at.position - center).sqrMagnitude > radius * radius ||
                    resident.GetComponentInParent<MainHubFemaleSoldierCompanion>() ||
                    resident.GetComponentInParent<RecruitedCompanionOrigin>()) return;
                var response = CivilianMedicalResponse.Attach(resident.gameObject);
                var health = resident.GetComponent<Health>();
                if (health.CurrentHealth <= 0f && !response.Downed) return;
                var state = new ProtectedResident
                {
                    Health = health,
                    Response = response,
                    Armed = street && (resident.GetEntityId().GetHashCode() & 7) == 0,
                    NextDefense = Time.time + Random.Range(.6f, 2f)
                };
                streetResidents.Add(at, state);
                if (street && !state.Armed && response.Trust<12f && response.Trust>-20f)
                    CivilianEvacuation.Alert(at, center, 45f, 12f);
                if (street) residentsSeen++;
            }
        }

        void TickResidentDefense(Transform resident, ProtectedResident state, Combatant[] force)
        {
            if (state.Lost || state.Response.Downed || !resident.gameObject.activeInHierarchy) return;
            bool neutral = state.Side == ResidentSide.Neutral;
            if (neutral && !state.Armed && !state.Pleaded && CivilianEvacuation.IsAlarmed(resident) &&
                !CivilianEvacuation.IsSheltered(resident) && player &&
                (resident.position-player.transform.position).sqrMagnitude<100f &&
                Time.unscaledTime>=subtitleUntil && Time.time>=nextHelpCall)
            {
                state.Pleaded=true;
                nextHelpCall=Time.time+12f;
                Speak(null,"Resident","Help me get inside!",true,resident);
            }
            if (Time.time < state.NextDefense || (neutral && (!state.Armed || CivilianEvacuation.IsSheltered(resident)))) return;

            bool pirate = state.Side == ResidentSide.Pirates;
            var threat = pirate ? null : ClosestAssaultTarget(resident.position, force);
            Transform targetRoot = threat?.Body.transform;
            var target = pirate ? ResidentPirateTarget(resident.position, out targetRoot) : threat?.Health;
            if (!target) return;
            Vector3 aim = pirate ? targetRoot.position + Vector3.up * 1.15f : threat.Aim;
            float range = neutral ? 16f : 30f;
            if ((aim - resident.position).sqrMagnitude > range * range) return;
            state.NextDefense = Time.time + Random.Range(2.4f, 4f);
            var animator = resident.GetComponentInChildren<Animator>();
            if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid) return;
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (!hand) return;
            if (!LineOfFire(resident.position + Vector3.up * 1.25f, aim, resident, targetRoot)) return;

            if (!state.Sidearm)
            {
                var grip = new GameObject("Resident Emergency Sidearm").transform;
                grip.SetParent(hand, false);
                grip.localScale = Vector3.one * (.82f / Mathf.Max(.001f, Mathf.Abs(hand.lossyScale.y)));
                state.Sidearm = grip;
                state.Muzzle = FAHArmoryPresentation.Build(grip, "Thread Sidearm");
            }

            state.Response.AimSidearm(animator, state.Sidearm, aim);
            Beam(state.Sidearm.TransformPoint(state.Muzzle), aim, !pirate);
            target.TakeDamage(pirate ? 9f : 14f, resident.gameObject);
        }

        Health ResidentPirateTarget(Vector3 position, out Transform target)
        {
            var companion = may ? may : CompanionBedSleep.CommandOwner?.transform;
            var ally = companion ? companion.GetComponentInChildren<Health>() : null;
            bool playerAvailable = player && !player.IsDead && playerHealth;
            if (ally && companion.gameObject.activeInHierarchy && ally.CurrentHealth > 0f &&
                (!playerAvailable || (companion.position - position).sqrMagnitude < (player.transform.position - position).sqrMagnitude))
            {
                target = companion;
                return ally;
            }
            target = playerAvailable ? player.transform : null;
            return playerAvailable ? playerHealth : null;
        }

        Transform SelectStreetTarget(Combatant enemy, int lane, Transform companion)
        {
            float nearest = 42f * 42f;
            Transform target = null;
            Vector3 origin = enemy.Body.transform.position;
            if (Time.time < enemy.BlastAlertUntil && enemy.BlastShooter && player && !player.IsDead)
                return enemy.BlastShooter;
            if (streetBattle && player && !player.IsDead &&
                ((player.transform.position-origin).sqrMagnitude < 64f ||
                (enemy.LastHit>0f && Time.time-enemy.LastHit<2f && (player.transform.position-origin).sqrMagnitude<1600f)) &&
                LineOfFire(enemy.Aim,StreetTargetPoint(player.transform,HumanHitRegion.Body),enemy.Body.transform,player.transform))
                return player.transform;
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
                        !pair.Value.Health || pair.Value.Health.CurrentHealth <= 0f || pair.Value.Side == ResidentSide.Pirates ||
                        CivilianEvacuation.IsSheltered(pair.Key)) continue;
                    float range = (pair.Key.position - origin).sqrMagnitude;
                    if (range < nearest && LineOfFire(enemy.Aim,pair.Key.position+Vector3.up*1.2f,
                        enemy.Body.transform,pair.Key)) { nearest = range; target = pair.Key; }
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
            if (player && target == player.transform && player.IsCrouching)
                return target.position + Vector3.up * (player.CapsuleHeightCrouching * .78f);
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
            resident.Impact.ShowHit(region, point, direction, fatal && !CivilianMedicalResponse.IsDowned(target));
        }

        void LoseResident(Transform target, ProtectedResident resident)
        {
            if (resident.Lost || CivilianMedicalResponse.IsDowned(target)) return;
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

        // A pair shares a firing lane. The soldier who just fired can withdraw while
        // the other holds the angle. A lone soldier still peeks between shots.
        bool MoveWithSquad(Combatant enemy, int lane, Transform target, Vector3 aim)
        {
            var body = enemy.Body.transform;
            float now = Time.time;
            int partnerIndex = lane ^ 1;
            var partner = partnerIndex < attackers.Length ? attackers[partnerIndex] : null;
            bool paired = partner != null && partner.Alive && !partner.Deploying && partner.Rooftop == enemy.Rooftop &&
                partner.Body.activeInHierarchy && (partner.Aim - enemy.Aim).sqrMagnitude < 225f;
            bool covering = paired && partner.Target == target && partner.FireAt - now < .9f;
            bool underFire = now < enemy.BlastAlertUntil || enemy.LastHit > 0f && now - enemy.LastHit < 2f;
            bool recovering = enemy.LastShot > 0f && now - enemy.LastShot < 1.2f;
            if (enemy.CoverTarget != target || now >= enemy.CoverUntil ||
                (enemy.CoverTarget && (!CombatCover.Occluded(body, target, aim, enemy.Cover, enemy.LowCover) ||
                    !LineOfFire(enemy.Peek + Vector3.up * 1.28f, aim, body, target))))
                enemy.CoverTarget = null;
            if (!enemy.CoverTarget && now >= enemy.NextCoverCheck &&
                (underFire || recovering || covering || !paired || (lane & 1) == 1))
            {
                enemy.NextCoverCheck = now + 1.4f + (lane % 4) * .17f;
                if (FindFiringCover(enemy, target, aim, lane))
                {
                    enemy.CoverTarget = target;
                    enemy.CoverUntil = now + 7f;
                }
            }
            if (enemy.CoverTarget)
            {
                bool hide = now < enemy.BlastAlertUntil || now < enemy.NextShot - .55f || covering;
                Vector3 goal = hide ? enemy.Cover : enemy.Peek;
                enemy.SetCrouch(hide && enemy.LowCover && (goal - body.position).sqrMagnitude <= .36f);
                if ((goal - body.position).sqrMagnitude > .04f)
                {
                    if (!StepToCover(enemy, goal)) enemy.CoverTarget = null;
                    return true;
                }
                return hide;
            }
            enemy.SetCrouch(false);
            if (covering && !underFire && !recovering) return true;
            if (!enemy.Rooftop && (!paired || covering || recovering || (enemy.Aim - aim).sqrMagnitude < 49f ||
                !LineOfFire(enemy.Aim, aim, body, target)))
                AdvanceEnemy(enemy, target.position, lane);
            return false;
        }

        bool FindFiringCover(Combatant enemy, Transform target, Vector3 aim, int lane)
        {
            Transform body = enemy.Body.transform;
            Vector3 side = Vector3.Cross(Vector3.up, body.forward) * ((lane & 1) == 0 ? -1f : 1f);
            for (int i = 0; i < 12; i++)
            {
                Vector3 direction = Quaternion.AngleAxis((i % 6) * 60f, Vector3.up) * side;
                Vector3 sample = body.position + direction * (i < 6 ? 2f : 4f);
                if (!CityStreet.LocalGround(body, sample, .3f, .35f, out var cover) ||
                    !CityStreet.ClearBody(body, cover) || !ClearCoverRoute(body.position, cover)) continue;
                bool low = !CombatCover.Occluded(body, target, aim, cover);
                if (low && (!enemy.Motion || !enemy.Motion.HasRig ||
                    !CombatCover.Occluded(body, target, aim, cover, crouched: true))) continue;
                bool occupied = false;
                foreach (var other in attackers)
                {
                    if (other == enemy || !other.Alive || !other.Body.activeInHierarchy) continue;
                    if ((other.Body.transform.position - cover).sqrMagnitude < 2.25f ||
                        (other.CoverTarget && (other.Cover - cover).sqrMagnitude < 2.25f))
                    { occupied = true; break; }
                }
                if (occupied) continue;
                for (int edge = 0; edge < 4; edge++)
                {
                    Vector3 offset = side * (edge % 2 == 0 ? 1f : -1f) * (edge < 2 ? .95f : 1.8f);
                    if (!CityStreet.LocalGround(body, cover + offset, .25f, .3f, out var peek) ||
                        !CityStreet.ClearBody(body, peek) || !ClearCoverRoute(cover, peek) ||
                        !LineOfFire(peek + Vector3.up * 1.28f, aim, body, target) ||
                        (peek - raidCenter).sqrMagnitude > StreetAssaultRadius * StreetAssaultRadius) continue;
                    enemy.Cover = cover;
                    enemy.Peek = peek;
                    enemy.LowCover = low;
                    return true;
                }
            }
            return false;
        }

        static bool ClearCoverRoute(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            return !Physics.SphereCast(from + Vector3.up * .9f, .32f, delta.normalized,
                out _, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        static bool StepToCover(Combatant enemy, Vector3 goal)
        {
            var body = enemy.Body.transform;
            var step = Vector3.ClampMagnitude(goal - body.position, (enemy.Crouched ? 1.6f : 3.6f) * Time.deltaTime);
            if (!CityStreet.LocalGround(body, body.position + step, .25f, .3f, out var foot) ||
                Mathf.Abs(foot.y - goal.y) > .35f ||
                !CityStreet.ClearBody(body, foot)) return false;
            body.position = foot;
            var local = body.InverseTransformDirection(step);
            enemy.Motion?.Step(Mathf.Abs(local.x) > Mathf.Abs(local.z)
                ? (local.x < 0 ? InvasionCombatMotion.Pose.Left : InvasionCombatMotion.Pose.Right)
                : local.z < 0 ? InvasionCombatMotion.Pose.Back : InvasionCombatMotion.Pose.Run);
            return true;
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
