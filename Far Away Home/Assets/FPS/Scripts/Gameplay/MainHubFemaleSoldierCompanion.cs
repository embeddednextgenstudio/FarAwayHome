using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Controller-free Main Hub squad companion. Follows the player and uses her own
    /// independently assigned FPS weapon/projectile system.
    /// </summary>
    [RequireComponent(typeof(Actor), typeof(NavMeshAgent), typeof(Health))]
    public partial class MainHubFemaleSoldierCompanion : MonoBehaviour
    {
        [Header("Squad behavior")]
        [Min(2f)] public float FollowDistance = 3.5f;
        [Min(5f)] public float DetectionRange = 32f;
        [Min(5f)] public float WeaponRange = 26f;
        [Min(2f)] public float PreferredEngagementDistance = 8f;
        [Min(0.1f)] public float FollowRefreshInterval = 0.2f;
        [Min(1f)] public float FallbackMoveSpeed = 3.8f;
        [Tooltip("How close an enemy can get before the companion retreats.")]
        [Min(1f)] public float RetreatDistance = 5f;
        [Tooltip("Distance tolerance around preferred engagement range to prevent constant repositioning.")]
        [Range(0.1f, 3f)] public float EngagementDistanceTolerance = 1f;

        [Header("Independent companion weapon")]
        [Tooltip("Weapon prefab used only by this companion. Assign a prefab with a configured WeaponController.")]
        public WeaponController CompanionWeaponPrefab;
        public bool AllowUnarmed;
        public Vector3 RightHandWeaponPosition = new Vector3(0.02f, -0.04f, 0.08f);
        public Vector3 RightHandWeaponRotation = Vector3.zero;
        [Min(1f)] public float WeaponAimSmoothing = 18f;
        [Header("Companion gunshot audio")]
        [Range(0f, 1f)] public float CompanionGunshotVolume = 0.85f;
        [Range(0f, 1f)] public float CompanionGunshotSpatialBlend = 0.1f;

        [Header("Combat diagnostics")]
        [Tooltip("Logs successful shots, muzzle alignment, ammunition and the first object along the projectile path.")]
        public bool DebugCompanionShots = false;
        [Range(0.1f, 10f)] public float MaximumFireAngle = 2f;

        [Header("Voice - US English clips can be assigned here")]
        public AudioClip[] HitVoiceClips;
        public AudioClip[] CombatCallouts;
        public AudioClip[] IdleDialogue;
        [Range(0f, 1f)] public float VoiceVolume = 0.75f;
        [Min(2f)] public float MinimumDialogueInterval = 24f;
        [Min(5f)] public float MaximumDialogueInterval = 48f;

        Actor m_Actor;
        NavMeshAgent m_Agent;
        CompanionBedSleep m_Home;
        bool m_ExitingHome;
        float m_NormalStoppingDistance;
        NavMeshPath m_FollowPath;
        readonly RaycastHit[] m_NavigationHits = new RaycastHit[24];
        Health m_Health;
        ActorsManager m_ActorsManager;
        Transform m_Player;
        Transform m_WeaponMount;
        WeaponController m_CompanionWeapon;
        GameObject m_WeaponSource;
        AudioSource m_Voice;
        CompanionAudioLipSync m_LipSync;
        AudioSource m_GunshotAudio;
        MainHubCompanionAnimatorDriver m_AnimatorDriver;
        float m_NextPathTime;
        float m_NextDialogueTime;
        float m_NextCombatCalloutTime;
        float m_LastHealth;
        float m_ChargeStartedAt;
        float m_LastSuccessfulShotTime = float.NegativeInfinity;
        bool m_UsingFallbackMovement;
        float m_NextNavmeshAttachAttempt, m_NextFollowPath;
        Vector3 m_FallbackDestination;
        [Header("Follow movement smoothing")]
        [Min(0.1f)] public float FollowStopBuffer = 0.85f;
        float m_NextShotDebugTime;
        Actor m_CurrentTarget;
        Animator m_WeaponPoseAnimator;
        CompanionRinseMotion.Limb m_WeaponRightArm, m_WeaponLeftArm;
        Vector3 m_LastPosition;
        const float StaminaSpeedScale = 1.16f;
        float m_DefaultAgentSpeed;
        bool m_StaminaSpeedApplied;
        internal bool ApproachingForGreeting { get; set; }

        internal float Stamina { get; private set; }
        internal void RestoreStamina(float amount) => Stamina = Mathf.Clamp(Stamina + amount, 0f, 100f);

        internal GameObject VisibleWeapon => m_CompanionWeapon != null ? m_CompanionWeapon.gameObject : null;
        internal bool RecentlyFired => Time.time - m_LastSuccessfulShotTime < 2f;
        internal bool CanDance => isActiveAndEnabled && m_Health.CurrentHealth > 0f && !m_CurrentTarget;

        void Awake()
        {
            HeroCelLighting.Attach(gameObject);
            m_Actor = GetComponent<Actor>();
            m_Agent = GetComponent<NavMeshAgent>();
            m_FollowPath = new NavMeshPath();
            m_Home = GetComponent<CompanionBedSleep>();
            m_Health = GetComponent<Health>();
            var shield = GetComponent<MainHubPlayerShield>();
            if (!shield) shield = gameObject.AddComponent<MainHubPlayerShield>();
            shield.IsAlly = true;
            shield.ShowStatusHUD = false;
            m_Health.OnDamaged += RecordCoverThreat;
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

            Animator animator = GetComponentInChildren<Animator>();
            if (animator && animator.isHuman && animator.avatar && animator.avatar.isValid)
            {
                m_WeaponPoseAnimator = animator;
                m_WeaponRightArm = new CompanionRinseMotion.Limb(animator, HumanBodyBones.RightUpperArm,
                    HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
                m_WeaponLeftArm = new CompanionRinseMotion.Limb(animator, HumanBodyBones.LeftUpperArm,
                    HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            }
            Transform hand = m_WeaponPoseAnimator
                ? animator.GetBoneTransform(HumanBodyBones.RightHand)
                : null;
            if (hand == null) hand = transform;
            GameObject mount = new GameObject("CompanionWeaponMount");
            mount.transform.SetParent(hand, false);
            // Keep metre-sized weapons and offsets on imported rigs with scaled hand bones.
            Vector3 handScale = hand.lossyScale;
            mount.transform.localScale = new Vector3(1f / Mathf.Max(.0001f, Mathf.Abs(handScale.x)), 1f / Mathf.Max(.0001f, Mathf.Abs(handScale.y)), 1f / Mathf.Max(.0001f, Mathf.Abs(handScale.z)));
            mount.transform.localPosition = hand.InverseTransformVector(hand.rotation * RightHandWeaponPosition);
            mount.transform.localRotation = Quaternion.Euler(RightHandWeaponRotation);
            m_WeaponMount = mount.transform;

            if (m_Agent != null && m_Agent.enabled && !m_Agent.isOnNavMesh &&
                NavMesh.SamplePosition(transform.position, out NavMeshHit startHit, 8f, NavMesh.AllAreas))
            {
                m_Agent.Warp(startHit.position);
            }

            if (CompanionWeaponPrefab != null || !AllowUnarmed) EquipCompanionWeapon();
        }

        void Update()
        {
            if (m_Player == null || m_Health.CurrentHealth <= 0f) return;
            StopAtCarBody();

            bool wasHit = m_Health.CurrentHealth < m_LastHealth;
            if (wasHit) PlayRandom(HitVoiceClips);
            m_LastHealth = m_Health.CurrentHealth;

            bool hadTarget = m_CurrentTarget != null;
            m_CurrentTarget = FindBestTarget();
            UpdateCombatCover(wasHit);
            UpdateStaminaSpeed();
            if (DebugCompanionShots && hadTarget && m_CurrentTarget == null)
            {
                int enemyCount = 0;
                int liveEnemyCount = 0;
                if (m_ActorsManager != null)
                {
                    foreach (Actor candidate in m_ActorsManager.Actors)
                    {
                        if (candidate == null || candidate == m_Actor ||
                            candidate.Affiliation == m_Actor.Affiliation) continue;
                        enemyCount++;
                        Health enemyHealth = candidate.GetComponent<Health>();
                        if (enemyHealth != null && enemyHealth.CurrentHealth > 0f)
                            liveEnemyCount++;
                    }
                }
                Debug.Log($"Companion has no visible target: actorsManager={(m_ActorsManager != null)}, " +
                    $"hostileActors={enemyCount}, livingHostiles={liveEnemyCount}, " +
                    $"weaponEquipped={(m_CompanionWeapon != null)}, " +
                    $"companionHealth={m_Health.CurrentHealth:F1}", this);
                m_NextShotDebugTime = Time.time + 1f;
            }

            if (Time.time >= m_NextPathTime)
            {
                UpdateMovement();
                m_NextPathTime = Time.time + FollowRefreshInterval;
            }
            if (m_UsingFallbackMovement)
                MoveWithoutNavMesh(m_FallbackDestination,Time.deltaTime);
            if (m_CurrentTarget == null)
            {
                Vector3 movement = transform.position - m_LastPosition;
                movement.y = 0f;
                if (movement.sqrMagnitude > .000001f)
                    Stamina = Mathf.Max(0f, Stamina - 2.5f * Time.deltaTime);
            }

            if (m_CurrentTarget != null && m_CompanionWeapon != null)
            {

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

        void StopAtCarBody()
        {
            if (!m_Agent || !m_Agent.enabled || !m_Agent.isOnNavMesh) return;
            Vector3 travel = Vector3.ProjectOnPlane(transform.position - m_LastPosition, Vector3.up);
            float distance = travel.magnitude;
            if (distance < .001f || distance > 1.5f ||
                Mathf.Abs(transform.position.y - m_LastPosition.y) > FallbackMaxGroundStep) return;

            float radius = Mathf.Max(.20f, m_Agent.radius);
            Vector3 feet = m_LastPosition + Vector3.up * (radius + .13f);
            Vector3 head = m_LastPosition + Vector3.up * Mathf.Max(radius + .13f, m_Agent.height - radius);
            int count = Physics.CapsuleCastNonAlloc(feet, head, radius, travel / distance, m_NavigationHits, distance + .03f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float allowed = distance;
            for (int i = 0; i < count; i++)
                if (m_NavigationHits[i].collider && CarDoorTransfer.IsCarBody(m_NavigationHits[i].collider))
                    allowed = Mathf.Min(allowed, Mathf.Max(0f, m_NavigationHits[i].distance - .04f));
            if (allowed >= distance) return;
            Vector3 stopped = Vector3.Lerp(m_LastPosition, transform.position, allowed / distance);
            m_Agent.nextPosition = stopped;
            transform.position = stopped;
            m_NextPathTime = 0f;
        }

        void LateUpdate()
        {
            if (m_Player && m_Health.CurrentHealth > 0f && m_CurrentTarget && !TakingCover &&
                AimAndFire(m_CurrentTarget))
                m_LastSuccessfulShotTime = Time.time;
            else if ((!m_CurrentTarget || TakingCover) && m_CompanionWeapon)
                ResetWeaponGrip();
        }

        internal void ArriveWithPlayer(Vector3 position, Quaternion rotation)
        {
            var agent = m_Agent ? m_Agent : GetComponent<NavMeshAgent>();
            if (agent && agent.enabled)
            {
                if (agent.isOnNavMesh) agent.ResetPath();
                agent.enabled = false;
            }
            transform.SetPositionAndRotation(position, rotation);
            m_LastPosition = position;
            m_UsingFallbackMovement = false;
            m_NextPathTime = 0f;
            m_NextNavmeshAttachAttempt = 0f;
        }

        internal void ResetWeaponGrip()
        {
            if (m_CompanionWeapon)
                m_CompanionWeapon.transform.localRotation = Quaternion.identity;
        }

        internal void PoseWeaponGrip(Vector3 direction, Vector3 up, float kick = 0f)
        {
            if (!m_CompanionWeapon || !m_CompanionWeapon.WeaponMuzzle || direction.sqrMagnitude < .0001f)
                return;

            Vector3 forward = direction.normalized;
            Vector3 right = Vector3.Cross(up, forward).normalized;
            if (right.sqrMagnitude < .01f) return;
            up = Vector3.Cross(forward, right);

            if (m_WeaponRightArm?.Upper.Bone && m_WeaponRightArm.End.Bone)
            {
                Transform hand = m_WeaponRightArm.End.Bone;
                Vector3 grip = m_WeaponRightArm.Upper.Bone.position + forward * (.29f - kick)
                    - right * .065f - up * .13f;
                m_WeaponRightArm.Reach(grip, right - up, true,
                    MountedVehicleCrew.HandOrientation(m_WeaponPoseAnimator, hand, false,
                        (forward - up).normalized, -right));
            }
            AlignWeaponGrip(forward, up, adjustReach: true);
        }

        void AlignWeaponGrip(Vector3 forward, Vector3 up, bool adjustReach = false)
        {
            var muzzle = m_CompanionWeapon.WeaponMuzzle;
            Quaternion muzzleCorrection = Quaternion.LookRotation(forward, up) * Quaternion.Inverse(muzzle.rotation);
            m_CompanionWeapon.transform.rotation = muzzleCorrection * m_CompanionWeapon.transform.rotation;

            if (!(m_WeaponLeftArm?.End.Bone) || !(m_WeaponRightArm?.End.Bone)) return;
            Vector3 right = muzzle.right;
            Transform rightWrist = m_WeaponRightArm.End.Bone;
            Vector3 supportOffset = -right * .045f - muzzle.up * .035f;
            Vector3 support = Vector3.Lerp(rightWrist.position, muzzle.position, .52f) + supportOffset;

            // Pull the weapon back into the overlap of both arms' reach before solving the support wrist.
            if (adjustReach && m_WeaponLeftArm.Upper.Bone && m_WeaponLeftArm.Lower.Bone)
            {
                Vector3 shoulder = m_WeaponLeftArm.Upper.Bone.position;
                Vector3 elbow = m_WeaponLeftArm.Lower.Bone.position;
                float reach = Vector3.Distance(shoulder, elbow) +
                    Vector3.Distance(elbow, m_WeaponLeftArm.End.Bone.position) - .035f;
                Vector3 reachOffset = support - shoulder;
                Vector3 correction = Vector3.ClampMagnitude(reachOffset, Mathf.Max(0f, reach)) - reachOffset;
                if (correction.sqrMagnitude > .000001f)
                {
                    m_WeaponRightArm.Reach(rightWrist.position + correction, right - up, true, rightWrist.rotation);
                    support = Vector3.Lerp(rightWrist.position, muzzle.position, .52f) + supportOffset;
                }
            }

            m_WeaponLeftArm.Reach(support, -right - muzzle.up, true,
                MountedVehicleCrew.HandOrientation(m_WeaponPoseAnimator, m_WeaponLeftArm.End.Bone, true,
                    (right + muzzle.forward * .35f).normalized, muzzle.up));
        }

        void UpdateStaminaSpeed()
        {
            if (m_Agent == null) return;
            bool boost = Stamina > 0f && m_CurrentTarget == null;
            if (boost && !m_StaminaSpeedApplied)
            {
                m_DefaultAgentSpeed = m_Agent.speed;
                m_Agent.speed = m_DefaultAgentSpeed * StaminaSpeedScale;
                m_StaminaSpeedApplied = true;
            }
            else if (!boost)
            {
                RestoreAgentSpeed();
            }
        }

        void RestoreAgentSpeed()
        {
            if (!m_StaminaSpeedApplied) return;
            if (m_Agent != null) m_Agent.speed = m_DefaultAgentSpeed;
            m_StaminaSpeedApplied = false;
        }

        void OnDisable()
        {
            coverUntil = 0f;
            RestoreAgentSpeed();
            SetHomeExitMoving(false);
        }

        WeaponController m_TrainingPreviousPrefab;
        bool m_TrainingPreviousUnarmed, m_TrainingLoan;
        internal bool BeginTrainingLoan(WeaponController prefab)
        {
            if(m_CompanionWeapon || !m_WeaponMount || !prefab || m_TrainingLoan)return false;
            m_TrainingPreviousPrefab=CompanionWeaponPrefab;m_TrainingPreviousUnarmed=AllowUnarmed;m_TrainingLoan=true;
            CompanionWeaponPrefab=prefab;AllowUnarmed=false;EquipCompanionWeapon();return m_CompanionWeapon;
        }
        internal void EndTrainingLoan()
        {
            if(!m_TrainingLoan)return;
            if(m_CompanionWeapon){m_CompanionWeapon.OnShootProcessed-=PlayCompanionGunshot;Destroy(m_CompanionWeapon.gameObject);m_CompanionWeapon=null;}
            if(m_GunshotAudio){Destroy(m_GunshotAudio.gameObject);m_GunshotAudio=null;}
            CompanionWeaponPrefab=m_TrainingPreviousPrefab;AllowUnarmed=m_TrainingPreviousUnarmed;m_TrainingLoan=false;
        }

        void EquipCompanionWeapon()
        {
            if (CompanionWeaponPrefab == null)
            {
                Debug.LogError("Main Hub companion has no CompanionWeaponPrefab assigned. Assign a weapon prefab on the companion component.", this);
                return;
            }

            if (CompanionWeaponPrefab.WeaponMuzzle == null)
            {
                Debug.LogError("The companion weapon prefab has no WeaponMuzzle assigned.", CompanionWeaponPrefab);
                return;
            }

            var catalog = CityWeaponCatalog.Current;
            var prefab = catalog ? catalog.Resolve(CompanionWeaponPrefab) : CompanionWeaponPrefab;
            m_CompanionWeapon = Instantiate(prefab, m_WeaponMount);
            m_CompanionWeapon.transform.localPosition = Vector3.zero;
            m_CompanionWeapon.transform.localRotation = Quaternion.identity;
            m_CompanionWeapon.transform.localScale = Vector3.one;
            m_CompanionWeapon.Owner = gameObject;
            m_CompanionWeapon.SourcePrefab = prefab.gameObject;
            if (m_CompanionWeapon.UsesCleanPresentation)
            {
                FAHArmoryPresentation.ApplyAudio(m_CompanionWeapon);
                FAHArmoryPresentation.PrepareCleanWeapon(m_CompanionWeapon);
            }

            // Companion weapons are world-visible, unlike first-person-only player weapon layers.
            foreach (Transform item in m_CompanionWeapon.GetComponentsInChildren<Transform>(true))
                item.gameObject.layer = 0;

            if (m_CompanionWeapon.WeaponRoot != null)
                m_CompanionWeapon.ShowWeapon(true);
            else
                m_CompanionWeapon.gameObject.SetActive(true);

            // Play companion gunshots through an independent source, avoiding
            // player weapon mixer routing and aggressive 3D attenuation.
            // Keep the weapon's original source for other weapon functionality.
            if (m_CompanionWeapon.ShootSfx != null)
            {
                GameObject audioObject = new GameObject("CompanionGunshotAudio");
                audioObject.transform.SetParent(m_WeaponMount, false);
                m_GunshotAudio = audioObject.AddComponent<AudioSource>();
                m_GunshotAudio.playOnAwake = false;
                m_GunshotAudio.loop = false;
                m_GunshotAudio.spatialBlend = CompanionGunshotSpatialBlend;
                m_GunshotAudio.volume = CompanionGunshotVolume;
                m_GunshotAudio.outputAudioMixerGroup = null;
                m_GunshotAudio.minDistance = 3f;
                m_GunshotAudio.maxDistance = 55f;
                m_GunshotAudio.rolloffMode = AudioRolloffMode.Linear;

                // Avoid doubling the same shot clip: WeaponController will still
                // execute PlayOneShot on its own source, which is muted here.
                AudioSource originalSource = m_CompanionWeapon.GetComponent<AudioSource>();
                if (originalSource != null)
                    originalSource.mute = true;
                m_CompanionWeapon.OnShootProcessed += PlayCompanionGunshot;
            }
            else
            {
                Debug.LogWarning("Companion weapon has no ShootSfx clip assigned.", this);
            }
        }

        void PlayCompanionGunshot()
        {
            if (m_GunshotAudio == null || m_CompanionWeapon == null ||
                m_CompanionWeapon.ShootSfx == null) return;

            m_GunshotAudio.volume = CompanionGunshotVolume;
            m_GunshotAudio.spatialBlend = CompanionGunshotSpatialBlend;
            m_GunshotAudio.PlayOneShot(m_CompanionWeapon.ShootSfx);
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
            m_UsingFallbackMovement = false;

            Vector3 desired = default;
            if (!m_Home) TryGetComponent(out m_Home);
            bool exitingHome = m_Home && m_Home.TryGetHomeExit(m_Player.position, out desired);
            SetHomeExitMoving(exitingHome);
            if (!exitingHome && TakingCover)
            {
                if (m_Agent && m_Agent.enabled && m_Agent.isOnNavMesh)
                {
                    m_Agent.isStopped = (transform.position - coverPoint).sqrMagnitude < .65f;
                    if (!m_Agent.isStopped) m_Agent.SetDestination(coverPoint);
                    return;
                }
                coverUntil = 0f;
            }
            if (!exitingHome && m_CurrentTarget != null && m_CompanionWeapon != null)
            {
                Vector3 awayFromTarget = transform.position - m_CurrentTarget.transform.position;
                awayFromTarget.y = 0f;
                float targetDistance = awayFromTarget.magnitude;
                Vector3 retreatDirection = targetDistance > 0.01f
                    ? awayFromTarget / targetDistance
                    : -transform.forward;

                float preferredDistance = Mathf.Max(PreferredEngagementDistance, RetreatDistance + 0.5f);
                float lowerHoldDistance = preferredDistance - EngagementDistanceTolerance;
                float upperHoldDistance = preferredDistance + EngagementDistanceTolerance;

                // Retreat when crowded, close in if too far away, and hold position
                // only inside the engagement band. This prevents enemies from walking
                // right up to the companion while she remains stopped.
                if (targetDistance >= lowerHoldDistance && targetDistance <= upperHoldDistance)
                {
                    if (m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
                    {
                        m_Agent.isStopped = true;
                        m_Agent.ResetPath();
                    }
                    return;
                }

                desired = m_CurrentTarget.transform.position + retreatDirection * preferredDistance;
            }
            else if (!exitingHome)
            {
                Vector3 flatToPlayer = m_Player.position - transform.position;
                flatToPlayer.y = 0f;
                if (ApproachingForGreeting)
                    desired = m_Player.position - flatToPlayer.normalized * .88f;
                else
                    desired = m_Player.position - m_Player.forward * FollowDistance + m_Player.right * 1.1f;
                float stoppingDistance = ApproachingForGreeting ? 1.13f : FollowDistance + FollowStopBuffer;
                if (flatToPlayer.magnitude <= stoppingDistance)
                {
                    if (m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
                    {
                        m_Agent.isStopped = true;
                        m_Agent.ResetPath();
                    }
                    return;
                }
            }

            var navigationFilter=new NavMeshQueryFilter{agentTypeID=m_Agent?m_Agent.agentTypeID:0,areaMask=m_Agent?m_Agent.areaMask:NavMesh.AllAreas};
            bool hasNavMeshDestination = NavMesh.SamplePosition(
                desired, out NavMeshHit destinationHit, exitingHome ? .65f : 4f, navigationFilter);
            Vector3 destination = hasNavMeshDestination ? destinationHit.position : desired;

            if (m_Agent == null)
            {
                m_FallbackDestination = destination;
                m_UsingFallbackMovement = true;
                return;
            }

            // Enable only on a point baked for this agent type. A sampled point can
            // be nearby while the current transform is still outside the mesh.
            if(m_Agent.enabled&&!m_Agent.isOnNavMesh)m_Agent.enabled=false;
            if(!m_Agent.enabled&&Time.time>=m_NextNavmeshAttachAttempt)
            {
                m_NextNavmeshAttachAttempt=Time.time+.75f;
                if(NavMesh.SamplePosition(transform.position,out NavMeshHit attach,1.5f,navigationFilter)&&
                    Mathf.Abs(attach.position.y-transform.position.y)<=FallbackMaxGroundStep)
                {
                    Vector3 previous=transform.position;transform.position=attach.position;
                    m_Agent.enabled=true;
                    if(!m_Agent.isOnNavMesh){m_Agent.enabled=false;transform.position=previous;}
                }
            }

            if (m_Agent.enabled && m_Agent.isOnNavMesh && hasNavMeshDestination)
            {
                if(Time.time<m_NextFollowPath&&m_Agent.hasPath&&m_Agent.pathStatus==NavMeshPathStatus.PathComplete&&(m_Agent.destination-destination).sqrMagnitude<1f)return;
                m_NextFollowPath=Time.time+.2f;
                bool calculated = m_Agent.CalculatePath(destination, m_FollowPath);
                if (calculated && m_FollowPath.status == NavMeshPathStatus.PathComplete)
                {
                    m_Agent.isStopped = false;
                    if (m_Agent.SetPath(m_FollowPath))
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

            m_FallbackDestination = exitingHome ? desired : destination;
            m_UsingFallbackMovement = true;
        }

        void SetHomeExitMoving(bool exiting)
        {
            if (!m_Agent || m_ExitingHome == exiting) return;
            if (exiting) m_NormalStoppingDistance = m_Agent.stoppingDistance;
            m_Agent.stoppingDistance = exiting ? .15f : m_NormalStoppingDistance;
            m_ExitingHome = exiting;
        }

        // Simple obstacle avoidance for terrain areas without a baked NavMesh.
        // Do not move straight through buildings or rover bodies when pathfinding fails.
        [Header("Fallback navigation")]
        [Min(0.15f)] public float FallbackBodyRadius = 0.4f;
        [Min(0.5f)] public float FallbackBodyHeight = 1.65f;
        [Min(0.1f)] public float FallbackObstacleLookahead = 1.25f;
        [Min(0.1f)] public float FallbackGroundProbeHeight = 3f;
        [Min(0.1f)] public float FallbackMaxGroundStep = 0.75f;
        int m_AvoidSide = 1;
        float m_NextAvoidSwitch;

        void MoveWithoutNavMesh(Vector3 destination, float movementDeltaTime)
        {
            if (movementDeltaTime <= 0f) return;
            Vector3 toTarget = destination - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude <= 0.04f) return;

            Vector3 desiredDirection = toTarget.normalized;
            float moveSpeed = Stamina > 0f && m_CurrentTarget == null ? FallbackMoveSpeed * StaminaSpeedScale : FallbackMoveSpeed;
            float distance = Mathf.Min(toTarget.magnitude, moveSpeed * movementDeltaTime);
            Vector3 movementDirection = desiredDirection;
            float lookahead = Mathf.Max(distance + .15f, FallbackObstacleLookahead);
            if (m_ExitingHome) lookahead = Mathf.Min(Mathf.Max(distance + .15f, .70f), toTarget.magnitude + .10f);
            if (FallbackBlocked(desiredDirection, lookahead))
            {
                // Pick a free sideways detour instead of forcing the capsule
                // through an obstacle. Reevaluate periodically to avoid oscillation.
                Vector3 right = Vector3.Cross(Vector3.up,desiredDirection);
                Vector3 first = (desiredDirection*.35f+right*m_AvoidSide).normalized;
                Vector3 second = (desiredDirection*.35f-right*m_AvoidSide).normalized;
                if (!FallbackBlocked(first, lookahead)) movementDirection=first;
                else if (!FallbackBlocked(second, lookahead)) { movementDirection=second; m_AvoidSide=-m_AvoidSide; }
                else
                {
                    if (Time.time>=m_NextAvoidSwitch)
                    {
                        m_AvoidSide=-m_AvoidSide;
                        m_NextAvoidSwitch=Time.time+1f;
                    }
                    return; // Blocked on all sides; never clip through solid geometry.
                }
            }

            Vector3 next = transform.position + movementDirection * distance;
            Vector3 probe = next + Vector3.up * FallbackGroundProbeHeight;
            float probeDistance = FallbackGroundProbeHeight + 5f;
            RaycastHit[] groundHits = m_NavigationHits;
            int groundCount = Physics.RaycastNonAlloc(probe, Vector3.down, groundHits,
                probeDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (groundCount == groundHits.Length)
            {
                groundHits = Physics.RaycastAll(probe, Vector3.down, probeDistance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                groundCount = groundHits.Length;
            }
            float nearest = float.MaxValue;
            bool foundGround = false;
            float groundY = next.y;
            for (int i = 0; i < groundCount; i++)
            {
                RaycastHit hit = groundHits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform)
                    || hit.collider.GetComponentInParent<MarsTwoSeatRover>() != null || CarDoorTransfer.IsCarBody(hit.collider))
                    continue;
                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    groundY = hit.point.y;
                    foundGround = true;
                }
            }
            if (!foundGround || Mathf.Abs(groundY-transform.position.y)>FallbackMaxGroundStep)
                return;
            next.y=groundY;

            transform.position=next;
            transform.rotation=Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(movementDirection),movementDeltaTime*7f);
        }

        bool FallbackBlocked(Vector3 direction,float distance)
        {
            float radius=Mathf.Max(.15f,FallbackBodyRadius);
            float height=Mathf.Max(radius*2f+.1f,FallbackBodyHeight);
            Vector3 feet=transform.position+Vector3.up*(radius+.12f);
            Vector3 head=transform.position+Vector3.up*(height-radius);
            RaycastHit[] hits = m_NavigationHits;
            int count = Physics.CapsuleCastNonAlloc(feet, head, radius, direction, hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.CapsuleCastAll(feet, head, radius, direction, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform))
                    continue;
                // The capsule can still overlap the floor edge after stepping onto the lower terrain.
                if (m_ExitingHome && hit.distance <= .001f && hit.collider.name == "Walkable Floor" &&
                    hit.collider.bounds.max.y - transform.position.y <= FallbackMaxGroundStep)
                    continue;
                // Terrain is handled separately by the ground-height probe.
                if (hit.collider is TerrainCollider) continue;
                if (hit.collider is MeshCollider && hit.collider.gameObject.name.Contains("Mars"))
                    continue;
                return true;
            }
            return false;
        }

        internal bool FireFromPickup(Actor target, bool faceTarget = true)
        {
            if (!target || !m_CompanionWeapon || !m_CompanionWeapon.WeaponMuzzle) return false;
            var aim = target.AimPoint ? target.AimPoint.position : target.transform.position + Vector3.up;
            var origin = m_CompanionWeapon.WeaponMuzzle.position;
            var offset = aim - origin;
            foreach (var hit in Physics.RaycastAll(origin, offset.normalized, offset.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(target.transform)) return false;
            return AimAndFire(target, faceTarget);
        }

        bool AimAndFire(Actor target, bool faceTarget = true)
        {
            if (target == null || m_CompanionWeapon == null || m_CompanionWeapon.WeaponMuzzle == null)
                return false;

            Vector3 aim = target.AimPoint != null
                ? target.AimPoint.position
                : target.transform.position + Vector3.up;
            Vector3 direction = aim - m_CompanionWeapon.WeaponMuzzle.position;
            if (direction.sqrMagnitude < 0.001f) return false;

            Vector3 flatDirection = Vector3.ProjectOnPlane(aim - transform.position, Vector3.up);
            if (faceTarget && flatDirection.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(flatDirection.normalized), Time.deltaTime * 8f);
                if (Vector3.Angle(transform.forward, flatDirection) > 30f)
                {
                    ResetWeaponGrip();
                    return false;
                }
            }

            if (faceTarget)
                PoseWeaponGrip(aim - m_CompanionWeapon.WeaponMuzzle.position, Vector3.up);
            direction = aim - m_CompanionWeapon.WeaponMuzzle.position;
            if (direction.sqrMagnitude < .001f) return false;
            AlignWeaponGrip(direction.normalized, Vector3.up);

            Vector3 muzzleToTarget = aim - m_CompanionWeapon.WeaponMuzzle.position;
            if (muzzleToTarget.sqrMagnitude < 0.001f) return false;
            float muzzleAngle = Vector3.Angle(m_CompanionWeapon.WeaponMuzzle.forward, muzzleToTarget);
            if (muzzleAngle > MaximumFireAngle)
            {
                if (DebugCompanionShots && Time.time >= m_NextShotDebugTime)
                {
                    Debug.Log($"Companion aligning muzzle: error={muzzleAngle:F1} degrees, ammo={m_CompanionWeapon.GetCurrentAmmo()}", this);
                    m_NextShotDebugTime = Time.time + 1f;
                }
                return false;
            }

            bool fired = false;
            switch (m_CompanionWeapon.ShootType)
            {
                case WeaponShootType.Burst:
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

            if (DebugCompanionShots && fired && Time.time >= m_NextShotDebugTime)
            {
                Vector3 origin = m_CompanionWeapon.WeaponMuzzle.position;
                Vector3 shotDirection = m_CompanionWeapon.WeaponMuzzle.forward;
                RaycastHit[] shotHits = Physics.RaycastAll(origin, shotDirection, WeaponRange,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
                System.Array.Sort(shotHits, (a, b) => a.distance.CompareTo(b.distance));
                string firstHit = "none";
                foreach (RaycastHit hit in shotHits)
                {
                    if (hit.collider.transform.IsChildOf(transform)) continue;
                    Transform hitTransform = hit.collider.transform;
                    string hierarchyPath = hitTransform.name;
                    for (Transform parent = hitTransform.parent; parent != null; parent = parent.parent)
                        hierarchyPath = parent.name + "/" + hierarchyPath;

                    Actor hitActor = hit.collider.GetComponentInParent<Actor>();
                    Damageable directDamageable = hit.collider.GetComponent<Damageable>();
                    Damageable parentDamageable = hit.collider.GetComponentInParent<Damageable>();
                    firstHit = hierarchyPath + " (" + hit.distance.ToString("F1") + "m)" +
                        ", actor=" + (hitActor != null ? hitActor.name : "none") +
                        ", directDamageable=" + (directDamageable != null) +
                        ", parentDamageable=" + (parentDamageable != null) +
                        ", trigger=" + hit.collider.isTrigger;
                    break;
                }

                Debug.Log($"Companion fired: ammo={m_CompanionWeapon.GetCurrentAmmo()}, " +
                    $"muzzleAngle={muzzleAngle:F1} degrees, target={target.name}, " +
                    $"firstRayHit={firstHit}, muzzle={origin}, direction={shotDirection}", this);
                Debug.DrawRay(origin, shotDirection * WeaponRange, Color.green, 1f);
                m_NextShotDebugTime = Time.time + 1f;
            }

            return fired;
        }

        // Animation Events in Walk_N and Run_N are sent to the Animator's GameObject.
        public void OnFootstep()
        {
            // Intentionally empty until companion footstep audio is assigned.
        }

        internal bool PlaySuiteLine(AudioClip clip)
        {
            if (!clip || !m_Voice) return false;
            m_Voice.Stop();
            m_Voice.volume = VoiceVolume;
            m_Voice.PlayOneShot(clip);
            if (!m_LipSync) m_LipSync = GetComponent<CompanionAudioLipSync>();
            if (m_LipSync) m_LipSync.NotifyVoiceStarted(m_Voice, clip);
            return true;
        }

        void PlayRandom(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || m_Voice == null || m_Voice.isPlaying) return;
            AudioClip clip = null;
            int eligible = 0;
            foreach (var candidate in clips)
                if (candidate && !MaximeVoice.IsBlockedCallout(candidate.name) && Random.Range(0, ++eligible) == 0)
                    clip = candidate;
            if (clip != null)
            {
                m_Voice.volume = VoiceVolume;
                m_Voice.PlayOneShot(clip);
                if (!m_LipSync) m_LipSync = GetComponent<CompanionAudioLipSync>();
                if (m_LipSync) m_LipSync.NotifyVoiceStarted(m_Voice, clip);
            }
        }

        void OnDestroy()
        {
            if (m_Health) m_Health.OnDamaged -= RecordCoverThreat;
            if (m_CompanionWeapon != null)
                m_CompanionWeapon.OnShootProcessed -= PlayCompanionGunshot;
            if (m_ActorsManager != null && m_ActorsManager.Actors.Contains(m_Actor))
                m_ActorsManager.Actors.Remove(m_Actor);
        }
    }
}
