using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Applies varied UMA DNA after the character has generated its mesh.
    /// Reflection keeps the Mars gameplay assembly independent of UMA assemblies.
    /// </summary>
    public sealed class MarsUmaAppearance : MonoBehaviour
    {
        public int Seed = 701;
        public Color HairColor = new Color(.3f, .2f, .1f);
        [Range(0f, 1f)] public float Variation = .7f;
        [Range(0f, .5f)] public float MaxGroundCorrection = .3f;

        IEnumerator Start()
        {
            // UMA builds asynchronously; allow the race/wardrobe mesh to appear.
            for (int attempt = 0; attempt < 90; attempt++)
            {
                if (GetComponentsInChildren<SkinnedMeshRenderer>().Length > 0) break;
                yield return null;
            }
            ApplyDNA();
            // Wait for UMA's regenerated mesh bounds to settle before grounding.
            yield return null;
            yield return new WaitForEndOfFrame();
            CorrectFeet();
        }

        void ApplyDNA()
        {
            MonoBehaviour avatar = null;
            foreach (MonoBehaviour component in GetComponents<MonoBehaviour>())
                if (component != null && component.GetType().Name == "DynamicCharacterAvatar")
                { avatar = component; break; }
            if (avatar == null) return;
            Type type = avatar.GetType();
            var getDNA = type.GetMethod("GetDNA", BindingFlags.Public | BindingFlags.Instance);
            if (getDNA == null) return;
            object result;
            try
            {
                var parameters = getDNA.GetParameters();
                result = parameters.Length == 0
                    ? getDNA.Invoke(avatar, null)
                    : getDNA.Invoke(avatar, new object[] { null });
            }
            catch (Exception ex) { Debug.LogWarning("UMA appearance: DNA unavailable: " + ex.Message, this); return; }
            var dna = result as System.Collections.IDictionary;
            if (dna == null) return;
            var random = new System.Random(Seed + transform.GetSiblingIndex() * 7919);
            int changed = 0;
            foreach (System.Collections.DictionaryEntry entry in dna)
            {
                string key = entry.Key as string;
                if (string.IsNullOrEmpty(key) || entry.Value == null) continue;
                string lower = key.ToLowerInvariant();
                // Facial features, height, build and proportions, avoiding extreme skeleton distortion.
                bool shape = lower.Contains("height") || lower.Contains("weight") ||
                    lower.Contains("muscle") || lower.Contains("belly") ||
                    lower.Contains("waist") || lower.Contains("hip") ||
                    lower.Contains("breast") || lower.Contains("chest") ||
                    lower.Contains("shoulder") || lower.Contains("nose") ||
                    lower.Contains("jaw") || lower.Contains("chin") ||
                    lower.Contains("cheek") || lower.Contains("eye") ||
                    lower.Contains("mouth") || lower.Contains("lip") ||
                    lower.Contains("ear") || lower.Contains("head") ||
                    lower.Contains("neck") || lower.Contains("leg") ||
                    lower.Contains("arm");
                if (!shape) continue;
                // Deterministic asymmetry and occasional more pronounced features.
                float spread = (float)(random.NextDouble() * 2 - 1);
                float strength = lower.Contains("height") ? .27f : .46f;
                int archetype = Mathf.Abs(Seed % 6);
                if (archetype == 0 && (lower.Contains("weight") || lower.Contains("belly") || lower.Contains("waist") || lower.Contains("hip")))
                    spread = Mathf.Abs(spread) * .6f + .4f;
                if (archetype == 1 && (lower.Contains("muscle") || lower.Contains("shoulder") || lower.Contains("chest")))
                    spread = Mathf.Abs(spread) * .6f + .4f;
                if (archetype == 2 && (lower.Contains("weight") || lower.Contains("waist") || lower.Contains("belly")))
                    spread = -Mathf.Abs(spread) * .6f - .4f;
                if (archetype == 3 && lower.Contains("height"))
                    spread = -Mathf.Abs(spread) * .6f - .4f;
                if (archetype == 4 && lower.Contains("height"))
                    spread = Mathf.Abs(spread) * .6f + .4f;
                float value = Mathf.Clamp01(.5f + spread * strength * Variation);
                MethodInfo setter = entry.Value.GetType().GetMethod("Set", new[] { typeof(float) });
                if (setter == null) continue;
                try { setter.Invoke(entry.Value, new object[] { value }); changed++; }
                catch (Exception) { }
            }
            try
            {
                MethodInfo setColor = type.GetMethod("SetColorValue", new[] { typeof(string), typeof(Color) });
                if (setColor != null) setColor.Invoke(avatar, new object[] { "Hair", HairColor });
                if (changed > 0)
                {
                    MethodInfo force = type.GetMethod("ForceUpdate", new[] {
                        typeof(bool), typeof(bool), typeof(bool), typeof(bool) });
                    if (force != null) force.Invoke(avatar, new object[] { true, false, false, false });
                }
            }
            catch (Exception ex) { Debug.LogWarning("UMA appearance update: " + ex.Message, this); }
        }

        void CorrectFeet()
        {
            var renderers = GetComponentsInChildren<SkinnedMeshRenderer>();
            float feet = float.PositiveInfinity;
            foreach (var renderer in renderers)
                if (renderer != null && renderer.enabled && renderer.bounds.size.y > .5f)
                    feet = Mathf.Min(feet, renderer.bounds.min.y);
            if (float.IsInfinity(feet)) return;
            Vector3 origin = transform.position + Vector3.up * 2f;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 5f,
                ~0, QueryTriggerInteraction.Ignore);
            float ground = float.NegativeInfinity;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (!(hit.collider is TerrainCollider) && !(hit.collider is MeshCollider)) continue;
                if (hit.point.y <= feet + .5f && hit.point.y > ground) ground = hit.point.y;
            }
            if (float.IsNegativeInfinity(ground)) return;
            float correction = Mathf.Clamp(ground + .025f - feet, -MaxGroundCorrection, MaxGroundCorrection);
            if (Mathf.Abs(correction) < .025f) return;
            NavMeshAgent agent = GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh)
                agent.baseOffset += correction;
            else
                transform.position += Vector3.up * correction;
        }
    }
}
