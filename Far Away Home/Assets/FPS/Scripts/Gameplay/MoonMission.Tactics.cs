using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Mission 3 combat: enemies keep range, flank and fall back, warn before firing,
    // lob slow low-gravity grenades, and the mech stomps a shockwave you can jump.
    public sealed partial class MoonHostile
    {
        const float AimTime = .6f, DodgeDistance = 1.3f;
        static Material warning;
        float aimUntil, nextGrenade, nextStomp, strafeUntil;
        float strafeSide = 1f;
        Vector3 lockedPoint;

        static Material Warning => warning ? warning : warning =
            new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(1f, .12f, .05f) };

        // Direction to move in, instead of walking straight at the player.
        Vector3 TacticalMove(Vector3 flat, bool sees)
        {
            if (!sees) return flat.magnitude > .15f ? flat.normalized : Vector3.zero;
            if (Heavy) return flat.magnitude > 7f ? flat.normalized : Vector3.zero;
            if (Time.time > strafeUntil)
            {
                strafeUntil = Time.time + Random.Range(1.4f, 3f);
                strafeSide = Random.value < .5f ? -1f : 1f;
            }
            // Stand still while lining up a shot, so the player can read it.
            if (aimUntil > 0f && !flying) return Vector3.zero;
            Vector3 toward = flat.normalized;
            Vector3 side = Vector3.Cross(Vector3.up, toward) * strafeSide;
            bool hurt = health.GetRatio() < .4f;
            float near = hurt ? 13f : 7f, far = hurt ? 18f : 12f;
            if (flat.magnitude > far) return (toward + side * .5f).normalized;
            if (flat.magnitude < near) return (side * .5f - toward).normalized;
            return side;
        }

        // Shows a red sight line first. Returns true when the shot should be resolved.
        bool Telegraph(ref Vector3 target, bool defending)
        {
            if (defending) return true;
            if (aimUntil <= 0f)
            {
                aimUntil = Time.time + (Heavy ? 1.1f : AimTime);
                lockedPoint = target;
                Line(AimPoint, lockedPoint - Vector3.up * .25f, Heavy ? .09f : .025f, aimUntil - Time.time);
                return false;
            }
            if (Time.time < aimUntil) return false;
            aimUntil = 0f;
            if ((target - lockedPoint).magnitude <= DodgeDistance) return true;
            // Dodged: the shot goes where the player was.
            if (combat) combat.Fire();
            HellraizerPulse.DrawArc(AimPoint, lockedPoint);
            nextShot = Time.time + (Heavy ? 3.5f : 1.3f);
            return false;
        }

        void TickSpecial(bool sees, float distance)
        {
            if (flying || !sees) return;
            if (nextGrenade <= 0f) nextGrenade = Time.time + Random.Range(6f, 11f);
            if (nextStomp <= 0f) nextStomp = Time.time + 5f;
            if (Heavy)
            {
                // Below half health the mech gets angrier.
                if (Time.time >= nextStomp && distance < 14f)
                {
                    nextStomp = Time.time + (health.GetRatio() < .5f ? 4.5f : 7f);
                    Hazard.Create(transform, player, transform.position, false);
                }
            }
            else if (Soldier && Time.time >= nextGrenade && distance > 6f && distance < 22f)
            {
                nextGrenade = Time.time + Random.Range(9f, 14f);
                Hazard.Create(transform, player, player.transform.position, true);
            }
        }

        static void Line(Vector3 from, Vector3 to, float width, float life)
        {
            var line = new GameObject("Aim warning").AddComponent<LineRenderer>();
            line.sharedMaterial = Warning;
            line.startWidth = line.endWidth = width;
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            Destroy(line.gameObject, life);
        }

        // A grenade's blast circle, or an expanding shockwave.
        sealed class Hazard : MonoBehaviour
        {
            const float BlastRadius = 3.5f, Fuse = 1.8f, WaveRadius = 12f, WaveSpeed = 8f;
            PlayerCharacterController player;
            LineRenderer ring;
            Transform shell, source;
            Vector3 thrownFrom;
            float age;
            bool grenade, hit;

            internal static void Create(Transform source, PlayerCharacterController player, Vector3 centre, bool grenade)
            {
                var hazard = new GameObject(grenade ? "Lunar grenade" : "Mech shockwave").AddComponent<Hazard>();
                // Parented to the district so leaving the area removes it.
                hazard.transform.SetParent(source.parent, false);
                hazard.transform.position = centre;
                hazard.player = player;
                hazard.source = source;
                hazard.grenade = grenade;
                hazard.thrownFrom = source.position + Vector3.up * 1.5f;
                hazard.ring = hazard.gameObject.AddComponent<LineRenderer>();
                hazard.ring.sharedMaterial = Warning;
                hazard.ring.useWorldSpace = true;
                hazard.ring.loop = true;
                hazard.ring.positionCount = 48;
                hazard.ring.startWidth = hazard.ring.endWidth = grenade ? .08f : .22f;
                if (!grenade) return;
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(ball.GetComponent<Collider>());
                ball.GetComponent<Renderer>().sharedMaterial = Warning;
                hazard.shell = ball.transform;
                hazard.shell.SetParent(hazard.transform, false);
                hazard.shell.localScale = Vector3.one * .22f;
            }

            void Update()
            {
                if (!player) { Destroy(gameObject); return; }
                age += Time.deltaTime;
                float radius = grenade ? BlastRadius : age * WaveSpeed;
                for (int i = 0; i < 48; i++)
                {
                    float angle = i * Mathf.PI / 24f;
                    ring.SetPosition(i, transform.position +
                        new Vector3(Mathf.Cos(angle) * radius, .12f, Mathf.Sin(angle) * radius));
                }
                Vector3 offset = player.transform.position - transform.position;
                float flat = Vector3.ProjectOnPlane(offset, Vector3.up).magnitude;
                if (grenade)
                {
                    float t = Mathf.Clamp01(age / Fuse);
                    shell.position = Vector3.Lerp(thrownFrom, transform.position + Vector3.up * .15f, t) +
                        Vector3.up * (Mathf.Sin(t * Mathf.PI) * 3.5f);
                    if (age < Fuse) return;
                    if (flat < BlastRadius && Mathf.Abs(offset.y) < 2.5f) Damage(24f);
                    var flash = new GameObject("Blast flash").AddComponent<Light>();
                    flash.transform.position = transform.position + Vector3.up;
                    flash.color = new Color(1f, .5f, .2f);
                    flash.range = 10f;
                    flash.intensity = 30f;
                    Destroy(flash.gameObject, .12f);
                    Destroy(gameObject);
                    return;
                }
                if (!hit && Mathf.Abs(flat - radius) < .6f && player.IsGrounded && Mathf.Abs(offset.y) < 1.5f)
                {
                    hit = true;
                    Damage(20f);
                }
                if (radius >= WaveRadius) Destroy(gameObject);
            }

            void Damage(float amount)
            {
                var start = transform.position + Vector3.up*.45f;
                var direction = player.transform.position + Vector3.up - start;
                if (HellraizerPulse.FirstHit(start,direction.normalized,direction.magnitude,
                    source ? source.gameObject : null,out var hit) && !hit.transform.IsChildOf(player.transform)) return;
                var health = player.GetComponent<Unity.FPS.Game.Health>();
                if (health) health.TakeDamage(amount, source ? source.gameObject : null);
            }
        }
    }
}
