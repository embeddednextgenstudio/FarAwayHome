using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Controller-free Main Hub squad companion. Follows the player, mirrors their currently
    /// selected weapon, and uses the FPS framework's real weapon/projectile system.
    /// </summary>
    [RequireComponent(typeof(Actor), typeof(NavMeshAgent), typeof(Health))]
    public class MainHubFemaleSoldierCompanion : MonoBehaviour
    {
        [Header("Squad behavior")]
        [Min(2f)] public float FollowDistance = 3.5f;
        [Min(5f)] public float DetectionRange = 32f;
        [Min(5f)] public float WeaponRange = 26f;
        [Min(2f)] public float PreferredEngagementDistance = 8f;
        [Min(0.1f)] public float FollowRefreshInterval = 0.2f;
        [Min(1f)] public float FallbackMoveSpeed = 3.8f;

        [Header("Weapon grip")]
        public Vector3 RightHandWeaponPosition = new Vector3(0.02f, -0.04f, 0.08f);
        public Vector3 RightHandWeaponRotation = Vector3.zero;
        [Min(0.1f)] public float WeaponSyncInterval = 0.35f;
        [Min(1f)] public float WeaponAimSmoothing = 18f;

        [Header("Voice - US English clips can be assigned here")]
        public AudioClip[] HitVoiceClips;
        public AudioClip[] CombatCallouts;
        public AudioClip[] IdleDialogue;
        [Range(0f, 1f)] public float VoiceVolume = 0.75f;
        [Min(2f)] public float MinimumDialogueInterval = 24f;
        [Min(5f)] public float MaximumDialogueInterval = 48f;

        Actor m_Actor;
        NavMeshAgent m_Agent;
        Health m_Health;
        ActorsManager m_ActorsManager;
        PlayerWeaponsManager m_PlayerWeapons;
        Transform m_Player;
        Transform m_WeaponMount;
        WeaponController m_CompanionWeapon;
        GameObject m_WeaponSource;
        AudioSource m_Voice;
        MainHubCompanionAnimatorDriver m_AnimatorDriver;
        float m_NextPathTime;
        float m_NextWeaponSyncTime;
        float m_NextDialogueTime;
        float m_NextCombatCalloutTime;
        float m_LastHealth;
        float m_ChargeStartedAt;
        float m_LastSuccessfulShotTime = float.NegativeInfinity;
        float m_LastMovementUpdateTime;
        Actor m_CurrentTarget;
        Vector3 m_LastPosition;

        void Awake()
        {
            m_Actor = GetComponent<Actor>();
            m_Agent = GetComponent<NavMeshAgent>();
            m_Health = GetComponent<Health>();
            m_AnimatorDriver = GetComponent<MainHubCompanionAnimatorDriver>();
            m_Voice = GetComponent<AudioSource>();
            if (m_Voice == null) m_Voice = gameObject.AddComponent<AudioSource>();
            m_Voice.playOnAwake = false;
            m_Voice.spatialBlend = 0f;
            m_Voice.volume = VoiceVolume;
            m_LastHealth = m_Health.CurrentHealth;
            m_LastPosition = transform.position;
            m_NextDialogueTime = Time.time + Random.Range(MinimumDialogueInterval, MaximumDialogueInterval);
        }

        void Start()
        {
            m_ActorsManager = FindAnyObjectByType<ActorsManager>();
            PlayerInputHandler[] players = FindObjectsByType<PlayerInputHandler>(FindObjectsSortMode.None);
            foreach (PlayerInputHandler player in players)
            {
                Actor playerActor = player.GetComponent<Actor>();
                if (playerActor == null) continue;

                m_Player = player.transform;
                m_PlayerWeapons = player.GetComponent<PlayerWeaponsManager>();
                m_Actor.Affiliation = playerActor.Affiliation;
                break;
            }

            if (m_Player == null)
            {
                Debug.LogError("Main Hub companion could not find the player Actor; companion behavior is disabled.", this);
                enabled = false;
                return;
            }

            if (m_ActorsManager != null && !m_ActorsManager.Actors.Contains(m_Actor))
                m_ActorsManager.Actors.Add(m_Actor);

            Animator animator = GetComponent<Animator>();
            Transform hand = animator != null && animator.isHuman
                ? animator.GetBoneTransform(HumanBodyBones.RightHand)
                : null;
            if (hand == null) hand = transform;
            GameObject mount = new GameObject("CompanionWeaponMount");
            mount.transform.SetParent(hand, false);
            mount.transform.localPosition = RightHandWeaponPosition;
            mount.transform.localRotation = Quaternion.Euler(RightHandWeaponRotation);
            m_WeaponMount = mount.transform;

            if (m_Agent != null && !m_Agent.isOnNavMesh &&
                NavMesh.SamplePosition(transform.position, out NavMeshHit startHit, 8f, NavMesh.AllAreas))
            {
                m_Agent.Warp(startHit.position);
            }

            SyncPlayerWeapon();
        }

        void Update()
        {
            if (m_Player == null || m_Health.CurrentHealth <= 0f) return;

            if (m_Health.CurrentHealth < m_LastHealth)
                PlayRandom(HitVoiceClips);
            m_LastHealth = m_Health.CurrentHealth;

            if (Time.time >= m_NextWeaponSyncTime)
                SyncPlayerWeapon();

            m_CurrentTarget = FindBestTarget();

            if (Time.time >= m_NextPathTime)
            {
                UpdateMovement();
                m_NextPathTime = Time.time + FollowRefreshInterval;
            }

            if (m_CurrentTarget != null && m_CompanionWeapon != null)
            {
                if (AimAndFire(m_CurrentTarget))
                    m_LastSuccessfulShotTime = Time.time;

                if (Time.time >= m_NextCombatCalloutTime)
                {
                    PlayRandom(CombatCallouts);
                    m_NextCombatCalloutTime = Time.time + Random.Range(18f, 30f);
                }
            }
            else if (Time.time >= m_NextDialogueTime)
            {
                PlayRandom(IdleDialogue);
                m_NextDialogueTime = Time.time + Random.Range(MinimumDialogueInterval, MaximumDialogueInterval);
            }

            bool recentlyFired = m_CompanionWeapon != null &&
                Time.time - m_LastSuccessfulShotTime <= Mathf.Max(0.35f, m_CompanionWeapon.DelayBetweenShots * 2.5f);
            if (m_AnimatorDriver != null)
                m_AnimatorDriver.SetShooting(recentlyFired);

            m_LastPosition = transform.position;
        }

        void SyncPlayerWeapon()
        {
            m_NextWeaponSyncTime = Time.time + WeaponSyncInterval;
            if (m_PlayerWeapons == null) return;

            WeaponController playerWeapon = m_PlayerWeapons.GetActiveWeapon();
            if (playerWeapon == null) return;

            GameObject source = playerWeapon.SourcePrefab != null
                ? playerWeapon.SourcePrefab
                : playerWeapon.gameObject;

            if (m_CompanionWeapon != null && m_WeaponSource == source)
                return;

            if (m_CompanionWeapon != null)
                Destroy(m_CompanionWeapon.gameObject);

            WeaponController prefabWeapon = source.GetComponent<WeaponController>();
            if (prefabWeapon == null)
            {
                Debug.LogWarning("The player's active weapon has no WeaponController prefab to share with the companion.", playerWeapon);
                m_CompanionWeapon = null;
                m_WeaponSource = null;
                return;
            }

            m_CompanionWeapon = Instantiate(prefabWeapon, m_WeaponMount);
            m_CompanionWeapon.transform.localPosition = Vector3.zero;
            m_CompanionWeapon.transform.localRotation = Quaternion.identity;
            m_CompanionWeapon.transform.localScale = Vector3.one;
            m_CompanionWeapon.Owner = gameObject;
            m_CompanionWeapon.SourcePrefab = source;
            m_WeaponSource = source;

            // Companion weapons are world-visible, unlike the player's first-person-only weapon layer.
            foreach (Transform item in m_CompanionWeapon.GetComponentsInChildren<Transform>(true))
                item.gameObject.layer = 0;

            if (m_CompanionWeapon.WeaponRoot != null)
                m_CompanionWeapon.ShowWeapon(true);
            else
                m_CompanionWeapon.gameObject.SetActive(true);

            // The stock FPS weapon audio is tuned for the player's first-person weapon
            // (1.5m max distance). The companion is several metres away, so make her
            // weapon report clearly across the hub while retaining the WeaponShoot mixer.
            AudioSource weaponAudio = m_CompanionWeapon.GetComponent<AudioSource>();
            if (weaponAudio != null)
            {
                weaponAudio.enabled = true;
                weaponAudio.mute = false;
                weaponAudio.spatialBlend = 0.2f;
                weaponAudio.volume = Mathf.Max(weaponAudio.volume, 0.8f);
                weaponAudio.minDistance = 3f;
                weaponAudio.maxDistance = 55f;
                weaponAudio.rolloffMode = AudioRolloffMode.Linear;
            }
        }

        Actor FindBestTarget()
        {
            if (m_ActorsManager == null) return null;
            Actor best = null;
            float bestDistance = DetectionRange * DetectionRange;

            foreach (Actor candidate in m_ActorsManager.Actors)
            {
                if (candidate == null || candidate == m_Actor || candidate.Affiliation == m_Actor.Affiliation)
                    continue;

                Health health = candidate.GetComponent<Health>();
                if (health == null || health.CurrentHealth <= 0f) continue;

                Vector3 aim = candidate.AimPoint != null
                    ? candidate.AimPoint.position
                    : candidate.transform.position + Vector3.up;
                Vector3 origin = transform.position + Vector3.up * 1.35f;
                Vector3 toTarget = aim - origin;
                float distance = toTarget.sqrMagnitude;
                if (distance >= bestDistance) continue;

                RaycastHit[] hits = Physics.RaycastAll(origin, toTarget.normalized,
                    Mathf.Sqrt(distance), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                bool visible = true;
                foreach (RaycastHit hit in hits)
                {
                    if (hit.collider.transform.IsChildOf(transform)) continue;
                    Actor hitActor = hit.collider.GetComponentInParent<Actor>();
                    visible = hitActor == candidate;
                    break;
                }

                if (!visible) continue;
                best = candidate;
                bestDistance = distance;
            }

            return best;
        }

        void UpdateMovement()
        {
            // UpdateMovement is throttled by FollowRefreshInterval for NavMesh path
            // recalculation, so fallback movement must use the elapsed interval rather
            // than the current frame's deltaTime.
            float movementDeltaTime = m_LastMovementUpdateTime > 0f
                ? Mathf.Max(0f, Time.time - m_LastMovementUpdateTime)
                : FollowRefreshInterval;
            m_LastMovementUpdateTime = Time.time;

            Vector3 desired;
            if (m_CurrentTarget != null)
            {
                Vector3 toTarget = m_CurrentTarget.transform.position - transform.position;
                float targetDistance = toTarget.magnitude;
                if (targetDistance <= PreferredEngagementDistance)
                {
                    // Hold a firing position while the target is in effective range.
                    if (m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
                    {
                        m_Agent.isStopped = true;
                        m_Agent.ResetPath();
                    }
                    return;
                }

                Vector3 direction = toTarget.sqrMagnitude > 0.001f
                    ? toTarget.normalized
                    : transform.forward;
                desired = m_CurrentTarget.transform.position - direction * PreferredEngagementDistance;
            }
            else
            {
                // As soon as combat ends, resume the normal player-follow behavior.
                desired = m_Player.position - m_Player.forward * FollowDistance + m_Player.right * 1.1f;
            }

            bool hasNavMeshDestination = NavMesh.SamplePosition(
                desired, out NavMeshHit destinationHit, 4f, NavMesh.AllAreas);
            Vector3 destination = hasNavMeshDestination ? destinationHit.position : desired;

            if (m_Agent == null)
            {
                MoveWithoutNavMesh(destination, movementDeltaTime);
                return;
            }

            // Reattach after fallback movement whenever we reach a nearby baked NavMesh.
            if (!m_Agent.enabled)
            {
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit currentHit, 2f, NavMesh.AllAreas))
                {
                    m_Agent.enabled = true;
                    if (!m_Agent.Warp(currentHit.position))
                        m_Agent.enabled = false;
                }
            }

            if (m_Agent.enabled && !m_Agent.isOnNavMesh)
            {
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit currentHit, 3f, NavMesh.AllAreas))
                {
                    if (!m_Agent.Warp(currentHit.position))
                        m_Agent.enabled = false;
                }
                else
                {
                    m_Agent.enabled = false;
                }
            }

            if (m_Agent.enabled && m_Agent.isOnNavMesh && hasNavMeshDestination)
            {
                NavMeshPath path = new NavMeshPath();
                bool calculated = m_Agent.CalculatePath(destination, path);
                if (calculated && path.status == NavMeshPathStatus.PathComplete)
                {
                    m_Agent.isStopped = false;
                    if (m_Agent.SetPath(path))
                        return;
                }
            }

            // Invalid/partial paths used to leave the ally stopped indefinitely.
            // Fall back to direct movement, then automatically rejoin the NavMesh later.
            if (m_Agent.enabled)
            {
                if (m_Agent.isOnNavMesh)
                {
                    m_Agent.isStopped = true;
                    m_Agent.ResetPath();
                }
                m_Agent.enabled = false;
            }

            MoveWithoutNavMesh(destination, movementDeltaTime);
        }

        void MoveWithoutNavMesh(Vector3 destination, float movementDeltaTime)
        {
            Vector3 flatDestination = new Vector3(destination.x, transform.position.y, destination.z);
            Vector3 delta = flatDestination - transform.position;
            if (delta.sqrMagnitude > 0.04f)
            {
                transform.position = Vector3.MoveTowards(transform.position, flatDestination,
                    FallbackMoveSpeed * movementDeltaTime);
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(delta.normalized), movementDeltaTime * 7f);
            }
        }

        bool AimAndFire(Actor target)
        {
            if (target == null || m_CompanionWeapon == null || m_CompanionWeapon.WeaponMuzzle == null)
                return false;

            Vector3 aim = target.AimPoint != null
                ? target.AimPoint.position
                : target.transform.position + Vector3.up;
            Vector3 direction = aim - m_CompanionWeapon.WeaponMuzzle.position;
            if (direction.sqrMagnitude < 0.001f) return false;

            Vector3 flatDirection = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (flatDirection.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(flatDirection.normalized), Time.deltaTime * 8f);

            // Correct the weapon root using its actual muzzle axis. Weapon prefabs do not
            // all share the same grip/pivot orientation, so facing the character alone can
            // leave the muzzle pointing sideways or behind the target.
            Quaternion muzzleCorrection = Quaternion.FromToRotation(
                m_CompanionWeapon.WeaponMuzzle.forward, direction.normalized);
            Quaternion desiredWeaponRotation = muzzleCorrection * m_CompanionWeapon.transform.rotation;
            m_CompanionWeapon.transform.rotation = Quaternion.Slerp(
                m_CompanionWeapon.transform.rotation, desiredWeaponRotation,
                1f - Mathf.Exp(-WeaponAimSmoothing * Time.deltaTime));

            bool fired = false;
            switch (m_CompanionWeapon.ShootType)
            {
                case WeaponShootType.Manual:
                    fired = m_CompanionWeapon.HandleShootInputs(true, false, false);
                    break;
                case WeaponShootType.Automatic:
                    fired = m_CompanionWeapon.HandleShootInputs(false, true, false);
                    break;
                case WeaponShootType.Charge:
                    if (m_CompanionWeapon.IsCharging)
                    {
                        if (Time.time - m_ChargeStartedAt >= m_CompanionWeapon.MaxChargeDuration)
                            fired = m_CompanionWeapon.HandleShootInputs(false, false, true);
                    }
                    else
                    {
                        m_ChargeStartedAt = Time.time;
                        m_CompanionWeapon.HandleShootInputs(true, true, false);
                    }
                    break;
            }

            return fired;
        }

        // Animation Events in Walk_N and Run_N are sent to the Animator's GameObject.
        public void OnFootstep()
        {
            // Intentionally empty until companion footstep audio is assigned.
        }

        void PlayRandom(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || m_Voice == null || m_Voice.isPlaying) return;
            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip != null)
            {
                m_Voice.volume = VoiceVolume;
                m_Voice.PlayOneShot(clip);
            }
        }

        void OnDestroy()
        {
            if (m_ActorsManager != null && m_ActorsManager.Actors.Contains(m_Actor))
                m_ActorsManager.Actors.Remove(m_Actor);
        }
    }
}