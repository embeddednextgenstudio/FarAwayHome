using System;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Fills the sky around the player's jet with the sound and sight of a battle that is bigger than the three
    /// fighters you can see: distant jets blowing up, flak bursts, burning wreckage tearing past the canopy,
    /// panicked radio traffic from both sides, and the occasional hit on the cockpit.
    /// It is purely atmospheric — it never touches hull values, targets or mission state.
    /// </summary>
    internal sealed class FlightChaosDirector
    {
        internal struct Kit
        {
            public Transform Parent;                 // orbit.transform (or group.transform)
            public int Layer;                        // layer the effects should render on
            public Material Flame, Smoke;
            public AudioClip Explosion, Cannon;
            public Action<Vector3, float> Blast;     // (position, scale)  -> EmitFlightBlast
            public Action<float> Shake;              // 0..1               -> camera shake
            public Action<string, string> Radio;     // (speaker, line)    -> Speak(null, speaker, line)
            public Action<AudioClip, Vector3, float, float> Sound; // (clip, position, volume, pitch)
            public Func<Transform> PlayerJet;
            public Func<bool> RadioBusy;             // true while a story line is on screen (so chatter yields)
            public float Gravity;                    // 0 in orbit, ~13 over the city
        }

        static readonly string[] Friendly =
        {
            "Splash one! Splash one!",
            "Break left, break left — he's on your tail!",
            "Cover me, I've got two on my six!",
            "Wingman down, wingman down! Close it up!",
            "Hold the line! They're not getting past us!",
        };

        static readonly string[] Hostile =
        {
            "Fighter four is gone — I lost him!",
            "They're everywhere! Pull back, pull BACK!",
            "I can't shake it! Somebody get it off me!",
            "Carrier, we are taking heavy losses!",
            "Tracking the colonists — weapons free!",
        };

        Kit kit;
        bool active;
        float intensity = 1f;
        float nextBlast, nextFlyby, nextFlak, nextChatter, nextHit;

        internal bool Active => active;

        /// <summary>Begin the ambient battle. intensity: ~.5 launch, 1 dogfight, ~.7 ascent.</summary>
        internal void Begin(Kit kit, float intensity)
        {
            this.kit = kit;
            this.intensity = Mathf.Max(.2f, intensity);
            active = true;
            float now = Time.unscaledTime;
            nextBlast = now + Rand(1.2f, 2.5f);
            nextFlyby = now + Rand(2.5f, 5f);
            nextFlak = now + Rand(.8f, 1.8f);
            nextChatter = now + Rand(3.5f, 6f);
            nextHit = now + Rand(8f, 14f);
        }

        internal void End() => active = false;

        internal void Tick()
        {
            if (!active || Time.timeScale <= 0f) return;
            var jet = kit.PlayerJet?.Invoke();
            if (!jet) return;
            float now = Time.unscaledTime;

            if (now >= nextBlast) { DistantKill(jet); nextBlast = now + Rand(2.2f, 4.6f) / intensity; }
            if (now >= nextFlyby) { WreckFlyby(jet); nextFlyby = now + Rand(4f, 8f) / intensity; }
            if (now >= nextFlak) { FlakBurst(jet); nextFlak = now + Rand(.9f, 2.2f) / intensity; }
            if (now >= nextChatter) { Chatter(); nextChatter = now + Rand(5f, 9f) / intensity; }
            if (now >= nextHit) { CockpitHit(jet); nextHit = now + Rand(9f, 17f) / intensity; }
        }

        static float Rand(float min, float max) => UnityEngine.Random.Range(min, max);

        // A point somewhere around and mostly ahead of the player, at a distance band.
        static Vector3 Around(Transform jet, float min, float max, bool ahead)
        {
            Vector3 direction = UnityEngine.Random.onUnitSphere;
            if (ahead && Vector3.Dot(direction, jet.forward) < 0f) direction = -direction;
            direction.y *= .6f;
            return jet.position + direction.normalized * Rand(min, max);
        }

        // Another fighter dies far away: flash, delayed rumble, and a burning piece falling out of the sky.
        void DistantKill(Transform jet)
        {
            Vector3 at = Around(jet, 160f, 340f, true);
            float distance = Vector3.Distance(jet.position, at);
            kit.Blast?.Invoke(at, Rand(1.4f, 2.4f));
            float delay = Mathf.Clamp(distance / 650f, .1f, .6f); // fake speed of sound
            var go = new GameObject("Distant kill audio");
            go.transform.SetParent(kit.Parent, true);
            go.transform.position = at;
            var source = go.AddComponent<DelayedSound>();
            source.Play(kit.Sound, kit.Explosion, at, .5f, Rand(.7f, .95f), delay);
            kit.Shake?.Invoke(Mathf.Lerp(.28f, .06f, Mathf.InverseLerp(160f, 340f, distance)));
            SpawnWreckage(at, Vector3.down * Rand(8f, 22f) + UnityEngine.Random.insideUnitSphere * 10f, 4.5f, 1.4f);
        }

        // A burning chunk of someone else's jet passes close to the canopy.
        void WreckFlyby(Transform jet)
        {
            Vector3 side = Vector3.Cross(jet.forward, Vector3.up).normalized * (UnityEngine.Random.value < .5f ? -1f : 1f);
            Vector3 start = jet.position + jet.forward * 90f + side * Rand(14f, 28f) + Vector3.up * Rand(-8f, 10f);
            Vector3 velocity = -jet.forward * Rand(120f, 190f) - side * Rand(2f, 7f);
            SpawnWreckage(start, velocity, 1.9f, 1.8f);
            kit.Sound?.Invoke(kit.Cannon, start, .22f, Rand(.45f, .6f)); // low rushing thump as it passes
        }

        // Black flak puffs and a dull crack, close enough to rattle the camera.
        void FlakBurst(Transform jet)
        {
            Vector3 at = Around(jet, 50f, 120f, true);
            kit.Blast?.Invoke(at, Rand(.35f, .6f));
            kit.Sound?.Invoke(kit.Cannon, at, .3f, Rand(.7f, .9f));
            kit.Shake?.Invoke(Rand(.05f, .14f));
        }

        void Chatter()
        {
            if (kit.RadioBusy != null && kit.RadioBusy()) return; // story and Maxime lines always win
            bool friendly = UnityEngine.Random.value < .5f;
            var lines = friendly ? Friendly : Hostile;
            kit.Radio?.Invoke(friendly ? "Interceptor Four" : "Earth fighter",
                lines[UnityEngine.Random.Range(0, lines.Length)]);
        }

        // Debris hits the player's jet: hard shake, sparks, and the comms portrait flashes red.
        void CockpitHit(Transform jet)
        {
            kit.Shake?.Invoke(.55f);
            FlightCommsBackdrop.Hit(.85f);
            kit.Blast?.Invoke(jet.position + jet.forward * 6f + jet.up * 1.5f, .3f);
            kit.Sound?.Invoke(kit.Explosion, jet.position, .55f, 1.5f);
        }

        void SpawnWreckage(Vector3 at, Vector3 velocity, float seconds, float intensityScale)
        {
            if (!kit.Parent) return;
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(piece.GetComponent<Collider>());
            piece.name = "Falling wreckage";
            piece.layer = kit.Layer;
            piece.transform.SetParent(kit.Parent, true);
            piece.transform.position = at;
            piece.transform.localScale = new Vector3(Rand(.6f, 2.2f), Rand(.3f, .8f), Rand(1.2f, 4.2f));
            piece.GetComponent<Renderer>().sharedMaterial = FlightFx.Char;
            piece.AddComponent<BurningDebris>().Launch(velocity, UnityEngine.Random.insideUnitSphere * Rand(90f, 300f),
                kit.Gravity, seconds, kit.Flame, kit.Smoke, intensityScale);
        }

        /// <summary>Plays a sound after a delay (the rumble of something that exploded far away).</summary>
        sealed class DelayedSound : MonoBehaviour
        {
            Action<AudioClip, Vector3, float, float> sound;
            AudioClip clip;
            Vector3 position;
            float volume, pitch;

            internal void Play(Action<AudioClip, Vector3, float, float> play, AudioClip audio, Vector3 at, float vol,
                float pitchValue, float delay)
            {
                sound = play; clip = audio; position = at; volume = vol; pitch = pitchValue;
                Invoke(nameof(Fire), delay);
                Destroy(gameObject, delay + .2f);
            }

            void Fire() => sound?.Invoke(clip, position, volume, pitch);
        }
    }
}
