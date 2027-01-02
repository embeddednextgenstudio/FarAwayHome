using System;
using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    internal sealed class VehicleIntegrity : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int LegacyColor = Shader.PropertyToID("_Color");
        static Material smokeMaterial, flameMaterial, glassMaterial;
        static Mesh shardMesh;
        readonly List<PaintSlot> panels = new();
        readonly List<MeshRenderer> windows = new();
        readonly List<MeshRenderer> shatteredWindows = new();
        MaterialPropertyBlock paint;
        Health hull;
        Action wrecked, repaired;
        ParticleSystem smoke, fire;
        Light glow;
        Vector3 impact;
        bool hasImpact;
        float lastCollision = -2f;
        float effectScale = 1f;
        float displayedRepairProgress;
        internal bool Wrecked { get; private set; }
        internal bool HasRepairFire => Wrecked && displayedRepairProgress < .52f;

        readonly struct PaintSlot
        {
            public readonly MeshRenderer Renderer;
            public readonly int Index, Property;
            public readonly Color Original;

            public PaintSlot(MeshRenderer renderer, int index, int property, Color original)
            {
                Renderer = renderer;
                Index = index;
                Property = property;
                Original = original;
            }
        }

        internal static VehicleIntegrity Attach(GameObject vehicle, float durability, Action onWreck = null,
            bool proxyForWeapons = false, Action onRepair = null)
        {
            if (vehicle.TryGetComponent<VehicleIntegrity>(out var existing))
            {
                if (!existing.hull) existing.Configure(durability, onWreck, proxyForWeapons, onRepair);
                return existing;
            }
            var integrity = vehicle.AddComponent<VehicleIntegrity>();
            integrity.Configure(durability, onWreck, proxyForWeapons, onRepair);
            return integrity;
        }

        void Configure(float durability, Action onWreck, bool proxyForWeapons, Action onRepair)
        {
            paint = new MaterialPropertyBlock();
            if (!TryGetComponent<Health>(out hull))
            {
                hull = gameObject.AddComponent<Health>();
                hull.MaxHealth = durability;
                hull.Restore(durability);
            }
            if (!TryGetComponent<Damageable>(out _)) gameObject.AddComponent<Damageable>();
            wrecked = onWreck;
            repaired = onRepair;
            hull.OnDamaged += OnDamage;
            hull.OnDie += OnWreck;
            foreach (var panel in GetComponentsInChildren<MeshRenderer>())
            {
                if (!panel.enabled) continue;
                if (IsGlass(panel)) windows.Add(panel);
                else CapturePaint(panel);
            }
            if (MarsInvasion.TryGetModelBounds(transform, out var bounds))
            {
                effectScale = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z) * .22f, .65f, 3f);
                if (proxyForWeapons)
                {
                    var target = gameObject.AddComponent<BoxCollider>();
                    target.center = bounds.center;
                    target.size = bounds.size;
                    target.isTrigger = true;
                }
            }
        }

        static bool IsGlass(MeshRenderer panel)
        {
            string name = panel.name.ToLowerInvariant();
            if (name.Contains("headlight") || name.Contains("taillight") || name.Contains("mirror") ||
                name.Contains("frame") || name.Contains("trim")) return false;
            if (name.Contains("glass") || name.Contains("windshield") || name.Contains("windscreen") ||
                name.Contains("window") || name.Contains("canopy glazing")) return true;
            var materials = panel.sharedMaterials;
            if (materials.Length != 1 || !materials[0]) return false;
            string finish = materials[0].name.ToLowerInvariant();
            return finish.Contains("glass") || finish.Contains("windscreen") || finish.Contains("window");
        }

        void CapturePaint(MeshRenderer panel)
        {
            var materials = panel.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                if (!material) continue;
                int color = material.HasProperty(BaseColor) ? BaseColor : LegacyColor;
                if (!material.HasProperty(color)) continue;
                panel.GetPropertyBlock(paint, i);
                if (!paint.HasColor(color)) panel.GetPropertyBlock(paint);
                panels.Add(new PaintSlot(panel, i, color, paint.HasColor(color) ? paint.GetColor(color) : material.GetColor(color)));
            }
        }

        internal void RecordImpact(Vector3 point)
        {
            impact = point;
            hasImpact = true;
        }

        internal void ClearImpact() => hasImpact = false;

        internal void HitObstacle(float speed, Vector3 contact)
        {
            if (!hull || Wrecked || speed < 9f || Time.time < lastCollision + .45f) return;
            lastCollision = Time.time;
            RecordImpact(contact);
            hull.TakeDamage((speed - 8f) * 3.2f, null);
            ClearImpact();
        }

        void OnCollisionEnter(Collision collision)
        {
            if (collision.contactCount != 0) HitObstacle(collision.relativeVelocity.magnitude, collision.GetContact(0).point);
        }

        void OnDamage(float amount, GameObject source)
        {
            if (Wrecked) return;
            if (source && TryGetComponent<MeridianTrafficCar>(out var patrol) && patrol.PoliceCar)
                patrol.EvacuateOfficer(source.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>());
            if (source && source.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>())
                CitySecurityPatrol.ReportRoadCrime(transform.position);
            if (source)
                NpcReactionNotes.Report(NpcReactionNotes.Event.VehicleShot, hasImpact ? impact : transform.position,
                    hostile: !source.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>() &&
                    !source.GetComponentInParent<MainHubFemaleSoldierCompanion>());
            else if (amount >= 8f)
                NpcReactionNotes.Report(NpcReactionNotes.Event.VehicleImpact, transform.position);
            float ratio = hull.GetRatio();
            if (hasImpact)
            {
                var pane = ClosestWindow(impact, .43f * effectScale);
                if (pane && amount >= 5f) BreakWindow(pane, impact);
            }
            if (ratio <= .48f)
            {
                var pane = ClosestWindow(transform.position, float.PositiveInfinity);
                if (pane) BreakWindow(pane, pane.bounds.center);
            }
            if (ratio <= .76f)
            {
                TintPanels(Mathf.InverseLerp(.80f, 0f, ratio));
                SetBurning(ratio <= .31f);
            }
        }

        void OnWreck()
        {
            if (Wrecked) return;
            var source = hull.LastDamageSource;
            bool playerCausedWreck = source && source.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>();
            Wrecked = true;
            displayedRepairProgress = 0f;
            TintPanels(1f);
            foreach (var pane in windows)
                if (pane && !pane.forceRenderingOff) BreakWindow(pane, pane.bounds.center);
            SetBurning(true);
            EmitBlast();
            wrecked?.Invoke();
            NpcReactionNotes.Report(NpcReactionNotes.Event.VehicleWreck, transform.position);
            if (repaired != null)
                EmergencyResponseRobot.Dispatch(transform, true, () => this && Wrecked, Repair, playerCausedWreck);
        }

        internal void ShowRepairProgress(float progress)
        {
            if (!Wrecked || progress < displayedRepairProgress + .025f) return;
            displayedRepairProgress = progress;
            float extinguish = 1f - Mathf.InverseLerp(.16f, .52f, progress);
            if (fire) Rate(fire, 22f * extinguish);
            if (glow) glow.intensity = 2.2f * extinguish;
            if (smoke) Rate(smoke, 19f * (1f - Mathf.InverseLerp(.26f, .94f, progress)));
            TintPanels(1f - Mathf.InverseLerp(.2f, .97f, progress));
        }

        void Repair()
        {
            if (!Wrecked) return;
            foreach (var pane in shatteredWindows)
                if (pane) pane.forceRenderingOff = false;
            shatteredWindows.Clear();
            TintPanels(0f);
            if (smoke)
            {
                smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                Destroy(smoke.gameObject);
                smoke = null;
            }
            if (fire)
            {
                fire.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (glow) glow.enabled = false;
                Destroy(fire.gameObject);
                fire = null;
                glow = null;
            }
            hull.Restore(hull.MaxHealth);
            Wrecked = false;
            repaired?.Invoke();
            NpcReactionNotes.Report(NpcReactionNotes.Event.RepairComplete, transform.position);
        }

        MeshRenderer ClosestWindow(Vector3 point, float reach)
        {
            MeshRenderer nearest = null;
            float best = reach * reach;
            foreach (var panel in windows)
            {
                if (!panel || !panel.enabled || panel.forceRenderingOff) continue;
                float distance = panel.bounds.SqrDistance(point);
                if (distance > best) continue;
                nearest = panel;
                best = distance;
            }
            return nearest;
        }

        void TintPanels(float charred)
        {
            var burntPaint = new Color(.10f, .065f, .048f);
            foreach (var slot in panels)
            {
                var panel = slot.Renderer;
                if (!panel || !panel.enabled) continue;
                panel.GetPropertyBlock(paint, slot.Index);
                if (paint.isEmpty) panel.GetPropertyBlock(paint);
                paint.SetColor(slot.Property, Color.Lerp(slot.Original, burntPaint, charred * .80f));
                panel.SetPropertyBlock(paint, slot.Index);
            }
        }

        void SetBurning(bool flames)
        {
            EnsureFxMaterials();
            Vector3 engine = transform.TransformPoint(new Vector3(0f, .55f, -effectScale));
            if (!smoke)
                smoke = Emitter("Engine smoke", engine, smokeMaterial, new Color(.23f, .22f, .21f, .68f),
                    effectScale * .65f, 3.5f, 1.15f * effectScale, transform);
            Rate(smoke, flames ? 19f : 7f);
            if (!flames || fire) return;
            fire = Emitter("Engine fire", engine, flameMaterial, new Color(1f, .50f, .10f, .82f),
                effectScale * .54f, .89f, 1.40f * effectScale, transform);
            Rate(fire, 22f);
            glow = new GameObject("Fire light").AddComponent<Light>();
            glow.transform.SetParent(fire.transform, false);
            glow.type = LightType.Point;
            glow.range = effectScale * 4f;
            glow.color = new Color(1f, .32f, .09f);
            glow.intensity = 2.2f;
        }

        static void Rate(ParticleSystem particles, float rate)
        {
            var emission = particles.emission;
            emission.rateOverTime = rate;
        }

        void BreakWindow(MeshRenderer pane, Vector3 at)
        {
            pane.forceRenderingOff = true;
            shatteredWindows.Add(pane);
            EnsureFxMaterials();
            var shards = Emitter("Broken vehicle glass", at, glassMaterial, new Color(.64f, .90f, 1f, .84f),
                .105f * effectScale, .88f, 3f * effectScale);
            var shape = shards.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .17f * effectScale;
            var main = shards.main;
            main.gravityModifier = 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
            var rotation = shards.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
            var renderer = shards.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = shardMesh;
            shards.Emit(19);
            if (Time.time >= nextGlassSound)
            {
                nextGlassSound = Time.time + .12f;
                PlayEffectAudio(SciFiSoundBank.Get(SciFiSoundBank.Cue.GlassBreak), at, .65f, 23f);
            }
        }

        float nextGlassSound;

        void EmitBlast()
        {
            var burst = Emitter("Vehicle wreck fireball", transform.position + Vector3.up * .72f, flameMaterial,
                new Color(1f, .51f, .13f, .92f), effectScale * 1.45f, 1.1f, effectScale * 4f);
            var shape = burst.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = effectScale * .42f;
            burst.Emit(24);
            PlayEffectAudio(Resources.Load<AudioClip>("FAHSoundFX/explosion"), burst.transform.position, .8f, 54f);
            // The ship explosion prefab includes full-size streaks that obscure the road.
            // Keep the fireball and smoke localized to the vehicle.
        }

        void PlayEffectAudio(AudioClip clip, Vector3 point, float volume, float range)
        {
            if (!clip) return;
            var source = new GameObject("Vehicle damage audio").AddComponent<AudioSource>();
            SceneManager.MoveGameObjectToScene(source.gameObject, gameObject.scene);
            source.transform.position = point;
            source.spatialBlend = 1f;
            source.minDistance = 1.8f;
            source.maxDistance = range;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.PlayOneShot(clip, volume);
            Destroy(source.gameObject, clip.length + .1f);
        }

        ParticleSystem Emitter(string title, Vector3 point, Material material, Color color,
            float size, float lifetime, float speed, Transform parent = null)
        {
            var effect = new GameObject(title);
            effect.layer = gameObject.layer;
            if (parent) effect.transform.SetParent(parent, false);
            else SceneManager.MoveGameObjectToScene(effect, gameObject.scene);
            effect.transform.SetPositionAndRotation(point, Quaternion.LookRotation(Vector3.up, Vector3.forward));
            var particles = effect.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = parent != null;
            main.startColor = color;
            main.startSize = new ParticleSystem.MinMaxCurve(size * .48f, size);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .34f, speed);
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * .55f, lifetime);
            main.maxParticles = 95;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particles.emission;
            emission.rateOverTime = 0f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 24f;
            shape.radius = effectScale * .14f;
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(.18f, 0f), new GradientAlphaKey(1f, .16f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            if (material == smokeMaterial)
            {
                var growth = particles.sizeOverLifetime;
                growth.enabled = true;
                growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .65f, 1f, 2.7f));
            }
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            particles.Play();
            if (!parent) Destroy(effect, Mathf.Max(lifetime + .5f, 2.5f));
            return particles;
        }

        static void EnsureFxMaterials()
        {
            if (smokeMaterial) return;
            var soft = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "Soft vehicle particle" };
            for (int y = 0; y < soft.height; y++)
            for (int x = 0; x < soft.width; x++)
            {
                var coordinates = new Vector2((x + .5f) / soft.width, (y + .5f) / soft.height) * 2f - Vector2.one;
                float alpha = Mathf.SmoothStep(0f, 1f, 1f - coordinates.magnitude);
                soft.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
            soft.Apply(false, true);
            smokeMaterial = ParticleMaterial("Vehicle smoke", soft, false);
            flameMaterial = ParticleMaterial("Vehicle flame", soft, true);
            glassMaterial = ParticleMaterial("Vehicle glass shards", Texture2D.whiteTexture, false);
            shardMesh = new Mesh { name = "Vehicle glass fragment" };
            shardMesh.vertices = new[] { new Vector3(-.5f, -.3f, 0f), new Vector3(.48f, -.15f, .05f), new Vector3(.16f, .5f, 0f) };
            shardMesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up };
            shardMesh.triangles = new[] { 0, 1, 2, 2, 1, 0 };
            shardMesh.RecalculateNormals();
        }

        static Material ParticleMaterial(string title, Texture texture, bool additive)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = title };
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            material.SetInt("_ZWrite", 0);
            material.SetInt("_Cull", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return material;
        }

        void OnDestroy()
        {
            if (!hull) return;
            hull.OnDamaged -= OnDamage;
            hull.OnDie -= OnWreck;
        }
    }
}
