using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class HellraizerPulse : ProjectileBase
    {
        public override bool TryResolveInstantShot(WeaponController weapon, Vector3 direction, out ShotResult result)
        {
            var owner = weapon.Owner;
            var muzzle = weapon.WeaponMuzzle.position;
            var player = owner ? owner.GetComponent<PlayerCharacterController>() : null;
            var camera = player ? player.PlayerCamera : null;
            Vector3 origin = camera ? camera.transform.position : muzzle;
            Vector3 forward = camera ? camera.transform.forward : direction;
            bool found = FirstHit(origin, forward, 95f, owner, out var hit);
            Vector3 end = found ? hit.point : origin + forward * 95f;
            if (FirstHit(muzzle, (end - muzzle).normalized, Vector3.Distance(muzzle, end) + .05f, owner, out var blocked))
            {
                found = true;
                hit = blocked;
                end = hit.point;
            }
            float damage = 0;
            DrawArc(muzzle, end);
            var first = found ? TargetHealth(hit.collider) : null;
            if (IsHostile(first, owner))
            {
                var candidates = FindObjectsByType<Health>();
                damage = Apply(first, 32f, owner);
                var struck = new HashSet<Health> { first };
                var current = first;
                for (int i = 0; i < 4; i++)
                {
                    Health nearest = null;
                    float distance = 7f;
                    Vector3 start = AimPoint(current);
                    foreach (var target in candidates)
                    {
                        if (!IsHostile(target, owner) || struck.Contains(target)) continue;
                        var offset = AimPoint(target) - start;
                        float length = offset.magnitude;
                        if (length >= distance || length < .01f) continue;
                        if (!FirstHit(start, offset.normalized, length + .1f, current.gameObject, out var obstruction) ||
                            TargetHealth(obstruction.collider) != target) continue;
                        nearest = target;
                        distance = length;
                    }
                    if (!nearest) break;
                    DrawArc(start, AimPoint(nearest));
                    var moon = nearest.GetComponent<MoonHostile>();
                    damage += Apply(nearest, moon && moon.Heavy ? 10f : 20f, owner);
                    struck.Add(nearest);
                    current = nearest;
                }
            }
            result = new ShotResult(muzzle, end, found ? hit.collider : null, damage);
            return true;
        }

        static Health TargetHealth(Collider collider)
        {
            if (!collider) return null;
            var damageable = collider.GetComponentInParent<Damageable>();
            return damageable ? damageable.Health : null;
        }

        static bool IsHostile(Health target, GameObject owner)
        {
            if (!target || !target.gameObject.activeInHierarchy || target.CurrentHealth <= 0f || target.gameObject == owner)
                return false;
            if (target.TryGetComponent<MoonHostile>(out var moon)) return moon.Alive;
            var enemy = target.GetComponent<Unity.FPS.AI.EnemyController>();
            var actor = target.GetComponent<Actor>();
            var friendly = owner ? owner.GetComponent<Actor>() : null;
            return enemy && enemy.isActiveAndEnabled && actor && friendly && actor.Affiliation != friendly.Affiliation;
        }

        static Vector3 AimPoint(Health target)
        {
            if (target.TryGetComponent<MoonHostile>(out var moon)) return moon.AimPoint;
            if (target.TryGetComponent<Actor>(out var actor) && actor.AimPoint) return actor.AimPoint.position;
            return target.transform.position + Vector3.up;
        }

        static float Apply(Health target, float damage, GameObject owner)
        {
            float before = target.CurrentHealth;
            target.TakeDamage(damage, owner);
            return before - target.CurrentHealth;
        }

        internal static bool FirstHit(Vector3 origin, Vector3 direction, float distance, GameObject ignored, out RaycastHit result)
        {
            result = default;
            float closest = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(origin, direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= closest || ignored && hit.collider.transform.IsChildOf(ignored.transform)) continue;
                closest = hit.distance;
                result = hit;
            }
            return result.collider;
        }

        internal static void DrawArc(Vector3 start, Vector3 end)
        {
            var arc = new GameObject("Hellraizer pulse");
            var line = arc.AddComponent<LineRenderer>();
            var shader = Shader.Find("Sprites/Default");
            if (!shader) { Destroy(arc); return; }
            var material = new Material(shader);
            line.sharedMaterial = material;
            line.startColor = Color.white;
            line.endColor = Color.cyan;
            line.startWidth = .065f;
            line.endWidth = .025f;
            line.positionCount = 5;
            for (int i = 0; i < 5; i++)
                line.SetPosition(i, Vector3.Lerp(start, end, i / 4f) + (i == 0 || i == 4 ? Vector3.zero : Random.insideUnitSphere * .14f));
            Destroy(arc, .12f);
            Destroy(material, .13f);
        }
    }
}
