using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    [DisallowMultipleComponent]
    internal sealed class PinprickCompression : MonoBehaviour
    {
        internal const string WeaponName = "Pinprick Compression Pistol";
        internal static readonly Color PulseColor = new(.3f, 1f, .82f);
        const float Duration = .62f;
        const float AntHeight = .012f;
        const int Segments = 36;
        static Material ringMaterial;

        Health target;
        GameObject shooter;
        Collider hitShape;
        Vector3 fullScale, localCenter;
        float started, radius, tinyScale;
        GameObject field;
        LineRenderer[] rings;
        bool finished;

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

        internal static void DrawShot(Vector3 from, Vector3 to)
        {
            if (!EnsureRingMaterial()) return;
            var beam = new GameObject("Pinprick pulse").AddComponent<LineRenderer>();
            beam.sharedMaterial = ringMaterial;
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.SetPosition(0, from);
            beam.SetPosition(1, to);
            beam.startWidth = .037f;
            beam.endWidth = .012f;
            beam.startColor = PulseColor;
            beam.endColor = new Color(.8f, .55f, 1f, .66f);
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(beam.gameObject, .10f);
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
            target.OnDie += Detonate;
            target.OnHealed += RestoreOnRevive;
            CreateField();
        }

        void Update()
        {
            if (finished) return;
            float time = Mathf.Clamp01((Time.time - started) / Duration);
            transform.localScale = fullScale * Mathf.Lerp(1f, tinyScale,
                Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, time * 1.22f)));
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
            FAHProceduralCombatFX.EmitSparks(at, Vector3.up, PulseColor, 42, 4.8f);
            FAHProceduralCombatFX.EmitSparks(at, Vector3.down, new Color(.93f, .46f, 1f), 18, 3.2f);
            var flash = new GameObject("Pinprick detonation flash").AddComponent<Light>();
            flash.transform.position = at;
            flash.color = PulseColor;
            flash.intensity = 4;
            flash.range = 2.4f;
            Destroy(flash.gameObject, .10f);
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
            ClearField();
            Destroy(this);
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
            if (!target) return;
            target.OnDie -= Detonate;
            target.OnHealed -= RestoreOnRevive;
        }

        static bool EnsureRingMaterial()
        {
            if (ringMaterial) return true;
            var shader = Shader.Find("Sprites/Default");
            if (!shader) return false;
            ringMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            return true;
        }

        void CreateField()
        {
            if (!EnsureRingMaterial()) return;
            field = new GameObject("Pinprick compression field");
            rings = new LineRenderer[2];
            for (int i = 0; i < rings.Length; i++)
            {
                var band = new GameObject("Compression ring").AddComponent<LineRenderer>();
                band.transform.SetParent(field.transform, false);
                band.sharedMaterial = ringMaterial;
                band.useWorldSpace = true;
                band.loop = true;
                band.positionCount = Segments;
                band.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                band.receiveShadows = false;
                rings[i] = band;
            }
            DrawField(0);
        }

        void DrawField(float time)
        {
            if (!field) return;
            Vector3 center = transform.TransformPoint(localCenter);
            float width = Mathf.Lerp(.027f, .007f, time);
            float size = Mathf.Lerp(radius, .04f, Mathf.SmoothStep(0f, 1f, time));
            for (int band = 0; band < rings.Length; band++)
            {
                var ring = rings[band];
                var rotation = Quaternion.Euler(band == 0 ? 17f : 71f, time * 140f + band * 65f, 32f);
                ring.startWidth = ring.endWidth = width;
                ring.startColor = ring.endColor = band == 0 ? PulseColor : new Color(.8f, .46f, 1f);
                for (int i = 0; i < Segments; i++)
                {
                    float angle = 2 * Mathf.PI * i / Segments;
                    ring.SetPosition(i, center + rotation * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * size);
                }
            }
        }

        void ClearField()
        {
            if (field) Destroy(field);
            field = null;
        }
    }
}
