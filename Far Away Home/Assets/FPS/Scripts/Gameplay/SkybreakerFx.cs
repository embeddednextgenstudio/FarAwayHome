using System.Collections.Generic;
using System.Text;
using Unity.FPS.Game;
using UnityEngine;
using Fx = FarAwayHome.Gameplay.LatticeCarbineFx;

namespace FarAwayHome.Gameplay
{
    // Skybreaker look and effects. Needs LatticeCarbineFx.cs and SciFiGlow.shader.
    public sealed class SkybreakerFx : MonoBehaviour
    {
        static readonly Color Plasma = new(0.35f, 1f, 0.25f), WhiteHot = new(0.9f, 1f, 0.85f), Fire = new(1f, 0.5f, 0.08f);

        [Tooltip("Tint applied to the launcher's solid parts")]
        public Color hullTint = new(0.17f, 0.2f, 0.25f, 1f);

        [Tooltip("Launcher size and position in view")]
        public float viewScale = 0.8f;
        public Vector3 viewOffset = new(0.04f, -0.05f, 0f);

        WeaponController weapon;
        float nextHazeCheck;
        Transform anchor;
        readonly LineRenderer[] rings = new LineRenderer[3];
        readonly HashSet<ProjectileBase> tracked = new();
        bool instant, placed;
        Material gunmetal;
        readonly List<Renderer> hulls = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var host = new GameObject("Skybreaker FX installer");
            DontDestroyOnLoad(host);
            host.AddComponent<Installer>();
        }

        sealed class Installer : MonoBehaviour
        {
            float next;
            void Update()
            {
                if (Time.unscaledTime < next || !Fx.MakeMaterials()) return;
                next = Time.unscaledTime + 1f;
                foreach (var w in FindObjectsByType<WeaponController>())
                    if (w.WeaponName != null && w.WeaponName.Contains("Skybreaker") && w.WeaponMuzzle && !w.GetComponent<SkybreakerFx>())
                        w.gameObject.AddComponent<SkybreakerFx>();
            }
        }

        void Start()
        {
            weapon = GetComponent<WeaponController>();
            Repaint();
            if (weapon.WeaponRoot)
            {
                // Smaller and lower, so it blocks less of the view. Applied before the rings are sized.
                weapon.WeaponRoot.transform.localScale *= viewScale;
                weapon.WeaponRoot.transform.localPosition += viewOffset;
            }

            int layer = weapon.WeaponMuzzle.gameObject.layer;
            var existing = weapon.WeaponRoot ? weapon.WeaponRoot.GetComponentInChildren<Renderer>(true) : null;
            if (existing) layer = existing.gameObject.layer;

            anchor = new GameObject("Skybreaker rings").transform;
            anchor.SetParent(weapon.WeaponMuzzle, false);
            Vector3 s = weapon.WeaponMuzzle.lossyScale;
            anchor.localScale = new Vector3(1f / Mathf.Max(.001f, Mathf.Abs(s.x)), 1f / Mathf.Max(.001f, Mathf.Abs(s.y)), 1f / Mathf.Max(.001f, Mathf.Abs(s.z)));

            for (int i = 0; i < rings.Length; i++)
            {
                rings[i] = Fx.Line("Charge ring", anchor, layer, 0.009f, 32);
                rings[i].useWorldSpace = false;
                rings[i].transform.localPosition = new Vector3(0, 0, -0.03f - i * 0.07f);
            }

            weapon.OnInstantShotResolved += OnResolved;
            weapon.OnShootProcessed += OnFired;
        }

        void OnDestroy()
        {
            if (weapon)
            {
                weapon.OnInstantShotResolved -= OnResolved;
                weapon.OnShootProcessed -= OnFired;
            }
            if (anchor) Destroy(anchor.gameObject);
            if (gunmetal) Destroy(gunmetal);
        }

        // Replaces the launcher's hull material outright; tinting it had no visible effect.
        void Repaint()
        {
            if (!weapon.WeaponRoot) return;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!lit) return;
            gunmetal = new Material(lit) { name = "Skybreaker gunmetal" };
            gunmetal.SetColor("_BaseColor", hullTint);
            gunmetal.SetFloat("_Metallic", 0.65f);
            gunmetal.SetFloat("_Smoothness", 0.5f);

            var report = new StringBuilder("Skybreaker renderers and materials:\n");
            foreach (var renderer in weapon.WeaponRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is not MeshRenderer && renderer is not SkinnedMeshRenderer) continue;
                var materials = renderer.sharedMaterials;
                foreach (var m in materials)
                    if (m) report.AppendLine($"{renderer.name} | {m.name} | {m.shader.name}");

