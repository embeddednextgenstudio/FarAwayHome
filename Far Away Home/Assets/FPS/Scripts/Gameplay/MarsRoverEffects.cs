using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Cosmetic wheel travel, dust and rover audio. Does not change vehicle physics.
    /// Install through the editor menu; all generated dust stays attached to wheel mounts.
    /// </summary>
    [RequireComponent(typeof(MarsTwoSeatRover))]
    public sealed class MarsRoverEffects : MonoBehaviour
    {
        [Header("Wheel suspension (visual only)")]
        public bool AnimateSuspension = true;
        [Range(0f, .25f)] public float SuspensionTravel = .075f;
        [Range(0.1f, 15f)] public float SuspensionFrequency = 3.5f;
        [Range(0f, 1f)] public float SuspensionResponse = .2f;

        [Header("Dust")]
        public bool EnableDust = true;
        [Range(0f, 35f)] public float DustMaxEmission = 15f;
        [Tooltip("Minimum rover speed in metres per second before dust starts.")]
        [Range(0f, 10f)] public float DustStartSpeed = .5f;
        [Tooltip("In Play Mode, show dust at all six wheels even while parked.")]
        public bool TestDustInPlayMode = false;
        [Range(0f, 1f)] public float TestDustIntensity = .85f;
        public ParticleSystem[] WheelDust;

        [Header("Audio (optional imported clips override synthesized sounds)")]
        public AudioClip EngineLoop;
        public AudioClip TireLoop;
        [Range(0f, 1f)] public float EngineVolume = .38f;
        [Range(0f, 1f)] public float TireVolume = .18f;
        public AudioSource EngineSource;
        public AudioSource TireSource;

        MarsTwoSeatRover rover;
        Transform[] wheels;
        Vector3[] restPositions;
        float[] phases;
        float distanceTraveled;
        float smoothedSpeed;
        AudioClip generatedEngine;
        AudioClip generatedTires;

        void Awake()
        {
            rover = GetComponent<MarsTwoSeatRover>();
            wheels = rover.Wheels;
            if (wheels != null)
            {
                restPositions = new Vector3[wheels.Length];
                phases = new float[wheels.Length];
                for (int i = 0; i < wheels.Length; i++)
                {
                    if (wheels[i] == null) continue;
                    restPositions[i] = wheels[i].localPosition;
                    phases[i] = i * 1.7f;
                }
            }
            if (EngineSource == null) EngineSource = NewAudioSource("Rover engine loop");
            if (TireSource == null) TireSource = NewAudioSource("Rover tire rumble");
            if (EngineLoop == null)
                generatedEngine = GenerateLoop("Rover synthetic electric motor", false);
            if (TireLoop == null)
                generatedTires = GenerateLoop("Rover synthetic tire rumble", true);
            ConfigureSource(EngineSource, EngineLoop != null ? EngineLoop : generatedEngine);
            ConfigureSource(TireSource, TireLoop != null ? TireLoop : generatedTires);
        }

        AudioSource NewAudioSource(string label)
        {
            GameObject child = new GameObject(label);
            child.transform.SetParent(transform, false);
            return child.AddComponent<AudioSource>();
        }

        static void ConfigureSource(AudioSource source, AudioClip clip)
        {
            if (source == null) return;
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = .8f;
            source.minDistance = 3f;
            source.maxDistance = 55f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.volume = 0f;
        }

        void Update()
        {
            if (rover == null) return;
            float speed = rover.IsDriving ? Mathf.Abs(rover.CurrentForwardSpeed) : 0f;
            float dt = Time.deltaTime;
            smoothedSpeed = Mathf.MoveTowards(smoothedSpeed, speed, dt * 9f);
            distanceTraveled += speed * dt;
            float intensity = Mathf.Clamp01((smoothedSpeed - DustStartSpeed) / 3.5f);
            if (TestDustInPlayMode) intensity = Mathf.Max(intensity, TestDustIntensity);

            if (wheels != null && restPositions != null)
            {
                for (int i = 0; i < wheels.Length; i++)
                {
                    Transform wheel = wheels[i];
                    if (wheel == null) continue;
                    Vector3 position = restPositions[i];
                    if (AnimateSuspension && rover.IsDriving)
                    {
                        // Different phases prevent all six tires bouncing in unison.
                        float wave = Mathf.Sin(distanceTraveled * SuspensionFrequency + phases[i]);
                        float travel = wave * SuspensionTravel * Mathf.Clamp01(smoothedSpeed / 6f);
                        position.y += travel;
                    }
                    wheel.localPosition = Vector3.Lerp(wheel.localPosition, position,
                        1f - Mathf.Exp(-dt / Mathf.Max(.015f, SuspensionResponse)));
                }
            }

            if (WheelDust != null)
            {
                foreach (ParticleSystem dust in WheelDust)
                {
                    if (dust == null) continue;
                    var emission = dust.emission;
                    emission.rateOverTime = EnableDust && (rover.IsDriving || TestDustInPlayMode) ?
                        DustMaxEmission * intensity : 0f;
                    if (EnableDust && (rover.IsDriving || TestDustInPlayMode) && !dust.isPlaying)
                        dust.Play();
                }
            }

            if (EngineSource != null)
            {
                if (!EngineSource.isPlaying && EngineSource.clip != null) EngineSource.Play();
                float throttle = rover.IsDriving ? Mathf.Abs(rover.CurrentThrottle) : 0f;
                float idle = rover.IsDriving ? .32f : .12f;
                float desiredVolume = EngineVolume * (idle + .68f * Mathf.Clamp01(smoothedSpeed / 12f));
                EngineSource.volume = Mathf.MoveTowards(EngineSource.volume, desiredVolume, dt * .6f);
                EngineSource.pitch = Mathf.Lerp(EngineSource.pitch,
                    .78f + Mathf.Clamp01(smoothedSpeed / 18f) * .95f + throttle * .13f,
                    1f - Mathf.Exp(-dt * 3f));
            }
            if (TireSource != null)
            {
                if (!TireSource.isPlaying && TireSource.clip != null) TireSource.Play();
                TireSource.volume = Mathf.MoveTowards(TireSource.volume,
                    TireVolume * Mathf.Clamp01(smoothedSpeed / 10f), dt * .5f);
                TireSource.pitch = .8f + Mathf.Clamp01(smoothedSpeed / 18f) * .4f;
            }
        }

        // Original, generated audio: simple layered electric motor and
        // filtered mechanical rumble, no third-party audio files required.
        static AudioClip GenerateLoop(string name, bool tires)
        {
            const int rate = 22050;
            const int count = rate * 2;
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                if (!tires)
                {
                    // Frequencies are integer multiples of .5 Hz so the
                    // two-second loop closes without an audible discontinuity.
                    data[i] = .19f * Mathf.Sin(2f * Mathf.PI * 55f * t)
                            + .08f * Mathf.Sin(2f * Mathf.PI * 110f * t)
                            + .035f * Mathf.Sin(2f * Mathf.PI * 165f * t);
                }
                else
                {
                    data[i] = .065f * Mathf.Sin(2f * Mathf.PI * 32f * t)
                            + .035f * Mathf.Sin(2f * Mathf.PI * 64f * t)
                            + .025f * Mathf.Sin(2f * Mathf.PI * 96f * t);
                }
            }
            AudioClip clip = AudioClip.Create(name, count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void OnDisable()
        {
            if (EngineSource != null) EngineSource.Stop();
            if (TireSource != null) TireSource.Stop();
            if (wheels != null && restPositions != null)
                for (int i = 0; i < wheels.Length; i++)
                    if (wheels[i] != null) wheels[i].localPosition = restPositions[i];
            if (WheelDust != null)
                foreach (ParticleSystem dust in WheelDust)
                    if (dust != null) { var emission = dust.emission; emission.rateOverTime = 0f; }
        }

        void OnDestroy()
        {
            if (generatedEngine != null) Destroy(generatedEngine);
            if (generatedTires != null) Destroy(generatedTires);
        }
    }
}
