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
        public KeyCode FinisherKey = KeyCode.V;
        public GameObject FinisherEffect;

        Health health;
        NavMeshAgent agent;
        bool dead, staggered;
        float staggerUntil, nextFlinch;
        Vector3 lastImpulseDirection = Vector3.back;
        static FAHEnemyCombatReactions executing;
        static int consumedFrame = -1;
        Unity.FPS.AI.EnemyController enemy;
        Camera view;
        Unity.FPS.Gameplay.PlayerWeaponsManager finisherWeapons;
        Transform weaponSocket;
        Quaternion socketRotation;
        Vector3 socketPosition;
        bool weaponsEnabled;
        [Range(0,1)] public float FinisherCameraMotion = .5f;
        float startFov;
        bool canFinish;
        internal bool IsHostileToPlayer { get; set; } = true;
        public bool Interrupted => staggered && !dead && Time.time < staggerUntil;
        public float ExecutionPose { get; private set; }
        GameObject lastSource;

        void Awake()
        {
            health = GetComponent<Health>();
            enemy = GetComponent<Unity.FPS.AI.EnemyController>();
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
            if (executing == this) EndExecution();
            if (health == null) return;
            health.OnDamaged -= OnDamage;
            health.OnDie -= OnDeath;
        }

        void Update()
        {
            canFinish = false;
            if (dead || !staggered || executing == this) return;
            if (Time.time >= staggerUntil)
            {
                staggered = false;
                if (agent && agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
                return;
            }
            if (!EnableFinisher || executing || Time.timeScale <= 0) return;
            if (!view || !view.isActiveAndEnabled) view = Camera.main;
            if (!view) return;
            Vector3 eye = view.transform.position;
            if ((eye - transform.position).sqrMagnitude > (FinisherRange + 2f) * (FinisherRange + 2f)) return;
            RaycastHit hit;
            canFinish = Physics.Raycast(eye, view.transform.forward, out hit, FinisherRange, ~0,
                QueryTriggerInteraction.Ignore) && hit.collider.transform.IsChildOf(transform);
            if (!canFinish || consumedFrame == Time.frameCount) return;
            if (Input.GetKeyDown(FinisherKey) || Input.GetKeyDown(KeyCode.JoystickButton8))
            {
                var player = view.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>();
                if (!player) return;
                consumedFrame = Time.frameCount;
                StartCoroutine(Execution(player.gameObject));
            }
        }

        IEnumerator Execution(GameObject player)
        {
            executing = this;
            canFinish = false;
            finisherWeapons = player.GetComponent<Unity.FPS.Gameplay.PlayerWeaponsManager>();
            weaponsEnabled = finisherWeapons && finisherWeapons.enabled;
            if (finisherWeapons) finisherWeapons.enabled = false;
            weaponSocket = finisherWeapons ? finisherWeapons.WeaponParentSocket : null;
            if (weaponSocket)
            {
                socketPosition = weaponSocket.localPosition;
                socketRotation = weaponSocket.localRotation;
            }
            startFov = view.fieldOfView;
            float side = Vector3.Dot(view.transform.right, transform.position - view.transform.position) >= 0 ? 1f : -1f;
            float duration = .42f;
            staggerUntil = Time.time + duration + .1f;
            if (enemy) enemy.AttackInterruptedUntil = staggerUntil;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (dead || !player || (player.transform.position-transform.position).sqrMagnitude >
                    (FinisherRange+1f)*(FinisherRange+1f)) break;
                ExecutionPose = Mathf.Sin(Mathf.PI * t / duration);
                float drive = Mathf.Sin(ExecutionPose * Mathf.PI * .5f);
                if (weaponSocket)
                {
                    weaponSocket.localPosition = socketPosition + new Vector3(side * .10f, -.06f, .34f) * drive;
                    weaponSocket.localRotation = socketRotation * Quaternion.Euler(-14f * drive, side * 24f * drive, -side * 19f * drive);
                }
                if (view) view.fieldOfView = startFov - drive * 7f * FinisherCameraMotion;
                yield return null;
            }
            ExecutionPose = 0;
            if (!dead && player && view && Physics.Raycast(view.transform.position,view.transform.forward,
                out var hit, FinisherRange,~0,QueryTriggerInteraction.Ignore) && hit.transform.IsChildOf(transform))
                Finish(player);
            EndExecution();
        }

        void EndExecution()
        {
            if (executing != this) return;
            if (weaponSocket) weaponSocket.SetLocalPositionAndRotation(socketPosition,socketRotation);
            if (finisherWeapons) finisherWeapons.enabled = weaponsEnabled;
            if (view) view.fieldOfView = startFov;
            executing = null;
        }

        void OnGUI()
        {
            if (canFinish) GUI.Box(new Rect(Screen.width*.5f-125,Screen.height*.7f,250,42),"V / L3  •  Finish enemy");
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
                if (enemy) enemy.AttackInterruptedUntil = staggerUntil;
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
            if (CharacterAnimator == null || !CharacterAnimator.runtimeAnimatorController || string.IsNullOrEmpty(parameter)) return;
            foreach (AnimatorControllerParameter p in CharacterAnimator.parameters)
                if (p.name == parameter && p.type == AnimatorControllerParameterType.Trigger)
                {
                    CharacterAnimator.SetTrigger(parameter);
                    return;
                }
        }
    }
}
