using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.Events;

namespace Unity.FPS.Gameplay
{
    [RequireComponent(typeof(PlayerInputHandler))]
    public class PlayerWeaponsManager : MonoBehaviour
    {
        public enum WeaponSwitchState
        {
            Up,
            Down,
            PutDownPrevious,
            PutUpNew,
        }

        [Tooltip("List of weapon the player will start with")]
        public List<WeaponController> StartingWeapons = new List<WeaponController>();

        [Header("References")] [Tooltip("Secondary camera used to avoid seeing weapon go throw geometries")]
        public Camera WeaponCamera;

        [Tooltip("Parent transform where all weapon will be added in the hierarchy")]
        public Transform WeaponParentSocket;

        [Tooltip("Position for weapons when active but not actively aiming")]
        public Transform DefaultWeaponPosition;

        [Tooltip("Position for weapons when aiming")]
        public Transform AimingWeaponPosition;

        [Tooltip("Position for innactive weapons")]
        public Transform DownWeaponPosition;

        [Header("Weapon Bob")]
        [Tooltip("Frequency at which the weapon will move around in the screen when the player is in movement")]
        public float BobFrequency = 10f;

        [Tooltip("How fast the weapon bob is applied, the bigger value the fastest")]
        public float BobSharpness = 10f;

        [Tooltip("Distance the weapon bobs when not aiming")]
        public float DefaultBobAmount = 0.05f;

        [Tooltip("Distance the weapon bobs when aiming")]
        public float AimingBobAmount = 0.02f;

        [Header("Weapon Recoil")]
        [Tooltip("This will affect how fast the recoil moves the weapon, the bigger the value, the fastest")]
        public float RecoilSharpness = 50f;

        [Tooltip("Maximum distance the recoil can affect the weapon")]
        public float MaxRecoilDistance = 0.5f;

        [Tooltip("How fast the weapon goes back to it's original position after the recoil is finished")]
        public float RecoilRestitutionSharpness = 10f;

        [Header("Misc")] [Tooltip("Speed at which the aiming animatoin is played")]
        public float AimingAnimationSpeed = 10f;

        [Tooltip("Field of view when not aiming")]
        public float DefaultFov = 60f;

        [Tooltip("Portion of the regular FOV to apply to the weapon camera")]
        public float WeaponFovMultiplier = 1f;

        [Tooltip("Delay before switching weapon a second time, to avoid recieving multiple inputs from mouse wheel")]
        public float WeaponSwitchDelay = 1f;

        [Tooltip("Layer to set FPS weapon gameObjects to")]
        public LayerMask FpsWeaponLayer;

        const float BashWindup = .08f;
        const float BashImpact = .18f;
        const float BashDuration = .44f;
        const float BashRange = 2.45f;
        const float BashFacingDot = .45f;
        const float BashDamage = 50f;
        float m_BashStartedAt = float.NegativeInfinity;
        WeaponController m_BashingWeapon;
        bool m_BashImpactPending, m_BashPoseApplied;
        Quaternion m_BashRestRotation;

        public bool IsAiming { get; private set; }
        public float LastBashHitAt { get; private set; } = float.NegativeInfinity;
        public float LastFiredAt { get; private set; } = float.NegativeInfinity;
        public WeaponSwitchState CurrentSwitchState => m_WeaponSwitchState;
        public bool IsPointingAtEnemy { get; private set; }
        public int ActiveWeaponIndex { get; private set; }

        public UnityAction<WeaponController> OnSwitchedToWeapon;
        public UnityAction<WeaponController, int> OnAddedWeapon;
        public UnityAction<WeaponController, int> OnRemovedWeapon;

        WeaponController[] m_WeaponSlots = new WeaponController[9]; // 9 available weapon slots
        PlayerInputHandler m_InputHandler;
        PlayerCharacterController m_PlayerCharacterController;
        float m_WeaponBobFactor;
        Vector3 m_LastCharacterPosition;
        Vector3 m_WeaponMainLocalPosition;
        Vector3 m_WeaponBobLocalPosition;
        Vector3 m_WeaponRecoilLocalPosition;
        Vector3 m_AccumulatedRecoil;
        float m_TimeStartedWeaponSwitch;
        WeaponSwitchState m_WeaponSwitchState;
        int m_WeaponSwitchNewWeaponIndex;
        int m_QueuedWeaponIndex = -1;
        float m_DrawFireBufferedUntil = float.NegativeInfinity;
        float m_HandlingRoll, m_RecoilPitch, m_KickRoll, m_Impulse;
        WeaponController instrumented;
        Transform slide;
        readonly Transform[] gauge = new Transform[6];
        int shotSequence;

