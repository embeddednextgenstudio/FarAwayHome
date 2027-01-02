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
        public enum BodyProfile
        {
            Seeded, Petite, Slender, Average, Curvy, FullFigured, PlusSize,
            Athletic, Muscular, Broad, Tall, Short
        }

        [Tooltip("Seeded selects a stable build for each streamed citizen.")]
        public BodyProfile Build = BodyProfile.Seeded;
        public int Seed = 701;
        public Color HairColor = new Color(.3f, .2f, .1f);
        [Range(0f, 1f)] public float Variation = .7f;
        [Range(0f, .5f)] public float MaxGroundCorrection = .3f;

        IEnumerator Start()
        {
            HeroCelLighting.Attach(gameObject);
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
            if (!GetComponent<TrafficDriver>()) CorrectFeet();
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
            var random = new System.Random(Seed);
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
            BodyProfile profile = Build == BodyProfile.Seeded
                ? (BodyProfile)(1 + (uint)Seed % (uint)BodyProfile.Short)
                : Build;
            // Apply related DNA controls together. Clothing and skeletons remain UMA-owned.
            var (build, muscle, shoulder, hip, waist, height) = profile switch
            {
                BodyProfile.Petite     => (-.55f, -.30f, -.4f, -.30f, -.50f, -.70f),
                BodyProfile.Slender    => (-.70f, -.20f, -.3f, -.40f, -.60f,  .30f),
                BodyProfile.Curvy      => ( .30f,  .05f, -.1f,  .80f, -.30f,  .00f),
                BodyProfile.FullFigured => ( .65f, -.10f,  .2f,  .65f,  .45f, -.05f),
                BodyProfile.PlusSize   => ( .95f, -.20f,  .3f,  .85f,  .80f,  .05f),
                BodyProfile.Athletic   => (-.10f,  .65f,  .5f, -.05f, -.25f,  .20f),
                BodyProfile.Muscular   => ( .25f,  .95f,  .7f,  .10f,  .10f,  .20f),
                BodyProfile.Broad      => ( .45f,  .35f,  .8f,  .25f,  .35f,  .05f),
                BodyProfile.Tall       => ( .05f,  .10f,  .1f,  .00f,  .00f,  .95f),
                BodyProfile.Short      => ( .05f,  .10f,  .0f,  .00f,  .00f, -.95f),
                _                     => ( .00f,  .00f,  .0f,  .00f,  .00f,  .00f)
            };
            float jitter = .045f * Variation;
            int changed = 0;
            foreach (System.Collections.DictionaryEntry entry in dna)
            {
                string key = entry.Key as string;
                if (string.IsNullOrEmpty(key) || entry.Value == null) continue;
                string k = key.ToLowerInvariant();
                float target;
                float amplitude;
                if (k == "height") { target = height; amplitude = .17f; }
                else if (k.Contains("muscle")) { target = muscle; amplitude = .19f; }
                else if (k == "upperweight") { target = .8f * build + .2f * shoulder; amplitude = .23f; }
                else if (k == "lowerweight") { target = .8f * build + .2f * hip; amplitude = .23f; }
                else if (k == "belly" || k.Contains("fat")) { target = .6f * build + .4f * waist; amplitude = .22f; }
                else if (k.Contains("shoulder")) { target = shoulder; amplitude = .15f; }
                else if (k.Contains("waist")) { target = waist; amplitude = .15f; }
                else if (k.Contains("hip") || k.Contains("butt") || k == "gluteussize") { target = hip; amplitude = .15f; }
                else if (k.Contains("chest") || k.Contains("breast") || k.Contains("pectoral"))
                { target = .55f * build + .45f * (male ? muscle : hip); amplitude = .14f; }
                else if (k == "armlength" || k == "forearmlength" || k == "leglength")
                { target = height; amplitude = .07f; }
                else if (k == "neckthickness")
                { target = .5f * build + .5f * shoulder; amplitude = .1f; }
                else if (k.Contains("upperarm") || k.Contains("lowerarm") || k.Contains("armwidth") || k.Contains("armgirth"))
                { target = .65f * build + .35f * muscle; amplitude = .12f; }
                else if (k.Contains("thigh") || k.Contains("calf") || k.Contains("legwidth") || k.Contains("leggirth") || k == "legssize")
                { target = .65f * build + .35f * hip; amplitude = .12f; }
                else if (k.Contains("nose") || k.Contains("jaw") || k.Contains("chin") ||
                         k.Contains("cheek") || k.Contains("eye") || k.Contains("mouth") ||
                         k.Contains("lip") || k.Contains("ear") || k.Contains("forehead") ||
                         k.Contains("mandible") || k == "headwidth")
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
                MethodInfo updateColors = type.GetMethod("UpdateColors", new[] { typeof(bool) });
                bool updateHair = setColor != null && updateColors != null;
                if (updateHair)
                {
                    setColor.Invoke(avatar, new object[] { "Hair", HeroCelLighting.NaturalColor(HairColor) });
                    updateColors.Invoke(avatar, new object[] { false });
                }
                if (changed > 0 || updateHair)
                {
                    MethodInfo force = type.GetMethod("ForceUpdate", new[] {
                        typeof(bool), typeof(bool), typeof(bool), typeof(bool) });
                    if (force != null) force.Invoke(avatar, new object[] { changed > 0, updateHair, false, false });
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
