using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class CityNatureWeather
    {
        readonly CityNatureAssets assets;
        readonly Transform owner;
        GameObject rain, snow, storm, fog;
        Transform follow;
        float nextShelterCheck;
        bool sheltered;

        internal CityNatureWeather(Transform owner)
        {
            this.owner = owner;
            assets = CityNatureAssets.Load();
        }

        internal static bool InCity(Vector3 point)
        {
            if (AtlantisCityRuntime.IsInSector(point)) return true;
            return Within(point, new Vector3(21f, -12f, -96f), 330f, 250f) ||
                Within(point, new Vector3(1240f, -6f, -25f), 540f, 310f);
        }

        static bool Within(Vector3 point, Vector3 center, float width, float depth)
        {
            Vector3 offset = point - center;
            return Mathf.Abs(offset.x) <= width && Mathf.Abs(offset.y) <= 48f && Mathf.Abs(offset.z) <= depth;
        }

        internal Vector2 Update(Transform target, float rainAmount, float snowAmount, bool thunder)
        {
            bool local = assets && target && InCity(target.position);
            if (local && (target != follow || Time.time >= nextShelterCheck))
            {
                follow = target;
                nextShelterCheck = Time.time + .4f;
                sheltered = Physics.Raycast(target.position + Vector3.up * .15f, Vector3.up, 15f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }

            bool outdoors = local && !sheltered && !MarsInvasion.FreeFlightActive;
            bool heavySnow = snowAmount >= .82f || (local && AtlantisCityRuntime.IsInSector(target.position) && snowAmount >= .6f);
            float rainStrength = outdoors ? rainAmount : 0f;
            float snowStrength = outdoors ? snowAmount : 0f;
            Vector3 position = target ? target.position : owner.position;
            bool rainHandled = SetEffect(ref rain, assets ? assets.Rain : null, position + Vector3.up * 9f, rainStrength, 360, 530f, -16f);
            bool snowHandled = SetEffect(ref snow, assets ? assets.Snow : null, position + Vector3.up * 5f, heavySnow ? 0f : snowStrength, 100, 54f, -2f);
            bool stormHandled = SetEffect(ref storm, assets ? assets.Snowstorm : null, position + Vector3.up * 5f, heavySnow ? snowStrength : 0f, 145, 84f, -3.4f);
            SetEffect(ref fog, assets ? assets.Fog : null, position - Vector3.up, outdoors && (heavySnow || thunder) ? Mathf.Max(rainStrength, snowStrength) : 0f, 20, 3f, 0f);
            if (!local) return new Vector2(rainAmount, snowAmount);
            if (!outdoors) return Vector2.zero;
            return new Vector2(rainHandled ? 0f : rainAmount, (heavySnow ? stormHandled : snowHandled) ? 0f : snowAmount);
        }

        bool SetEffect(ref GameObject instance, GameObject prefab, Vector3 position, float strength, int budget, float rate, float fallSpeed)
        {
            if (strength <= .025f)
            {
                if (instance && instance.activeSelf) instance.SetActive(false);
                return false;
            }

            if (!instance)
            {
                if (!assets || !prefab) return false;
                instance = assets.Spawn(prefab, owner, owner.InverseTransformPoint(position));
                if (!instance) return false;
                var systems = instance.GetComponentsInChildren<ParticleSystem>(true);
                ParticleSystem primary = null;
                foreach (var system in systems)
                    if (!primary || system.main.maxParticles > primary.main.maxParticles) primary = system;
                if (!primary)
                {
                    Object.Destroy(instance);
                    instance = null;
                    return false;
                }
                foreach (var system in systems)
                {
                    system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var collision = system.collision;
                    collision.enabled = false;
                    var subEmitters = system.subEmitters;
                    subEmitters.enabled = false;
                    var main = system.main;
                    main.playOnAwake = false;
                    var emission = system.emission;
                    emission.enabled = system == primary;
                    if (system != primary) continue;
                    primary.transform.SetPositionAndRotation(position, Quaternion.identity);
                    main.loop = true;
                    main.maxParticles = budget;
                    main.simulationSpace = ParticleSystemSimulationSpace.World;
                    main.startSpeed = 0f;
                    var shape = system.shape;
                    shape.enabled = true;
                    shape.shapeType = ParticleSystemShapeType.Box;
                    shape.scale = new Vector3(32f, 1f, 32f);
                    var velocity = system.velocityOverLifetime;
                    velocity.enabled = true;
                    velocity.space = ParticleSystemSimulationSpace.World;
                    velocity.x = fallSpeed < -8f ? 1.8f : .65f;
                    velocity.y = fallSpeed;
                    velocity.z = .3f;
                    emission.SetBursts(System.Array.Empty<ParticleSystem.Burst>());
                }
                instance = Wrap(instance, primary);
            }

            instance.transform.position = position;
            if (!instance.activeSelf) instance.SetActive(true);
            var active = instance.GetComponentInChildren<ParticleSystem>(true);
            var output = active.emission;
            output.rateOverTime = rate * strength;
            if (!active.isPlaying) active.Play(false);
            return true;
        }

        GameObject Wrap(GameObject instance, ParticleSystem primary)
        {
            // The largest authored emitter supplies the weather texture and motion. The demo
            // splash and mist layers are replaced by the game's own street impacts and fog.
            if (primary.gameObject == instance)
            {
                foreach (Transform child in instance.transform) child.gameObject.SetActive(false);
                return instance;
            }
            primary.transform.SetParent(owner, true);
            instance.SetActive(false);
            Object.Destroy(instance);
            return primary.gameObject;
        }

        internal void Dispose()
        {
            foreach (var effect in new[] { rain, snow, storm, fog })
                if (effect)
                {
                    effect.SetActive(false);
                    Object.Destroy(effect);
                }
        }
    }
}
