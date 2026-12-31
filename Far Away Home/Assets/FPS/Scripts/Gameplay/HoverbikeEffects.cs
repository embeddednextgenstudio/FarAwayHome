using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    [RequireComponent(typeof(FAHHoverbike))]
    public sealed class HoverbikeEffects : MonoBehaviour
    {
        public Material IonMaterial;
        public Material DustMaterial;
        FAHHoverbike bike;
        AudioSource motor;
        AudioClip loop;
        Texture2D falloff;
        ParticleSystem left, right, dust;

        void Awake()
        {
            bike = GetComponent<FAHHoverbike>();
            motor = gameObject.AddComponent<AudioSource>();
            motor.playOnAwake = false;
            motor.loop = true;
            motor.spatialBlend = 1f;
            motor.dopplerLevel = .18f;
            motor.minDistance = 3f;
            motor.maxDistance = 48f;
            motor.volume = 0f;
            motor.clip = loop = MakeTurbine();

            falloff = BuildFalloff();
            var frame = bike.LeaningFrame ? bike.LeaningFrame : transform;
            left = Emitter(frame, new Vector3(-.54f,.25f,-1.43f), Vector3.back, IonMaterial,
                new Color(.26f,.72f,1f,.78f), .13f, .075f, 4f, 7f);
            right = Emitter(frame, new Vector3(.54f,.25f,-1.43f), Vector3.back, IonMaterial,
                new Color(.26f,.72f,1f,.78f), .13f, .075f, 4f, 7f);
            dust = Emitter(transform, new Vector3(0f,-.56f,-.42f), Vector3.back, DustMaterial,
                new Color(.72f,.40f,.29f,.34f), .65f, .30f, 1.4f, 37f);
        }

        void Update()
        {
            float load = Mathf.Clamp01(Mathf.Abs(bike.CurrentThrottle) * .5f +
                Mathf.Abs(bike.CurrentSpeed) / bike.TopSpeed * .65f);
            float volume = bike.IsDriving ? Mathf.Lerp(.18f,.52f,load) : 0f;
            motor.volume = Mathf.MoveTowards(motor.volume, volume, Time.unscaledDeltaTime * 1.8f);
            motor.pitch = Mathf.Lerp(motor.pitch, Mathf.Lerp(.72f,1.42f,load), Time.unscaledDeltaTime * 4f);
            if (bike.IsDriving && !motor.isPlaying) motor.Play();
            else if (!bike.IsDriving && motor.volume <= .001f && motor.isPlaying) motor.Stop();
            SetRate(left, bike.IsDriving ? Mathf.Lerp(16f,70f,load) : 0f);
            SetRate(right, bike.IsDriving ? Mathf.Lerp(16f,70f,load) : 0f);
            SetRate(dust, bike.IsDriving ? Mathf.Lerp(5f,29f,load) : 0f);
        }

        static void SetRate(ParticleSystem effect, float rate)
        {
            if (!effect) return;
            var emission = effect.emission;
            emission.rateOverTime = rate;
        }

        ParticleSystem Emitter(Transform frame, Vector3 point, Vector3 direction, Material material,
            Color color, float lifetime, float size, float speed, float angle)
        {
            if (!material) return null;
            var effect = new GameObject("Hover thrust particles");
            effect.transform.SetParent(frame, false);
            effect.transform.SetLocalPositionAndRotation(point, Quaternion.LookRotation(direction));
            var particles = effect.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * .6f,lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .55f,speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .55f,size);
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 96;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = .06f;
            var colorLife = particles.colorOverLifetime;
            colorLife.enabled = true;
            var ramp = new Gradient();
            ramp.SetKeys(new[]{new GradientColorKey(Color.white,0f), new GradientColorKey(Color.white,1f)},
                new[]{new GradientAlphaKey(.2f,0f),new GradientAlphaKey(1f,.18f),new GradientAlphaKey(0f,1f)});
            colorLife.color = ramp;
            var renderer = effect.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_BaseMap", falloff);
            renderer.SetPropertyBlock(properties);
            var sizeLife = particles.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f,.52f),new Keyframe(.65f,1f),new Keyframe(1f,1.25f)));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            SetRate(particles, 0f);
            particles.Play();
            return particles;
        }

        internal static AudioClip MakeTurbine()
        {
            const int rate = 24000;
            const int seconds = 2;
            var samples = new float[rate * seconds];
            var noise = new System.Random(149);
            float low = 0f, high = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                float phase = t * 2f * Mathf.PI;
                float random = 2f * (float)noise.NextDouble() - 1f;
                low = Mathf.Lerp(low, random, .062f);
                high = Mathf.Lerp(high, random, .23f);
                float edge = Mathf.SmoothStep(0f,1f,Mathf.Min(i,samples.Length - i - 1) / 420f);
                float beat = .83f + .17f * Mathf.Sin(6f * phase);
                samples[i] = beat * (.24f * Mathf.Sin(63f*phase) + .102f * Mathf.Sin(126f*phase) +
                    .043f * Mathf.Sin(314f*phase) + .024f * Mathf.Sin(510f*phase)) +
                    edge * (.32f*low + .17f*(high-low));
            }
            var clip = AudioClip.Create("XR-7 ducted turbine loop",samples.Length,1,rate,false);
            clip.SetData(samples,0);
            return clip;
        }

        static Texture2D BuildFalloff()
        {
            const int size = 32;
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,false)
            {
                name = "Hover exhaust soft falloff",
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size*size];
            for (int y=0;y<size;y++)
                for (int x=0;x<size;x++)
                {
                    var offset = new Vector2((x+.5f)/size*2f-1f,(y+.5f)/size*2f-1f);
                    float alpha = 1f - Mathf.SmoothStep(0f,1f,offset.magnitude);
                    pixels[y*size+x] = new Color(1f,1f,1f,alpha*alpha);
                }
            texture.SetPixels(pixels);
            texture.Apply(false,true);
            return texture;
        }

        void OnDestroy()
        {
            if (loop) Destroy(loop);
            if (falloff) Destroy(falloff);
        }
    }
}
