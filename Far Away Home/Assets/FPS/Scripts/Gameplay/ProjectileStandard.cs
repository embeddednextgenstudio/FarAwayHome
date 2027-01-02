using System.Collections.Generic;
using Unity.FPS.Game;
using FarAwayHome.Gameplay;
using UnityEngine;

namespace Unity.FPS.Gameplay
{
    public class ProjectileStandard : ProjectileBase
    {
        [Header("General")] [Tooltip("Radius of this projectile's collision detection")]
        public float Radius = 0.01f;

        [Tooltip("Transform representing the root of the projectile (used for accurate collision detection)")]
        public Transform Root;

        [Tooltip("Transform representing the tip of the projectile (used for accurate collision detection)")]
        public Transform Tip;

        [Tooltip("LifeTime of the projectile")]
        public float MaxLifeTime = 5f;

        [Tooltip("VFX prefab to spawn upon impact")]
        public GameObject ImpactVfx;

        [Tooltip("LifeTime of the VFX before being destroyed")]
        public float ImpactVfxLifetime = 5f;

        [Tooltip("Offset along the hit normal where the VFX will be spawned")]
        public float ImpactVfxSpawnOffset = 0.1f;

        [Tooltip("Clip to play on impact")] 
        public AudioClip ImpactSfxClip;

        [Tooltip("Layers this projectile can collide with")]
        public LayerMask HittableLayers = -1;

        [Header("Movement")] [Tooltip("Speed of the projectile")]
        public float Speed = 20f;

        [Min(0f)] public float InstantHitRange;
        [Range(0f, 1f)] public float FalloffStartRatio = .65f;
        [Range(0f, 1f)] public float DamageAtMaxRange = 1f;
        static readonly RaycastHit[] InstantHitBuffer = new RaycastHit[32];

        [Tooltip("Downward acceleration from gravity")]
        public float GravityDownAcceleration = 0f;

        [Tooltip(
            "Distance over which the projectile will correct its course to fit the intended trajectory (used to drift projectiles towards center of screen in First Person view). At values under 0, there is no correction")]
        public float TrajectoryCorrectionDistance = -1;

        [Tooltip("Determines if the projectile inherits the velocity that the weapon's muzzle had when firing")]
        public bool InheritWeaponVelocity = false;

        [Min(0f)] public float StreetAircraftTurnRate;
        public bool StingerCamera;
        Transform streetAircraftLock;

        [Header("Damage")] [Tooltip("Damage of the projectile")]
        public float Damage = 40f;
        public bool CompressionPulse;

        [Tooltip("Area of damage. Keep empty if you don<t want area damage")]
        public DamageArea AreaOfDamage;

        [Header("Debug")] [Tooltip("Color of the projectile radius debug view")]
        public Color RadiusColor = Color.cyan * 0.2f;

        ProjectileBase m_ProjectileBase;
        Vector3 m_LastRootPosition;
        Vector3 m_Velocity;
        bool m_HasTrajectoryOverride;
        float m_ShootTime;
        Vector3 m_TrajectoryCorrectionVector;
        Vector3 m_ConsumedTrajectoryCorrectionVector;
        List<Collider> m_IgnoredColliders;
        bool m_DidHit;
        bool m_DebugCompanionProjectile;

        const QueryTriggerInteraction k_TriggerInteraction = QueryTriggerInteraction.Collide;

        void OnEnable()
        {
            m_ProjectileBase = GetComponent<ProjectileBase>();
            DebugUtility.HandleErrorIfNullGetComponent<ProjectileBase, ProjectileStandard>(m_ProjectileBase, this,
                gameObject);

            m_ProjectileBase.OnShoot += OnShoot;

            Destroy(gameObject, MaxLifeTime);
        }

