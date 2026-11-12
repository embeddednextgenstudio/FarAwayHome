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
            // A coherent body archetype drives related anatomy together.
            // DNA values are normalized: 0.5 is the neutral race shape.
            // Use smaller offsets than the old independent +/- .46 variation.
            bool male = false;
            var raceField = type.GetField("activeRace", BindingFlags.Public | BindingFlags.Instance);
            object raceValue = raceField != null ? raceField.GetValue(avatar) : null;
            if (raceValue != null)
            {
                var nameField = raceValue.GetType().GetField("name");
                string raceName = nameField != null ? nameField.GetValue(raceValue) as string : "";
                male = !string.IsNullOrEmpty(raceName) && raceName.IndexOf("Male", StringComparison.OrdinalIgnoreCase) >= 0
                    && raceName.IndexOf("Female", StringComparison.OrdinalIgnoreCase) < 0;
            }
            int archetype = (Seed & int.MaxValue) % 6;
            float build = 0f, muscle = 0f, shoulder = 0f, hip = 0f, waist = 0f, height = 0f;
            switch (archetype)
            {
                case 0: build = -.65f; muscle = -.35f; shoulder = -.35f; hip = -.2f; waist = -.55f; height = -.45f; break; // petite/slim
                case 1: build = -.35f; muscle = .15f; shoulder = .05f; hip = -.25f; waist = -.35f; height = .4f; break; // slender/lean
                case 2: build = .05f; muscle = .7f; shoulder = .55f; hip = -.05f; waist = -.25f; height = .25f; break; // athletic
                case 3: build = .2f; muscle = .05f; shoulder = -.15f; hip = .65f; waist = -.3f; height = -.1f; break; // pear/hourglass
                case 4: build = .65f; muscle = -.15f; shoulder = .35f; hip = .55f; waist = .6f; height = -.2f; break; // fuller/stocky
                default: build = .4f; muscle = .55f; shoulder = .7f; hip = .15f; waist = .25f; height = .55f; break; // broad/muscular
            }
            // Individuality within the archetype; don't distort limbs independently.
            float jitter = Mathf.Lerp(.025f, .07f, Variation);
            int changed = 0;
            foreach (System.Collections.DictionaryEntry entry in dna)
            {
                string key = entry.Key as string;
                if (string.IsNullOrEmpty(key) || entry.Value == null) continue;
                string k = key.ToLowerInvariant();
                float target;
                float amplitude;
                if (k.Contains("height")) { target = height; amplitude = .14f; }
                else if (k.Contains("muscle")) { target = muscle; amplitude = .19f; }
                else if (k.Contains("weight") || k.Contains("fat") || k.Contains("belly")) { target = build; amplitude = .18f; }
                else if (k.Contains("shoulder")) { target = shoulder; amplitude = .15f; }
                else if (k.Contains("waist")) { target = waist; amplitude = .15f; }
                else if (k.Contains("hip") || k.Contains("butt")) { target = hip; amplitude = .15f; }
                else if (k.Contains("chest") || k.Contains("breast") || k.Contains("pectoral"))
                { target = .55f * build + .45f * (male ? muscle : hip); amplitude = .14f; }
                else if (k.Contains("upperarm") || k.Contains("lowerarm") || k.Contains("armwidth") || k.Contains("armgirth"))
                { target = .65f * build + .35f * muscle; amplitude = .12f; }
                else if (k.Contains("thigh") || k.Contains("calf") || k.Contains("legwidth") || k.Contains("leggirth"))
                { target = .65f * build + .35f * hip; amplitude = .12f; }
                else if (k.Contains("nose") || k.Contains("jaw") || k.Contains("chin") ||
                         k.Contains("cheek") || k.Contains("eye") || k.Contains("mouth") ||
                         k.Contains("lip") || k.Contains("ear"))
                { target = (float)(random.NextDouble() * 2 - 1); amplitude = .13f; }
                else continue;
                float noise = ((float)random.NextDouble() * 2f - 1f) * jitter;
                float value = Mathf.Clamp(.5f + target * amplitude + noise, .28f, .72f);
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
