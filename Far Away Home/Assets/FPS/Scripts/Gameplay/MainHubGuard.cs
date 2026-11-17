using System.Collections.Generic;
using System.Linq;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    internal sealed class MainHubGuard : MonoBehaviour
    {
        static readonly (Vector3 start, Vector3 end)[] Patrols =
        {
            (new(-99f, -12.08f, -131.17f), new(-92f, -12.08f, -131.17f)),
            (new(69.667f, .5f, 60.833f), new(76.667f, .5f, 60.5f)),
            (new(-17.17f, .33f, 33.67f), new(-24.17f, .33f, 33.67f))
        };

        readonly Dictionary<Material, Material> armor = new();
        FreeRoamSession session;
        PlayerCharacterController player;
        Health playerHealth, health;
        NavMeshAgent agent;
        PenalColonyActor motion;
        GameObject model;
        CapsuleCollider body;
        AudioSource speaker;
        AudioClip shot;
        Light flash;
        Vector3 post, turnaround;
        bool outbound = true, spotted;
        float suspicion, nextShot, lastSeen, respawnAt, nextCheck, distance = float.PositiveInfinity;

        internal static void Populate(FreeRoamSession session)
        {
            var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            if (!cast || !cast.Guard || !session.Player.TryGetComponent<Health>(out var target)) return;
            var audio = session.WeaponCatalog.Select(w => w.Prefab ? w.Prefab.ShootSfx : null).FirstOrDefault(clip => clip);
            var root = new GameObject("Free Roam Guard Patrols").transform;
            root.SetParent(session.transform, false);
            var filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
            foreach (var route in Patrols)
            {
                if (!NavMesh.SamplePosition(route.start, out var start, 1f, filter) ||
                    !NavMesh.SamplePosition(route.end, out var end, 1f, filter)) continue;
                var path = new NavMeshPath();
                if (!NavMesh.CalculatePath(start.position, end.position, filter, path) ||
                    path.status != NavMeshPathStatus.PathComplete) continue;

                var guardObject = new GameObject("Colony Guard");
                guardObject.transform.SetParent(root, false);
                guardObject.transform.SetPositionAndRotation(start.position, Quaternion.LookRotation(end.position - start.position));
                var guard = guardObject.AddComponent<MainHubGuard>();
                guard.Initialize(session, target, cast, audio, start.position, end.position);
            }
        }

        void Initialize(FreeRoamSession owner, Health targetHealth, PenalColonyCast cast, AudioClip weaponSound,
            Vector3 start, Vector3 end)
        {
            session = owner;
            player = owner.Player;
            playerHealth = targetHealth;
            post = start;
            turnaround = end;
            shot = weaponSound;
            model = Instantiate(cast.Guard, transform, false);
            PenalColonyCampaign.UseUrpArmor(model, armor);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

            var animator = model.GetComponentsInChildren<Animator>().FirstOrDefault(a => a.avatar && a.avatar.isHuman);
            motion = gameObject.AddComponent<PenalColonyActor>();
            motion.Bind(animator, cast.GuardIdle, cast.GuardWalk, cast.Footstep);
            health = gameObject.AddComponent<Health>();
            health.MaxHealth = 55f;
            health.OnDie += Defeated;
            health.OnDamaged += OnHit;
            body = gameObject.AddComponent<CapsuleCollider>();
            body.center = Vector3.up * .91f;
            body.height = 1.82f;
            body.radius = .31f;
            gameObject.AddComponent<Damageable>();

            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.radius = .32f;
            agent.height = 1.86f;
            agent.speed = 1.6f;
            agent.stoppingDistance = .2f;
            agent.autoRepath = true;
            if (agent.isOnNavMesh) agent.SetDestination(turnaround);

            speaker = PenalColonyCampaign.SpatialSound(gameObject);
            speaker.maxDistance = 42f;
            flash = new GameObject("Guard weapon flash").AddComponent<Light>();
            flash.transform.SetParent(transform, false);
            flash.transform.localPosition = new Vector3(.28f, 1.30f, .67f);
            flash.color = new Color(1f, .66f, .29f);
            flash.intensity = 3f;
            flash.range = 3f;
            flash.enabled = false;
        }

        void Update()
        {
            if (!player || !agent) return;
            float now = Time.time;
            if (flash.enabled && now > nextShot - .7f) flash.enabled = false;
            if (now < nextCheck) return;
            nextCheck = now + .1f;
            distance = Vector3.Distance(player.transform.position, transform.position);

            if (respawnAt > 0f)
            {
                if (now >= respawnAt && distance > 35f && Vector3.Distance(player.transform.position, post) > 35f)
                    Respawn();
                return;
            }

            if (!agent.isOnNavMesh) return;
            Vector3 eye = transform.position + Vector3.up * 1.52f;
            Vector3 target = player.PlayerCamera.transform.position;
            Vector3 toward = target - eye;
            bool tracking = now < lastSeen;
            float range = tracking ? 22f : player.IsCrouching ? 7f : 16f;
            bool visible = !player.IsDead && distance < range &&
                (tracking || Vector3.Dot(transform.forward, toward.normalized) > .55f) &&
                (!Physics.Linecast(eye, target, out var hit, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(player.transform));

            if (visible)
            {
                suspicion = Mathf.Min(1f, suspicion + .15f);
                agent.isStopped = true;
                motion.Hold();
                Vector3 heading = Vector3.ProjectOnPlane(toward, Vector3.up);
                if (heading.sqrMagnitude > .01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(heading), 36f);
                if (suspicion < 1f) return;
                if (!spotted)
                {
                    spotted = true;
                    nextShot = Mathf.Max(nextShot, now + .35f);
                    session.Notify("Spotted by a guard · Break line of sight");
                }
                lastSeen = now + 2f;
                if (now >= nextShot) Fire(now);
                return;
            }

            suspicion = Mathf.Max(0f, suspicion - .12f);
            if (tracking) return;
            spotted = false;
            agent.isStopped = false;
            if (!agent.pathPending && (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + .15f))
            {
                outbound = !outbound;
                agent.SetDestination(outbound ? turnaround : post);
            }
            motion.SetLocomotion(agent.velocity.magnitude);
        }

        void OnHit(float damage, GameObject source)
        {
            if (!source || !source.transform.IsChildOf(player.transform)) return;
            lastSeen = Time.time + 2f;
            nextShot = Mathf.Max(nextShot, Time.time + .22f);
        }

        void Fire(float now)
        {
            nextShot = now + .76f;
            flash.enabled = true;
            if (shot) speaker.PlayOneShot(shot, .62f);
            playerHealth.TakeDamage(8f, gameObject);
        }

        void Defeated()
        {
            respawnAt = Time.time + 60f;
            motion.enabled = false;
            agent.enabled = false;
            body.enabled = false;
            flash.enabled = false;
            model.SetActive(false);
        }

        void Respawn()
        {
            transform.position = post;
            agent.enabled = true;
            if (agent.isOnNavMesh) agent.SetDestination(turnaround);
            health.Restore(health.MaxHealth);
            model.SetActive(true);
            body.enabled = true;
            motion.enabled = true;
            motion.Hold();
            outbound = true;
            spotted = false;
            respawnAt = suspicion = lastSeen = nextShot = 0f;
        }

        void OnDestroy()
        {
            foreach (var material in armor.Values)
                if (material) Destroy(material);
        }
    }
}

