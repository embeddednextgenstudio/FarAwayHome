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
        [Range(0,1)] public float ParticleIntensity = 1f;
        [Range(0,1)] public float MotionIntensity = 1f;
        static readonly ParticleSystem[] bursts = new ParticleSystem[12];
        static readonly GameObject[] debris = new GameObject[36];
        static int burstIndex, debrisIndex;
        static Material sparkMaterial;
        public Color SparkColor = new Color(0.12f, 0.85f, 1f);

        Health health;
        Quaternion restRotation;
        float hitTime = -10f, staggerTime = -10f;
        Vector3 impact = Vector3.back;
        bool dead;
        float impactWeight;
        FAHEnemyCombatReactions reactions;

        void Awake()
        {
            health = GetComponent<Health>();
            reactions = GetComponent<FAHEnemyCombatReactions>();
            if (VisualPivot == null)
            {
                int largest = 0;
                foreach (Transform child in transform)
                {
                    if (child.GetComponent<Health>() || child.GetComponent<UnityEngine.AI.NavMeshAgent>()) continue;
                    int vertices=0;
                    foreach(var mesh in child.GetComponentsInChildren<MeshFilter>())
                        if(mesh.sharedMesh) vertices += mesh.sharedMesh.vertexCount;
                    foreach(var skin in child.GetComponentsInChildren<SkinnedMeshRenderer>())
                        if(skin.sharedMesh) vertices += skin.sharedMesh.vertexCount;
                    if(vertices>largest) { largest=vertices; VisualPivot=child; }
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
            float tilt = wave * hit * HitTiltDegrees * impactWeight + stagger * StaggerTiltDegrees + (reactions ? reactions.ExecutionPose * 55f : 0f);
            Vector3 localImpact = transform.InverseTransformDirection(impact);
            Quaternion reaction = Quaternion.Euler(-localImpact.z * tilt, 0f, localImpact.x * tilt);
            VisualPivot.localRotation = Quaternion.Slerp(VisualPivot.localRotation,
                restRotation * Quaternion.Slerp(Quaternion.identity,reaction,MotionIntensity), Mathf.Clamp01(Time.deltaTime * 20f));
        }

        void Damaged(float amount, GameObject source)
        {
            if (dead) return;
            if (source != null)
            {
                Vector3 dir = transform.position - source.transform.position;
                if (dir.sqrMagnitude > .001f) impact = dir.normalized;
            }
            impactWeight = Mathf.Clamp(.6f + amount / Mathf.Max(1f,health.MaxHealth) * 4f,.6f,2.4f);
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
            foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (count >= MaxDebrisPieces) return;
                if (!skin.enabled || !skin.sharedMesh) continue;
                var mesh = new Mesh { name = skin.name + " broken armor" };
                skin.BakeMesh(mesh);
                SpawnPiece(skin,mesh);
                Destroy(mesh,WreckLifetime);
                count++;
            }
            foreach (var filter in GetComponentsInChildren<MeshFilter>())
            {
                if (count >= MaxDebrisPieces) return;
                if (!filter.sharedMesh || !filter.TryGetComponent<Renderer>(out var source) || !source.enabled) continue;
                SpawnPiece(source,filter.sharedMesh);
                count++;
            }
        }

        void SpawnPiece(Renderer source,Mesh mesh)
        {
            var piece=new GameObject("FAH Robot Wreckage");
            piece.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
            piece.transform.localScale=source.transform.lossyScale;
            piece.AddComponent<MeshFilter>().sharedMesh=mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterials=source.sharedMaterials;
            var collider=piece.AddComponent<BoxCollider>();
            collider.size=mesh.bounds.size;
            collider.center=mesh.bounds.center;
            var body=piece.AddComponent<Rigidbody>();
            body.mass=.4f;
            body.AddForce(impact*Random.Range(1.5f,4f)+Vector3.up*Random.Range(2f,5f),ForceMode.Impulse);
            body.AddTorque(Random.insideUnitSphere*8f,ForceMode.Impulse);
            Destroy(piece,WreckLifetime);
            if(debris[debrisIndex]) Destroy(debris[debrisIndex]);
            debris[debrisIndex]=piece;
            debrisIndex=(debrisIndex+1)%debris.Length;
        }

        void Burst(Vector3 position, Color color, int count, float speed)
        {
            EmitSparks(position, (-impact + Vector3.up * .35f).normalized, color,
                Mathf.CeilToInt(count * ParticleIntensity), speed);
        }

        internal static void EmitSparks(Vector3 position, Vector3 direction, Color color, int count, float speed,
            bool shortFlash = false, bool streaks = false, float playbackSpeed = 1f)
        {
            if (count <= 0) return;
            var ps=bursts[burstIndex];
            if (!ps)
            {
                ps=new GameObject("Combat impact particles").AddComponent<ParticleSystem>();
                bursts[burstIndex]=ps;
                ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var setup=ps.main;
                setup.playOnAwake=false;
                setup.loop=false;
                setup.duration=.7f;
                setup.startLifetime=new ParticleSystem.MinMaxCurve(.15f,.55f);
                setup.startSize=new ParticleSystem.MinMaxCurve(.035f,.12f);
                setup.gravityModifier=.9f;
                var collision = ps.collision;
                collision.type = ParticleSystemCollisionType.World;
                collision.quality = ParticleSystemCollisionQuality.Low;
                collision.enableDynamicColliders = false;
                collision.maxCollisionShapes = 12;
                collision.dampen = .45f;
                collision.bounce = .32f;
                collision.lifetimeLoss = .45f;
                collision.enabled = FAHQuality.Enabled && FAHQuality.Level >= FAHQuality.Tier.High;
                setup.maxParticles=64;
                var emission=ps.emission;
                emission.enabled=false;
                var shape=ps.shape;
                shape.shapeType=ParticleSystemShapeType.Cone;
                shape.angle=36;
                shape.radius=.12f;
                if (!sparkMaterial && LatticeCarbineFx.MakeMaterials())
                {
                    sparkMaterial = new Material(LatticeCarbineFx.dot);
                    sparkMaterial.SetColor("_Color", Color.white * 1.5f);
                }
                if (!sparkMaterial)
                {
                    Shader shader=Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                    if (shader) sparkMaterial=new Material(shader);
                }
                if(sparkMaterial) ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=sparkMaterial;
            }
            burstIndex=(burstIndex+1)%bursts.Length;
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.SetPositionAndRotation(position,Quaternion.LookRotation(direction));
            var main=ps.main;
            main.simulationSpeed=playbackSpeed;
            var renderer=ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode=streaks ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (streaks)
            {
                renderer.velocityScale=.035f;
                renderer.lengthScale=2.2f;
            }
            main.startSpeed=new ParticleSystem.MinMaxCurve(speed*.35f,speed);
            main.startColor=color;
            ps.Play();
            if (streaks)
                ps.Emit(new ParticleSystem.EmitParams { startSize = .015f, startLifetime = .28f }, count);
            else if (shortFlash)
                ps.Emit(new ParticleSystem.EmitParams { startSize = .032f, startLifetime = .085f }, count);
            else
                ps.Emit(count);
        }
    }
}
