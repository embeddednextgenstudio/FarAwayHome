using System.Collections.Generic;
using System.Reflection;
using Unity.FPS.Game;
using UnityEngine;
using Fx = FarAwayHome.Gameplay.LatticeCarbineFx;

namespace FarAwayHome.Gameplay
{
    // Kiln Shotgun effects, plus soft textures for the old particles that drew as squares.
    // Needs LatticeCarbineFx.cs and SciFiGlow.shader.
    public sealed class KilnShotgunFx : MonoBehaviour
    {
        static readonly Color Ember = new(1f, 0.45f, 0.06f), WhiteHot = new(1f, 0.9f, 0.65f);
        static Material soft;

        WeaponController weapon;
        Light glow;
        float flash;
        readonly List<ShotResult> pellets = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var host = new GameObject("Kiln FX installer");
            DontDestroyOnLoad(host);
            host.AddComponent<Installer>();
        }

        sealed class Installer : MonoBehaviour
        {
            float next;
            void Update()
            {
                if (Time.unscaledTime < next || !Fx.MakeMaterials()) return;
                next = Time.unscaledTime + 0.5f;
                SoftenOldParticles();
                foreach (var w in FindObjectsByType<WeaponController>())
                    if (w.WeaponName == "Kiln Shotgun" && w.WeaponMuzzle && !w.GetComponent<KilnShotgunFx>())
                        w.gameObject.AddComponent<KilnShotgunFx>();
            }
        }

        static void SoftenOldParticles()
        {
            if (!soft)
            {
                soft = new Material(Fx.dot);
                soft.SetColor("_Color", Color.white * 1.5f);
                // Shot and impact sparks create their material only if this is still empty.
                var field = typeof(FAHProceduralCombatFX).GetField("sparkMaterial", BindingFlags.NonPublic | BindingFlags.Static);
                field?.SetValue(null, soft);
            }
            foreach (var particles in FindObjectsByType<ParticleSystemRenderer>())
            {
                var material = particles.sharedMaterial;
                if (!material) continue;
                if (particles.name == "Combat impact particles") particles.sharedMaterial = soft;
                else if (material.name == "Street gunfire particles") material.mainTexture = Fx.dot.mainTexture;
            }
        }

        void Start()
        {
            weapon = GetComponent<WeaponController>();
            glow = new GameObject("Kiln light").AddComponent<Light>();
            glow.transform.SetParent(weapon.WeaponMuzzle, false);
            glow.type = LightType.Point;
            glow.color = Ember;
            glow.range = 9f;
            glow.intensity = 0f;
            weapon.OnInstantShotResolved += OnPellet;
            weapon.OnShootProcessed += OnFired;
        }

        void OnDestroy()
        {
            if (!weapon) return;
            weapon.OnInstantShotResolved -= OnPellet;
            weapon.OnShootProcessed -= OnFired;
        }

