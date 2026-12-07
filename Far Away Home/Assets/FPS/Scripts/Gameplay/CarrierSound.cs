using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal static class CarrierSound
    {
        static AudioClip motor, latch, weld;
        internal static AudioClip Motor => motor ? motor : motor = Build("Carrier door motor", .58f, 0);
        internal static AudioClip Latch => latch ? latch : latch = Build("Carrier door latch", .21f, 1);
        internal static AudioClip Weld => weld ? weld : weld = Build("Welding arc loop", 1.2f, 2);

        internal static AudioSource Emitter(GameObject owner, float range)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 1.5f;
            source.maxDistance = range;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.dopplerLevel = 0f;
            return source;
        }

        static AudioClip Build(string label, float seconds, int cue)
        {
            const int rate = 22050;
            var samples = new float[Mathf.CeilToInt(seconds * rate)];
            var noise = new System.Random(814 + cue);
            float filtered = 0f, phase = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                float progress = i / (samples.Length - 1f);
                float random = (float)noise.NextDouble() * 2f - 1f;
                filtered = Mathf.Lerp(filtered, random, .19f);
                if (cue == 2)
                {
                    float edge = Mathf.Min(1f, 65f * Mathf.Min(progress, 1f - progress));
                    float crackle = Mathf.Pow(.5f + .5f * Mathf.Sin(t * 124f + 2.4f * Mathf.Sin(t * 48f)), 4f);
                    samples[i] = (filtered * .22f + random * crackle * .27f + Mathf.Sin(t * Mathf.PI * 2f * 119f) * .075f) * edge;
                }
                else if (cue == 1)
                {
                    samples[i] = (Mathf.Sin(t * 680f) * .31f + filtered * .72f) *
                        Mathf.Exp(-31f * t) * Mathf.Min(1f, t * 280f);
                }
                else
                {
                    phase += Mathf.Lerp(93f, 235f, Mathf.Sin(progress * Mathf.PI)) * Mathf.PI * 2f / rate;
                    float edge = Mathf.SmoothStep(0f, 1f, t * 16f) * Mathf.SmoothStep(0f, 1f, (seconds - t) * 11f);
                    samples[i] = (Mathf.Sin(phase) * .23f + Mathf.Sin(phase * 2.6f) * .11f + filtered * .29f) * edge;
                }
            }

            var clip = AudioClip.Create(label, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