        new void OnShoot()
        {
            m_ShootTime = Time.time;
            m_DidHit = false;
            MainHubFemaleSoldierCompanion companion = m_ProjectileBase.Owner != null
                ? m_ProjectileBase.Owner.GetComponent<MainHubFemaleSoldierCompanion>()
                : null;
            m_DebugCompanionProjectile = companion != null && companion.DebugCompanionShots;
            if (m_ProjectileBase.Owner && m_ProjectileBase.Owner.GetComponentInParent<Unity.FPS.AI.EnemyController>() &&
                !m_ProjectileBase.Owner.GetComponentInParent<RecruitedCompanionOrigin>())
                NpcReactionNotes.Report(NpcReactionNotes.Event.Gunfire, transform.position, hostile: true);
            if (InstantHitRange > 0f)
            {
                TryResolveInstantShot(SourceWeapon, InitialDirection, out _);
                m_DidHit = true;
                Destroy(gameObject);
                return;
            }
            m_LastRootPosition = Root.position;
            m_Velocity = transform.forward * Speed;
            if (StreetAircraftTurnRate > 0f)
                streetAircraftLock = MarsInvasion.AcquireStreetAircraft(m_ProjectileBase.Owner);
            m_IgnoredColliders = new List<Collider>();
            transform.position += m_ProjectileBase.InheritedMuzzleVelocity * Time.deltaTime;

            // Ignore colliders of owner
            Collider[] ownerColliders = m_ProjectileBase.Owner.GetComponentsInChildren<Collider>();
            m_IgnoredColliders.AddRange(ownerColliders);

            // Handle case of player shooting (make projectiles not go through walls, and remember center-of-screen trajectory)
            PlayerWeaponsManager playerWeaponsManager = m_ProjectileBase.Owner.GetComponent<PlayerWeaponsManager>();
            if (playerWeaponsManager)
            {
                m_HasTrajectoryOverride = true;
                if (StingerCamera) gameObject.AddComponent<StingerFollowCamera>().Initialize(playerWeaponsManager);

                var playerController = playerWeaponsManager.GetComponent<PlayerCharacterController>();
                Transform aim = playerController && playerController.PlayerCamera
                    ? playerController.PlayerCamera.transform : playerWeaponsManager.WeaponCamera.transform;
                Vector3 cameraToMuzzle = m_ProjectileBase.InitialPosition - aim.position;

                m_TrajectoryCorrectionVector = Vector3.ProjectOnPlane(-cameraToMuzzle, aim.forward);
                if (TrajectoryCorrectionDistance == 0)
                {
                    transform.position += m_TrajectoryCorrectionVector;
                    m_ConsumedTrajectoryCorrectionVector = m_TrajectoryCorrectionVector;
                }
                else if (TrajectoryCorrectionDistance < 0)
                {
                    m_HasTrajectoryOverride = false;
                }

                if (Physics.Raycast(aim.position, cameraToMuzzle.normalized,
                    out RaycastHit hit, cameraToMuzzle.magnitude, HittableLayers, k_TriggerInteraction))
                {
                    if (IsHitValid(hit))
                    {
                        OnHit(hit.point, hit.normal, hit.collider);
                        return;
                    }
                }
            }
        }

        public override bool TryResolveInstantShot(WeaponController weapon, Vector3 direction, out ShotResult result)
        {
            result = default;
            if (InstantHitRange <= 0f) return false;

            var owner = weapon.Owner;
            Transform muzzle = weapon.WeaponMuzzle;
            var displayMuzzle = InvasionTacticalCamera.VisualMuzzle(weapon);
            Vector3 origin = displayMuzzle ? displayMuzzle.position : muzzle.position;
            float distance = InstantHitRange;
            var player = owner ? owner.GetComponent<PlayerCharacterController>() : null;
            if (player && player.PlayerCamera)
            {
                Transform aim = player.PlayerCamera.transform;
                Vector3 toMuzzle = origin - aim.position;
                if (TryFindImpact(aim.position, toMuzzle, toMuzzle.magnitude, owner, out var obstruction))
                {
                    result = ResolveImpact(owner, origin, obstruction);
                    if (CompressionPulse) PinprickCompression.DrawShot(origin, obstruction.point);
                    return true;
                }

                Vector3 cameraDirection = aim.rotation * (Quaternion.Inverse(muzzle.rotation) * direction);
                Vector3 target = TryFindImpact(aim.position, cameraDirection, InstantHitRange, owner, out var intended)
                    ? intended.point : aim.position + cameraDirection * InstantHitRange;
                Vector3 offset = target - origin;
                direction = Vector3.Dot(offset, cameraDirection) > .001f ? offset.normalized : cameraDirection;
                distance = Mathf.Min(InstantHitRange, Mathf.Max(.1f, offset.magnitude + .05f));
            }

            bool found = TryFindImpact(origin, direction, distance, owner, out var hit);
            Vector3 end = found ? hit.point : origin + direction * distance;
            MainHubGuard.CheckPoliceNearMiss(owner, origin, end);
            if (CompressionPulse && player) PinprickCompression.DrawShot(origin, end);
            result = found ? ResolveImpact(owner, origin, hit) : new ShotResult(origin, end, null, 0f);
            return true;
        }

        ShotResult ResolveImpact(GameObject owner, Vector3 origin, RaycastHit hit)
        {
            float rangeRatio = Vector3.Distance(origin, hit.point) / InstantHitRange;
            float falloff = Mathf.InverseLerp(FalloffStartRatio, 1f, rangeRatio);
            float damage = Damage * Mathf.Lerp(1f, DamageAtMaxRange, falloff);
            float applied = ApplyImpact(hit.point, hit.normal, hit.collider, owner, damage, false);
            return new ShotResult(origin, hit.point, hit.collider, applied, hit.normal);
        }