        void Update()
        {
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 7f);
            if (glow) glow.intensity = flash * flash * 5f;
        }

        void OnPellet(ShotResult shot) => pellets.Add(shot);

        void OnFired()
        {
            flash = 1f;
            var muzzle = weapon.WeaponMuzzle;
            Vector3 origin = muzzle.position, forward = muzzle.forward;
            Fireball(origin + forward * 0.08f);
            Shockwave(origin + forward * 0.25f, forward, 0.22f, 0.16f);
            Shockwave(origin + forward * 0.6f, forward, 0.4f, 0.24f);

            if (pellets.Count > 0)
            {
                foreach (var shot in pellets)
                {
                    Tracer(origin, shot.End);
                    if (shot.Collider)
                        Scorch(shot.End, shot.Normal.sqrMagnitude > .1f ? shot.Normal : -forward);
                }
            }
            else
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector3 direction = (forward + Random.insideUnitSphere * 0.06f).normalized;
                    bool hit = Physics.Raycast(origin, direction, out var info, 60f, ~0, QueryTriggerInteraction.Ignore);
                    Tracer(origin, hit ? info.point : origin + direction * 30f);
                    if (hit) Scorch(info.point, info.normal);
                }
            }
            pellets.Clear();
        }

        static void Fireball(Vector3 position)
        {
            var quad = Fx.Quad("Kiln flash", null, 0, out _);
            quad.position = position;
            var burst = quad.gameObject.AddComponent<Fx.Burst>();
            burst.life = 0.09f;
            burst.step = t =>
            {
                if (Camera.main) quad.rotation = Camera.main.transform.rotation;
                quad.localScale = Vector3.one * Mathf.Lerp(0.25f, 0.55f, t);
                Fx.Tint(quad, Color.Lerp(WhiteHot, Ember, t) * new Color(1, 1, 1, 1 - t));
            };
            burst.step(0f);
        }

        static void Shockwave(Vector3 position, Vector3 forward, float radius, float life)
        {
            var ring = Fx.Line("Kiln shockwave", null, 0, 0.04f, 24);
            ring.loop = true;
            ring.useWorldSpace = false;
            ring.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI / 12f;
                ring.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0));
            }
            var burst = ring.gameObject.AddComponent<Fx.Burst>();
            burst.life = life;
            burst.step = t =>
            {
                float size = Mathf.Lerp(0.04f, radius, 1 - (1 - t) * (1 - t));
                ring.transform.localScale = Vector3.one * size;
                ring.widthMultiplier = 0.05f * (1 - t);
                Fx.Colour(ring, new Color(1f, 0.6f, 0.2f, 0.8f * (1 - t)));
            };
            burst.step(0f);
        }

        static void Tracer(Vector3 from, Vector3 to)
        {
            var line = Fx.Line("Kiln pellet", null, 0, 0.035f, 2);
            var burst = line.gameObject.AddComponent<Fx.Burst>();
            burst.life = 0.1f;
            burst.step = t =>
            {
                // A short slug of light that races to the target.
                line.SetPosition(0, Vector3.Lerp(from, to, Mathf.Clamp01(t * 1.6f - 0.35f)));
                line.SetPosition(1, Vector3.Lerp(from, to, Mathf.Clamp01(t * 1.6f)));
                Fx.Colour(line, new Color(1f, 0.7f, 0.3f, 1 - t * 0.5f));
            };
            burst.step(0f);
        }

        static void Scorch(Vector3 point, Vector3 normal)
        {
            var quad = Fx.Quad("Kiln molten hit", null, 0, out _);
            quad.SetPositionAndRotation(point + normal * 0.015f, Quaternion.LookRotation(-normal));
            var sparks = new LineRenderer[4];
            var velocity = new Vector3[4];
            for (int i = 0; i < sparks.Length; i++)
            {
                sparks[i] = Fx.Line("Ember", quad, 0, 0.018f, 2);
                velocity[i] = (normal + Random.onUnitSphere).normalized * Random.Range(1.5f, 4f);
            }
            var burst = quad.gameObject.AddComponent<Fx.Burst>();
            burst.life = 0.9f;
            burst.step = t =>
            {
                float seconds = t * 0.9f;
                quad.localScale = Vector3.one * Mathf.Lerp(0.3f, 0.12f, t);
                Fx.Tint(quad, Color.Lerp(WhiteHot, new Color(0.8f, 0.08f, 0f), t * 2f) * new Color(1, 1, 1, 1 - t));
                for (int i = 0; i < sparks.Length; i++)
                {
                    Vector3 head = point + velocity[i] * seconds + Physics.gravity * (0.5f * seconds * seconds);
                    sparks[i].SetPosition(0, head);
                    sparks[i].SetPosition(1, head - (velocity[i] + Physics.gravity * seconds) * 0.02f);
                    Fx.Colour(sparks[i], new Color(1f, 0.55f, 0.15f, Mathf.Clamp01(1 - t * 1.7f)));
                }
            };
            burst.step(0f);
        }
    }
}
