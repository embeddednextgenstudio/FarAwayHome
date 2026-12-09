using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    public static class InterfaceAudio
    {
        public enum Cue { Navigate, Confirm, Close, Open, TerminalOpen, TerminalClose, TerminalSuccess }
        static AudioSource output;
        static GameObject library;
        static AudioClip typing;
        static float lastTick;

        public static void TypeTick(float volume = .16f)
        {
            if (Time.unscaledTime >= lastTick && Time.unscaledTime - lastTick < .065f) return;
            lastTick = Time.unscaledTime;
            if (!typing)
            {
                const int rate = 24000;
                var samples = new float[1080];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = i / (float)rate;
                    float envelope = Mathf.Min(1f, t * 620f) * Mathf.Exp(-t * 108f);
                    samples[i] = envelope * (.52f * Mathf.Sin(2f * Mathf.PI * (830f * t - 2200f * t * t)) +
                        .18f * Mathf.Sin(2f * Mathf.PI * 1530f * t));
                }
                typing = AudioClip.Create("Telemetry text tick", samples.Length, 1, rate, false);
                typing.SetData(samples, 0);
            }
            Output().PlayOneShot(typing, volume);
        }

        static AudioSource Output()
        {
            if (output) return output;
            var root = new GameObject("Menu audio");
            Object.DontDestroyOnLoad(root);
            output = root.AddComponent<AudioSource>();
            output.spatialBlend = 0;
            output.playOnAwake = false;
            return output;
        }

        public static void Play(Cue cue)
        {
            if (!library) library = Resources.Load<GameObject>("WorldAdditions/interface-audio");
            if (!library) return;
            string name = cue switch
            {
                Cue.Navigate => "Snap",
                Cue.Confirm => "Chime",
                Cue.Close => "End",
                _ => cue.ToString()
            };
            var sound = library.transform.Find(name)?.GetComponent<AudioSource>()?.clip;
            if (!sound) return;
            Output().PlayOneShot(sound, cue == Cue.Navigate ? .35f : .55f);
        }
    }
}
