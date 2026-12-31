using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class CanisterExplosionEvent : GameEvent
    {
        internal readonly MarsInvasion Mission;
        internal readonly Vector3 Position;
        internal readonly float OccurredAt;
        internal readonly GameObject Shooter;

        internal CanisterExplosionEvent(MarsInvasion mission, Vector3 position, GameObject source)
        {
            Mission = mission;
            Position = position;
            OccurredAt = Time.time;
            Shooter = source && source.TryGetComponent<WeaponController>(out var weapon) && weapon.Owner
                ? weapon.Owner : source;
        }
    }

    internal sealed class StreetGunfireEvent : GameEvent
    {
        internal readonly MarsInvasion Mission;
        internal readonly Vector3 Origin, End;
        internal readonly float OccurredAt;

        internal StreetGunfireEvent(MarsInvasion mission, Vector3 origin, Vector3 end)
        {
            Mission = mission;
            Origin = origin;
            End = end;
            OccurredAt = Time.time;
        }
    }

    internal sealed partial class MarsInvasion
    {
        readonly Queue<GameEvent> battleEvents = new();
        CanisterExplosionEvent witnessedBlast;
        float nextMaximeReaction;
        float nextStreetAlarm;

        void ListenForBattleEvents()
        {
            EventManager.AddListener<StreetGunfireEvent>(AlertOpeningResidents);
            EventManager.AddListener<CanisterExplosionEvent>(AlertSoldiers);
            EventManager.AddListener<CanisterExplosionEvent>(AlertCivilians);
            EventManager.AddListener<CanisterExplosionEvent>(RecordMaximeWitness);
        }

        void StopBattleEvents()
        {
            EventManager.RemoveListener<StreetGunfireEvent>(AlertOpeningResidents);
            if (men != null)
                foreach (var resident in men)
                    if (resident)
                    {
                        CivilianEvacuation.Forget(resident.transform);
                        resident.GetComponent<PenalColonyActor>()?.SetShelterPose(false);
                    }
            EventManager.RemoveListener<CanisterExplosionEvent>(AlertSoldiers);
            EventManager.RemoveListener<CanisterExplosionEvent>(AlertCivilians);
            EventManager.RemoveListener<CanisterExplosionEvent>(RecordMaximeWitness);
            battleEvents.Clear();
            witnessedBlast = null;
            nextMaximeReaction = 0f;
            nextStreetAlarm = 0f;
        }

        void TickBattleEvents()
        {
            if (Time.timeScale <= 0f || PhotoMode.IsActive) return;
            // A listener can publish another event. Handle it on the next tick.
            int pending = battleEvents.Count;
            for (int i = 0; i < pending && battleEvents.Count > 0; i++)
                EventManager.Broadcast(battleEvents.Dequeue());

            if (witnessedBlast == null || Time.time < witnessedBlast.OccurredAt + 1.2f) return;
            var blast = witnessedBlast;
            witnessedBlast = null;
            if (!MaximeAvailable() || Time.time > blast.OccurredAt + 4f ||
                (may.position - blast.Position).sqrMagnitude > 625f) return;

            // A silent check of the blast site, then resume the normal cover and fire cycle.
            Face(may, blast.Position);
            nextSupport = Mathf.Max(nextSupport, Time.time + .6f);
            maySeekCoverAt = Time.time + .6f;
            nextMaximeReaction = Time.time + 10f;
        }

        void AlertSoldiers(CanisterExplosionEvent blast)
        {
            if (blast.Mission != this) return;
            foreach (var enemy in attackers)
            {
                if (!enemy.Alive || enemy.Friendly || enemy.Deploying || !enemy.Body.activeInHierarchy ||
                    enemy.Body.transform == escapeCommander) continue;
                float distance = (enemy.Aim - blast.Position).sqrMagnitude;
                if (distance > 324f || (distance > 64f &&
                    !LineOfFire(enemy.Aim, blast.Position, enemy.Body.transform, null))) continue;

                enemy.Target = null;
                enemy.BlastShooter = null;
                if (blast.Shooter && player && !player.IsDead && blast.Shooter.transform.IsChildOf(player.transform) &&
                    (enemy.Aim - player.transform.position).sqrMagnitude <= 36f * 36f &&
                    Vector3.Dot(enemy.Body.transform.forward, player.transform.position - enemy.Aim) >= 0f &&
                    LineOfFire(enemy.Aim, StreetTargetPoint(player.transform, HumanHitRegion.Body),
                        enemy.Body.transform, player.transform))
                    enemy.BlastShooter = player.transform;
                enemy.NextCoverCheck = 0f;
                enemy.BlastAlertUntil = Time.time + 2.4f;
                enemy.NextShot = Mathf.Max(enemy.NextShot, Time.time + .7f);
            }
        }

        void AlertCivilians(CanisterExplosionEvent blast)
        {
            if (blast.Mission != this) return;
            CivilianEvacuation.RaiseAlarm(new[] { blast.Position }, 24f, 14f, WitnessedBlast, prioritySeconds: 4f);
            AlertOpeningResidents(blast.Position, blast.Position, 24f, 4f);
        }

        internal void ReportStreetGunfire(Vector3 origin, Vector3 end)
        {
            if (phase == Phase.Battle && isActiveAndEnabled && men != null && !squadArrivalRoot)
                battleEvents.Enqueue(new StreetGunfireEvent(this, origin, end));
        }

        void AlertOpeningResidents(StreetGunfireEvent shot)
        {
            if (shot.Mission != this || Time.time - shot.OccurredAt > 1f) return;
            AlertOpeningResidents(shot.Origin, shot.End, 20f, 1.5f);
            if (Time.time < nextStreetAlarm) return;
            nextStreetAlarm = Time.time + 1.25f;
            CivilianEvacuation.RaiseAlarm(new[] { shot.Origin, shot.End }, 24f, 14f, WitnessedBlast, 1.5f);
        }

        void AlertOpeningResidents(Vector3 origin, Vector3 end, float range, float priority)
        {
            if (men == null) return;
            Vector3 segment = end - origin;
            foreach (var resident in men)
            {
                if (!resident || !resident.activeInHierarchy) continue;
                var actor = resident.transform;
                Vector3 chest = actor.position + Vector3.up;
                float fraction = Mathf.Clamp01(Vector3.Dot(chest - origin, segment) /
                    Mathf.Max(.001f, segment.sqrMagnitude));
                Vector3 nearest = origin + segment * fraction;
                bool nearMiss = (chest - nearest).sqrMagnitude <= 9f;
                if (nearMiss && !LineOfFire(chest, nearest, actor, null)) continue;
                if (!nearMiss && ((chest - origin).sqrMagnitude > range * range ||
                    !WitnessedBlast(actor, origin))) continue;
                CivilianEvacuation.Alert(actor, nearMiss ? nearest : origin, 14f, priority);
                if (nearMiss && resident.TryGetComponent<PenalColonyActor>(out var motion))
                    motion.ReactToNearMiss();
            }
        }

        void TickOpeningResidents()
        {
            if (men == null || squadArrivalRoot || Time.timeScale <= 0f || PhotoMode.IsActive) return;
            foreach (var resident in men)
            {
                if (!resident || !resident.activeInHierarchy ||
                    !resident.TryGetComponent<PenalColonyActor>(out var motion)) continue;
                var actor = resident.transform;
                bool fleeing = CivilianEvacuation.Tick(actor, null, out float speed);
                motion.SetLocomotion(speed);
                motion.SetShelterPose(fleeing && speed <= 0f);
            }
        }

        static bool WitnessedBlast(Transform actor, Vector3 point)
        {
            Vector3 ear = actor.position + Vector3.up * 1.45f;
            return (ear - point).sqrMagnitude <= 100f || LineOfFire(ear, point, actor, null);
        }

        bool MaximeAvailable() => may && may.gameObject.activeInHierarchy && player && !player.IsDead &&
            !MayInPickup && !InvasionTacticalCamera.IsControlledPartner(may) && !squadArrivalRoot &&
            !cinema && mayLeapDuration <= 0f && !CivilianMedicalResponse.IsDowned(may);

        void RecordMaximeWitness(CanisterExplosionEvent blast)
        {
            if (blast.Mission != this || !MaximeAvailable() || Time.time < nextMaximeReaction ||
                witnessedBlast != null) return;
            Vector3 eye = may.position + Vector3.up * 1.55f;
            Vector3 delta = blast.Position - eye;
            if (delta.sqrMagnitude > 400f || Vector3.Dot(may.forward, delta) < 0f ||
                !LineOfFire(eye, blast.Position, may, null)) return;
            witnessedBlast = blast;
        }
    }
}