        void UpdateReceiver(WeaponController gun)
        {
            if (!gun) return;
            if (instrumented!=gun)
            {
                instrumented=gun;
                slide=null;
                System.Array.Clear(gauge,0,gauge.Length);
                foreach(var part in gun.GetComponentsInChildren<Transform>(true))
                {
                    if (part.name!="Induction slide") continue;
                    slide=part;
                    for(int i=0;i<gauge.Length;i++) gauge[i]=part.parent.Find("Charge "+i);
                    break;
                }
            }
            if (!slide) return;
            float age=Time.time-LastFiredAt;
            float stroke=age<.18f ? Mathf.Sin(Mathf.PI*Mathf.Sqrt(age/.18f)) : 0f;
            slide.localPosition=new Vector3(0,.058f,-.154f-stroke*.038f*m_Impulse);
            int bars=Mathf.CeilToInt(Mathf.Clamp01(gun.CurrentAmmoRatio)*6);
            for(int i=0;i<gauge.Length;i++)
                if (gauge[i] && gauge[i].gameObject.activeSelf!=(i<bars)) gauge[i].gameObject.SetActive(i<bars);
        }
        Quaternion m_WeaponRestRotation;

        void Start()
        {
            ActiveWeaponIndex = -1;
            m_WeaponSwitchState = WeaponSwitchState.Down;

            m_InputHandler = GetComponent<PlayerInputHandler>();
            DebugUtility.HandleErrorIfNullGetComponent<PlayerInputHandler, PlayerWeaponsManager>(m_InputHandler, this,
                gameObject);

            m_PlayerCharacterController = GetComponent<PlayerCharacterController>();
            DebugUtility.HandleErrorIfNullGetComponent<PlayerCharacterController, PlayerWeaponsManager>(
                m_PlayerCharacterController, this, gameObject);

            m_WeaponRestRotation = WeaponParentSocket.localRotation;
            SetFov(DefaultFov);

            OnSwitchedToWeapon += OnWeaponSwitched;

            var catalog = FarAwayHome.Gameplay.CityWeaponCatalog.Current;
            if (catalog) WeaponSwitchDelay = Mathf.Min(WeaponSwitchDelay, .145f);
            if (catalog && StartingWeapons.Exists(weapon => weapon))
            {
                AddWeapon(catalog.StartingSidearm);
            }
            else
                foreach (var weapon in StartingWeapons)
                    AddWeapon(weapon);

            FarAwayHome.Gameplay.FAHFirstPersonSpacesuit.Attach(this);
            SwitchWeapon(true);
        }

