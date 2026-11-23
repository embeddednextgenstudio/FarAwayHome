using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Self-contained procedural hit/stagger motion, muzzle-impact sparks and robot wreckage.
    /// Requires no animation clips, external particle prefabs or custom shaders.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health))]
    public sealed class FAHProceduralCombatFX : MonoBehaviour
    {
        public bool IsRobot = true;
        public Transform VisualPivot;
        public float HitTiltDegrees = 10f;
        public float StaggerTiltDegrees = 18f;
        public float WreckLifetime = 10f;
        public int MaxDebrisPieces = 8;
        public Color SparkColor = new Color(0.12f, 0.85f, 1f);

        Health health;
        Quaternion restRotation;
        float hitTime = -10f, staggerTime = -10f;
        Vector3 impact = Vector3.back;
        bool dead;

        void Awake()
        {
            health = GetComponent<Health>();
            if (VisualPivot == null)
            {
                foreach (Transform child in transform)
                {
                    if (child.GetComponentInChildren<Renderer>() != null &&
                        child.GetComponent<Health>() == null &&
                        child.GetComponent<UnityEngine.AI.NavMeshAgent>() == null)
                    { VisualPivot = child; break; }
                }
            }
            if (VisualPivot != null) restRotation = VisualPivot.localRotation;
        }

        void OnEnable()
        {
            if (health == null) health = GetComponent<Health>();
            health.OnDamaged += Damaged;
            health.OnDie += Died;
        }

        void OnDisable()
        {
            if (health != null) { health.OnDamaged -= Damaged; health.OnDie -= Died; }
        }

        void LateUpdate()
        {
            if (dead || VisualPivot == null) return;
            float hit = Mathf.Clamp01(1f - (Time.time - hitTime) / .32f);
            float stagger = Mathf.Clamp01(1f - (Time.time - staggerTime) / 1.3f);
            float wave = Mathf.Sin(Mathf.Clamp01((Time.time - hitTime) / .32f) * Mathf.PI);
            float tilt = wave * hit * HitTiltDegrees + stagger * StaggerTiltDegrees;
            Vector3 localImpact = transform.InverseTransformDirection(impact);
            Quaternion reaction = Quaternion.Euler(-localImpact.z * tilt, 0f, localImpact.x * tilt);
            VisualPivot.localRotation = Quaternion.Slerp(VisualPivot.localRotation,
                restRotation * reaction, Mathf.Clamp01(Time.deltaTime * 20f));
        }

        void Damaged(float amount, GameObject source)
        {
            if (dead) return;
            if (source != null)
            {
                Vector3 dir = transform.position - source.transform.position;
                if (dir.sqrMagnitude > .001f) impact = dir.normalized;
            }
            hitTime = Time.time;
            if (health.CurrentHealth > 0 && health.GetRatio() <= .25f) staggerTime = Time.time;
            Burst(transform.position + Vector3.up, IsRobot ? SparkColor : new Color(.95f,.3f,.2f), 9, 2.8f);
        }

        void Died()
        {
            if (dead) return;
            dead = true;
            Burst(transform.position + Vector3.up, IsRobot ? SparkColor : new Color(1f,.5f,.2f), 35, 7f);
            if (IsRobot) SpawnWreckage();
        }

        void SpawnWreckage()
        {
            int count = 0;
            foreach (MeshFilter filter in GetComponentsInChildren<MeshFilter>(true))
            {
                if (count >= MaxDebrisPieces) break;
                if (filter.sharedMesh == null || filter.GetComponent<Renderer>() == null) continue;
                GameObject piece = new GameObject("FAH Robot Wreckage");
                piece.transform.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
                piece.transform.localScale = filter.transform.lossyScale;
                piece.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = piece.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = filter.GetComponent<Renderer>().sharedMaterials;
                var collider = piece.AddComponent<BoxCollider>();
                collider.size = filter.sharedMesh.bounds.size;
                collider.center = filter.sharedMesh.bounds.center;
                var body = piece.AddComponent<Rigidbody>();
                body.mass = .4f;
                body.AddForce(impact * Random.Range(1.5f, 4f) + Vector3.up * Random.Range(2f, 5f), ForceMode.Impulse);
                body.AddTorque(Random.insideUnitSphere * 8f, ForceMode.Impulse);
                Destroy(piece, WreckLifetime);
                count++;
            }
        }

        void Burst(Vector3 position, Color color, int count, float speed)
        {
            GameObject root = new GameObject("FAH Combat Sparks");
            root.transform.position = position;
            ParticleSystem ps = root.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = .5f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.15f, .55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .35f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(.035f, .12f);
            main.startColor = color;
            main.gravityModifier = .9f;
            main.maxParticles = 64;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .22f;
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            Shader shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                Material material = new Material(shader);
                material.color = color;
                pr.material = material;
                Destroy(material, 2f);
            }
            ps.Play();
            ps.Emit(count);
            Destroy(root, 2f);
        }
    }
}
