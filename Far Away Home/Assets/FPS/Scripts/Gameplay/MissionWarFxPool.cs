using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed class MissionWarFxPool : MonoBehaviour
    {
        internal enum Effect { HullImpact, CityStrike, FighterBlast }

        sealed class Slot
        {
            internal GameObject Root;
            internal ParticleSystem[] Systems;
            internal Vector3 Scale;
            internal float RetireAt;
        }

        readonly Dictionary<Effect, List<Slot>> slots = new();
        MissionWarEffects assets;

        internal static bool Play(Transform parent, Effect effect, Vector3 position, Quaternion rotation, int layer, float scale)
        {
            var pool = parent.GetComponent<MissionWarFxPool>();
            if (!pool)
            {
                var catalog = Resources.Load<MissionWarEffects>(MissionWarEffects.ResourcePath);
                if (!catalog || !catalog.ParticleShader || !catalog.ParticleShader.isSupported) return false;
                pool = parent.gameObject.AddComponent<MissionWarFxPool>();
                pool.assets = catalog;
            }
            return pool.Play(effect, position, rotation, layer, scale);
        }

        bool Play(Effect effect, Vector3 position, Quaternion rotation, int layer, float scale)
        {
            GameObject prefab = effect switch
            {
                Effect.HullImpact => assets.HullImpact,
                Effect.CityStrike => assets.CityStrike,
                _ => assets.FighterBlast
            };
            if (!prefab) return false;
            if (!slots.TryGetValue(effect, out var group))
                slots.Add(effect, group = new List<Slot>());
            Slot slot = group.Find(entry => !entry.Root.activeSelf);
            if (slot == null)
            {
                int limit = effect switch { Effect.HullImpact => 8, Effect.CityStrike => 3, _ => 5 };
                if (group.Count >= limit) return true;
                slot = Create(prefab);
                if (slot == null) return false;
                group.Add(slot);
            }
            slot.Root.transform.SetPositionAndRotation(position, rotation * prefab.transform.localRotation);
            slot.Root.transform.localScale = slot.Scale * scale;
            foreach (Transform child in slot.Root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer;
            slot.Root.SetActive(true);
            foreach (var system in slot.Systems)
            {
                system.Clear(false);
                if (system.gameObject.activeInHierarchy) system.Play(false);
            }
            slot.RetireAt = Time.time + (effect == Effect.HullImpact ? 1.6f : 5f);
            return true;
        }

        Slot Create(GameObject prefab)
        {
            // Keep the vendor self-destruct behaviour inactive before the clone is enabled.
            var staging = new GameObject("War FX staging");
            staging.transform.SetParent(transform, false);
            staging.SetActive(false);
            var instance = Instantiate(prefab, staging.transform, false);
            instance.SetActive(false);
            instance.transform.SetParent(transform, false);
            Destroy(staging);
            foreach (var behaviour in instance.GetComponentsInChildren<Behaviour>(true)) behaviour.enabled = false;
            var systems = instance.GetComponentsInChildren<ParticleSystem>(true);
            bool visible = false;
            foreach (var system in systems)
            {
                var main = system.main;
                main.loop = false;
                main.playOnAwake = false;
                main.stopAction = ParticleSystemStopAction.None;
                main.maxParticles = Mathf.Min(main.maxParticles, 170);
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                var collision = system.collision;
                collision.enabled = false;
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                if (!renderer || !renderer.sharedMaterial) continue;
                renderer.sharedMaterial = CityNatureAssets.ConvertMaterial(renderer.sharedMaterial, assets.ParticleShader, true);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                visible = true;
            }
            if (!visible)
            {
                Destroy(instance);
                return null;
            }
            return new Slot { Root = instance, Systems = systems, Scale = instance.transform.localScale };
        }

        void LateUpdate()
        {
            foreach (var group in slots.Values)
            foreach (var slot in group)
                if (slot.Root.activeSelf && Time.time >= slot.RetireAt) slot.Root.SetActive(false);
        }

        void OnDisable()
        {
            foreach (var group in slots.Values)
            foreach (var slot in group)
                if (slot.Root && slot.Root.activeSelf) slot.Root.SetActive(false);
        }
    }
}