        bool TryFindImpact(Vector3 origin, Vector3 direction, float distance, GameObject owner, out RaycastHit closest)
        {
            closest = default;
            if (distance <= .001f || direction.sqrMagnitude <= .000001f) return false;
            direction.Normalize();
            int count = Physics.RaycastNonAlloc(origin, direction, InstantHitBuffer, distance, HittableLayers, k_TriggerInteraction);
            var hits = InstantHitBuffer;
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(origin, direction, distance, HittableLayers, k_TriggerInteraction);
                count = hits.Length;
            }

            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || (owner && hit.collider.transform.IsChildOf(owner.transform)) || !IsHitValid(hit)) continue;
                nearest = hit.distance;
                closest = hit;
            }
            return closest.collider;
        }

        void Update()
        {
            if (m_DidHit || InstantHitRange > 0f)
                return;

            if (streetAircraftLock && streetAircraftLock.gameObject.activeInHierarchy)
            {
                Vector3 bearing = streetAircraftLock.position + Vector3.up * .5f - transform.position;
                if (bearing.sqrMagnitude > .01f)
                    m_Velocity = Vector3.RotateTowards(m_Velocity, bearing.normalized * Speed,
                        StreetAircraftTurnRate * Mathf.Deg2Rad * Time.deltaTime, 0f);
            }

            // Move
            transform.position += m_Velocity * Time.deltaTime;
            if (InheritWeaponVelocity)
            {
                transform.position += m_ProjectileBase.InheritedMuzzleVelocity * Time.deltaTime;
            }

            // Drift towards trajectory override (this is so that projectiles can be centered 
            // with the camera center even though the actual weapon is offset)
            if (m_HasTrajectoryOverride && m_ConsumedTrajectoryCorrectionVector.sqrMagnitude <
                m_TrajectoryCorrectionVector.sqrMagnitude)
            {
                Vector3 correctionLeft = m_TrajectoryCorrectionVector - m_ConsumedTrajectoryCorrectionVector;
                float distanceThisFrame = (Root.position - m_LastRootPosition).magnitude;
                Vector3 correctionThisFrame =
                    (distanceThisFrame / TrajectoryCorrectionDistance) * m_TrajectoryCorrectionVector;
                correctionThisFrame = Vector3.ClampMagnitude(correctionThisFrame, correctionLeft.magnitude);
                m_ConsumedTrajectoryCorrectionVector += correctionThisFrame;

                // Detect end of correction
                if (m_ConsumedTrajectoryCorrectionVector.sqrMagnitude == m_TrajectoryCorrectionVector.sqrMagnitude)
                {
                    m_HasTrajectoryOverride = false;
                }

                transform.position += correctionThisFrame;
            }

            // Orient towards velocity
            transform.forward = m_Velocity.normalized;

            // Gravity
            if (GravityDownAcceleration > 0)
            {
                // add gravity to the projectile velocity for ballistic effect
                m_Velocity += Vector3.down * GravityDownAcceleration * Time.deltaTime;
            }

            // Hit detection
            {
                RaycastHit closestHit = new RaycastHit();
                closestHit.distance = Mathf.Infinity;
                bool foundHit = false;

                // Sphere cast
                Vector3 displacementSinceLastFrame = Tip.position - m_LastRootPosition;
                RaycastHit[] hits = Physics.SphereCastAll(m_LastRootPosition, Radius,
                    displacementSinceLastFrame.normalized, displacementSinceLastFrame.magnitude, HittableLayers,
                    k_TriggerInteraction);
                foreach (var hit in hits)
                {
                    if (IsHitValid(hit) && hit.distance < closestHit.distance)
                    {
                        foundHit = true;
                        closestHit = hit;
                    }
                }

                MainHubGuard.CheckPoliceNearMiss(m_ProjectileBase.Owner, m_LastRootPosition,
                    foundHit ? m_LastRootPosition + displacementSinceLastFrame.normalized * closestHit.distance : Tip.position);

                if (foundHit)
                {
                    // Handle case of casting while already inside a collider
                    if (closestHit.distance <= 0f)
                    {
                        closestHit.point = Root.position;
                        closestHit.normal = -transform.forward;
                    }

                    OnHit(closestHit.point, closestHit.normal, closestHit.collider);
                }
            }

            m_LastRootPosition = Root.position;
        }

        bool IsHitValid(RaycastHit hit)
        {
            // ignore hits with an ignore component
            if (hit.collider.GetComponent<IgnoreHitDetection>())
            {
                return false;
            }

            // ignore hits with triggers that don't have a Damageable component
            if (hit.collider.isTrigger && hit.collider.GetComponentInParent<Damageable>() == null)
            {
                return false;
            }

            // ignore hits with specific ignored colliders (self colliders, by default)
            if (m_IgnoredColliders != null && m_IgnoredColliders.Contains(hit.collider))
            {
                return false;
            }

            return true;
        }

        void OnHit(Vector3 point, Vector3 normal, Collider collider)
        {
            if (m_DidHit) return;
            m_DidHit = true;
            ApplyImpact(point, normal, collider, m_ProjectileBase.Owner, Damage, m_DebugCompanionProjectile);
            Destroy(gameObject);
        }

        float ApplyImpact(Vector3 point, Vector3 normal, Collider collider, GameObject owner, float damageAmount, bool debug)
        {
            if(owner && owner.GetComponentInParent<PlayerCharacterController>()) PoliceResponder.Report(point,true);
            Damageable hitDamageable = collider.GetComponentInParent<Damageable>();
            if (collider.GetComponentInParent<SpaceportPillar>() is { } pillar)
                pillar.Impact(point, normal, damageAmount);
            Health hitHealth = hitDamageable != null ? hitDamageable.Health : null;
            var human = hitHealth ? hitHealth.GetComponent<FarAwayHome.Gameplay.FAHHumanCombatImpact>() : null;
            if (human && human.IsCorpse)
            {
                if (owner && owner.GetComponent<PlayerCharacterController>())
                    human.ShowHit(human.RegionAt(collider, point), point, -normal, true);
                if (!AreaOfDamage) return 0f;
            }
            var vehicle = hitHealth ? hitHealth.GetComponent<VehicleIntegrity>() : null;
            var patient = hitHealth ? hitHealth.GetComponent<CivilianMedicalResponse>() : null;
            if (!vehicle && !patient && CompressionPulse && owner && owner.GetComponent<PlayerCharacterController>() &&
                (!hitHealth || PinprickCompression.Resolve(hitHealth, owner, collider)))
            {
                FAHProceduralCombatFX.EmitSparks(point, normal, PinprickCompression.PulseColor, 9, 3.6f, shortFlash: true);
                return 0f; // Compression applies damage at detonation, after the target shrinks.
            }
            float healthBefore = hitHealth != null ? hitHealth.CurrentHealth : -1f;
            var region = human ? human.RegionAt(collider, point) : FarAwayHome.Gameplay.HumanHitRegion.Body;
            if (vehicle) vehicle.RecordImpact(point);

            // damage
            if (AreaOfDamage)
            {
                // area damage
                AreaOfDamage.InflictDamageInArea(damageAmount, point, HittableLayers, k_TriggerInteraction, owner);
            }
            else
            {
                // point damage
                Damageable damageable = hitDamageable;
                if (damageable)
                {
                    float multiplier = FarAwayHome.Gameplay.FAHHumanCombatImpact.Multiplier(region);
                    damageable.InflictDamage(damageAmount * multiplier, false, owner);
                }
            }

            if (vehicle) vehicle.ClearImpact();
            if (debug)
            {
                Actor hitActor = collider.GetComponentInParent<Actor>();
                string actorName = hitActor != null ? hitActor.name : "none";
                string healthResult = hitHealth != null
                    ? healthBefore.ToString("F1") + " -> " + hitHealth.CurrentHealth.ToString("F1")
                    : "no Health on directly hit Damageable";
                Debug.Log($"Companion projectile HIT: collider={collider.name}, actor={actorName}, " +
                    $"damageable={(hitDamageable != null)}, health={healthResult}, " +
                    $"point={point}, flightTime={Time.time - m_ShootTime:F3}s", this);
            }

            if (human && hitHealth && healthBefore > hitHealth.CurrentHealth)
                human.ShowHit(region, point, -normal, !patient && hitHealth.CurrentHealth <= 0f);

            // impact vfx
            if (Application.isPlaying && InstantHitRange > 0f && !human)
                FAHProceduralCombatFX.EmitSparks(point, normal, FAHArmoryPresentation.ShotSparkColor, 4, 2.8f, shortFlash: true);
            else if (ImpactVfx && !human)
            {
                GameObject impactVfxInstance = Instantiate(ImpactVfx, point + (normal * ImpactVfxSpawnOffset),
                    Quaternion.LookRotation(normal));
                if (ImpactVfxLifetime > 0)
                {
                    Destroy(impactVfxInstance.gameObject, ImpactVfxLifetime);
                }
            }

            // impact sfx
            if (ImpactSfxClip)
            {
                AudioUtility.CreateSFX(ImpactSfxClip, point, AudioUtility.AudioGroups.Impact, 1f, 3f);
            }

            return hitHealth ? Mathf.Max(0f, healthBefore - hitHealth.CurrentHealth) : 0f;
        }

        void OnDestroy()
        {
            if (m_DebugCompanionProjectile && !m_DidHit)
            {
                Debug.Log($"Companion projectile EXPIRED without hit: position={transform.position}, " +
                    $"flightTime={Time.time - m_ShootTime:F2}s, forward={transform.forward}", this);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = RadiusColor;
            Gizmos.DrawSphere(transform.position, Radius);
        }
    }
}
