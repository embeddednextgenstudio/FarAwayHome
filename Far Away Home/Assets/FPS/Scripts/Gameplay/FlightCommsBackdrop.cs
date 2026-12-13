using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Makes the wingman comms portrait (Maxime on the radio) feel like she is sitting in a jet that is moving.
    /// The old feed rendered her against a flat colour (orbital) or a frozen skybox (street), with a 1.8 m far clip,
    /// so nothing behind her could ever move.
    ///
    /// This adds, to the comms camera only:
    ///  - a slipstream of stretched streaks that stream past her, driven by the real speed of her jet,
    ///  - a star/sky backdrop that turns with the jet's heading,
    ///  - bank, sway and engine vibration that follow the jet's yaw rate and speed,
    ///  - cockpit warning/instrument light flicker, with a hard strobe + shake when the player's jet is hit.
    ///
    /// Attach once with <see cref="Attach"/> when the overlay builds its camera. Call <see cref="Hit"/> on damage.
    /// </summary>
    [DefaultExecutionOrder(50)]
    internal sealed class FlightCommsBackdrop : MonoBehaviour
    {
        const float HitSeconds = .55f;
        static float hitUntil, hitStrength;

        Camera view;
        Transform jet;
        bool orbital;
        int layer;
        ParticleSystem streaks;
        ParticleSystemRenderer streakRenderer;
        Light warning, instruments;
        Skybox skybox;
        Material skyInstance, streakInstance;

        bool primed;
        Vector3 lastPosition, velocity, appliedOffset;
        float lastYaw, yawRate, lastPitch, pitchRate, appliedRoll, seed;

        /// <summary>Strobe + shake the comms feed. strength 0..1.</summary>
        internal static void Hit(float strength)
        {
            hitUntil = Time.unscaledTime + HitSeconds;
            hitStrength = Mathf.Clamp01(strength);
        }

        internal static FlightCommsBackdrop Attach(Camera comms, Transform speakerJet, bool orbitalView, int speakerLayer,
            Material streakMaterial)
        {
            if (!comms) return null;
            var backdrop = comms.GetComponent<FlightCommsBackdrop>();
            if (!backdrop) backdrop = comms.gameObject.AddComponent<FlightCommsBackdrop>();
            if (backdrop.jet == speakerJet && backdrop.orbital == orbitalView && backdrop.streaks) return backdrop;
            backdrop.view = comms;
            backdrop.jet = speakerJet;
            backdrop.orbital = orbitalView;
            backdrop.layer = speakerLayer;
            backdrop.primed = false;
            backdrop.Build(streakMaterial);
            return backdrop;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += OnBeginCamera;

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            Update();
            if (streakRenderer) streakRenderer.enabled = false;
            if (warning) warning.intensity = 0f;
            if (instruments) instruments.intensity = 0f;
        }

        void OnDestroy()
        {
            if (streaks) Destroy(streaks.gameObject);
            if (warning) Destroy(warning.gameObject);
            if (instruments) Destroy(instruments.gameObject);
            if (skybox) Destroy(skybox);
            if (skyInstance) Destroy(skyInstance);
            if (streakInstance) Destroy(streakInstance);
        }

        // The streaks live on the speaker's layer so the comms camera can see them. Hide them from every other camera.
        void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (streakRenderer) streakRenderer.enabled = camera == view;
        }

        void Build(Material streakMaterial)
        {
            seed = Random.value * 100f;
            if (!streaks)
            {
                var go = new GameObject("Comms slipstream") { layer = layer };
                go.transform.SetParent(transform, false);
                streaks = go.AddComponent<ParticleSystem>();
                streaks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                var main = streaks.main;
                main.loop = true;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.65f, .95f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(.018f, .036f);
                bool reduced = InvasionGraphicsBudget.Reduced;
                main.maxParticles = reduced ? 64 : 160;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    orbital ? new Color(.62f, .86f, 1f, .75f) : new Color(1f, .72f, .48f, .55f),
                    orbital ? new Color(1f, 1f, 1f, .9f) : new Color(.85f, .45f, .26f, .4f));

                var emission = streaks.emission;
                emission.rateOverTime = reduced ? 54f : 145f;
                var flow = streaks.velocityOverLifetime; // driven every frame from the jet's real motion
                flow.enabled = true;
                flow.space = ParticleSystemSimulationSpace.Local;

                var shape = streaks.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.position = new Vector3(1.13f, 0f, 1.58f);
                shape.scale = new Vector3(.36f, 1.32f, .15f);

                var fade = streaks.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f), new GradientAlphaKey(0f, 1f) });
                fade.color = gradient;

                streakRenderer = go.GetComponent<ParticleSystemRenderer>();
                streakRenderer.renderMode = ParticleSystemRenderMode.Stretch;
                streakRenderer.lengthScale = .8f;
                streakRenderer.velocityScale = .15f;
                streakRenderer.cameraVelocityScale = 0f;
                streakRenderer.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>
                    { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV });
                if (!streakMaterial)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                    if (shader) { streakInstance = new Material(shader); streakMaterial = streakInstance; }
                }
                streakRenderer.sharedMaterial = streakMaterial;
                streaks.Play();
            }

            if (!warning) warning = MakeLamp("Comms warning light", new Vector3(-.5f, .35f, .9f), new Color(1f, .16f, .08f));
            if (!instruments) instruments = MakeLamp("Comms instrument light", new Vector3(.45f, -.25f, .7f), new Color(.45f, .85f, 1f));

            if (orbital && !skybox)
            {
                var space = Resources.Load<Material>("WorldAdditions/invasion-galaxy-sky");
                if (space)
                {
                    skyInstance = new Material(space);
                    skybox = gameObject.AddComponent<Skybox>();
                    skybox.material = skyInstance;
                }
            }
        }

        Light MakeLamp(string label, Vector3 localPosition, Color color)
        {
            var go = new GameObject(label) { layer = layer };
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            var lamp = go.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 3.5f;
            lamp.color = color;
            lamp.intensity = 0f;
            lamp.shadows = LightShadows.None;
            lamp.cullingMask = 1 << layer;
            return lamp;
        }

        float Noise(float channel, float rate) =>
            (Mathf.PerlinNoise(Time.unscaledTime * rate, seed + channel * 17.3f) - .5f) * 2f;

        // Runs before the overlay repositions the camera, so last frame's motion never accumulates in its smoothing.
        void Update()
        {
            if (!view) return;
            var t = transform;
            t.position -= appliedOffset;
            t.rotation *= Quaternion.AngleAxis(-appliedRoll, Vector3.forward);
            appliedOffset = Vector3.zero;
            appliedRoll = 0f;
        }

        void LateUpdate()
        {
            if (!view) return;
            float dt = Mathf.Max(Time.unscaledDeltaTime, .0001f);
            Transform source = jet ? jet : transform;

            if (!primed)
            {
                lastPosition = source.position;
                lastYaw = source.eulerAngles.y;
                lastPitch = source.eulerAngles.x;
                primed = true;
            }
            float follow = 1f - Mathf.Exp(-8f * dt);
            velocity = Vector3.Lerp(velocity, (source.position - lastPosition) / dt, follow);
            yawRate = Mathf.Lerp(yawRate, Mathf.DeltaAngle(lastYaw, source.eulerAngles.y) / dt, follow);
            pitchRate = Mathf.Lerp(pitchRate, Mathf.DeltaAngle(lastPitch, source.eulerAngles.x) / dt, follow);
            lastPosition = source.position;
            lastYaw = source.eulerAngles.y;
            lastPitch = source.eulerAngles.x;

            float speed = velocity.magnitude;
            float hit = Time.unscaledTime < hitUntil ? hitStrength * (hitUntil - Time.unscaledTime) / HitSeconds : 0f;

            // Flow across the frame like a side window: faster jet = faster, longer streaks; turns bend the flow.
            // This is deliberately independent of whether the portrait set itself moves through the world.
            float flowSpeed = Mathf.Lerp(4f, 16f, Mathf.Clamp01(speed / 90f)) * (hit > 0f ? 1.4f : 1f);
            var flow = streaks.velocityOverLifetime;
            flow.x = (-1f + Mathf.Clamp(yawRate * .006f, -.55f, .55f)) * flowSpeed;
            flow.y = Mathf.Clamp(pitchRate * .004f, -.3f, .3f) * flowSpeed;
            flow.z = 0f;

            // Make the backdrop visible to this camera.
            view.cullingMask |= 1 << layer;
            // The streak volume fits behind Maxime and before the far plane, which keeps the surface set out of the feed.
            view.farClipPlane = 1.8f;
            view.clearFlags = CameraClearFlags.Skybox;
            if (orbital)
            {
                if (skybox)
                {
                    skybox.enabled = true;
                    if (skyInstance.HasProperty("_Rotation")) skyInstance.SetFloat("_Rotation", source.eulerAngles.y);
                }
            }
            else if (skybox) skybox.enabled = false;

            // Vibration grows with speed and turn rate; hits add a hard jolt.
            float amplitude = Mathf.Clamp01(speed / 90f) * .006f + Mathf.Clamp01(Mathf.Abs(yawRate) / 120f) * .01f + hit * .06f;
            var t = transform;
            Vector3 offset = t.TransformDirection(new Vector3(Noise(0f, 38f), Noise(1f, 41f), 0f) * amplitude)
                + t.right * Mathf.Clamp(-yawRate * .0004f, -.04f, .04f);
            float bank = Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.up, source.forward), source.up, source.forward);
            float roll = Mathf.Clamp(bank * .35f, -9f, 9f) + Noise(2f, 33f) * (hit * 3f + amplitude * 40f);
            float motion = MarsInvasion.FlightImpactMotion;
            offset *= motion;
            roll *= motion;
            t.position += offset;
            t.rotation *= Quaternion.AngleAxis(roll, Vector3.forward);
            appliedOffset = offset;
            appliedRoll = roll;

            // Cockpit lighting: slow instrument flicker, red strobe when hit or the jet is pulling hard.
            float strobe = hit > 0f ? (Mathf.Sin(Time.unscaledTime * 55f) > 0f ? 1f : .15f) * hit : 0f;
            warning.intensity = Mathf.Max(strobe * 9f, Mathf.Clamp01(Mathf.Abs(yawRate) / 160f) * .8f);
            instruments.intensity = 1.1f + Noise(3f, 9f) * .35f - hit * .8f;
        }
    }
}
