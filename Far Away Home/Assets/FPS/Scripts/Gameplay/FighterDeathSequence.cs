using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Replaces the instant fireball in MarsInvasion.ExplodeFighter with a short directed crash:
    /// flame-out and uncontrolled spin in brief slow motion, the pilot screaming over the radio (or ejecting),
    /// a mid-air breakup into burning chunks with secondary blasts, then a big final explosion — or a ground impact
    /// if the wreck hits the city. It works on a visual clone of the jet, so the mission can deactivate the real jet
    /// immediately, exactly as it does today.
    /// </summary>
    internal sealed class FighterDeathSequence : MonoBehaviour
    {
        /// <summary>Everything the sequence needs from MarsInvasion, passed as callbacks so it stays decoupled.</summary>
        internal struct Kit
        {
            public Transform Parent;
            public Material Flame, Smoke;
            public AudioClip Explosion, Scream;
            public Action<Vector3, float> Blast;            // (position, scale)  -> EmitFlightBlast
            public Action<float> Shake;                     // 0..1 camera shake
            public Action<string, string> Radio;            // (speaker, line)    -> Speak(null, speaker, line)
            public Action<AudioClip, Vector3, float, float> Sound; // (clip, position, volume, pitch) -> PlayEnemySound
        }

        static int running;
        /// <summary>True while any crash is still playing. Hold phase changes (e.g. BeginCarrierBoarding) until false.</summary>
        internal static bool Busy => running > 0;
        internal Transform MovingWreck => finished ? null : wreck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => running = 0;

        static readonly string[] WingmanPanic =
        {
            "I'm hit! I'm hit! Engine's gone —",
            "Controls are dead! I can't pull up! Mayday, mayday!",
            "It's on fire — it's ON FIRE! Get me out!",
            "Breaker two is going down! Somebody, anybody —",
        };

        static readonly string[] CommanderPanic =
        {
            "Carrier, I've lost both engines! I'm falling!",
            "No — no, NO! Not to a colonist! Not like this!",
        };

        Transform wreck;
        Kit kit;
        Camera view;
        Vector3 velocity;
        Vector3 spin;
        bool boss, ejects, urban, broke, finished;
        float age, total, breakAt, gravity;
        readonly List<Chunk> chunks = new List<Chunk>();
        AudioSource screamSource;
        bool screamPaused;
        Transform debrisRoot;

        sealed class Chunk
        {
            public Transform T;
            public Vector3 Velocity, Spin;
            public float Life;
        }

        /// <param name="jet">The jet that has just been destroyed (still active when this is called).</param>
        /// <param name="velocity">Its world velocity. Pass jet.forward * speed if you do not track it.</param>
        /// <param name="urbanSortie">True over the city (gravity + ground impact); false in orbit.</param>
        internal static FighterDeathSequence Begin(Transform jet, Vector3 velocity, bool isBoss, bool urbanSortie, Kit kit, Camera view)
        {
            if (!jet) return null;
            var staging = new GameObject("Inactive wreck staging");
            staging.SetActive(false);
            var clone = Instantiate(jet.gameObject, jet.position, jet.rotation, staging.transform);
            clone.name = "Wreck (" + jet.name + ")";
            clone.SetActive(false);
            // Keep renderers, lights and particle systems (damage smoke); switch off everything that could act.
            foreach (var behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
            foreach (var collider in clone.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var body in clone.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
            foreach (var source in clone.GetComponentsInChildren<AudioSource>(true)) { source.Stop(); source.enabled = false; }
            clone.transform.SetParent(kit.Parent ? kit.Parent : jet.parent, true);
            Destroy(staging);

            var sequence = clone.AddComponent<FighterDeathSequence>();
            sequence.wreck = clone.transform;
            sequence.kit = kit;
            sequence.view = view;
            sequence.boss = isBoss;
            sequence.urban = urbanSortie;
            sequence.velocity = velocity.sqrMagnitude < 400f ? jet.forward * 30f : velocity;
            sequence.gravity = urbanSortie ? 13f : 0f;
            sequence.total = isBoss ? 3.6f : 2.3f;
            sequence.breakAt = sequence.total * .58f;
            sequence.ejects = isBoss || UnityEngine.Random.value < .45f;
            float side = UnityEngine.Random.value < .5f ? -1f : 1f;
            sequence.spin = new Vector3(UnityEngine.Random.Range(-30f, 30f), UnityEngine.Random.Range(-60f, 60f),
                side * UnityEngine.Random.Range(isBoss ? 220f : 320f, isBoss ? 380f : 640f));
            running++;
            clone.SetActive(true);
            sequence.Open();
            return sequence;
        }

        void Open()
        {
            kit.Blast?.Invoke(wreck.position, boss ? .8f : .55f); // the killing hit
            Shake(boss ? .35f : .22f, wreck.position);
            AddWreckFire(wreck, boss ? 1.4f : 1f);
            kit.Radio?.Invoke(boss ? "Commander" : "Pilot", Pick(boss ? CommanderPanic : WingmanPanic, 0));

            if (!ejects) PlayScream(wreck, .25f);
        }

        void PlayScream(Transform anchor, float delay)
        {
            if (!kit.Scream) return;
            screamSource = anchor.gameObject.AddComponent<AudioSource>();
            screamSource.clip = kit.Scream;
            screamSource.playOnAwake = false;
            screamSource.spatialBlend = 0f;
            screamSource.volume = .65f;
            screamSource.pitch = UnityEngine.Random.Range(.92f, 1.05f);
            anchor.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 295f;
            anchor.gameObject.AddComponent<AudioDistortionFilter>().distortionLevel = .055f;
            screamSource.PlayDelayed(delay);
        }

        static string Pick(string[] lines, int offset) =>
            lines[(UnityEngine.Random.Range(0, lines.Length) + offset) % lines.Length];

        void OnDestroy()
        {
            running = Mathf.Max(0, running - 1);
            if (debrisRoot) Destroy(debrisRoot.gameObject);
        }

        void Update()
        {
            if (finished) return;
            if (Time.timeScale <= 0f)
            {
                if (screamSource && screamSource.isPlaying) { screamSource.Pause(); screamPaused = true; }
                return;
            }
            if (screamPaused && screamSource) { screamSource.UnPause(); screamPaused = false; }
            float real = Mathf.Min(Time.unscaledDeltaTime, .05f);
            // Brief kill-cam slow motion on the player's side, easing back to full speed.
            float rampSeconds = boss ? 1.7f : 1f;
            float k = Mathf.Lerp(boss ? .24f : .38f, 1f, Mathf.SmoothStep(0f, 1f, age / rampSeconds));
            float dt = real * k;
            age += real;

            // Wreck motion: ballistic, tumbling, nose pitching down.
            Vector3 previous = wreck.position;
            velocity += Vector3.down * gravity * dt;
            if (urban) velocity += wreck.forward * -6f * dt; // drag bleeds speed as it tumbles
            wreck.position += velocity * dt;
            wreck.Rotate(spin * dt, Space.Self);
            spin.x += (boss ? 45f : 70f) * dt; // nose goes over

            if (!ejectDone && ejects && age >= .55f) { ejectDone = true; Eject(); }

            if (!broke && age >= breakAt) Breakup();
            if (broke) TickChunks(dt);

            if (urban && age > .35f && Physics.Linecast(previous, wreck.position, out var hit, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(wreck))
            {
                Finish(hit.point + hit.normal * .5f, ground: true);
                return;
            }
            if (age >= total) Finish(wreck.position, ground: false);
        }

        bool ejectDone;

        void Eject()
        {
            // Seat + pilot shoot clear of the canopy. The scream follows the seat, not the dying jet.
            var seat = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(seat.GetComponent<Collider>());
            seat.name = "Ejection seat";
            seat.layer = wreck.gameObject.layer;
            seat.transform.SetParent(wreck.parent, true);
            seat.transform.SetPositionAndRotation(wreck.position + wreck.up * 1.2f, wreck.rotation);
            seat.transform.localScale = new Vector3(.42f, .55f, .42f);
            seat.GetComponent<Renderer>().sharedMaterial = FlightFx.Char;
            var body = seat.AddComponent<BurningDebris>();
            body.Launch(wreck.up * 17f + velocity * .6f, UnityEngine.Random.insideUnitSphere * 280f, gravity * .8f, 3.6f, kit.Flame, kit.Smoke, .5f);
            kit.Radio?.Invoke(boss ? "Commander" : "Pilot", "EJECT, EJECT, EJECT!");
            PlayScream(seat.transform, 0f);
        }

        void Breakup()
        {
            broke = true;
            var renderers = wreck.GetComponentsInChildren<Renderer>(true);
            var parts = new List<Renderer>();
            foreach (var r in renderers)
                if (r.transform != wreck && (r is MeshRenderer || r is SkinnedMeshRenderer)) parts.Add(r);
            parts.Sort((a, b) => Volume(b.bounds).CompareTo(Volume(a.bounds)));

            Vector3 centre = wreck.position;
            var root = debrisRoot = new GameObject("Wreck debris").transform;
            root.SetParent(wreck.parent, true);
            for (int i = 0; i < parts.Count && chunks.Count < 14; i++)
            {
                var part = parts[i];
                if (part is SkinnedMeshRenderer) continue; // cannot detach a skinned part safely
                var piece = part.transform;
                piece.SetParent(root, true);
                Vector3 outward = (piece.position - centre);
                outward = outward.sqrMagnitude < .01f ? UnityEngine.Random.onUnitSphere : outward.normalized;
                var chunk = new Chunk
                {
                    T = piece,
                    Velocity = velocity * .85f + outward * UnityEngine.Random.Range(8f, 24f)
                        + Vector3.up * UnityEngine.Random.Range(0f, 8f),
                    Spin = UnityEngine.Random.insideUnitSphere * UnityEngine.Random.Range(160f, 560f),
                    Life = UnityEngine.Random.Range(1.4f, 2.6f),
                };
                chunks.Add(chunk);
                if (i < 6) FlightFx.AddTrail(piece, kit.Flame, i < 3 ? 1f : .6f);
                if (i < 4) AddWreckFire(piece, .6f);
            }
            if (!ejects) kit.Radio?.Invoke(boss ? "Commander" : "Pilot", "[SCREAMING]");
            kit.Blast?.Invoke(centre + UnityEngine.Random.insideUnitSphere * 2f, .7f);
            Invoke(nameof(SecondaryBlast), .18f);
            Invoke(nameof(SecondaryBlast), .38f);
            Shake(boss ? .55f : .35f, centre);
        }

        void SecondaryBlast()
        {
            if (finished || !wreck) return;
            Vector3 at = wreck.position;
            if (chunks.Count > 0)
            {
                var pick = chunks[UnityEngine.Random.Range(0, chunks.Count)];
                if (pick.T) at = pick.T.position;
            }
            kit.Blast?.Invoke(at, UnityEngine.Random.Range(.4f, .75f));
            kit.Sound?.Invoke(kit.Explosion, at, .45f, UnityEngine.Random.Range(1.1f, 1.4f));
            Shake(.2f, at);
        }

        void TickChunks(float dt)
        {
            foreach (var c in chunks)
            {
                if (!c.T) continue;
                c.Velocity += Vector3.down * gravity * 1.2f * dt;
                c.T.position += c.Velocity * dt;
                c.T.Rotate(c.Spin * dt, Space.Self);
                c.Life -= dt;
                if (c.Life < .5f) c.T.localScale = Vector3.Lerp(Vector3.zero, c.T.localScale, Mathf.Clamp01(c.Life / .5f));
            }
        }

        void Finish(Vector3 at, bool ground)
        {
            finished = true;
            CancelInvoke();
            float scale = (boss ? 2.4f : 1.5f) * (ground ? 1.35f : 1f);
            kit.Blast?.Invoke(at, scale);
            kit.Sound?.Invoke(kit.Explosion, at, boss ? 1f : .8f, ground ? .7f : boss ? .8f : .95f);
            Shake(ground ? 1f : boss ? .9f : .6f, at);

            var light = new GameObject("Wreck flash").AddComponent<Light>();
            light.transform.SetParent(wreck.parent, true);
            light.transform.position = at;
            light.color = new Color(1f, .55f, .2f);
            light.range = boss ? 60f : 32f;
            light.intensity = boss ? 22f : 12f;
            light.gameObject.layer = wreck.gameObject.layer;
            light.cullingMask = 1 << wreck.gameObject.layer;
            Destroy(light.gameObject, .22f);

            if (ground) FlightFx.DustRing(wreck.parent, at, kit.Smoke, wreck.gameObject.layer, boss ? 1.6f : 1f);
            // Let the debris and smoke finish naturally, then clean up.
            Destroy(wreck.gameObject, 1.8f); // OnDestroy also removes the debris root and releases Busy
            enabled = false;
        }

        void AddWreckFire(Transform parent, float scale)
        {
            FlightFx.Emitter(parent, "Wreck fire", kit.Flame, new Color(1f, .55f, .14f, .95f), 2.4f * scale, .8f, 3f, 55f, false);
            FlightFx.Emitter(parent, "Wreck smoke", kit.Smoke ? kit.Smoke : kit.Flame, new Color(.12f, .11f, .1f, .8f), 3.4f * scale, 2.4f, 1.5f, 30f, false);
        }

        void Shake(float strength, Vector3 at)
        {
            if (kit.Shake == null) return;
            float falloff = view ? 1f - Mathf.Clamp01(Vector3.Distance(view.transform.position, at) / 170f) : 1f;
            kit.Shake(strength * Mathf.Max(.15f, falloff));
        }

        static float Volume(Bounds b) => b.size.x * b.size.y * b.size.z;
    }

    /// <summary>Small procedural FX helpers shared by the crash sequence and the ambient chaos director.</summary>
    internal static class FlightFx
    {
        static Material charred;

        internal static Material Char
        {
            get
            {
                if (charred) return charred;
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                charred = new Material(shader ? shader : Shader.Find("Sprites/Default")) { color = new Color(.07f, .065f, .06f) };
                charred.SetFloat("_Metallic", .6f);
                charred.SetFloat("_Smoothness", .25f);
                return charred;
            }
        }

        internal static ParticleSystem Emitter(Transform parent, string label, Material material, Color color,
            float size, float lifetime, float speed, float rate, bool sparks)
        {
            var go = new GameObject(label) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * .55f, lifetime);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .5f, size);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .5f, speed);
            main.startColor = color;
            main.maxParticles = 120;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = sparks ? 65f : 25f;
            shape.radius = .2f;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.gray, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .6f, 1f, 2.2f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = sparks ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            ps.Play();
            return ps;
        }

        internal static void AddTrail(Transform target, Material material, float scale)
        {
            var trail = target.gameObject.AddComponent<TrailRenderer>();
            trail.time = .9f;
            trail.startWidth = .55f * scale;
            trail.endWidth = 0f;
            trail.minVertexDistance = .4f;
            trail.sharedMaterial = material;
            trail.startColor = new Color(1f, .6f, .2f, .9f);
            trail.endColor = new Color(.25f, .2f, .18f, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Expanding ground dust + smoke ring for wrecks that hit the city.</summary>
        internal static void DustRing(Transform parent, Vector3 at, Material smoke, int layer, float scale)
        {
            var go = new GameObject("Impact dust") { layer = layer };
            go.transform.SetParent(parent, true);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.duration = .4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(5f * scale, 11f * scale);
            main.startSpeed = new ParticleSystem.MinMaxCurve(12f * scale, 28f * scale);
            main.startColor = new Color(.42f, .33f, .28f, .6f);
            main.maxParticles = 60;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)48) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.5f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = smoke;
            ps.Play();
            UnityEngine.Object.Destroy(go, 6f);
        }
    }

    /// <summary>A burning, tumbling piece of wreckage on a ballistic path (ejection seats, falling fighters, flybys).</summary>
    internal sealed class BurningDebris : MonoBehaviour
    {
        Vector3 velocity, spin;
        float gravity, life;

        internal void Launch(Vector3 initialVelocity, Vector3 angularDegrees, float gravityValue, float seconds,
            Material flame, Material smoke, float intensity)
        {
            velocity = initialVelocity;
            spin = angularDegrees;
            gravity = gravityValue;
            life = seconds;
            FlightFx.Emitter(transform, "Debris fire", flame, new Color(1f, .5f, .12f, .95f), 1.8f * intensity, .6f, 2f, 45f, false);
            FlightFx.Emitter(transform, "Debris smoke", smoke ? smoke : flame, new Color(.13f, .12f, .11f, .8f), 2.6f * intensity, 1.8f, 1f, 25f, false);
            FlightFx.AddTrail(transform, flame, intensity);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            velocity += Vector3.down * gravity * dt;
            transform.position += velocity * dt;
            transform.Rotate(spin * dt, Space.Self);
            life -= dt;
            if (life <= 0f) Destroy(gameObject);
        }
    }
}
