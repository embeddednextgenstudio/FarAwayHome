using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        GameObject civilianCar;
        Material flameMaterial, smokeMaterial;
        Texture2D incidentParticle;
        bool streetDamageStarted;

        void PrepareStreetCar()
        {
            var asset = Resources.Load<GameObject>("WorldAdditions/invasion-civilian-car");
            if (!asset) return;
            var position = Ground(raidCenter + new Vector3(-5f, 0f, -5.8f));
            civilianCar = Instantiate(asset, position, Quaternion.Euler(0f, -90f, 0f), group.transform);
        }

        void DamageStreet()
        {
            if (streetDamageStarted || !group) return;
            streetDamageStarted = true;
            var car = civilianCar ? civilianCar.transform.position : raidCenter + new Vector3(-5f, 0f, -5.8f);
            car += Vector3.up * .8f;
            var blast = Resources.Load<GameObject>("WorldAdditions/invasion-explosion");
            if (blast)
            {
                var effect = Instantiate(blast, car, Quaternion.identity, group.transform);
                effect.transform.localScale = Vector3.one * 1.55f;
                foreach (var emitter in effect.GetComponentsInChildren<ParticleSystem>())
                    if (!emitter.isPlaying) emitter.Play(false);
                Destroy(effect, 5f);
            }
            PodImpact(car);
            if (civilianCar)
                civilianCar.transform.rotation *= Quaternion.Euler(0, 0, -7f);
            Burn(car, 1f);
            Burn(car + new Vector3(-1.8f, -.2f, 0), .72f);
            Burn(FacadeFirePoint(3f, 1.55f), 1.55f);
            Burn(FacadeFirePoint(6.2f, 2.35f), 1.35f);
        }

        Vector3 FacadeFirePoint(float offset, float height)
        {
            var start = raidCenter + new Vector3(offset, height, 0f);
            if (Physics.Raycast(start, Vector3.forward, out var wall, 24f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                Mathf.Abs(wall.normal.y) < .35f && !wall.rigidbody)
                return wall.point + wall.normal * .45f;
            return Ground(raidCenter + new Vector3(offset, 0f, 8.4f)) + Vector3.up * height;
        }

        void Burn(Vector3 position, float size)
        {
            if (!flameMaterial)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (!shader) return;
                incidentParticle = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var colors = new Color32[32 * 32];
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                    {
                        float radius = new Vector2((x - 15.5f) / 15.5f, (y - 15.5f) / 15.5f).magnitude;
                        colors[y * 32 + x] = new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - radius), 1.55f));
                    }
                incidentParticle.SetPixels32(colors);
                incidentParticle.Apply(false, true);
                smokeMaterial = IncidentMaterial(shader, false);
                flameMaterial = IncidentMaterial(shader, true);
            }

            Emitter(true);
            Emitter(false);

            void Emitter(bool flame)
            {
                var go = new GameObject(flame ? "Street fire" : "Rising smoke");
                go.transform.SetParent(group.transform, false);
                go.transform.SetPositionAndRotation(position, Quaternion.Euler(-90f, 0f, 0f));
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.loop = true;
                main.startLifetime = flame ? new ParticleSystem.MinMaxCurve(.4f, 1.1f) : new ParticleSystem.MinMaxCurve(2f, 5.4f);
                main.startSpeed = flame ? new ParticleSystem.MinMaxCurve(1.4f, 4f) : new ParticleSystem.MinMaxCurve(1.8f, 3.6f);
                main.startSize = (flame ? .95f : 2.8f) * size;
                main.startColor = flame ? new Color(1, .45f, .08f, .88f) : new Color(.20f, .19f, .19f, .50f);
                main.maxParticles = 120;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = flame ? 15f : 23f;
                shape.radius = .48f * size;
                var emission = ps.emission;
                emission.rateOverTime = flame ? 29 : 17;
                var life = ps.colorOverLifetime;
                life.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(flame ? new Color(1, .22f, .04f) : new Color(.48f, .48f, .48f), 1) },
                    new[] { new GradientAlphaKey(.25f, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(.65f, .7f), new GradientAlphaKey(0, 1) });
                life.color = gradient;
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = flame ? flameMaterial : smokeMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                ps.Play();
            }
        }

        Material IncidentMaterial(Shader shader, bool additive)
        {
            var material = new Material(shader);
            material.SetTexture("_BaseMap", incidentParticle);
            material.SetFloat("_Surface", 1);
            material.SetFloat("_Cull", 0);
            material.SetFloat("_ZWrite", 0);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return material;
        }

        void ReleaseIncidentMaterials()
        {
            if (flameMaterial) Destroy(flameMaterial);
            if (smokeMaterial) Destroy(smokeMaterial);
            if (incidentParticle) Destroy(incidentParticle);
        }
    }
}