        void Update()
        {
            WeaponController activeWeapon = GetActiveWeapon();
            if (m_PlayerCharacterController.IsDead || m_PlayerCharacterController.IsSwimming ||
                (m_PlayerCharacterController.PickupSeat && m_PlayerCharacterController.PickupSeat.parent &&
                 m_PlayerCharacterController.PickupSeat.parent.TryGetComponent<FarAwayHome.Gameplay.MeridianStadium>(out _)) ||
                !m_InputHandler.CanProcessInput() || m_InputHandler.ActivityCapturesInput ||
                FarAwayHome.Gameplay.PhotoMode.CapturesInput)
            {
                IsAiming = false;
                m_DrawFireBufferedUntil = float.NegativeInfinity;
                m_QueuedWeaponIndex = -1;
                CancelWeaponBash();
                if (activeWeapon)
                    activeWeapon.CancelFiring();
                return;
            }

            if (m_BashingWeapon)
            {
                var context = m_InputHandler.ControlContext;
                if (activeWeapon != m_BashingWeapon || m_WeaponSwitchState != WeaponSwitchState.Up ||
                    context is not (GameplayControlContext.OnFoot or GameplayControlContext.Combat))
                {
                    CancelWeaponBash();
                }
                else
                {
                    float elapsed = Time.time - m_BashStartedAt;
                    if (m_BashImpactPending && elapsed >= BashImpact)
                    {
                        m_BashImpactPending = false;
                        TryBashHit();
                    }
                    if (elapsed < BashDuration) return;
                    CancelWeaponBash();
                }
            }

            if (activeWeapon != null && m_WeaponSwitchState == WeaponSwitchState.Up)
            {
                if (m_InputHandler.GetWeaponBashInputDown())
                {
                    IsAiming = false;
                    activeWeapon.CancelFiring();
                    m_BashingWeapon = activeWeapon;
                    m_BashStartedAt = Time.time;
                    m_BashImpactPending = true;
                    return;
                }

                if (activeWeapon.SupportsReload && m_InputHandler.GetReloadButtonDown() && activeWeapon.CurrentAmmoRatio < 1f)
                {
                    IsAiming = false;
                    activeWeapon.StartReloadAnimation();
                }
                // handle aiming down sights
                IsAiming = !activeWeapon.IsReloading && m_InputHandler.GetAimInputHeld();

                Vector3 velocity = m_PlayerCharacterController.CharacterVelocity;
                float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
                float movement = Mathf.Clamp01(horizontalSpeed / Mathf.Max(0.01f, m_PlayerCharacterController.MaxSpeedOnGround));
                float stance = !m_PlayerCharacterController.IsGrounded ? 1.45f :
                    m_PlayerCharacterController.IsCrouching ? .82f : 1f;
                if (m_InputHandler.GetSprintInputHeld() && movement > .35f) stance *= 1.2f;
                activeWeapon.SpreadMultiplier = (IsAiming ? .55f : 1f) * (1f + .35f * movement) * stance;

                // handle shooting
                bool fireDown = m_InputHandler.GetFireInputDown() ||
                    (Time.time <= m_DrawFireBufferedUntil && !FarAwayHome.Gameplay.InvasionTacticalCamera.BlocksFire);
                m_DrawFireBufferedUntil = float.NegativeInfinity;
                bool hasFired = activeWeapon.HandleShootInputs(
                    fireDown,
                    m_InputHandler.GetFireInputHeld(),
                    m_InputHandler.GetFireInputReleased());

                // Handle accumulating recoil
                if (hasFired)
                {
                    LastFiredAt = Time.time;
                    FarAwayHome.Gameplay.PoliceResponder.Report(transform.position,true,true);
                    m_Impulse=FarAwayHome.Gameplay.FAHArmoryPresentation.Impulse(activeWeapon.WeaponName);
                    float kick=m_Impulse*(IsAiming ? .54f : 1f)*FarAwayHome.Gameplay.FreeRoamSession.Modifier(0,this);
                    m_PlayerCharacterController.Impulse(-.22f*kick,Mathf.Sin(shotSequence*2.4f));
                    m_KickRoll=kick*(++shotSequence%2==0 ? .98f : -.68f);
                    m_RecoilPitch=Mathf.Min(7f,m_RecoilPitch+kick*(1.55f+Mathf.Min(1.2f,activeWeapon.RecoilForce*3)));
                    float travel=activeWeapon.UsesCleanPresentation ? activeWeapon.RecoilForce*.115f : activeWeapon.RecoilForce;
                    m_AccumulatedRecoil+=Vector3.back*(kick*Mathf.Clamp(travel,.024f,.085f));
                    m_AccumulatedRecoil = Vector3.ClampMagnitude(m_AccumulatedRecoil, MaxRecoilDistance);
                }
            }

            bool changingWeapons = m_WeaponSwitchState is WeaponSwitchState.PutDownPrevious or WeaponSwitchState.PutUpNew;
            if (changingWeapons && m_InputHandler.GetFireInputDown())
                m_DrawFireBufferedUntil = Time.time + .32f;
            int directSlot = m_InputHandler.GetSelectWeaponInput() - 1;
            if (directSlot >= 0 && GetWeaponAtSlotIndex(directSlot))
            {
                if (changingWeapons) m_QueuedWeaponIndex = directSlot;
                else SwitchToWeaponIndex(directSlot);
            }
            else if ((!IsAiming || (activeWeapon && activeWeapon.UsesCleanPresentation)) && !changingWeapons)
            {
                int switchWeaponInput = m_InputHandler.GetSwitchWeaponInput();
                if (switchWeaponInput != 0)
                {
                    bool switchUp = switchWeaponInput > 0;
                    SwitchWeapon(switchUp);
                }

            }

            // Pointing at enemy handling
            IsPointingAtEnemy = false;
            if (activeWeapon)
            {
                if (Physics.Raycast(WeaponCamera.transform.position, WeaponCamera.transform.forward, out RaycastHit hit,
                    1000, -1, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.GetComponentInParent<Health>() != null)
                    {
                        IsPointingAtEnemy = true;
                    }
                }
            }
        }


        void OnDisable()
        {
            CancelWeaponBash();
        }