                string n = renderer.name;
                bool hull = n == "Secondary_Weapon" || n == "Mesh_Weapon_Secondary" || n == "Secondary_Weapon_Disc_Frame";
                if (!hull) continue;
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = gunmetal;
                    renderer.SetPropertyBlock(null, i);
                }
                renderer.sharedMaterials = materials;
                hulls.Add(renderer);
            }
            Debug.Log(report.ToString(), this);
        }

        // How far the launcher sticks out past the muzzle point, so the rings sit in front of it.
        float FrontOfHull()
        {
            var muzzle = weapon.WeaponMuzzle;
            float front = 0f;
            foreach (var hull in hulls)
            {
                Bounds box = hull.bounds;
                Vector3 f = muzzle.forward;
                float reach = Vector3.Dot(box.center - muzzle.position, f) +
                              Mathf.Abs(f.x) * box.extents.x + Mathf.Abs(f.y) * box.extents.y + Mathf.Abs(f.z) * box.extents.z;
                front = Mathf.Max(front, reach);
            }
            return Mathf.Min(front, 0.6f);
        }

        // The launcher's overheat particles stay on while it reloads and block the aim.
        void HideHaze()
        {
            if (!weapon.WeaponRoot || Time.unscaledTime < nextHazeCheck) return;
            nextHazeCheck = Time.unscaledTime + 0.25f;
            foreach (var haze in weapon.WeaponRoot.GetComponentsInChildren<ParticleSystemRenderer>(true))
                haze.enabled = false;
        }

        // Rings double as a reload gauge: they refill from red to green.
        void LateUpdate()
        {
            anchor.gameObject.SetActive(weapon.IsWeaponActive);
            if (!weapon.IsWeaponActive) return;
            HideHaze();
            if (!placed) // bounds are only reliable once the launcher is showing
            {
                placed = true;
                float front = FrontOfHull();
                for (int i = 0; i < rings.Length; i++)
                    rings[i].transform.localPosition = new Vector3(0, 0, front + 0.03f + i * 0.05f);
            }
            float charge = Mathf.Clamp01(weapon.CurrentAmmoRatio);
            Color colour = charge >= 1f ? Plasma : Color.Lerp(new Color(1f, 0.15f, 0.05f), Fire, charge);
            for (int i = 0; i < rings.Length; i++)
            {
                var ring = rings[i];
                float radius = 0.12f + i * 0.018f;
                float arc = Mathf.Clamp01(charge * 3f - i) * Mathf.PI * 1.75f;
                ring.enabled = arc > 0.01f;
                float turn = Time.time * (i % 2 == 0 ? 1.6f : -2.3f);
                for (int p = 0; p < 32; p++)
                {
                    float a = turn + arc * p / 31f;
                    ring.SetPosition(p, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0));
                }
                Fx.Colour(ring, colour);
            }
        }

        void OnResolved(ShotResult shot)
        {
            instant = true;
            Rocket(null, weapon.WeaponMuzzle.position, shot.End);
        }

        void OnFired()
        {
            var muzzle = weapon.WeaponMuzzle;
            Vector3 origin = muzzle.position, forward = muzzle.forward;
            Flash(origin + forward * 0.1f, 0.45f, 0.1f, WhiteHot, Plasma);
            Flash(origin - forward * 1.1f, 0.8f, 0.2f, Fire, Fire); // backblast
            for (int i = 0; i < 3; i++)
                Ring(origin + forward * (0.35f + i * 0.45f), forward, 0.3f + i * 0.2f, 0.2f + i * 0.07f, Plasma);
            Glow(origin, Plasma, 10f, 4f, 0.25f);

            if (!instant)
                foreach (var projectile in FindObjectsByType<ProjectileBase>())
                    if (!tracked.Contains(projectile) && (projectile.transform.position - origin).sqrMagnitude < 4f)
                    {
                        tracked.Add(projectile);
                        Rocket(projectile, origin, origin + forward * 200f);
                    }
            instant = false;
        }

        // Follows the real projectile when there is one, otherwise flies to the known hit point.
        void Rocket(ProjectileBase projectile, Vector3 from, Vector3 to)
        {
            var head = Fx.Quad("Skybreaker warhead", null, 0, out _);
            head.position = from;
            var tail = new GameObject("Trail");
            tail.transform.SetParent(head, false);
            var trail = tail.AddComponent<TrailRenderer>(); // on a child: one renderer per object
            trail.sharedMaterial = Fx.line;
            trail.time = 0.45f;
            trail.widthCurve = AnimationCurve.Linear(0f, 0.16f, 1f, 0f);
            trail.emitting = false; // starts a few metres out, so it cannot fill the screen
            trail.minVertexDistance = 0.3f;
            trail.startColor = Plasma;
            trail.endColor = new Color(0.1f, 0.5f, 0.1f, 0f);

            var runner = head.gameObject.AddComponent<Flight>();
            runner.trail = trail;
            runner.projectile = projectile;
            runner.follow = projectile;
            runner.from = from;
            runner.to = to;
            Fx.Tint(head, WhiteHot);
            head.localScale = Vector3.one * 0.5f;
        }

        sealed class Flight : MonoBehaviour
        {
            public TrailRenderer trail;
            public ProjectileBase projectile;
            public bool follow;
            public Vector3 from, to;
            Vector3 direction;
            float age;
            bool done;

            void LateUpdate()
            {
                if (done) return;
                age += Time.deltaTime;
                if (trail && !trail.emitting && (transform.position - from).sqrMagnitude > 9f) trail.emitting = true;
                if (Camera.main) transform.rotation = Camera.main.transform.rotation;

                if (follow && projectile)
                {
                    Vector3 step = projectile.transform.position - transform.position;
                    if (step.sqrMagnitude > .0001f) direction = step.normalized;
                    transform.position = projectile.transform.position;
                    if (age > 4f) Finish();
                    return;
                }
                if (follow)
                {
                    // The projectile is gone: find the surface it was about to hit.
                    bool hit = Physics.Raycast(transform.position - direction, direction, out var info, 8f, ~0, QueryTriggerInteraction.Ignore);
                    Explode(hit ? info.point : transform.position, hit ? info.normal : -direction, hit);
                    Finish();
                    return;
                }

                float distance = Vector3.Distance(from, to);
                float travelled = age * 155f;
                transform.position = Vector3.MoveTowards(from, to, travelled);
                if (travelled < distance) return;
                Vector3 back = (from - to).normalized;
                bool surface = Physics.Raycast(to + back * 0.5f, -back, out var point, 1f, ~0, QueryTriggerInteraction.Ignore);
                Explode(to, surface ? point.normal : back, surface);
                Finish();
            }

            void Finish()
            {
                done = true;
                GetComponent<Renderer>().enabled = false;
                Destroy(gameObject, 0.5f); // let the trail fade
            }
        }

        static void Explode(Vector3 point, Vector3 normal, bool onSurface)
        {
            Vector3 centre = point + normal * 0.6f;
            Flash(centre, 9f, 0.18f, WhiteHot, Plasma);
            Flash(centre, 5f, 0.7f, Fire, new Color(0.6f, 0.08f, 0f));
            for (int i = 0; i < 7; i++)
                Flash(centre + Random.insideUnitSphere * 2f, Random.Range(1.5f, 3.5f), Random.Range(0.4f, 1f), Plasma, Fire);
            Ring(point + normal * 0.15f, normal, 9f, 0.6f, Plasma);
            if (onSurface) Ring(point + normal * 0.3f, normal, 5f, 0.9f, Fire);
            Glow(centre, Plasma, 30f, 12f, 0.6f);

            for (int i = 0; i < 30; i++)
            {
                var ember = Fx.Line("Skybreaker ember", null, 0, 0.07f, 2);
                Vector3 velocity = (normal + Random.onUnitSphere).normalized * Random.Range(6f, 18f);
                var burst = ember.gameObject.AddComponent<Fx.Burst>();
                burst.life = Random.Range(0.6f, 1.4f);
                float life = burst.life;
                burst.step = t =>
                {
                    float seconds = t * life;
                    Vector3 head = point + velocity * seconds + Physics.gravity * (0.5f * seconds * seconds);
                    ember.SetPosition(0, head);
                    ember.SetPosition(1, head - (velocity + Physics.gravity * seconds) * 0.04f);
                    Fx.Colour(ember, Color.Lerp(WhiteHot, Fire, t * 2f) * new Color(1, 1, 1, 1 - t));
                };
                burst.step(0f);
            }
        }

        static void Flash(Vector3 position, float size, float life, Color start, Color end)
        {
            var quad = Fx.Quad("Skybreaker flash", null, 0, out _);
            quad.position = position;
            var burst = quad.gameObject.AddComponent<Fx.Burst>();
            burst.life = life;
            burst.step = t =>
            {
                if (Camera.main) quad.rotation = Camera.main.transform.rotation;
                quad.localScale = Vector3.one * size * Mathf.Lerp(0.35f, 1f, 1 - (1 - t) * (1 - t));
                Fx.Tint(quad, Color.Lerp(start, end, t) * new Color(1, 1, 1, 1 - t));
            };
            burst.step(0f);
        }

        static void Ring(Vector3 position, Vector3 normal, float radius, float life, Color colour)
        {
            var ring = Fx.Line("Skybreaker shockwave", null, 0, 0.1f, 40);
            ring.loop = true;
            ring.useWorldSpace = false;
            ring.transform.SetPositionAndRotation(position, Quaternion.LookRotation(normal));
            for (int i = 0; i < 40; i++)
            {
                float a = i * Mathf.PI / 20f;
                ring.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0));
            }
            var burst = ring.gameObject.AddComponent<Fx.Burst>();
            burst.life = life;
            burst.step = t =>
            {
                float size = Mathf.Lerp(0.05f, radius, 1 - (1 - t) * (1 - t));
                ring.transform.localScale = Vector3.one * size;
                ring.widthMultiplier = radius * 0.09f * (1 - t);
                Fx.Colour(ring, colour * new Color(1, 1, 1, 1 - t));
            };
            burst.step(0f);
        }

        static void Glow(Vector3 position, Color colour, float range, float intensity, float life)
        {
            var light = new GameObject("Skybreaker light").AddComponent<Light>();
            light.transform.position = position;
            light.type = LightType.Point;
            light.color = colour;
            light.range = range;
            var burst = light.gameObject.AddComponent<Fx.Burst>();
            burst.life = life;
            burst.step = t => light.intensity = intensity * (1 - t) * (1 - t);
            burst.step(0f);
        }
    }
}
