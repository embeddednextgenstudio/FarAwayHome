using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class InvasionGunfire : MonoBehaviour
    {
        internal PlayerWeaponsManager Player;
        internal MarsInvasion Mission;
        int lastInstantShotFrame = -1;
        internal AudioClip Report { get; private set; }
        WeaponController bound;

        GameObject originalFlash;
        ParticleSystem flashes, smoke, sparks;
        Material particleMaterial;
        Light kickLight;
        float lightUntil;
        int impactFrame = -1, impactsThisFrame;

        void Awake() => Report = FAHArmoryPresentation.CombatReport(true);

        void Update()
        {
            var current = Player ? Player.GetActiveWeapon() : null;
            if (current && !current.UsesCleanPresentation && !IsRifle(current.WeaponName) && !InvasionTacticalCamera.VisualMuzzle(current)) current = null;
            if (current != bound)
            {
                Unbind();
                if (current)
                {
                    bound = current;

                    originalFlash = bound.MuzzleFlashPrefab;

                    bound.MuzzleFlashPrefab = null;
                    bound.OnShootProcessed += OnPlayerShot;
                    bound.OnInstantShotResolved += OnPlayerBulletImpact;
                }
            }
            if (kickLight && Time.time >= lightUntil) kickLight.enabled = false;
        }

        static bool IsRifle(string label)
        {
            label = (label ?? "").ToLowerInvariant();
            return label.Contains("rifle") || label.Contains("blaster") || label.Contains("pistol") ||
                label.Contains("shotgun") || label.Contains("carbine") || label.Contains("smg") ||
                label.Contains("wlt") || label.Contains("gun");
        }

        void OnPlayerShot()
        {
            if (!bound || !bound.WeaponMuzzle) return;
            var muzzle = bound.WeaponMuzzle;
            if (lastInstantShotFrame != Time.frameCount && Mission)
                Mission.ReportStreetGunfire(muzzle.position, muzzle.position);
            var visualMuzzle = InvasionTacticalCamera.VisualMuzzle(bound);
            if (!visualMuzzle) visualMuzzle = muzzle;
            float scale = bound.BulletsPerShot > 1 || bound.MaxAmmo == 1 ? 1.65f : bound.RecoilForce + .48f;
            if (bound.WeaponName == "Lattice Carbine" || bound.WeaponName == "Kiln Shotgun" ||
                bound.WeaponName.Contains("Skybreaker")) return;
            Flash(visualMuzzle.position, visualMuzzle.forward, scale);
        }

        void OnPlayerBulletImpact(ShotResult shot)
        {
            lastInstantShotFrame = Time.frameCount;
            if (Mission) Mission.ReportStreetGunfire(shot.Origin, shot.End);
            if (!shot.Collider || shot.Normal.sqrMagnitude < .01f ||
                (shot.End - shot.Origin).sqrMagnitude < .2f) return;
            if (impactFrame != Time.frameCount)
            {
                impactFrame = Time.frameCount;
                impactsThisFrame = 0;
            }
            if (impactsThisFrame >= 3) return;
            impactsThisFrame++;
            if (shot.HealthDamage > 0f && shot.Collider.GetComponentInParent<FAHHumanCombatImpact>()) return;
            Impact(shot.End, shot.Normal);
        }

        internal void Flash(Vector3 position, Vector3 forward, float scale)
        {
            if (!EnsureParticles()) return;
            Emit(flashes, position + forward * .24f, forward * 4f, new Color(1f,.66f,.28f), .17f * scale, .043f);
            Emit(flashes, position + forward * .32f, forward * 7f, new Color(1f,.94f,.64f), .095f * scale, .029f);
            for (int i = 0; i < 3; i++)
                Emit(smoke, position + forward * .14f, forward * Random.Range(.75f,1.7f) + Random.insideUnitSphere * .45f
                    + Vector3.up * .45f, new Color(.43f,.39f,.35f,.34f), Random.Range(.07f,.13f) * scale, Random.Range(.18f,.33f));
            kickLight.transform.position = position + forward * .27f;
            kickLight.intensity = scale * 1.25f;
            kickLight.enabled = true;
            lightUntil = Time.time + .037f;
        }

        internal void Impact(Vector3 position, Vector3 normal)
        {
            if (!EnsureParticles()) return;
            position += normal * .025f;
            for (int i = 0; i < 4; i++)
                Emit(sparks, position, (normal + Random.insideUnitSphere * .65f) * Random.Range(2f,5f),
                    new Color(1f,.66f,.26f), .026f, .1f);
            Emit(smoke, position, normal * .3f + Vector3.up * .25f, new Color(.54f,.45f,.37f,.3f), .095f, .24f);
        }

        bool EnsureParticles()
        {
            if (flashes) return true;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader) return false;
            particleMaterial = new Material(shader) { name = "Street gunfire particles", renderQueue = 3000 };
            if (LatticeCarbineFx.MakeMaterials()) particleMaterial.mainTexture = LatticeCarbineFx.dot.mainTexture;
            particleMaterial.SetFloat("_Surface", 1f);
            particleMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            particleMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            particleMaterial.SetInt("_ZWrite", 0);
            particleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            flashes = MakeSystem("Muzzle flash", false, false);
            smoke = MakeSystem("Shot smoke", true, false);
            sparks = MakeSystem("Impact sparks", false, true);
            var lamp = new GameObject("Muzzle light");
            lamp.transform.SetParent(transform, false);
            kickLight = lamp.AddComponent<Light>();
            kickLight.enabled = false;
            kickLight.color = new Color(1f,.64f,.24f);
            kickLight.range = 3.4f;
            kickLight.shadows = LightShadows.None;
            return true;
        }

        ParticleSystem MakeSystem(string label, bool swell, bool stretch)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var setup = particles.main;
            setup.playOnAwake = false;
            setup.loop = true;
            setup.startColor = Color.white;
            setup.startSpeed = 0f;
            setup.simulationSpace = ParticleSystemSimulationSpace.World;
            setup.maxParticles = 160;
            setup.gravityModifier = stretch ? .55f : 0f;
            var emit = particles.emission;
            emit.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = particleMaterial;
            if (stretch) { renderer.renderMode = ParticleSystemRenderMode.Stretch; renderer.velocityScale = .14f; }
            if (swell)
            {
                var size = particles.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f,.35f,1f,1.8f));
            }
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var ramp = new Gradient();
            ramp.SetKeys(new[] { new GradientColorKey(Color.white,0f), new GradientColorKey(Color.white,1f) },
                new[] { new GradientAlphaKey(1f,0f), new GradientAlphaKey(0f,1f) });
            fade.color = new ParticleSystem.MinMaxGradient(ramp);
            particles.Play();
            return particles;
        }

        static void Emit(ParticleSystem particles, Vector3 position, Vector3 velocity, Color color, float size, float lifetime)
        {
            var settings = new ParticleSystem.EmitParams
            {
                position = position, velocity = velocity, startColor = color, startSize = size, startLifetime = lifetime
            };
            particles.Emit(settings, 1);
        }

        void Unbind()
        {
            if (!bound) return;
            bound.OnShootProcessed -= OnPlayerShot;
            bound.OnInstantShotResolved -= OnPlayerBulletImpact;

            bound.MuzzleFlashPrefab = originalFlash;
            bound = null;
        }

        void OnDisable()
        {
            Unbind();
            if (kickLight) kickLight.enabled = false;
        }

        void OnDestroy()
        {
            if (flashes) Destroy(flashes.gameObject);
            if (smoke) Destroy(smoke.gameObject);
            if (sparks) Destroy(sparks.gameObject);
            if (kickLight) Destroy(kickLight.gameObject);
            if (particleMaterial) Destroy(particleMaterial);
        }
    }
}