        void CancelWeaponBash()
        {
            m_BashingWeapon = null;
            m_BashImpactPending = false;
            if (!m_BashPoseApplied) return;
            m_BashPoseApplied = false;
            if (!WeaponParentSocket) return;
            WeaponParentSocket.SetLocalPositionAndRotation(
                m_WeaponMainLocalPosition + m_WeaponBobLocalPosition + m_WeaponRecoilLocalPosition,
                m_BashRestRotation);
        }

        void ApplyWeaponBashPose(Vector3 readyPosition)
        {
            if (!m_BashingWeapon)
            {
                CancelWeaponBash();
                var weapon = GetActiveWeapon();
                float reload = weapon && weapon.UsesCleanPresentation && weapon.IsReloading
                    ? Mathf.Sin(weapon.ReloadProgress * Mathf.PI) : 0f;
                m_HandlingRoll = Mathf.Lerp(m_HandlingRoll, reload, 1f - Mathf.Exp(-Time.deltaTime * 28f));
                WeaponParentSocket.localPosition = readyPosition + new Vector3(.045f, -.115f, -.05f) * m_HandlingRoll;
                WeaponParentSocket.localRotation = m_WeaponRestRotation *
                    Quaternion.Euler(12f * m_HandlingRoll - m_RecoilPitch, m_KickRoll*.34f, m_KickRoll-28f * m_HandlingRoll);
                return;
            }

            if (!m_BashPoseApplied)
            {
                m_BashRestRotation = WeaponParentSocket.localRotation;
                m_BashPoseApplied = true;
            }

            float elapsed = Time.time - m_BashStartedAt;
            var windupOffset = new Vector3(.13f, -.035f, -.09f);
            var strikeOffset = new Vector3(-.44f, .045f, .18f);
            var windupRotation = Quaternion.Euler(8f, 19f, 13f);
            var strikeRotation = Quaternion.Euler(-10f, -55f, -29f);
            Vector3 offset;
            Quaternion rotation;
            if (elapsed < BashWindup)
            {
                float t = Mathf.SmoothStep(0f, 1f, elapsed / BashWindup);
                offset = Vector3.Lerp(Vector3.zero, windupOffset, t);
                rotation = Quaternion.Slerp(Quaternion.identity, windupRotation, t);
            }
            else if (elapsed < BashImpact)
            {
                float t = Mathf.SmoothStep(0f, 1f, (elapsed - BashWindup) / (BashImpact - BashWindup));
                offset = Vector3.Lerp(windupOffset, strikeOffset, t);
                rotation = Quaternion.Slerp(windupRotation, strikeRotation, t);
            }
            else
            {
                float t = Mathf.SmoothStep(0f, 1f, (elapsed - BashImpact) / (BashDuration - BashImpact));
                offset = Vector3.Lerp(strikeOffset, Vector3.zero, t);
                rotation = Quaternion.Slerp(strikeRotation, Quaternion.identity, t);
            }

            WeaponParentSocket.SetLocalPositionAndRotation(readyPosition + offset, m_BashRestRotation * rotation);
        }

        void TryBashHit()
        {
            Transform view = m_PlayerCharacterController.PlayerCamera.transform;
            Vector3 origin = view.position;
            Vector3 facing = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            if (facing.sqrMagnitude < .01f) facing = transform.forward;

            var ownActor = GetComponent<Actor>();
            float bestScore = float.PositiveInfinity;
            Damageable victim = null;
            foreach (var collider in Physics.OverlapSphere(origin, BashRange, Physics.DefaultRaycastLayers,
                         QueryTriggerInteraction.Collide))
            {
                if (collider.transform.IsChildOf(transform)) continue;

                var damageable = collider.GetComponentInParent<Damageable>();
                if (!damageable || !damageable.Health || damageable.Health.CurrentHealth <= 0f) continue;

                var actor = damageable.GetComponentInParent<Actor>();
                var reactions = damageable.Health.GetComponent<FarAwayHome.Gameplay.FAHEnemyCombatReactions>();
                bool hostile = reactions ? reactions.IsHostileToPlayer :
                    actor && ownActor && actor.Affiliation != ownActor.Affiliation;
                if (!hostile) continue;

                Vector3 heading = Vector3.ProjectOnPlane(collider.bounds.center - origin, Vector3.up);
                float forward = Vector3.Dot(facing, heading.normalized);
                if (forward < BashFacingDot) continue;

                Vector3 point = collider is MeshCollider mesh && !mesh.convex
                    ? collider.bounds.ClosestPoint(origin) : collider.ClosestPoint(origin);
                float distance = Vector3.Distance(origin, point);
                float score = distance + (1f - forward);
                if (distance > BashRange || score >= bestScore || BashPathBlocked(origin, point, damageable.Health))
                    continue;

                bestScore = score;
                victim = damageable;
            }

            if (!victim) return;
            float previousHealth = victim.Health.CurrentHealth;
            var targetHealth = victim.Health;
            victim.InflictDamage(BashDamage, false, gameObject);
            if (targetHealth && targetHealth.CurrentHealth < previousHealth)
                LastBashHitAt = Time.time;
        }

