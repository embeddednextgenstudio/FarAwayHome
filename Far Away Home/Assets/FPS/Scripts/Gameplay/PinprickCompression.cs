using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    [DisallowMultipleComponent]
    internal sealed class PinprickCompression : MonoBehaviour
    {
        internal const string WeaponName = "Pinprick Compression Pistol";
        internal static readonly Color PulseColor = new(.3f, 1f, .82f);
        static readonly Color VioletColor = new(.78f, .42f, 1f);
        const float Duration = 1.12f;
        const float ShrinkDuration = .84f;
        const float AntHeight = .012f;
        const int Segments = 40;
        const int RingCount = 3;
        const float Bloom = 3f; // HDR multiplier so URP bloom picks the lines up
        static Material fieldMaterial, beamMaterial;

        Health target;
        GameObject shooter;
        Collider hitShape;
        Vector3 fullScale, localCenter;
        float started, radius, tinyScale;
        GameObject field;
        LineRenderer[] rings;
        readonly Vector3[] ringPoints = new Vector3[Segments];
        AudioSource whine;
        Light focus;
        NavMeshAgent agent;
        Animator animator;
        float savedAnimatorSpeed = 1f;
        bool agentWasStopped;
        bool finished;
        internal static bool IsCompressing(GameObject actor) =>
            actor.TryGetComponent<PinprickCompression>(out var effect) && effect.target && !effect.finished;

        internal static bool Resolve(Health target, GameObject shooter, Collider shape)
        {
            if (!target || !shooter || target.CurrentHealth <= 0f || target.Invincible ||
                Health.IgnoreDamage?.Invoke(target, shooter) == true) return true;
            if (target.GetComponentInParent<MainHubFemaleSoldierCompanion>() ||
                target.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>()) return true;

            var sourceActor = shooter.GetComponent<Actor>();
            var targetActor = target.GetComponentInParent<Actor>();
            var reaction = target.GetComponent<FAHEnemyCombatReactions>();
            bool hostile = reaction ? reaction.IsHostileToPlayer :
                targetActor && sourceActor && targetActor.Affiliation != sourceActor.Affiliation ||
                target.GetComponentInParent<Unity.FPS.AI.EnemyController>();
            if (!hostile)
            {
                // World props still take point damage; friendly actors and companions are protected.
                return reaction || targetActor;
            }

            if (!target.TryGetComponent<PinprickCompression>(out _))
                target.gameObject.AddComponent<PinprickCompression>().Begin(target, shooter, shape);
            return true;
        }

        // A twin-strand helix that spins forward along the shot, with a bright bolt head,
        // a muzzle flash and an impact shockwave.
        internal static void DrawShot(Vector3 from, Vector3 to)
        {
            if (!EnsureMaterials()) return;
            Vector3 axis = to - from;
            float length = axis.magnitude;
            if (length < .05f) return;
            axis /= length;
            Vector3 side = Vector3.Cross(axis, Vector3.up);
            if (side.sqrMagnitude < .0001f) side = Vector3.Cross(axis, Vector3.right);
            side.Normalize();
            Vector3 up = Vector3.Cross(axis, side);

            const int points = 32;
            var strandA = new Vector3[points];
            var strandB = new Vector3[points];
            LineRenderer cyan = null, violet = null, orb = null;
            Light flash = null;

            var fx = PinprickPulseFX.Spawn("Pinprick pulse", .18f, t =>
            {
                if (!cyan) return;
                float travel = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 2.2f));
                float fade = 1f - t * t;
                for (int i = 0; i < points; i++)
                {
                    float u = i / (points - 1f);
                    float angle = u * Mathf.PI * 4f - t * 55f;          // two twists, spinning forward
                    float amp = .05f * Mathf.Sin(Mathf.PI * u) * fade;   // pinched at both ends
                    Vector3 spine = from + axis * (u * travel * length);
                    Vector3 offset = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    strandA[i] = spine + offset * amp;
                    strandB[i] = spine - offset * amp;
                }
                cyan.SetPositions(strandA);
                violet.SetPositions(strandB);
                cyan.startWidth = cyan.endWidth = .022f * fade;
                violet.startWidth = violet.endWidth = .012f * fade;
                cyan.startColor = cyan.endColor = Hdr(PulseColor, fade);
                violet.startColor = violet.endColor = Hdr(VioletColor, fade);

                float headDistance = length * travel;
                Vector3 head = from + axis * headDistance;
                orb.SetPosition(0, head - axis * Mathf.Min(.14f, headDistance));
                orb.SetPosition(1, head);
                orb.startWidth = .05f * fade;
                orb.endWidth = .018f * fade;
                orb.startColor = orb.endColor = Hdr(Color.white, fade);

                flash.intensity = Mathf.Max(0f, 4f * (1f - t * 3f));
            });

            fx.transform.position = from;
            cyan = NewLine(fx.transform, beamMaterial, points, false);
            violet = NewLine(fx.transform, beamMaterial, points, false);
            orb = NewLine(fx.transform, beamMaterial, 2, false);
            flash = fx.gameObject.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = PulseColor;
            flash.range = 2.2f;
            flash.intensity = 4f;

            Shockwave(to, .45f, PulseColor, .22f, .035f);
        }

        void Begin(Health health, GameObject owner, Collider shape)
        {
            target = health;
            shooter = owner;
            hitShape = shape;
            fullScale = transform.localScale;
            started = Time.time;
            var bounds = shape.bounds;
            foreach (var renderer in GetComponentsInChildren<Renderer>())
                if (renderer.enabled && renderer is MeshRenderer or SkinnedMeshRenderer)
                    bounds.Encapsulate(renderer.bounds);
            localCenter = transform.InverseTransformPoint(bounds.center);
            radius = Mathf.Clamp(bounds.extents.magnitude * .82f, .48f, 3f);
            tinyScale = Mathf.Min(.028f, AntHeight / Mathf.Max(.1f, bounds.size.y));

            // Lock the target in place while it is being compressed.
            agent = target.GetComponentInParent<NavMeshAgent>();
            if (agent && agent.isActiveAndEnabled && agent.isOnNavMesh)
            {
                agentWasStopped = agent.isStopped;
                agent.isStopped = true;
            }
            else agent = null;
            animator = target.GetComponentInChildren<Animator>();
            if (animator)
            {
                savedAnimatorSpeed = animator.speed;
                animator.speed = .15f;
            }

            target.OnDie += Detonate;
            target.OnHealed += RestoreOnRevive;
            CreateField();
        }

        void Update()
        {
            if (finished) return;
            float time = Mathf.Clamp01((Time.time - started) / Duration);

            // Hold the final size briefly so the shrink and the burst have separate beats.
            float squeeze = Mathf.Clamp01((Time.time - started) / ShrinkDuration);
            float k = Mathf.SmoothStep(0f, 1f, squeeze);
            float stretch = 1f + Mathf.Sin(Time.time * 70f) * .055f * Mathf.Sin(squeeze * Mathf.PI);
            float shrink = Mathf.Lerp(1f, tinyScale, k);
            transform.localScale = Vector3.Scale(fullScale, new Vector3(stretch, 1f / stretch, stretch)) * shrink;

            DrawField(time);
            if (time < 1f) return;
            target.TakeDamage(target.CurrentHealth, shooter);
            if (!finished) Release();
        }

        void Detonate()
        {
            if (finished) return;
            finished = true;
            transform.localScale = fullScale * tinyScale;
            Vector3 at = hitShape && hitShape.enabled ? hitShape.bounds.center : transform.TransformPoint(localCenter);
            ClearField();
            ReleaseTarget();

            // Implosion sparks in two colours, then a shockwave and a colour-shifting flash.
            FAHProceduralCombatFX.EmitSparks(at, Vector3.up, PulseColor, 42, 4.8f);
            FAHProceduralCombatFX.EmitSparks(at, Vector3.down, VioletColor, 18, 3.2f);
            Shockwave(at, Mathf.Clamp(radius * 2f, .9f, 4f), PulseColor, .44f, .075f);
            Shockwave(at + Vector3.up * .09f, Mathf.Clamp(radius * 1.2f, .6f, 3f), VioletColor, .31f, .045f);

            Light flash = null;
            var fx = PinprickPulseFX.Spawn("Pinprick detonation flash", .24f, t =>
            {
                if (!flash) return;
                flash.intensity = 6f * (1f - t) * (1f - t);
                flash.color = Color.Lerp(PulseColor, VioletColor, t);
            });
            fx.transform.position = at;
            flash = fx.gameObject.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = PulseColor;
            flash.range = 3f;
            flash.intensity = 6f;

            AudioSource.PlayClipAtPoint(FAHArmoryPresentation.CompressionBurst, at, .65f);
            enabled = false;
        }

        void RestoreOnRevive(float amount)
        {
            if (finished && target.CurrentHealth > 0) Release();
        }

        void Release()
        {
            finished = true;
            transform.localScale = fullScale;
            ReleaseTarget();
            ClearField();
            Destroy(this);
        }

        void ReleaseTarget()
        {
            if (agent && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = agentWasStopped;
            if (animator) animator.speed = savedAnimatorSpeed;
            agent = null;
            animator = null;
        }

        void OnDisable()
        {
            ClearField();
            if (target && !finished)
            {
                if (target.CurrentHealth <= 0f) Detonate();
                else Release();
            }
        }

        void OnDestroy()
        {
            if (!finished) ReleaseTarget();
            if (!target) return;
            target.OnDie -= Detonate;
            target.OnHealed -= RestoreOnRevive;
        }

        void CreateField()
        {
            if (!EnsureMaterials()) return;
            field = new GameObject("Pinprick compression field");
            field.transform.position = transform.TransformPoint(localCenter);
            rings = new LineRenderer[RingCount];
            for (int i = 0; i < RingCount; i++)
                rings[i] = NewLine(field.transform, fieldMaterial, Segments, true);

            // Buzzing charge tone, rising in pitch as the field tightens.
            whine = field.AddComponent<AudioSource>();
            whine.clip = FAHArmoryPresentation.CompressionBurst;
            whine.loop = true;
            whine.spatialBlend = 1f;
            whine.volume = 0f;
            whine.pitch = .8f;
            whine.Play();
            focus = field.AddComponent<Light>();
            focus.type = LightType.Point;
            focus.color = PulseColor;
            focus.range = 2.4f;

            DrawField(0f);
        }

        void DrawField(float time)
        {
            if (!field) return;
            Vector3 center = transform.TransformPoint(localCenter);
            float width = Mathf.Lerp(.03f, .008f, time);
            float size = Mathf.Lerp(radius * 1.08f, .09f, Mathf.SmoothStep(0f, 1f, time));
            float pulse = 1f + .06f * Mathf.Sin(Time.time * 38f);

            for (int band = 0; band < rings.Length; band++)
            {
                var ring = rings[band];
                float spin = time * 160f * (band % 2 == 0 ? 1f : -1.7f) + band * 65f;
                var rotation = Quaternion.Euler(17f + band * 27f, spin, 32f + band * 41f);
                Color colour = band == 1 ? VioletColor : PulseColor;
                ring.startWidth = ring.endWidth = width * (band == 0 ? 1f : .6f);
                ring.startColor = ring.endColor = Hdr(colour, 1f);
                SetCircle(ringPoints, center, rotation, size * (band == 2 ? .55f : 1f) * pulse);
                ring.SetPositions(ringPoints);
            }

            if (whine)
            {
                whine.pitch = Mathf.Lerp(.8f, 2f, time);
                whine.volume = .3f * time;
            }
            if (focus)
            {
                field.transform.position = center + Vector3.up * .045f;
                focus.intensity = Mathf.Lerp(.5f, 3.8f, time);
            }
        }

        void ClearField()
        {
            if (field) Destroy(field);
            field = null;
            rings = null;
            whine = null;
        }

        static void Shockwave(Vector3 center, float maxRadius, Color color, float duration, float width)
        {
            if (!EnsureMaterials()) return;
            LineRenderer ring = null;
            var points = new Vector3[Segments];
            var fx = PinprickPulseFX.Spawn("Pinprick shockwave", duration, t =>
            {
                if (!ring) return;
                float eased = 1f - (1f - t) * (1f - t);
                float fade = 1f - t;
                SetCircle(points, center, Quaternion.identity, Mathf.Lerp(.08f, maxRadius, eased));
                ring.SetPositions(points);
                ring.startWidth = ring.endWidth = width * fade;
                ring.startColor = ring.endColor = Hdr(color, fade);
            });
            ring = NewLine(fx.transform, beamMaterial, Segments, true);
        }

        static void SetCircle(Vector3[] points, Vector3 center, Quaternion rotation, float radius)
        {
            for (int i = 0; i < points.Length; i++)
            {
                float angle = 2f * Mathf.PI * i / points.Length;
                points[i] = center + rotation * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            }
        }

        static Color Hdr(Color c, float alpha) => new(c.r * Bloom, c.g * Bloom, c.b * Bloom, alpha);

        static LineRenderer NewLine(Transform parent, Material material, int count, bool loop)
        {
            var line = new GameObject("Pinprick line").AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.positionCount = count;
            line.loop = loop;
            line.numCapVertices = 4;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        static bool EnsureMaterials()
        {
            if (fieldMaterial && beamMaterial) return true;
            // Shader.Find is cached here once; avoid it in per-shot code. Make sure the shader
            // is included in the build (Always Included Shaders or a material reference).
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (!shader) return false;
            fieldMaterial = MakeAdditive(shader, "Pinprick field");
            beamMaterial = MakeAdditive(shader, "Pinprick beam");
            return true;
        }

        static Material MakeAdditive(Shader shader, string name)
        {
            var material = new Material(shader)
            {
                name = name,
                hideFlags = HideFlags.DontSave,
                renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent
            };
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 2f);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            if (material.HasProperty("_SrcBlend") && material.HasProperty("_DstBlend"))
            {
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                material.SetOverrideTag("RenderType", "Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            return material;
        }
    }

    /// <summary>
    /// Tiny lifetime driver for transient pulse visuals. Calls step(0..1) each frame, then destroys itself.
    /// Child renderers and lights live under this object, so they are cleaned up with it.
    /// </summary>
    internal sealed class PinprickPulseFX : MonoBehaviour
    {
        float duration, started;
        System.Action<float> step;

        internal static PinprickPulseFX Spawn(string name, float duration, System.Action<float> step)
        {
            var fx = new GameObject(name).AddComponent<PinprickPulseFX>();
            fx.duration = duration;
            fx.started = Time.time;
            fx.step = step;
            return fx;
        }

        void Update()
        {
            float t = Mathf.Clamp01((Time.time - started) / duration);
            step?.Invoke(t);
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
