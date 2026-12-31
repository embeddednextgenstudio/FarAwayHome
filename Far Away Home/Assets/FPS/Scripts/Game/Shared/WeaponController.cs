using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Unity.FPS.Game
{
    public enum WeaponShootType
    {
        Manual,
        Automatic,
        Charge,
        Burst,
    }

    [Serializable]
    public struct CrosshairData
    {
        [Tooltip("The image that will be used for this weapon's crosshair")]
        public Sprite CrosshairSprite;

        [Tooltip("The size of the crosshair image")]
        public int CrosshairSize;

        [Tooltip("The color of the crosshair image")]
        public Color CrosshairColor;
    }

    [RequireComponent(typeof(AudioSource))]
    public class WeaponController : MonoBehaviour
    {
        [Header("Information")] [Tooltip("The name that will be displayed in the UI for this weapon")]
        public string WeaponName;

        public bool UsesCleanPresentation;

        [Tooltip("The image that will be displayed in the UI for this weapon")]
        public Sprite WeaponIcon;

        [Tooltip("Default data for the crosshair")]
        public CrosshairData CrosshairDataDefault;

        [Tooltip("Data for the crosshair when targeting an enemy")]
        public CrosshairData CrosshairDataTargetInSight;

        [Header("Internal References")]
        [Tooltip("The root object for the weapon, this is what will be deactivated when the weapon isn't active")]
        public GameObject WeaponRoot;

        [Tooltip("Tip of the weapon, where the projectiles are shot")]
        public Transform WeaponMuzzle;

        [Header("Shoot Parameters")] [Tooltip("The type of weapon wil affect how it shoots")]
        public WeaponShootType ShootType;

        [Tooltip("The projectile prefab")] public ProjectileBase ProjectilePrefab;

        [Tooltip("Minimum duration between two shots")]
        public float DelayBetweenShots = 0.5f;

        [Min(2)] public int BurstSize = 3;
        [Min(0.01f)] public float BurstShotInterval = 0.065f;

        [Tooltip("Angle for the cone in which the bullets will be shot randomly (0 means no spread at all)")]
        public float BulletSpreadAngle = 0f;

        [Tooltip("Amount of bullets per shot")]
        public int BulletsPerShot = 1;

        [Tooltip("Force that will push back the weapon after each shot")] [Range(0f, 2f)]
        public float RecoilForce = 1;

        [Tooltip("Ratio of the default FOV that this weapon applies while aiming")] [Range(0f, 1f)]
        public float AimZoomRatio = 1f;

        [Tooltip("Translation to apply to weapon arm when aiming with this weapon")]
        public Vector3 AimOffset;

        [Header("Ammo Parameters")]
        [Tooltip("Should the player manually reload")]
        public bool AutomaticReload = true;
        [Min(0f)] public float ManualReloadDuration = 1.4f;
        [Min(0f)] public float EnergyReloadDuration;
        public AudioClip ReloadSfx;
        public AudioClip[] ShotVariations;
        [System.NonSerialized] public AudioClip ShotLayer;
        [Tooltip("Has physical clip on the weapon and ammo shells are ejected when firing")]
        public bool HasPhysicalBullets = false;
        [Tooltip("Number of bullets in a clip")]
        public int ClipSize = 30;
        [Tooltip("Bullet Shell Casing")]
        public GameObject ShellCasing;
        [Tooltip("Weapon Ejection Port for physical ammo")]
        public Transform EjectionPort;
        [Tooltip("Force applied on the shell")]
        [Range(0.0f, 5.0f)] public float ShellCasingEjectionForce = 2.0f;
        [Tooltip("Maximum number of shell that can be spawned before reuse")]
        [Range(1, 30)] public int ShellPoolSize = 1;
        [Tooltip("Amount of ammo reloaded per second")]
        public float AmmoReloadRate = 1f;

        [Tooltip("Delay after the last shot before starting to reload")]
        public float AmmoReloadDelay = 2f;

        [Tooltip("Maximum amount of ammo in the gun")]
        public int MaxAmmo = 8;

        [Header("Charging parameters (charging weapons only)")]
        [Tooltip("Trigger a shot when maximum charge is reached")]
        public bool AutomaticReleaseOnCharged;

        [Tooltip("Duration to reach maximum charge")]
        public float MaxChargeDuration = 2f;

        [Tooltip("Initial ammo used when starting to charge")]
        public float AmmoUsedOnStartCharge = 1f;

        [Tooltip("Additional ammo used when charge reaches its maximum")]
        public float AmmoUsageRateWhileCharging = 1f;

        [Header("Audio & Visual")] 
        [Tooltip("Optional weapon animator for OnShoot animations")]
        public Animator WeaponAnimator;

        [Tooltip("Prefab of the muzzle flash")]
        public GameObject MuzzleFlashPrefab;

        [Tooltip("Unparent the muzzle flash instance on spawn")]
        public bool UnparentMuzzleFlash;

        [Tooltip("sound played when shooting")]
        public AudioClip ShootSfx;

        [Tooltip("Sound played when changing to this weapon")]
        public AudioClip ChangeWeaponSfx;

        [Tooltip("Continuous Shooting Sound")] public bool UseContinuousShootSound = false;
        public AudioClip ContinuousShootStartSfx;
        public AudioClip ContinuousShootLoopSfx;
        public AudioClip ContinuousShootEndSfx;
        AudioSource m_ContinuousShootAudioSource = null;
        bool m_WantsToShoot = false;

        public UnityAction OnShoot;
        public event Action OnShootProcessed;
        public event Action<ShotResult> OnInstantShotResolved;
        [SerializeField] bool DrawShotDebug;
        public float LastConfirmedHitAt { get; private set; } = Mathf.NegativeInfinity;
        public float SpreadMultiplier { get; set; } = 1f;

        int m_CarriedPhysicalBullets;
        float m_CurrentAmmo;
        int m_BurstShotsRemaining;
        float m_NextBurstShotAt;
        float m_ReloadCompleteAt;
        float m_ReloadStartedAt;
        int m_ShotVariationIndex;
        float m_BufferedShotUntil = Mathf.NegativeInfinity;
        float m_NextAutomaticShotAt = Mathf.NegativeInfinity;
        float m_LastTimeShot = Mathf.NegativeInfinity;
        public float LastChargeTriggerTimestamp { get; private set; }
        Vector3 m_LastMuzzlePosition;

        public GameObject Owner { get; set; }
        public GameObject SourcePrefab { get; set; }
        public bool IsCharging { get; private set; }
        public bool IsBurstInProgress => m_BurstShotsRemaining > 0;
        public float CurrentAmmoRatio => MaxAmmo > 0 ? m_CurrentAmmo / MaxAmmo : 0f;
        public bool IsWeaponActive { get; private set; }
        public bool IsCooling { get; private set; }
        public float CurrentCharge { get; private set; }
        public Vector3 MuzzleWorldVelocity { get; private set; }

        public float GetAmmoNeededToShoot() =>
            (ShootType != WeaponShootType.Charge ? 1f : Mathf.Max(1f, AmmoUsedOnStartCharge)) /
            Mathf.Max(1, MaxAmmo);

        public int GetCarriedPhysicalBullets() => m_CarriedPhysicalBullets;
        public float SavedAmmo => m_CurrentAmmo;
        public int SavedReserve => m_CarriedPhysicalBullets;
        public void RestoreAmmo(float ammo, int reserve)
        {
            m_CurrentAmmo = Mathf.Clamp(ammo, 0f, MaxAmmo);
            m_CarriedPhysicalBullets = Mathf.Max(0, reserve);
        }

        public int GetCurrentAmmo() => Mathf.FloorToInt(m_CurrentAmmo);

        AudioSource m_ShootAudioSource;

        public bool IsReloading { get; private set; }
        public bool SupportsReload => !AutomaticReload || EnergyReloadDuration > 0f;
        public float ReloadProgress => IsReloading ? Mathf.InverseLerp(m_ReloadStartedAt, m_ReloadCompleteAt, Time.time) : 0f;

        const string k_AnimAttackParameter = "Attack";

        private Queue<Rigidbody> m_PhysicalAmmoPool;

        public static event Action<WeaponController> Activated;
        void OnEnable() => Activated?.Invoke(this);

        void Awake()
        {
            m_CurrentAmmo = MaxAmmo;
            m_CarriedPhysicalBullets = HasPhysicalBullets ? ClipSize : 0;
            m_LastMuzzlePosition = WeaponMuzzle.position;

            m_ShootAudioSource = GetComponent<AudioSource>();
            DebugUtility.HandleErrorIfNullGetComponent<AudioSource, WeaponController>(m_ShootAudioSource, this,
                gameObject);

            if (UseContinuousShootSound)
            {
                m_ContinuousShootAudioSource = gameObject.AddComponent<AudioSource>();
                m_ContinuousShootAudioSource.playOnAwake = false;
                m_ContinuousShootAudioSource.clip = ContinuousShootLoopSfx;
                m_ContinuousShootAudioSource.outputAudioMixerGroup =
                    AudioUtility.GetAudioGroup(AudioUtility.AudioGroups.WeaponShoot);
                m_ContinuousShootAudioSource.loop = true;
            }

            if (HasPhysicalBullets && EjectionPort && ShellCasing && ShellCasing.GetComponent<Rigidbody>() && ShellPoolSize > 0)
            {
                m_PhysicalAmmoPool = new Queue<Rigidbody>(ShellPoolSize);

                for (int i = 0; i < ShellPoolSize; i++)
                {
                    GameObject shell = Instantiate(ShellCasing, transform);
                    shell.SetActive(false);
                    m_PhysicalAmmoPool.Enqueue(shell.GetComponent<Rigidbody>());
                }
            }
        }

        public void AddCarriablePhysicalBullets(int count)
        {
            if (count > 0)
                m_CarriedPhysicalBullets = (int)Math.Min(int.MaxValue, (long)m_CarriedPhysicalBullets + count);
        }

        void ShootShell()
        {
            Rigidbody nextShell = m_PhysicalAmmoPool.Dequeue();

            nextShell.transform.position = EjectionPort.transform.position;
            nextShell.transform.rotation = EjectionPort.transform.rotation;
            nextShell.gameObject.SetActive(true);
            nextShell.linearVelocity = Vector3.zero;
            nextShell.angularVelocity = Vector3.zero;
            nextShell.collisionDetectionMode = CollisionDetectionMode.Continuous;
            nextShell.AddForce(nextShell.transform.up * ShellCasingEjectionForce, ForceMode.Impulse);

            m_PhysicalAmmoPool.Enqueue(nextShell);
        }

        void PlaySFX(AudioClip sfx) => AudioUtility.CreateSFX(sfx, transform.position, AudioUtility.AudioGroups.WeaponShoot, 0.0f);


        void Reload()
        {
            if (!IsReloading)
                return;

            if (AutomaticReload) m_CurrentAmmo = MaxAmmo;
            else
            {
                int loaded = Mathf.Min(m_CarriedPhysicalBullets, Mathf.Max(0, MaxAmmo - Mathf.CeilToInt(m_CurrentAmmo)));
                m_CurrentAmmo += loaded;
                m_CarriedPhysicalBullets -= loaded;
            }
            IsReloading = false;
        }

        public void StartReloadAnimation()
        {
            if (!SupportsReload || IsReloading || IsCharging || (!AutomaticReload && m_CarriedPhysicalBullets <= 0) ||
                m_CurrentAmmo >= MaxAmmo)
                return;

            CancelFiring();
            IsReloading = true;
            m_ReloadStartedAt = Time.time;
            m_ReloadCompleteAt = m_ReloadStartedAt + (AutomaticReload ? EnergyReloadDuration : ManualReloadDuration);
            if (ReloadSfx && m_ShootAudioSource) m_ShootAudioSource.PlayOneShot(ReloadSfx, .72f);
            Animator animator = WeaponAnimator ? WeaponAnimator : GetComponent<Animator>();
            if (!animator || !animator.isActiveAndEnabled || !animator.runtimeAnimatorController)
                return;

            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Trigger && parameter.name == "Reload")
                {
                    animator.SetTrigger(parameter.nameHash);
                    break;
                }
            }
        }

        public void CancelFiring()
        {
            m_WantsToShoot = false;
            m_BufferedShotUntil = Mathf.NegativeInfinity;
            m_BurstShotsRemaining = 0;
            IsCharging = false;
            CurrentCharge = 0f;
            if (m_ContinuousShootAudioSource && m_ContinuousShootAudioSource.isPlaying)
                m_ContinuousShootAudioSource.Stop();
        }

        public void InterruptUse()
        {
            CancelFiring();
            IsReloading = false;
        }

        void OnDisable() => InterruptUse();

        void Update()
        {
            if (IsReloading && Time.time >= m_ReloadCompleteAt)
                Reload();

            UpdateAmmo();
            UpdateCharge();
            UpdateContinuousShootSound();

            if (Time.deltaTime > 0)
            {
                MuzzleWorldVelocity = (WeaponMuzzle.position - m_LastMuzzlePosition) / Time.deltaTime;
                m_LastMuzzlePosition = WeaponMuzzle.position;
            }
        }

        void UpdateAmmo()
        {
            if (AutomaticReload && !IsReloading && m_LastTimeShot + AmmoReloadDelay < Time.time && m_CurrentAmmo < MaxAmmo && !IsCharging)
            {
                // reloads weapon over time
                float previousAmmo = m_CurrentAmmo;
                m_CurrentAmmo += AmmoReloadRate * Time.deltaTime;
                if (MaxAmmo == 1 && IsWeaponActive && previousAmmo < 1f && m_CurrentAmmo >= 1f && ReloadSfx)
                    m_ShootAudioSource.PlayOneShot(ReloadSfx, .52f);

                // limits ammo to max value
                m_CurrentAmmo = Mathf.Clamp(m_CurrentAmmo, 0, MaxAmmo);

                IsCooling = true;
            }
            else
            {
                IsCooling = false;
            }

        }

        void UpdateCharge()
        {
            if (IsCharging)
            {
                if (CurrentCharge < 1f)
                {
                    float chargeLeft = 1f - CurrentCharge;

                    // Calculate how much charge ratio to add this frame
                    float chargeAdded = 0f;
                    if (MaxChargeDuration <= 0f)
                    {
                        chargeAdded = chargeLeft;
                    }
                    else
                    {
                        chargeAdded = (1f / MaxChargeDuration) * Time.deltaTime;
                    }

                    chargeAdded = Mathf.Clamp(chargeAdded, 0f, chargeLeft);

                    if (AmmoUsageRateWhileCharging > 0f)
                        chargeAdded = Mathf.Min(chargeAdded, m_CurrentAmmo / AmmoUsageRateWhileCharging);

                    // See if we can actually add this charge
                    float ammoThisChargeWouldRequire = chargeAdded * AmmoUsageRateWhileCharging;
                    if (ammoThisChargeWouldRequire <= m_CurrentAmmo)
                    {
                        // Use ammo based on charge added
                        UseAmmo(ammoThisChargeWouldRequire);

                        // set current charge ratio
                        CurrentCharge = Mathf.Clamp01(CurrentCharge + chargeAdded);
                    }
                }
            }
        }

        void UpdateContinuousShootSound()
        {
            if (UseContinuousShootSound)
            {
                if (m_WantsToShoot && Time.time <= m_LastTimeShot + Mathf.Max(.065f, DelayBetweenShots * 1.65f))
                {
                    if (!m_ContinuousShootAudioSource.isPlaying)
                    {
                        if (ShootSfx) m_ShootAudioSource.PlayOneShot(ShootSfx);
                        if (ContinuousShootStartSfx) m_ShootAudioSource.PlayOneShot(ContinuousShootStartSfx);
                        m_ContinuousShootAudioSource.Play();
                    }
                }
                else if (m_ContinuousShootAudioSource.isPlaying)
                {
                    if (ContinuousShootEndSfx) m_ShootAudioSource.PlayOneShot(ContinuousShootEndSfx);
                    m_ContinuousShootAudioSource.Stop();
                }
            }
        }

        public void ShowWeapon(bool show)
        {
            if (!show)
                InterruptUse();
            else
            {
                m_LastMuzzlePosition = WeaponMuzzle.position;
                MuzzleWorldVelocity = Vector3.zero;
            }

            WeaponRoot.SetActive(show);

            if (show && ChangeWeaponSfx && m_ShootAudioSource && m_ShootAudioSource.isActiveAndEnabled)
            {
                m_ShootAudioSource.PlayOneShot(ChangeWeaponSfx);
            }

            IsWeaponActive = show;
        }

        public void UseAmmo(float amount)
        {
            m_CurrentAmmo = Mathf.Clamp(m_CurrentAmmo - amount, 0f, MaxAmmo);
            m_LastTimeShot = Time.time;
        }

        public bool HandleShootInputs(bool inputDown, bool inputHeld, bool inputUp)
        {
            if (IsReloading)
            {
                if (!AutomaticReload || !inputDown || m_CurrentAmmo < 1f) return false;
                IsReloading = false;
            }

            bool wasFiring = m_WantsToShoot;
            m_WantsToShoot = inputDown || inputHeld;
            if (ShootType == WeaponShootType.Burst)
                return UpdateBurst(inputDown);

            switch (ShootType)
            {
                case WeaponShootType.Manual:
                    if (UsesCleanPresentation)
                    {
                        if (inputDown) m_BufferedShotUntil = Time.time + .12f;
                        if (Time.time <= m_BufferedShotUntil && TryShoot())
                        {
                            m_BufferedShotUntil = Mathf.NegativeInfinity;
                            return true;
                        }
                        return false;
                    }
                    if (inputDown)
                    {
                        return TryShoot();
                    }

                    return false;

                case WeaponShootType.Automatic:
                    if (!m_WantsToShoot)
                        return false;

                    float now = Time.time;
                    if (!wasFiring)
                        m_NextAutomaticShotAt = Mathf.Max(now, m_LastTimeShot + DelayBetweenShots);
                    if (m_CurrentAmmo < 1f || now < m_NextAutomaticShotAt)
                        return false;

                    // Keep the cadence across frames and discard time lost to long stalls.
                    float interval = Mathf.Max(0f, DelayBetweenShots);
                    float shotTime = now - m_NextAutomaticShotAt < interval ? m_NextAutomaticShotAt : now;
                    m_NextAutomaticShotAt = shotTime + interval;
                    UseAmmo(1f);
                    HandleShoot();
                    return true;

                case WeaponShootType.Charge:
                    if (inputHeld)
                    {
                        TryBeginCharge();
                    }

                    // Check if we released charge or if the weapon shoot autmatically when it's fully charged
                    if (inputUp || (AutomaticReleaseOnCharged && CurrentCharge >= 1f))
                    {
                        return TryReleaseCharge();
                    }

                    return false;

                default:
                    return false;
            }
        }

        bool UpdateBurst(bool inputDown)
        {
            if (m_BurstShotsRemaining == 0)
            {
                if (!inputDown || !TryShoot())
                    return false;

                m_BurstShotsRemaining = Mathf.Min(Mathf.Max(0, BurstSize - 1), GetCurrentAmmo());
                m_NextBurstShotAt = Time.time + BurstShotInterval;
                return true;
            }

            if (Time.time < m_NextBurstShotAt)
                return false;

            if (m_CurrentAmmo < 1f)
            {
                m_BurstShotsRemaining = 0;
                return false;
            }

            m_BurstShotsRemaining--;
            m_NextBurstShotAt = Mathf.Max(m_NextBurstShotAt + BurstShotInterval, Time.time);
            UseAmmo(1f);
            HandleShoot();
            return true;
        }

        bool TryShoot()
        {
            if (m_CurrentAmmo >= 1f
                && m_LastTimeShot + DelayBetweenShots <= Time.time)
            {
                UseAmmo(1f);
                HandleShoot();

                return true;
            }

            return false;
        }

        bool TryBeginCharge()
        {
            if (!IsCharging
                && m_CurrentAmmo >= AmmoUsedOnStartCharge
                && Mathf.FloorToInt((m_CurrentAmmo - AmmoUsedOnStartCharge) * BulletsPerShot) > 0
                && m_LastTimeShot + DelayBetweenShots <= Time.time)
            {
                UseAmmo(AmmoUsedOnStartCharge);

                LastChargeTriggerTimestamp = Time.time;
                IsCharging = true;

                return true;
            }

            return false;
        }

        bool TryReleaseCharge()
        {
            if (IsCharging)
            {
                bool hasCharge = CurrentCharge > 0f;
                if (hasCharge)
                    HandleShoot();

                CurrentCharge = 0f;
                IsCharging = false;

                return hasCharge;
            }

            return false;
        }

        void HandleShoot()
        {
            int bulletsPerShotFinal = ShootType == WeaponShootType.Charge
                ? Mathf.CeilToInt(CurrentCharge * BulletsPerShot)
                : BulletsPerShot;

            // spawn all bullets with random direction
            for (int i = 0; i < bulletsPerShotFinal; i++)
            {
                Vector3 shotDirection = GetShotDirectionWithinSpread(WeaponMuzzle);
                if (ProjectilePrefab.TryResolveInstantShot(this, shotDirection, out ShotResult result))
                {
                    if (result.HealthDamage > 0f) LastConfirmedHitAt = Time.time;
                    OnInstantShotResolved?.Invoke(result);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    if (DrawShotDebug) Debug.DrawLine(result.Origin, result.End, result.Collider ? Color.yellow : Color.cyan, .3f);
#endif
                    continue;
                }
                ProjectileBase newProjectile = Instantiate(ProjectilePrefab, WeaponMuzzle.position,
                    Quaternion.LookRotation(shotDirection));
                newProjectile.Shoot(this);
            }

            // muzzle flash
            if (MuzzleFlashPrefab != null)
            {
                GameObject muzzleFlashInstance = Instantiate(MuzzleFlashPrefab, WeaponMuzzle.position,
                    WeaponMuzzle.rotation, WeaponMuzzle.transform);
                // Unparent the muzzleFlashInstance
                if (UnparentMuzzleFlash)
                {
                    muzzleFlashInstance.transform.SetParent(null);
                }

                Destroy(muzzleFlashInstance, 2f);
            }

            if (m_PhysicalAmmoPool != null)
                ShootShell();

            m_LastTimeShot = Time.time;

            // play shoot SFX
            if (!UseContinuousShootSound)
            {
                var report = ShootSfx;
                if (ShotVariations != null && ShotVariations.Length > 0)
                    report = ShotVariations[m_ShotVariationIndex++ % ShotVariations.Length] ?? report;
                if (report)
                {
                    if (ShotLayer && ShotLayer != report)
                        m_ShootAudioSource.PlayOneShot(ShotLayer, UsesCleanPresentation ? .23f : .44f);
                    float volume = ShotVariations?.Length > 0 ? .76f : .92f;
                    if (UsesCleanPresentation && report.length > .75f && DelayBetweenShots < .16f)
                        volume *= .78f;
                    m_ShootAudioSource.PlayOneShot(report, volume);
                }
            }

            // Trigger attack animation if there is any
            if (WeaponAnimator)
            {
                WeaponAnimator.SetTrigger(k_AnimAttackParameter);
            }

            OnShoot?.Invoke();
            OnShootProcessed?.Invoke();
        }

        public Vector3 GetShotDirectionWithinSpread(Transform shootTransform)
        {
            float angle = Mathf.Clamp(BulletSpreadAngle * Mathf.Max(0f, SpreadMultiplier), 0f, 85f);
            if (angle <= 0f) return shootTransform.forward;
            Vector2 sample = UnityEngine.Random.insideUnitCircle * Mathf.Tan(angle * Mathf.Deg2Rad);
            return shootTransform.rotation * new Vector3(sample.x, sample.y, 1f).normalized;
        }
    }
}