        bool BashPathBlocked(Vector3 origin, Vector3 point, Health target)
        {
            Vector3 offset = point - origin;
            float distance = offset.magnitude;
            if (distance < .001f) return false;

            foreach (var hit in Physics.RaycastAll(origin, offset / distance, distance,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(target.transform))
                    return true;
            }

            return false;
        }

        // Update various animated features in LateUpdate because it needs to override the animated arm position
        void LateUpdate()
        {
            if (FarAwayHome.Gameplay.PhotoMode.CapturesInput) return;


            UpdateWeaponAiming();
            UpdateWeaponBob();
            if (!m_PlayerCharacterController.ImpactHold) UpdateWeaponRecoil();
            UpdateReceiver(GetActiveWeapon());
            m_KickRoll*=Mathf.Exp(-Time.deltaTime*14f);
            if (!m_PlayerCharacterController.ImpactHold && Time.time-LastFiredAt>.035f) m_RecoilPitch *= Mathf.Exp(-Time.deltaTime * 15f);
            UpdateWeaponSwitching();

            ApplyWeaponBashPose(m_WeaponMainLocalPosition + m_WeaponBobLocalPosition + m_WeaponRecoilLocalPosition);
        }

        // Sets the FOV of the main camera and the weapon camera simultaneously
        public void SetFov(float fov)
        {
            if (!FarAwayHome.Gameplay.DialogueCloseUp.OwnsView(m_PlayerCharacterController.PlayerCamera))
                m_PlayerCharacterController.PlayerCamera.fieldOfView = fov;
            WeaponCamera.fieldOfView = fov * WeaponFovMultiplier;
        }

        // Iterate on all weapon slots to find the next valid weapon to switch to
        public void SwitchWeapon(bool ascendingOrder)
        {
            int newWeaponIndex = -1;
            int closestSlotDistance = m_WeaponSlots.Length;
            for (int i = 0; i < m_WeaponSlots.Length; i++)
            {
                // If the weapon at this slot is valid, calculate its "distance" from the active slot index (either in ascending or descending order)
                // and select it if it's the closest distance yet
                if (i != ActiveWeaponIndex && GetWeaponAtSlotIndex(i) != null)
                {
                    int distanceToActiveIndex = GetDistanceBetweenWeaponSlots(ActiveWeaponIndex, i, ascendingOrder);

                    if (distanceToActiveIndex < closestSlotDistance)
                    {
                        closestSlotDistance = distanceToActiveIndex;
                        newWeaponIndex = i;
                    }
                }
            }

            // Handle switching to the new weapon index
            SwitchToWeaponIndex(newWeaponIndex);
        }

        // Switches to the given weapon index in weapon slots if the new index is a valid weapon that is different from our current one
        public void SwitchToWeaponIndex(int newWeaponIndex, bool force = false)
        {
            if (force || (newWeaponIndex != ActiveWeaponIndex && newWeaponIndex >= 0))
            {
                if (force)
                {
                    m_QueuedWeaponIndex = -1;
                    m_DrawFireBufferedUntil = float.NegativeInfinity;
                }
                GetActiveWeapon()?.InterruptUse();
                IsAiming = false;

                // Store data related to weapon switching animation
                m_WeaponSwitchNewWeaponIndex = newWeaponIndex;
                m_TimeStartedWeaponSwitch = Time.time;

                // Handle case of switching to a valid weapon for the first time (simply put it up without putting anything down first)
                if (GetActiveWeapon() == null)
                {
                    m_WeaponMainLocalPosition = DownWeaponPosition.localPosition;
                    m_WeaponSwitchState = WeaponSwitchState.PutUpNew;
                    ActiveWeaponIndex = m_WeaponSwitchNewWeaponIndex;

                    WeaponController newWeapon = GetWeaponAtSlotIndex(m_WeaponSwitchNewWeaponIndex);
                    if (OnSwitchedToWeapon != null)
                    {
                        OnSwitchedToWeapon.Invoke(newWeapon);
                    }
                }
                // otherwise, remember we are putting down our current weapon for switching to the next one
                else
                {
                    m_WeaponSwitchState = WeaponSwitchState.PutDownPrevious;
                }
            }
        }

