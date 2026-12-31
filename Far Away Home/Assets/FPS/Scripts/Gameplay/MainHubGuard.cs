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
        internal event System.Action WeaponFired;
        internal bool WeaponVisible => !riding && respawnAt <= 0f;
        internal Vector3 WeaponDirection => assaultTarget && assaultTarget.CurrentHealth > 0f
            ? (assaultTarget.transform.position + Vector3.up * 1.2f - (transform.position + Vector3.up * 1.31f)).normalized
            : spotted && player ? (player.PlayerCamera.transform.position - (transform.position + Vector3.up * 1.31f)).normalized : transform.forward;
        static readonly (Vector3 start, Vector3 end)[] Patrols =
        {
            (new(-99f, -12.08f, -131.17f), new(-92f, -12.08f, -131.17f)),
            (new(69.667f, .5f, 60.833f), new(76.667f, .5f, 60.5f)),
            (new(-17.17f, .33f, 33.67f), new(-24.17f, .33f, 33.67f))
        };

        static readonly (Vector3 start, Vector3 end)[] PolicePatrols =
        {
            (new(42.667f, .5f, 46.167f), new(49.667f, .5f, 46.167f)),
            (new(-68.5f, .333f, 94.667f), new(-61.5f, .333f, 94.667f))
        };
        static readonly List<MainHubGuard> Police = new();

        readonly Dictionary<Material, Material> armor = new();
        FreeRoamSession session;
        PlayerCharacterController player;
        Health playerHealth, health, assaultTarget;
        NavMeshAgent agent;
        PenalColonyActor motion;
        Animator animator;
        bool riding;
        GameObject model;
        CapsuleCollider body;
        AudioSource speaker;
        PoliceOfficerVoice voice;
        bool voiceWasHostile;
        AudioClip shot;
        Light flash;
        Vector3 post, turnaround;
        bool outbound = true, spotted, police;
        float retaliateUntil;
        float suspicion, nextShot, lastSeen, respawnAt, nextCheck, distance = float.PositiveInfinity;
        Vector3 reportedTheft;
        float investigateUntil;

        internal static bool ReportTheft(Vector3 point)
        {
            bool witnessed=false;
            foreach(var officer in Police)
            {
                if(!officer||!officer.isActiveAndEnabled||officer.riding)continue;
                Vector3 eye=officer.transform.position+Vector3.up*1.5f,delta=point+Vector3.up*.8f-eye;
                if(delta.sqrMagnitude>24*24||Vector3.Dot(officer.transform.forward,delta.normalized)<.1f)continue;
                if(Physics.Linecast(eye,point+Vector3.up*.8f,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                    (hit.point-point).sqrMagnitude>1.5f&&!hit.collider.GetComponentInParent<PlayerCharacterController>())continue;
                officer.retaliateUntil=Mathf.Max(officer.retaliateUntil,Time.time+45);witnessed=true;
            }
            return witnessed;
        }
        internal static bool ReportFromDriver(Vector3 incident)
        {
            MainHubGuard responding = null;
            float nearest = 90f * 90f;
            foreach (var officer in Police)
            {
                if (!officer || !officer.isActiveAndEnabled || officer.riding || officer.respawnAt > 0f) continue;
                float squared = (officer.transform.position - incident).sqrMagnitude;
                if (squared >= nearest) continue;
                nearest = squared;
                responding = officer;
            }
            if (!responding) return false;
            responding.reportedTheft = incident;
            responding.investigateUntil = Time.time + 36f;
            return true;
        }

        internal static void Populate(FreeRoamSession session)
        {
            var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            if (!cast || !cast.Guard || !session.Player.TryGetComponent<Health>(out var target)) return;
            var audio = session.WeaponCatalog.Select(w => w.Prefab ? w.Prefab.ShootSfx : null).FirstOrDefault(clip => clip);
            SpawnPatrols(session, target, cast, audio, Patrols, false);
            SpawnPatrols(session, target, cast, audio, PolicePatrols, true);
            MainHubVehiclePatrol.Install(session, cast);
        }

        internal static void PopulateMeridian(FreeRoamSession owner, Transform parent, Vector3 origin)
        {
            if (!owner || !owner.Player || !owner.Player.TryGetComponent<Health>(out var target)) return;
            var cast=Resources.Load<PenalColonyCast>("PenalColonyCast");
            if(!cast || !cast.Guard)return;
            var shot=owner.WeaponCatalog.Select(w=>w.Prefab?w.Prefab.ShootSfx:null).FirstOrDefault(c=>c);
            var filter=new NavMeshQueryFilter{agentTypeID=0,areaMask=NavMesh.AllAreas};
            foreach(int x in new[]{-180,-72,72,180})
            foreach(int z in new[]{-72,108})
            {
                var a=origin+new Vector3(x+7.3f,.18f,z+12);
                var b=a+Vector3.forward*24;
                if(!NavMesh.SamplePosition(a,out var start,1,filter)||!NavMesh.SamplePosition(b,out var end,1,filter))continue;
                var go=new GameObject("Meridian Police Officer");
                go.transform.SetParent(parent,true);go.transform.position=start.position;
                var officer=go.AddComponent<MainHubGuard>();
                officer.Initialize(owner,target,cast,shot,start.position,end.position,true);
                Police.Add(officer);
            }
        }

        static void SpawnPatrols(FreeRoamSession session, Health target, PenalColonyCast cast, AudioClip audio,
            (Vector3 start, Vector3 end)[] routes, bool police)
        {
            var root = new GameObject(police ? "City Police Patrols" : "Free Roam Guard Patrols").transform;
            root.SetParent(session.transform, false);
            var filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
            foreach (var route in routes)
            {
                if (!NavMesh.SamplePosition(route.start, out var start, 1f, filter) ||
                    !NavMesh.SamplePosition(route.end, out var end, 1f, filter)) continue;
                var path = new NavMeshPath();
                if (!NavMesh.CalculatePath(start.position, end.position, filter, path) ||
                    path.status != NavMeshPathStatus.PathComplete) continue;

                var guardObject = new GameObject(police ? "City Police Officer" : "Colony Guard");
                guardObject.transform.SetParent(root, false);
                guardObject.transform.SetPositionAndRotation(start.position, Quaternion.LookRotation(end.position - start.position));
                var guard = guardObject.AddComponent<MainHubGuard>();
                guard.Initialize(session, target, cast, audio, start.position, end.position, police);
                if (police) Police.Add(guard);
            }
        }

        void Initialize(FreeRoamSession owner, Health targetHealth, PenalColonyCast cast, AudioClip weaponSound,
            Vector3 start, Vector3 end, bool isPolice)
        {
            police = isPolice;
            if(police)voice=gameObject.AddComponent<PoliceOfficerVoice>();
            session = owner;
            player = owner.Player;
            playerHealth = targetHealth;
            post = start;
            turnaround = end;
            shot = weaponSound;
            model = Instantiate(cast.Guard, transform, false);
            PenalColonyCampaign.UseUrpArmor(model, armor, police ? new Color(.34f, .59f, .88f) : null);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

            animator = model.GetComponentsInChildren<Animator>().FirstOrDefault(a => a.avatar && a.avatar.isHuman);
            motion = gameObject.AddComponent<PenalColonyActor>();
            motion.Bind(animator, cast.GuardIdle, cast.GuardWalk, cast.Footstep);
            if (animator) animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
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

        internal bool IsPolice => police;

        void Update()
        {
            if (!player || !agent || riding) return;
            float now = Time.time;
            if (flash.enabled && now > nextShot - .7f) flash.enabled = false;
            if (now < nextCheck) return;
            nextCheck = now + .1f;
            var stolen = MeridianTrafficCar.ActiveStolenVehicle;
            var suspectPosition = stolen ? stolen.position : player.transform.position;
            distance = Vector3.Distance(suspectPosition, transform.position);
            if (FAHQuality.Enabled && distance>100 && retaliateUntil<now && investigateUntil<now)
                nextCheck=now+.4f;

            if (respawnAt > 0f)
            {
                if (now >= respawnAt && distance > 35f && Vector3.Distance(player.transform.position, post) > 35f)
                    Respawn();
                return;
            }

            bool assault = police && MarsInvasion.StreetBattleAt(transform.position);
            assaultTarget = assault ? MarsInvasion.AssaultThreat(transform, 32f) : null;
            if (assaultTarget)
            {
                if (agent.isOnNavMesh) agent.isStopped = true;
                motion.Hold();
                spotted = false;
                Vector3 heading = Vector3.ProjectOnPlane(assaultTarget.transform.position - transform.position, Vector3.up);
                if (heading.sqrMagnitude > .01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(heading), 36f);
                if (now >= nextShot && Vector3.Dot(transform.forward, heading.normalized) > .94f)
                    Fire(now, assaultTarget);
                return;
            }
            if (!agent.isOnNavMesh) return;
            Vector3 eye = transform.position + Vector3.up * 1.52f;
            Vector3 target = stolen ? stolen.position + Vector3.up * 1.22f : player.PlayerCamera.transform.position;
            Vector3 toward = target - eye;
            bool tracking = !assault && now < lastSeen;
            bool hostile = !police || (!assault && now < retaliateUntil);
            if(police && voice)
            {
                if(voiceWasHostile && !hostile)voice.TrySpeak(PoliceVoiceContext.Clear,true);
                if(!hostile)voice.Patrol(player.transform.position);
                voiceWasHostile=hostile;
            }
            float range = tracking ? 22f : player.IsCrouching ? 7f : 16f;
            bool visible = hostile && !player.IsDead && distance < range &&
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
                    if(police && voice)voice.TrySpeak(PoliceVoiceContext.Engage);
                    nextShot = Mathf.Max(nextShot, now + .35f);
                    session.Notify(police ? "Police returning fire · Break line of sight" : "Spotted by a guard · Break line of sight");
                }
                lastSeen = now + 2f;
                if (now >= nextShot) Fire(now, playerHealth);
                return;
            }

            suspicion = Mathf.Max(0f, suspicion - .12f);
            if (tracking) return;
            spotted = false;
            agent.isStopped = false;
            if (police && now < investigateUntil)
            {
                Vector3 focus = stolen && (stolen.position - reportedTheft).sqrMagnitude < 65f * 65f ? stolen.position : reportedTheft;
                if (NavMesh.SamplePosition(focus, out var approach, 8f, NavMesh.AllAreas)) agent.SetDestination(approach.position);
                motion.SetLocomotion(agent.velocity.magnitude);
                return;
            }
            if (!agent.pathPending && (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + .15f))
            {
                outbound = !outbound;
                agent.SetDestination(outbound ? turnaround : post);
            }
            motion.SetLocomotion(agent.velocity.magnitude);
        }

        void OnHit(float damage, GameObject source)
        {
            if (!source || !source.transform.IsChildOf(player.transform) || (police && MarsInvasion.StreetBattleAt(transform.position))) return;
            if (police)
            {
                Provoke();
                CitySecurityPatrol.ReportPoliceHit(transform.position,source);
            }
            lastSeen = Time.time + 2f;
            nextShot = Mathf.Max(nextShot, Time.time + .22f);
        }

        void Provoke()
        {
            if (retaliateUntil <= Time.time)
            {
                suspicion = .85f;
                if(voice)voice.TrySpeak(PoliceVoiceContext.Warning,true);
                nextShot = Time.time + .45f;
            }
            retaliateUntil = Time.time + 20f;
            lastSeen = Time.time + 2f;
        }

        internal static void CheckPoliceNearMiss(GameObject source, Vector3 from, Vector3 to)
        {
            if (!source || Police.Count == 0) return;
            Vector3 segment = to - from;
            float lengthSquared = segment.sqrMagnitude;
            if (lengthSquared < .0001f) return;
            foreach (var officer in Police)
            {
                if (officer.respawnAt > 0f || !officer.player || source != officer.player.gameObject ||
                    MarsInvasion.StreetBattleAt(officer.transform.position)) continue;
                Vector3 center = officer.transform.position + Vector3.up;
                Vector3 nearest = from + Mathf.Clamp01(Vector3.Dot(center - from, segment) / lengthSquared) * segment;
                if ((nearest - center).sqrMagnitude > 1.25f * 1.25f) continue;
                if (Physics.Linecast(nearest, center, out var hit, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(officer.transform)) continue;
                officer.Provoke();
            }
        }

        void Fire(float now, Health target)
        {
            if(police && voice)voice.TrySpeak(PoliceVoiceContext.Engage);
            nextShot = now + .76f;
            WeaponFired?.Invoke();
            flash.enabled = true;
            if (shot) speaker.PlayOneShot(shot, .62f);
            target.TakeDamage(8f, gameObject);
        }

        internal bool TryBoard(VehicleSeatPose seat, MountedVehicleCrew crew)
        {
            if (riding || respawnAt > 0f || spotted || !seat.Seat || !agent.isOnNavMesh ||
                (transform.position - post).sqrMagnitude > .7f || !animator) return false;
            agent.enabled = false;
            motion.enabled = false;
            body.enabled = false;
            model.transform.SetParent(seat.Seat, false);
            crew.ApplyPose(animator, model.transform, seat);
            riding = true;
            return true;
        }

        internal void Dismount(Vector3 patrolStart, Vector3 patrolEnd)
        {
            post = patrolStart;
            turnaround = patrolEnd;
            transform.position = post;
            model.transform.SetParent(transform, false);
            model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            animator.enabled = true;
            agent.enabled = true;
            outbound = true;
            if (agent.isOnNavMesh) agent.SetDestination(turnaround);
            motion.Hold();
            motion.enabled = true;
            body.enabled = true;
            riding = false;
        }

        internal Vector3 PatrolStart => post;
        internal Vector3 PatrolEnd => turnaround;

        void Defeated()
        {
            assaultTarget = null;
            if(voice)voice.enabled=false;
            respawnAt = Time.time + 60f;
            motion.enabled = false;
            agent.enabled = false;
            body.enabled = false;
            flash.enabled = false;
            model.SetActive(false);
        }

        void Respawn()
        {
            if(voice)voice.enabled=true;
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
            respawnAt = suspicion = lastSeen = nextShot = retaliateUntil = 0f;
        }

        void OnDestroy()
        {
            if (police) Police.Remove(this);
            foreach (var material in armor.Values)
                if (material) Destroy(material);
        }
    }
}


