using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierLandingExhaust : MonoBehaviour
    {
        readonly ParticleSystem[] columns = new ParticleSystem[4];
        ParticleSystem groundCloud;
        Material vapor;
        Texture2D texture;
        float groundHeight;
        Transform landingPlane;

        internal void Install(Bounds hull, float surfaceY, Color dust)
        {
            groundHeight = surfaceY;
            landingPlane = new GameObject("Vapor collision plane").transform;
            landingPlane.SetParent(transform, false);
            landingPlane.SetPositionAndRotation(new Vector3(transform.position.x, groundHeight, transform.position.z), Quaternion.identity);
            texture = new Texture2D(64, 64, TextureFormat.RGBA32, false) { name = "Soft landing vapor" };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float radial = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 31.5f;
                    float alpha = Mathf.SmoothStep(0f, 1f, 1f - radial) * Mathf.Lerp(.5f, 1f, Mathf.PerlinNoise(x * .13f, y * .13f));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            texture.Apply();
            vapor = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Landing engine condensate" };
            vapor.SetTexture("_BaseMap", texture);
            vapor.SetFloat("_Surface", 1f);
            vapor.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            vapor.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            vapor.SetInt("_ZWrite", 0);
            vapor.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            vapor.renderQueue = (int)RenderQueue.Transparent;

            for (int index = 0; index < columns.Length; index++)
            {
                float side = index % 2 == 0 ? -1f : 1f;
                float fore = index < 2 ? -.32f : .32f;
                Vector3 position = new Vector3(hull.center.x + side * hull.extents.x * .58f, hull.min.y + .5f,
                    hull.center.z + fore * hull.size.z);
                columns[index] = Emitter("Downward landing vapor", position, Color.Lerp(Color.white, dust, .25f), 3f, 17f, 2.4f, 65f, 12f);
            }
            groundCloud = Emitter("Ground wash cloud", Vector3.zero, dust, 4.5f, 7f, 5f, 85f, 76f);
            groundCloud.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            Drive(0f, 0f);
        }

        ParticleSystem Emitter(string label, Vector3 position, Color tint, float life, float speed, float size, float rate, float angle)
        {
            var go = new GameObject(label);
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .7f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .55f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size);
            main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
            main.startColor = new Color(tint.r, tint.g, tint.b, .58f); main.maxParticles = 550;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = angle; shape.radius = .65f;
            var noise = ps.noise; noise.enabled = true; noise.strength = 2.5f; noise.frequency = .35f;
            var sizeOver = ps.sizeOverLifetime; sizeOver.enabled = true;
            sizeOver.size = new ParticleSystem.MinMaxCurve(2.4f, new AnimationCurve(new Keyframe(0f,.35f),new Keyframe(1f,1f)));
            var fade = new Gradient(); fade.SetKeys(new[]{new GradientColorKey(Color.white,0f),new GradientColorKey(Color.white,1f)},new[]{new GradientAlphaKey(0f,0f),new GradientAlphaKey(.85f,.12f),new GradientAlphaKey(.55f,.5f),new GradientAlphaKey(0f,1f)});
            var color = ps.colorOverLifetime; color.enabled = true; color.color = fade;
            var collision = ps.collision;
            collision.enabled = true; collision.type = ParticleSystemCollisionType.Planes;
            collision.SetPlane(0, landingPlane); collision.bounce = 0f; collision.dampen = .8f; collision.lifetimeLoss = 1f;
            var emission = ps.emission; emission.rateOverTime = rate;
            var renderer = go.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = vapor; renderer.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play(); return ps;
        }

        internal void Drive(float thrusters, float groundWash)
        {
            if (landingPlane) landingPlane.SetPositionAndRotation(new Vector3(transform.position.x, groundHeight, transform.position.z), Quaternion.identity);
            foreach (var column in columns)
            {
                if (!column) continue;
                var emission = column.emission; emission.rateOverTime = 65f * thrusters;
            }
            if (!groundCloud) return;
            groundCloud.transform.position = new Vector3(transform.position.x, groundHeight + .25f, transform.position.z);
            var groundEmission = groundCloud.emission; groundEmission.rateOverTime = groundWash * 85f;
        }

        internal void Finish()
        {
            Drive(0f, 0f);
            Destroy(gameObject, 5f);
        }

        void OnDestroy()
        {
            if (vapor) Destroy(vapor);
            if (texture) Destroy(texture);
        }
    }
}