        internal void RestoreAfterMissionTransfer(int fallbackSlot)
        {
            CancelWeaponBash();
            IsAiming = false;
            m_QueuedWeaponIndex = -1;
            m_DrawFireBufferedUntil = float.NegativeInfinity;
            var active = GetActiveWeapon();
            if (!active && GetWeaponAtSlotIndex(fallbackSlot))
            {
                ActiveWeaponIndex = fallbackSlot;
                active = GetActiveWeapon();
            }
            if (!active)
            {
                SwitchWeapon(true);
                return;
            }
            for (int i = 0; i < m_WeaponSlots.Length; i++)
            {
                var weapon = m_WeaponSlots[i];
                if (!weapon) continue;
                weapon.InterruptUse();
                if (weapon.IsWeaponActive != (weapon == active)) weapon.ShowWeapon(weapon == active);
            }
            m_WeaponSwitchState = WeaponSwitchState.Up;
            m_WeaponSwitchNewWeaponIndex = ActiveWeaponIndex;
            m_WeaponMainLocalPosition = DefaultWeaponPosition.localPosition;
            m_InputHandler.RestoreOnFootInput();
            OnSwitchedToWeapon?.Invoke(active);
        }

        public WeaponController HasWeapon(WeaponController weaponPrefab)
        {
            var catalog = FarAwayHome.Gameplay.CityWeaponCatalog.Current;
            if (catalog) weaponPrefab = catalog.Resolve(weaponPrefab);
            if (!weaponPrefab) return null;

            // Checks if we already have a weapon coming from the specified prefab
            for (var index = 0; index < m_WeaponSlots.Length; index++)
            {
                var w = m_WeaponSlots[index];
                if (w != null && w.SourcePrefab == weaponPrefab.gameObject)
                {
                    return w;
                }
            }

            return null;
        }

