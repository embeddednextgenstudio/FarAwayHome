using System.Collections;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Additive FPS enemy feedback: directional flinch, critical stagger, optional finisher,
    /// and a detached death visual that survives EnemyController's normal destruction.
    /// Keeps Health/EnemyManager/loot/mission logic authoritative.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health))]
    public sealed class FAHEnemyCombatReactions : MonoBehaviour
    {
        public enum EnemyKind { Organic, Robot }
        [Header("Reaction")]
        public EnemyKind Kind = EnemyKind.Robot;
        public Animator CharacterAnimator;
        public string HitTrigger = "Hit";
        public string StaggerTrigger = "Stagger";
        [Range(0f, 1f)] public float StaggerHealthRatio = 0.25f;
        public float StaggerSeconds = 1.5f;
        public float HitImpulse = 2f;
        [Header("Death")]
        public GameObject DeathVisualPrefab;
        public GameObject RobotDeathEffect;
        public GameObject OrganicDeathEffect;
        public float DeathVisualLifetime = 12f;
        public float DeathImpulse = 5f;
        [Header("Optional finishing move")]
        public bool EnableFinisher = true;
        public float FinisherRange = 2.6f;
        public KeyCode FinisherKey = KeyCode.E;
        public GameObject FinisherEffect;

        Health health;
        NavMeshAgent agent;
        bool dead, staggered;
        float staggerUntil, nextFlinch;
        Vector3 lastImpulseDirection = Vector3.back;
        GameObject lastSource;

        void Awake()
        {
            health = GetComponent<Health>();
            agent = GetComponent<NavMeshAgent>();
            if (CharacterAnimator == null) CharacterAnimator = GetComponentInChildren<Animator>();
        }

        void OnEnable()
        {
            if (health == null) health = GetComponent<Health>();
            health.OnDamaged += OnDamage;
            health.OnDie += OnDeath;
        }

        void OnDisable()
        {
            if (health == null) return;
            health.OnDamaged -= OnDamage;
            health.OnDie -= OnDeath;
        }

        void Update()
        {
            if (dead) return;
            if (staggered && Time.time >= staggerUntil)
            {
                staggered = false;
                if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
            }
            if (!staggered || !EnableFinisher) return;
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null || Vector3.Distance(player.transform.position, transform.position) > FinisherRange) return;
            if (Input.GetKeyDown(FinisherKey)) Finish(player);
        }

        void OnGUI()
        {
            if (!staggered || dead || !EnableFinisher) return;
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null && Vector3.Distance(player.transform.position, transform.position) <= FinisherRange)
                GUI.Box(new Rect(Screen.width * .5f - 125f, Screen.height * .7f, 250f, 42f),
                    "E - FINISH ENEMY");
        }

        void OnDamage(float amount, GameObject source)
        {
            if (dead) return;
            lastSource = source;
            if (source != null)
            {
                Vector3 direction = transform.position - source.transform.position;
                direction.y = .2f;
                if (direction.sqrMagnitude > .001f) lastImpulseDirection = direction.normalized;
            }
            if (Time.time >= nextFlinch)
            {
                TriggerIfPresent(HitTrigger);
                nextFlinch = Time.time + .22f;
            }
            if (health.CurrentHealth > 0f && health.GetRatio() <= StaggerHealthRatio && !staggered)
            {
                staggered = true;
                staggerUntil = Time.time + StaggerSeconds;
                TriggerIfPresent(StaggerTrigger);
                if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
            }
        }

        void Finish(GameObject player)
        {
            if (!staggered || dead || health.CurrentHealth <= 0f) return;
            lastSource = player;
            lastImpulseDirection = (transform.position - player.transform.position).normalized;
            if (FinisherEffect != null) Destroy(Instantiate(FinisherEffect, transform.position + Vector3.up, Quaternion.identity), 5f);
            // Use existing Health API so kill counts, loot, and mission objectives still fire.
            health.TakeDamage(Mathf.Max(1f, health.CurrentHealth), player);
        }

        void OnDeath()
        {
            if (dead) return;
            dead = true;
            // Spawn an independent corpse. EnemyController can safely destroy its own root.
            if (DeathVisualPrefab != null)
            {
                GameObject corpse = Instantiate(DeathVisualPrefab, transform.position, transform.rotation);
                PrepareCorpse(corpse);
                Destroy(corpse, DeathVisualLifetime);
            }
            GameObject effect = Kind == EnemyKind.Robot ? RobotDeathEffect : OrganicDeathEffect;
            if (effect != null) Destroy(Instantiate(effect, transform.position + Vector3.up, Quaternion.identity), 6f);
        }

        void PrepareCorpse(GameObject corpse)
        {
            // The assigned prefab should contain visual meshes and optional ragdoll rigidbodies.
            // Disable gameplay scripts and AI so the visual cannot attack or be killed twice.
            foreach (MonoBehaviour script in corpse.GetComponentsInChildren<MonoBehaviour>(true))
                script.enabled = false;
            foreach (Animator animator in corpse.GetComponentsInChildren<Animator>(true))
                animator.enabled = false;
            foreach (NavMeshAgent nav in corpse.GetComponentsInChildren<NavMeshAgent>(true))
                nav.enabled = false;
            Rigidbody[] bodies = corpse.GetComponentsInChildren<Rigidbody>(true);
            if (bodies.Length > 0)
            {
                foreach (Rigidbody body in bodies)
                {
                    body.isKinematic = false;
                    body.useGravity = true;
                }
                bodies[0].AddForce(lastImpulseDirection * DeathImpulse + Vector3.up * 1.5f, ForceMode.Impulse);
            }
        }

        void TriggerIfPresent(string parameter)
        {
            if (CharacterAnimator == null || string.IsNullOrEmpty(parameter)) return;
            foreach (AnimatorControllerParameter p in CharacterAnimator.parameters)
                if (p.name == parameter && p.type == AnimatorControllerParameterType.Trigger)
                {
                    CharacterAnimator.SetTrigger(parameter);
                    return;
                }
        }
    }
}