        // Updates weapon position and camera FoV for the aiming transition
        void UpdateWeaponAiming()
        {
            if (FarAwayHome.Gameplay.HomeArcade.IsActive) return;
            if (m_WeaponSwitchState == WeaponSwitchState.Up)
            {
                WeaponController activeWeapon = GetActiveWeapon();
                if (IsAiming && activeWeapon)
                {
                    m_WeaponMainLocalPosition = Vector3.Lerp(m_WeaponMainLocalPosition,
                        AimingWeaponPosition.localPosition + activeWeapon.AimOffset,
                        AimingAnimationSpeed * Time.deltaTime);
                    SetFov(Mathf.Lerp(m_PlayerCharacterController.PlayerCamera.fieldOfView,
                        activeWeapon.AimZoomRatio * DefaultFov, AimingAnimationSpeed * Time.deltaTime));
                }
                else
                {
                    m_WeaponMainLocalPosition = Vector3.Lerp(m_WeaponMainLocalPosition,
                        DefaultWeaponPosition.localPosition, AimingAnimationSpeed * Time.deltaTime);
                    SetFov(Mathf.Lerp(m_PlayerCharacterController.PlayerCamera.fieldOfView, DefaultFov + 5f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,1,m_PlayerCharacterController.Pace)),
                        AimingAnimationSpeed * Time.deltaTime));
                }
            }
        }

        // Updates the weapon bob animation based on character speed
        float stride;
        void UpdateWeaponBob()
        {
            if (Time.deltaTime > 0f)
            {
                Vector3 playerCharacterVelocity =
                    (m_PlayerCharacterController.transform.position - m_LastCharacterPosition) / Time.deltaTime;

                // calculate a smoothed weapon bob amount based on how close to our max grounded movement velocity we are
                float characterMovementFactor = 0f;
                if (m_PlayerCharacterController.IsGrounded)
                {
                    characterMovementFactor =
                        Mathf.Clamp01(playerCharacterVelocity.magnitude /
                                      (m_PlayerCharacterController.MaxSpeedOnGround *
                                       m_PlayerCharacterController.SprintSpeedModifier));
                }

                m_WeaponBobFactor =
                    Mathf.Lerp(m_WeaponBobFactor, characterMovementFactor, BobSharpness * Time.deltaTime);

                // Calculate vertical and horizontal weapon bob values based on a sine function
                float bobAmount = IsAiming ? AimingBobAmount : DefaultBobAmount;
                float frequency = BobFrequency;
                stride = Mathf.Repeat(stride + Time.deltaTime*frequency*m_PlayerCharacterController.Pace,2*Mathf.PI);
                float hBobValue = Mathf.Sin(stride) * bobAmount * m_WeaponBobFactor;
                float vBobValue = ((Mathf.Sin(stride * 2f) * 0.5f) + 0.5f) * bobAmount *
                                  m_WeaponBobFactor;

                // Apply weapon bob
                m_WeaponBobLocalPosition.x = hBobValue;
                m_WeaponBobLocalPosition.y = Mathf.Abs(vBobValue);

                m_LastCharacterPosition = m_PlayerCharacterController.transform.position;
            }
        }

        // Updates the weapon recoil animation
        void UpdateWeaponRecoil()
        {
            // if the accumulated recoil is further away from the current position, make the current position move towards the recoil target
            if (m_WeaponRecoilLocalPosition.z >= m_AccumulatedRecoil.z * 0.99f)
            {
                m_WeaponRecoilLocalPosition = Vector3.Lerp(m_WeaponRecoilLocalPosition, m_AccumulatedRecoil,
                    RecoilSharpness * Time.deltaTime);
            }
            // otherwise, move recoil position to make it recover towards its resting pose
            else
            {
                m_WeaponRecoilLocalPosition = Vector3.Lerp(m_WeaponRecoilLocalPosition, Vector3.zero,
                    RecoilRestitutionSharpness * Time.deltaTime);
                m_AccumulatedRecoil = m_WeaponRecoilLocalPosition;
            }
        }

        // Updates the animated transition of switching weapons
        void UpdateWeaponSwitching()
        {
            // Calculate the time ratio (0 to 1) since weapon switch was triggered
            float switchingTimeFactor = 0f;
            if (WeaponSwitchDelay == 0f)
            {
                switchingTimeFactor = 1f;
            }
            else
            {
                switchingTimeFactor = Mathf.Clamp01((Time.time - m_TimeStartedWeaponSwitch) / WeaponSwitchDelay);
            }

            // Handle transiting to new switch state
            if (switchingTimeFactor >= 1f)
            {
                if (m_WeaponSwitchState == WeaponSwitchState.PutDownPrevious)
                {
                    // Deactivate old weapon
                    WeaponController oldWeapon = GetWeaponAtSlotIndex(ActiveWeaponIndex);
                    if (oldWeapon != null)
                    {
                        oldWeapon.ShowWeapon(false);
                    }

                    ActiveWeaponIndex = m_WeaponSwitchNewWeaponIndex;
                    switchingTimeFactor = 0f;

                    // Activate new weapon
                    WeaponController newWeapon = GetWeaponAtSlotIndex(ActiveWeaponIndex);
                    if (OnSwitchedToWeapon != null)
                    {
                        OnSwitchedToWeapon.Invoke(newWeapon);
                    }

                    if (newWeapon)
                    {
                        m_TimeStartedWeaponSwitch = Time.time;
                        m_WeaponSwitchState = WeaponSwitchState.PutUpNew;
                    }
                    else
                    {
                        // if new weapon is null, don't follow through with putting weapon back up
                        m_WeaponSwitchState = WeaponSwitchState.Down;
                    }
                }
                else if (m_WeaponSwitchState == WeaponSwitchState.PutUpNew)
                {
                    m_WeaponSwitchState = WeaponSwitchState.Up;
                    int queued = m_QueuedWeaponIndex;
                    m_QueuedWeaponIndex = -1;
                    if (queued >= 0 && queued != ActiveWeaponIndex && GetWeaponAtSlotIndex(queued))
                    {
                        SwitchToWeaponIndex(queued);
                        switchingTimeFactor = 0f;
                    }
                }
            }

            // Handle moving the weapon socket position for the animated weapon switching
            if (m_WeaponSwitchState == WeaponSwitchState.PutDownPrevious)
            {
                m_WeaponMainLocalPosition = Vector3.Lerp(DefaultWeaponPosition.localPosition,
                    DownWeaponPosition.localPosition, switchingTimeFactor);
            }
            else if (m_WeaponSwitchState == WeaponSwitchState.PutUpNew)
            {
                m_WeaponMainLocalPosition = Vector3.Lerp(DownWeaponPosition.localPosition,
                    DefaultWeaponPosition.localPosition, switchingTimeFactor);
            }
        }

        // Adds a weapon to our inventory
        public bool AddWeapon(WeaponController weaponPrefab)
        {
            var catalog = FarAwayHome.Gameplay.CityWeaponCatalog.Current;
            if (catalog) weaponPrefab = catalog.Resolve(weaponPrefab);
            if (!weaponPrefab || !weaponPrefab.WeaponRoot || !weaponPrefab.WeaponMuzzle || !weaponPrefab.ProjectilePrefab)
                return false;

            // if we already hold this weapon type (a weapon coming from the same source prefab), don't add the weapon
            if (HasWeapon(weaponPrefab) != null)
            {
                return false;
            }

            // search our weapon slots for the first free one, assign the weapon to it, and return true if we found one. Return false otherwise
            for (int i = 0; i < m_WeaponSlots.Length; i++)
            {
                // only add the weapon if the slot is free
                if (m_WeaponSlots[i] == null)
                {
                    // spawn the weapon prefab as child of the weapon socket
                    WeaponController weaponInstance = Instantiate(weaponPrefab, WeaponParentSocket);
                    weaponInstance.transform.localPosition = Vector3.zero;
                    weaponInstance.transform.localRotation = Quaternion.identity;

                    // Set owner to this gameObject so the weapon can alter projectile/damage logic accordingly
                    weaponInstance.Owner = gameObject;
                    weaponInstance.SourcePrefab = weaponPrefab.gameObject;
                    FarAwayHome.Gameplay.FAHArmoryPresentation.ApplyAudio(weaponInstance);
                    if (weaponInstance.UsesCleanPresentation)
                        FarAwayHome.Gameplay.FAHArmoryPresentation.PrepareCleanWeapon(weaponInstance);
                    weaponInstance.ShowWeapon(false);

                    // Assign the first person layer to the weapon
                    int layerIndex =
                        Mathf.RoundToInt(Mathf.Log(FpsWeaponLayer.value,
                            2)); // This function converts a layermask to a layer index
                    foreach (Transform t in weaponInstance.gameObject.GetComponentsInChildren<Transform>(true))
                    {
                        t.gameObject.layer = layerIndex;
                    }

                    m_WeaponSlots[i] = weaponInstance;

                    if (OnAddedWeapon != null)
                    {
                        OnAddedWeapon.Invoke(weaponInstance, i);
                    }

                    return true;
                }
            }

            // Handle auto-switching to weapon if no weapons currently
            if (GetActiveWeapon() == null)
            {
                SwitchWeapon(true);
            }

            return false;
        }

        public bool RemoveWeapon(WeaponController weaponInstance)
        {
            // Look through our slots for that weapon
            for (int i = 0; i < m_WeaponSlots.Length; i++)
            {
                // when weapon found, remove it
                if (m_WeaponSlots[i] == weaponInstance)
                {
                    m_WeaponSlots[i] = null;

                    if (OnRemovedWeapon != null)
                    {
                        OnRemovedWeapon.Invoke(weaponInstance, i);
                    }

                    Destroy(weaponInstance.gameObject);

                    // Handle case of removing active weapon (switch to next weapon)
                    if (i == ActiveWeaponIndex)
                    {
                        SwitchWeapon(true);
                    }

                    return true;
                }
            }

            return false;
        }

        public WeaponController GetActiveWeapon()
        {
            return GetWeaponAtSlotIndex(ActiveWeaponIndex);
        }

        public WeaponController GetWeaponAtSlotIndex(int index)
        {
            // find the active weapon in our weapon slots based on our active weapon index
            if (index >= 0 &&
                index < m_WeaponSlots.Length)
            {
                return m_WeaponSlots[index];
            }

            // if we didn't find a valid active weapon in our weapon slots, return null
            return null;
        }

        // Calculates the "distance" between two weapon slot indexes
        // For example: if we had 5 weapon slots, the distance between slots #2 and #4 would be 2 in ascending order, and 3 in descending order
        int GetDistanceBetweenWeaponSlots(int fromSlotIndex, int toSlotIndex, bool ascendingOrder)
        {
            int distanceBetweenSlots = 0;

            if (ascendingOrder)
            {
                distanceBetweenSlots = toSlotIndex - fromSlotIndex;
            }
            else
            {
                distanceBetweenSlots = -1 * (toSlotIndex - fromSlotIndex);
            }

            if (distanceBetweenSlots < 0)
            {
                distanceBetweenSlots = m_WeaponSlots.Length + distanceBetweenSlots;
            }

            return distanceBetweenSlots;
        }

        void OnWeaponSwitched(WeaponController newWeapon)
        {
            if (newWeapon != null)
            {
                newWeapon.ShowWeapon(true);
            }
        }
    }
}

