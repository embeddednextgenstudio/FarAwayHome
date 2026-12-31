using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.Events;

namespace Unity.FPS.Gameplay
{
    [RequireComponent(typeof(CharacterController), typeof(PlayerInputHandler), typeof(AudioSource))]
    public class PlayerCharacterController : MonoBehaviour
    {
        [Header("References")] [Tooltip("Reference to the main camera used for the player")]
        public Camera PlayerCamera;

        [Tooltip("Force the player's EVA suit while this scene or mission requires it.")]
        public bool RequiresSpacesuit;
        internal bool LunarEVA => FarAwayHome.Gameplay.MoonMission.OnLunarSurface(this);
#if UNITY_EDITOR
        // The Play Mode drop control changes only descent physics, never contact detection.
        [System.NonSerialized] public bool CompareUnassistedLanding;
        bool AssistDescent => LunarEVA && !CompareUnassistedLanding;
#else
        bool AssistDescent => LunarEVA;
#endif
        internal float MovementGravity => AssistDescent ? GravityDownForce * .38f : GravityDownForce;

        [Tooltip("Audio source for footsteps, jump, etc...")]
        public AudioSource AudioSource;

        [Header("General")] [Tooltip("Force applied downward when in the air")]
        public float GravityDownForce = 20f;

        [Tooltip("Physic layers checked to consider the player grounded")]
        public LayerMask GroundCheckLayers = -1;

        [Tooltip("distance from the bottom of the character controller capsule to test for grounded")]
        public float GroundCheckDistance = 0.05f;

        [Header("Movement")] [Tooltip("Max movement speed when grounded (when not sprinting)")]
        public float MaxSpeedOnGround = 10f;

        [Tooltip(
            "Sharpness for the movement when grounded, a low value will make the player accelerate and decelerate slowly, a high value will do the opposite")]
        public float MovementSharpnessOnGround = 15;

        [Tooltip("Max movement speed when crouching")] [Range(0, 1)]
        public float MaxSpeedCrouchedRatio = 0.5f;

        [Tooltip("Max movement speed when not grounded")]
        public float MaxSpeedInAir = 10f;

        [Tooltip("Acceleration speed when in the air")]
        public float AccelerationSpeedInAir = 25f;

        [Tooltip("Multiplicator for the sprint speed (based on grounded speed)")]
        public float SprintSpeedModifier = 2f;

        [Tooltip("Use a rechargeable stamina meter for sprinting.")]
        public bool UseSprintStamina;
        const float BaseStamina = 100f;
        const float IntimacyStaminaBonus = 25f;
        const float SprintStaminaCost = 9f;
        const float StaminaRecovery = 18f;

        public float MaxStamina { get; private set; } = BaseStamina;
        public float Stamina { get; private set; } = BaseStamina;
        bool m_SprintExhausted;
        float m_LastStaminaUse = float.NegativeInfinity;

        public bool RewardCompanionIntimacy()
        {
            bool increased = MaxStamina == BaseStamina;
            MaxStamina = BaseStamina + IntimacyStaminaBonus;
            Stamina = MaxStamina;
            m_SprintExhausted = false;
            return increased;
        }

        public void RecoverFromCompanionRest(float deltaTime, bool sleeping)
        {
            Stamina = Mathf.Min(MaxStamina, Stamina + (sleeping ? 32f : 23f) * deltaTime * FarAwayHome.Gameplay.FreeRoamEconomy.RestMultiplier);
        }

        bool UpdateSprintStamina(bool sprintRequested, bool moving)
        {
            if (!UseSprintStamina) return sprintRequested;

            if (IsGrounded && moving && sprintRequested && !m_SprintExhausted)
            {
                Stamina = Mathf.Max(0f, Stamina - SprintStaminaCost * FarAwayHome.Gameplay.FreeRoamSession.Modifier(1,this) * Time.deltaTime);
                m_LastStaminaUse = Time.time;
                m_SprintExhausted = Stamina <= 0f;
                return !m_SprintExhausted;
            }

            if (Time.time - m_LastStaminaUse >= 0.65f)
                Stamina = Mathf.Min(MaxStamina, Stamina + StaminaRecovery * FarAwayHome.Gameplay.FreeRoamSession.Modifier(5,this) * Time.deltaTime * FarAwayHome.Gameplay.FreeRoamEconomy.RestMultiplier);

            if (m_SprintExhausted && !sprintRequested && Stamina >= 15f)
                m_SprintExhausted = false;

            return sprintRequested && !m_SprintExhausted;
        }

        float roll, pitchPulse, rollPulse, holdUntil, chainUntil, combatUntil;
        int chain, style, step;
        string reward;
        internal bool ImpactHold => Time.time < holdUntil;
        internal bool InCombat => Time.time < combatUntil;
        internal float Pace => Mathf.Clamp01(new Vector2(CharacterVelocity.x,CharacterVelocity.z).magnitude /
            Mathf.Max(.1f, MaxSpeedOnGround * SprintSpeedModifier));

        internal void Impulse(float strength, float side)
        {
            pitchPulse = Mathf.Clamp(pitchPulse + strength, -1.6f, 1.6f);
            rollPulse = Mathf.Clamp(rollPulse + strength * side, -2f, 2f);
        }

        void Hurt(float amount, GameObject source)
        {
            chain = style = 0;
            reward = null;
            if (source && source != gameObject) combatUntil = Time.time + 6f;
            float side = source ? Vector3.Dot(transform.right,(source.transform.position-transform.position).normalized) : 0f;
            Impulse(Mathf.Min(1.3f,4f*amount/Mathf.Max(1f,m_Health.MaxHealth)),side);
        }

        internal void CombatHit(Health target, float damage, GameObject source)
        {
            if (!source || damage <= 0 || !target || IsDead) return;
            if (source.TryGetComponent<WeaponController>(out var gun) && gun.Owner) source = gun.Owner;
            if (!source.transform.IsChildOf(transform)) return;
            combatUntil = Time.time + 6f;
            float force = Mathf.Clamp01(damage / Mathf.Max(1f,target.MaxHealth));
            bool lethal = target.CurrentHealth <= 0;
            Impulse(-force * .32f, Mathf.Sin(Time.time*39f));
            if (lethal || force > .28f) holdUntil = Time.time + .018f + .035f*force;
            if (!lethal) return;
            if (Time.time >= chainUntil) chain = style = 0;
            chainUntil = Time.time + 4f;
            bool risk = m_Health.GetRatio() < .3f || Pace > .86f;
            float multiplier = Mathf.Min(3f, 1f + .25f*chain++ + (risk ? .5f : 0));
            style += Mathf.RoundToInt(100*multiplier);
            reward = (risk ? "EDGE" : "CHAIN") + $"  {chain}   x{multiplier:0.##}    {style} STYLE";
        }

        void OnGUI()
        {
            if (reward != null && Time.time < chainUntil && m_InputHandler && m_InputHandler.CanProcessInput())
            {
                Color old = GUI.color;
                GUI.color = new Color(1f, Mathf.Clamp(1f-.08f*chain,.52f,1f),.5f,Mathf.Clamp01((chainUntil-Time.time)*2));
                GUI.Box(new Rect(Screen.width*.5f-112,Screen.height*.65f+8*Mathf.Exp(-12*(Time.time-chainUntil+4)),224,25),reward);
                GUI.color = old;
            }
            if (!UseSprintStamina || m_InputHandler == null || !m_InputHandler.CanProcessInput() ||
                FarAwayHome.Gameplay.CompanionBedSleep.IsRomanceActive ||
                Mathf.Approximately(Stamina, MaxStamina)) return;

            Rect bounds = new Rect((Screen.width - 188f) * 0.5f, Screen.height - 62f, 188f, 25f);
            GUI.Box(bounds, $"Stamina  {Mathf.CeilToInt(Stamina)} / {MaxStamina:0}");
        }

        [Tooltip("Height at which the player dies instantly when falling off the map")]
        public float KillHeight = -50f;

        [Header("Rotation")] [Tooltip("Rotation speed for moving the camera")]
        public float RotationSpeed = 200f;

        [Range(0.1f, 1f)] [Tooltip("Rotation speed multiplier when aiming")]
        public float AimingRotationMultiplier = 0.65f;

        [Header("Jump")] [Tooltip("Force applied upward when jumping")]
        public float JumpForce = 9f;

        [Header("Stance")] [Tooltip("Ratio (0-1) of the character height where the camera will be at")]
        public float CameraHeightRatio = 0.9f;

        [Tooltip("Height of character when standing")]
        public float CapsuleHeightStanding = 1.8f;

        [Tooltip("Height of character when crouching")]
        public float CapsuleHeightCrouching = 0.9f;

        [Tooltip("Speed of crouching transitions")]
        public float CrouchingSharpness = 10f;

        [Header("Audio")] [Tooltip("Amount of footstep sounds played when moving one meter")]
        public float FootstepSfxFrequency = 1f;

        [Tooltip("Amount of footstep sounds played when moving one meter while sprinting")]
        public float FootstepSfxFrequencyWhileSprinting = 1f;

        [Tooltip("Sound played for footsteps")]
        public AudioClip FootstepSfx;

        [Tooltip("Sound played when jumping")] public AudioClip JumpSfx;
        [Tooltip("Sound played when landing")] public AudioClip LandSfx;

        [Tooltip("Sound played when taking damage froma fall")]
        public AudioClip FallDamageSfx;

        [Header("Fall Damage")]
        [Tooltip("Whether the player will recieve damage when hitting the ground at high speed")]
        public bool RecievesFallDamage;

        [Tooltip("Minimun fall speed for recieving fall damage")]
        public float MinSpeedForFallDamage = 10f;

        [Tooltip("Fall speed for recieving th emaximum amount of fall damage")]
        public float MaxSpeedForFallDamage = 30f;

        [Tooltip("Damage recieved when falling at the mimimum speed")]
        public float FallDamageAtMinSpeed = 10f;

        [Tooltip("Damage recieved when falling at the maximum speed")]
        public float FallDamageAtMaxSpeed = 50f;

        public UnityAction<bool> OnStanceChanged;

        public Vector3 CharacterVelocity { get; set; }
        public bool IsGrounded { get; private set; }
        public bool HasJumpedThisFrame { get; private set; }
        public bool IsDead { get; private set; }
        public bool IsCrouching { get; private set; }

        public float RotationMultiplier
        {
            get
            {
                if (m_WeaponsManager.IsAiming)
                {
                    return AimingRotationMultiplier;
                }

                return 1f;
            }
        }

        Health m_Health;
        PlayerInputHandler m_InputHandler;
        CharacterController m_Controller;
        PlayerWeaponsManager m_WeaponsManager;
        Actor m_Actor;
        Vector3 m_GroundNormal;
        Vector3 m_CharacterVelocity;
        Vector3 m_LatestImpactSpeed;
        Jetpack dropJetpack;
        float m_LastTimeJumped = 0f;
        float m_CameraVerticalAngle = 0f;
        float m_FootstepDistanceCounter;
        float suppressLandingUntil;
        float m_TargetCharacterHeight;

        const float k_JumpGroundingPreventionTime = 0.2f;
        const float k_GroundCheckDistanceInAir = 0.07f;

        void Awake()
        {
            ActorsManager actorsManager = FindAnyObjectByType<ActorsManager>();
            if (actorsManager != null)
                actorsManager.SetPlayer(gameObject);
        }

        void Start()
        {
            suppressLandingUntil = Time.time + .6f;
            if (PlayerCamera && !GetComponent<FarAwayHome.Gameplay.PhotoMode>())
                gameObject.AddComponent<FarAwayHome.Gameplay.PhotoMode>();
            // fetch components on the same gameObject
            m_Controller = GetComponent<CharacterController>();
            DebugUtility.HandleErrorIfNullGetComponent<CharacterController, PlayerCharacterController>(m_Controller,
                this, gameObject);

            m_InputHandler = GetComponent<PlayerInputHandler>();
            DebugUtility.HandleErrorIfNullGetComponent<PlayerInputHandler, PlayerCharacterController>(m_InputHandler,
                this, gameObject);

            m_WeaponsManager = GetComponent<PlayerWeaponsManager>();
            DebugUtility.HandleErrorIfNullGetComponent<PlayerWeaponsManager, PlayerCharacterController>(
                m_WeaponsManager, this, gameObject);

            m_Health = GetComponent<Health>();
            DebugUtility.HandleErrorIfNullGetComponent<Health, PlayerCharacterController>(m_Health, this, gameObject);

            m_Actor = GetComponent<Actor>();
            DebugUtility.HandleErrorIfNullGetComponent<Actor, PlayerCharacterController>(m_Actor, this, gameObject);

            m_Controller.enableOverlapRecovery = true;

            m_Health.OnDie += OnDie;
            m_Health.OnDamaged += Hurt;

            // force the crouch state to false when starting
            SetCrouchingState(false, true);
            UpdateCharacterHeight(true);
            tacticalView = FarAwayHome.Gameplay.InvasionTacticalCamera.Install(this);
        }

        public bool IsSwimming { get; private set; }
        internal Transform PickupSeat { get; private set; }
        internal bool DrivingPickup { get; private set; }
        bool controllerBeforePickup;
        float pickupYaw;

        internal bool EnterPickupSeat(Transform seat, bool driving)
        {
            if (!seat || PickupSeat || !m_Controller || IsDead || IsSwimming) return false;
            SetCrouchingState(false, true);
            UpdateCharacterHeight(true);
            controllerBeforePickup = m_Controller.enabled;
            m_Controller.enabled = false;
            PickupSeat = seat;
            DrivingPickup = driving;
            pickupYaw = seat.eulerAngles.y;
            transform.SetPositionAndRotation(seat.position, Quaternion.Euler(0, pickupYaw, 0));
            m_Controller.enabled = controllerBeforePickup;
            CharacterVelocity = m_LatestImpactSpeed = Vector3.zero;
            IsGrounded = true;
            return true;
        }

        internal void LeavePickupSeat(Vector3 foot)
        {
            PickupSeat = null;
            DrivingPickup = false;
            if (m_Controller) m_Controller.enabled = false;
            transform.position = foot;
            CharacterVelocity = m_LatestImpactSpeed = Vector3.zero;
            if (m_Controller) m_Controller.enabled = controllerBeforePickup;
        }

        void SyncPickupSeat()
        {
            float yaw = PickupSeat.eulerAngles.y;
            transform.Rotate(0, Mathf.DeltaAngle(pickupYaw, yaw), 0, Space.World);
            pickupYaw = yaw;
            transform.position = PickupSeat.position;
        }

        void LateUpdate()
        {
            if (PickupSeat) SyncPickupSeat();
        }
        FarAwayHome.Gameplay.CommunalPool swimPool;
        bool weaponBeforeSwimming;
        float nextBodyCollisionScan;
        readonly System.Collections.Generic.List<Animator> nearbyBodies = new();
        Vector3 RespectHumanBodies(Vector3 motion)
        {
            if(Time.time>=nextBodyCollisionScan)
            {
                nextBodyCollisionScan=Time.time+1f;
                nearbyBodies.Clear();
                foreach(var animator in FindObjectsByType<Animator>())
                    if(animator && animator.isHuman && !animator.transform.IsChildOf(transform) &&
                        (animator.transform.position-transform.position).sqrMagnitude<35f*35f)
                        nearbyBodies.Add(animator);
            }
            Vector3 center=transform.TransformPoint(m_Controller.center);
            Vector3 horizontal=Vector3.ProjectOnPlane(motion,Vector3.up);
            foreach(var animator in nearbyBodies)
            {
                if(!animator || !animator.gameObject.activeInHierarchy)continue;
                var hips=animator.GetBoneTransform(HumanBodyBones.Hips);
                var head=animator.GetBoneTransform(HumanBodyBones.Head);
                if(!hips || !head)continue;
                if(Mathf.Max(hips.position.y,head.position.y)+.18f<center.y-m_Controller.height*.5f ||
                    Mathf.Min(hips.position.y,head.position.y)-.65f>center.y+m_Controller.height*.5f)continue;
                Vector3 delta=Vector3.ProjectOnPlane(center-hips.position,Vector3.up);
                float radius=m_Controller.radius+.27f;
                float length=horizontal.magnitude;
                if(length<.00001f)continue;
                Vector3 direction=horizontal/length;
                float along=Vector3.Dot(delta,direction);
                if(along>=0)continue;
                float c=delta.sqrMagnitude-radius*radius;
                if(c<=0)
                {
                    if(delta.sqrMagnitude>.00001f)horizontal-=delta.normalized*Mathf.Min(0,Vector3.Dot(horizontal,delta.normalized));
                    continue;
                }
                float discriminant=along*along-c;
                if(discriminant<0)continue;
                float hit=-along-Mathf.Sqrt(discriminant);
                if(hit>length)continue;
                Vector3 normal=(delta+direction*hit).normalized;
                Vector3 advance=direction*Mathf.Max(0,hit-.015f);
                Vector3 rest=horizontal-advance;
                horizontal=advance+rest-normal*Mathf.Min(0,Vector3.Dot(rest,normal));
            }
            return horizontal+Vector3.up*motion.y;
        }

        void Update()
        {
            if (FarAwayHome.Gameplay.PhotoMode.CapturesInput || FarAwayHome.Gameplay.MarsInvasion.PlayerInEarthCockpit) return;

            if (PickupSeat)
            {
                HasJumpedThisFrame = false;
                SyncPickupSeat();
                if (!IsDead) HandleCharacterLook();
                return;
            }

            // check for Y kill
            if (!IsDead && transform.position.y < KillHeight)
            {
                m_Health.Kill();
            }

            swimPool = FarAwayHome.Gameplay.CommunalPool.SwimmingAt(transform.position);
            bool swimming = swimPool && !IsDead && m_Controller.enabled;
            if (swimming != IsSwimming)
            {
                var socket=m_WeaponsManager.WeaponParentSocket;
                if(swimming){weaponBeforeSwimming=socket&&socket.gameObject.activeSelf;if(socket)socket.gameObject.SetActive(false);}
                else if(socket)socket.gameObject.SetActive(weaponBeforeSwimming);
                CharacterVelocity=m_LatestImpactSpeed=Vector3.zero;
            }
            IsSwimming=swimming;
            if(IsSwimming)
            {
                if (dropJetpack) dropJetpack.EndJetDrop();
                HasJumpedThisFrame=false;
                SetCrouchingState(false,false);
                UpdateCharacterHeight(false);
                HandleCharacterMovement();
                return;
            }
            HasJumpedThisFrame = false;

            bool wasGrounded = IsGrounded;
            GroundCheck();
            if (LunarEVA && !IsGrounded && m_Controller.isGrounded && CharacterVelocity.y <= 0f &&
                Time.time >= m_LastTimeJumped + k_JumpGroundingPreventionTime)
                IsGrounded = true;

            bool assistedLanding = dropJetpack && dropJetpack.DuringJetDrop;
            if (assistedLanding && (IsGrounded || IsDead)) dropJetpack.EndJetDrop();

            // landing
            if (IsGrounded && !wasGrounded)
            {
                // Fall damage
                float fallSpeed = -Mathf.Min(CharacterVelocity.y, m_LatestImpactSpeed.y);
                float fallSpeedRatio = (fallSpeed - MinSpeedForFallDamage) /
                                       (MaxSpeedForFallDamage - MinSpeedForFallDamage);
                if (!assistedLanding && RecievesFallDamage && fallSpeedRatio > 0f)
                {
                    float dmgFromFall = Mathf.Lerp(FallDamageAtMinSpeed, FallDamageAtMaxSpeed, fallSpeedRatio);
                    m_Health.TakeDamage(dmgFromFall, null);

                    // fall damage SFX
                    AudioSource.PlayOneShot(FallDamageSfx);
                }
                else if (fallSpeed > .5f && Time.time >= suppressLandingUntil)
                {
                    // land SFX
                    float weight = Mathf.Clamp01(fallSpeed/12f);
                    Impulse(weight, .32f*Mathf.Sin(Time.time*15f));
                    AudioSource.PlayOneShot(LandSfx, .26f + .74f*weight);
                }
            }

            // crouching
            tacticalView.ReadSquadControls();
            if (m_InputHandler.GetCrouchInputDown() && !tacticalView.InCover && !tacticalView.Dodging)
            {
                SetCrouchingState(!IsCrouching, false);
            }

            UpdateCharacterHeight(false);

            HandleCharacterMovement();
        }

        internal void BeginJetDrop(Jetpack jetpack, Vector3 velocity)
        {
            ResetEarthGrounding();
            dropJetpack = jetpack;
            jetpack.BeginJetDrop();
            IsGrounded = false;
            CharacterVelocity = velocity;
        }

        internal void ResetEarthGrounding()
        {
            suppressLandingUntil = Time.time + .45f;
            CharacterVelocity = m_LatestImpactSpeed = Vector3.zero;
            m_FootstepDistanceCounter = 0f;
            if (dropJetpack) dropJetpack.EndJetDrop();
            IsGrounded = true;
            m_GroundNormal = Vector3.up;
            m_CameraVerticalAngle = 0f;
            if (PlayerCamera) PlayerCamera.transform.localRotation = Quaternion.identity;
        }

        internal int WeaponBeforeDefeat { get; private set; } = -1;

        internal void RestoreFreeRoamVitals(float health, float stamina, float maxStamina)
        {
            IsDead = false;
            CharacterVelocity = m_LatestImpactSpeed = Vector3.zero;
            MaxStamina = Mathf.Max(BaseStamina,maxStamina);
            Stamina = Mathf.Clamp(stamina,0f,MaxStamina);
            m_SprintExhausted = false;
            GetComponent<Health>().Restore(health);
        }

        void OnDie()
        {
            WeaponBeforeDefeat = m_WeaponsManager.ActiveWeaponIndex;
            IsDead = true;

            // Tell the weapons manager to switch to a non-existing weapon in order to lower the weapon
            m_WeaponsManager.SwitchToWeaponIndex(-1, true);

            EventManager.Broadcast(Events.PlayerDeathEvent);
        }

        void GroundCheck()
        {
            // Make sure that the ground check distance while already in air is very small, to prevent suddenly snapping to ground
            float chosenGroundCheckDistance =
                IsGrounded ? (m_Controller.skinWidth + GroundCheckDistance) : k_GroundCheckDistanceInAir;

            // reset values before the ground check
            IsGrounded = false;
            m_GroundNormal = Vector3.up;

            // only try to detect ground if it's been a short amount of time since last jump; otherwise we may snap to the ground instantly after we try jumping
            if (Time.time >= m_LastTimeJumped + k_JumpGroundingPreventionTime)
            {
                // if we're grounded, collect info about the ground normal with a downward capsule cast representing our character capsule
                if (Physics.CapsuleCast(GetCapsuleBottomHemisphere(), GetCapsuleTopHemisphere(m_Controller.height),
                    m_Controller.radius, Vector3.down, out RaycastHit hit, chosenGroundCheckDistance, GroundCheckLayers,
                    QueryTriggerInteraction.Ignore))
                {
                    // storing the upward direction for the surface found
                    m_GroundNormal = hit.normal;

                    // Only consider this a valid ground hit if the ground normal goes in the same direction as the character up
                    // and if the slope angle is lower than the character controller's limit
                    if (Vector3.Dot(hit.normal, transform.up) > 0f &&
                        IsNormalUnderSlopeLimit(m_GroundNormal))
                    {
                        IsGrounded = true;

                        // handle snapping to the ground
                        if (hit.distance > m_Controller.skinWidth)
                        {
                            m_Controller.Move(Vector3.down * hit.distance);
                        }
                    }
                }
            }
        }

        void HandleCharacterLook()
        {
            Vector2 look = m_InputHandler.GetLookInput() * (RotationSpeed * RotationMultiplier);

            float orbit = tacticalView.UpdateOrbit(look.x, m_InputHandler.GetMoveInput());
            m_CameraVerticalAngle = Mathf.Clamp(m_CameraVerticalAngle + look.y, -89f, 89f);
            float strafe = Vector3.Dot(CharacterVelocity,transform.right)/Mathf.Max(1f,MaxSpeedOnGround);
            roll = Mathf.Lerp(roll, Mathf.Clamp(-strafe,-1.25f,1.25f),1f-Mathf.Exp(-10f*Time.deltaTime));
            float decay = Mathf.Exp(-17f*Time.deltaTime);
            pitchPulse *= decay;
            rollPulse *= decay;
            PlayerCamera.transform.localEulerAngles = new Vector3(m_CameraVerticalAngle + pitchPulse, orbit, roll + rollPulse);
        }

        void HandleCharacterMovement()
        {
            HandleCharacterLook();
            if(IsSwimming)
            {
                swimPool.Swim(this,m_Controller,m_InputHandler);
                return;
            }

            // character movement handling
            bool isSprinting = m_InputHandler.GetSprintInputHeld() && !tacticalView.InCover && !tacticalView.Dodging;
            {
                if (isSprinting)
                {
                    isSprinting = SetCrouchingState(false, false);
                }

                Vector3 moveInput = m_InputHandler.GetMoveInput();
                isSprinting = UpdateSprintStamina(isSprinting, moveInput.sqrMagnitude > 0.01f);
                float speedModifier = isSprinting ? SprintSpeedModifier : 1f;

                // converts move input to a worldspace vector based on our character's transform orientation
                Vector3 worldspaceMoveInput = transform.TransformVector(Quaternion.Euler(0f, tacticalView.OrbitYaw, 0f) * moveInput);
                worldspaceMoveInput = tacticalView.ConstrainMovement(worldspaceMoveInput);

                // handle grounded movement
                if (IsGrounded)
                {
                    // calculate the desired velocity from inputs, max speed, and current slope
                    Vector3 targetVelocity = worldspaceMoveInput * MaxSpeedOnGround * speedModifier;
                    // reduce speed if crouching by crouch speed ratio
                    if (IsCrouching)
                        targetVelocity *= MaxSpeedCrouchedRatio;
                    targetVelocity = GetDirectionReorientedOnSlope(targetVelocity.normalized, m_GroundNormal) *
                                     targetVelocity.magnitude;

                    // smoothly interpolate between our current velocity and the target velocity based on acceleration speed
                    CharacterVelocity = Vector3.Lerp(CharacterVelocity, targetVelocity,
                        1f - Mathf.Exp(-MovementSharpnessOnGround * Time.deltaTime *
                            (targetVelocity.sqrMagnitude < .001f ? 1.45f :
                            Vector3.Dot(CharacterVelocity,targetVelocity)<0f ? 1.85f : isSprinting ? .83f : 1.15f)));

                    CharacterVelocity = tacticalView.DodgeVelocity(CharacterVelocity);
                    // jumping
                    if (IsGrounded && m_InputHandler.GetJumpInputDown() && !tacticalView.ConsumedJump && !tacticalView.Dodging)
                    {
                        // force the crouch state to false
                        if (SetCrouchingState(false, false))
                        {
                            // start by canceling out the vertical component of our velocity
                            CharacterVelocity = new Vector3(CharacterVelocity.x, 0f, CharacterVelocity.z);

                            // then, add the jumpSpeed value upwards
                            CharacterVelocity += Vector3.up * JumpForce * (LunarEVA ? .76f : 1f);

                            // play sound
                            AudioSource.PlayOneShot(JumpSfx);

                            // remember last time we jumped because we need to prevent snapping to ground for a short time
                            m_LastTimeJumped = Time.time;
                            HasJumpedThisFrame = true;

                            // Force grounding to false
                            IsGrounded = false;
                            m_GroundNormal = Vector3.up;
                        }
                    }

                    // footsteps sound
                    float chosenFootstepSfxFrequency =
                        (isSprinting ? FootstepSfxFrequencyWhileSprinting : FootstepSfxFrequency);
                    if (m_FootstepDistanceCounter >= 1f / chosenFootstepSfxFrequency)
                    {
                        m_FootstepDistanceCounter = 0f;
                        AudioSource.PlayOneShot(FootstepSfx, .45f + .48f*Pace + .06f*Mathf.Sin(++step*2.7f));
                    }

                    // keep track of distance traveled for footsteps sound
                    m_FootstepDistanceCounter += CharacterVelocity.magnitude * Time.deltaTime;
                }
                // handle air movement
                else
                {
                    // add air acceleration
                    CharacterVelocity += worldspaceMoveInput * AccelerationSpeedInAir * Time.deltaTime;

                    // limit air speed to a maximum, but only horizontally
                    float verticalVelocity = CharacterVelocity.y;
                    Vector3 horizontalVelocity = Vector3.ProjectOnPlane(CharacterVelocity, Vector3.up);
                    horizontalVelocity = Vector3.ClampMagnitude(horizontalVelocity, MaxSpeedInAir * speedModifier);
                    CharacterVelocity = horizontalVelocity + (Vector3.up * verticalVelocity);

                    // apply the gravity to the velocity
                    CharacterVelocity += Vector3.down * MovementGravity * Time.deltaTime;
                    // EVA descent assist brakes before impact, including when the jump tank is empty.
                    if (AssistDescent && CharacterVelocity.y < -MinSpeedForFallDamage * .85f)
                        CharacterVelocity = new Vector3(CharacterVelocity.x, -MinSpeedForFallDamage * .85f, CharacterVelocity.z);
                    if (dropJetpack && dropJetpack.DuringJetDrop)
                    {
                        float descent = Mathf.Max(1f, dropJetpack.MaxDescentSpeed);
                        CharacterVelocity = new Vector3(CharacterVelocity.x, Mathf.Max(-descent, CharacterVelocity.y), CharacterVelocity.z);
                    }
                }
            }

            // apply the final calculated velocity value as a character movement
            Vector3 capsuleBottomBeforeMove = GetCapsuleBottomHemisphere();
            Vector3 capsuleTopBeforeMove = GetCapsuleTopHemisphere(m_Controller.height);
            m_Controller.Move(RespectHumanBodies(CharacterVelocity * Time.deltaTime));

            // detect obstructions to adjust velocity accordingly
            m_LatestImpactSpeed = Vector3.zero;
            if (Physics.CapsuleCast(capsuleBottomBeforeMove, capsuleTopBeforeMove, m_Controller.radius,
                CharacterVelocity.normalized, out RaycastHit hit, CharacterVelocity.magnitude * Time.deltaTime, -1,
                QueryTriggerInteraction.Ignore))
            {
                // We remember the last impact speed because the fall damage logic might need it
                m_LatestImpactSpeed = CharacterVelocity;

                CharacterVelocity = Vector3.ProjectOnPlane(CharacterVelocity, hit.normal);
            }
        }

        // Returns true if the slope angle represented by the given normal is under the slope angle limit of the character controller
        FarAwayHome.Gameplay.InvasionTacticalCamera tacticalView;
        internal void StopCoverMomentum() => CharacterVelocity = Vector3.zero;

        internal bool SetCoverCrouch(bool crouch)
        {
            return IsCrouching == crouch || SetCrouchingState(crouch, false);
        }

        internal void TransferControl(Vector3 position, Quaternion heading)
        {
            m_Controller.enabled = false;
            transform.SetPositionAndRotation(position, heading);
            m_Controller.enabled = true;
            ResetEarthGrounding();
            m_InputHandler.RequireFireRelease();
        }

        bool IsNormalUnderSlopeLimit(Vector3 normal)
        {
            return Vector3.Angle(transform.up, normal) <= m_Controller.slopeLimit;
        }

        // Gets the center point of the bottom hemisphere of the character controller capsule    
        Vector3 GetCapsuleBottomHemisphere()
        {
            return transform.position + (transform.up * m_Controller.radius);
        }

        // Gets the center point of the top hemisphere of the character controller capsule    
        Vector3 GetCapsuleTopHemisphere(float atHeight)
        {
            return transform.position + (transform.up * (atHeight - m_Controller.radius));
        }

        // Gets a reoriented direction that is tangent to a given slope
        public Vector3 GetDirectionReorientedOnSlope(Vector3 direction, Vector3 slopeNormal)
        {
            Vector3 directionRight = Vector3.Cross(direction, transform.up);
            return Vector3.Cross(slopeNormal, directionRight).normalized;
        }

        void UpdateCharacterHeight(bool force)
        {
            if (FarAwayHome.Gameplay.DialogueCloseUp.OwnsView(PlayerCamera)) return;
            // Update height instantly
            if (force)
            {
                m_Controller.height = m_TargetCharacterHeight;
                m_Controller.center = Vector3.up * m_Controller.height * 0.5f;
                PlayerCamera.transform.localPosition = Vector3.up * m_TargetCharacterHeight * CameraHeightRatio;
                m_Actor.AimPoint.transform.localPosition = m_Controller.center;
            }
            // Update smooth height
            else if (m_Controller.height != m_TargetCharacterHeight)
            {
                // resize the capsule and adjust camera position
                m_Controller.height = Mathf.Lerp(m_Controller.height, m_TargetCharacterHeight,
                    CrouchingSharpness * Time.deltaTime);
                m_Controller.center = Vector3.up * m_Controller.height * 0.5f;
                PlayerCamera.transform.localPosition = Vector3.Lerp(PlayerCamera.transform.localPosition,
                    Vector3.up * m_TargetCharacterHeight * CameraHeightRatio, CrouchingSharpness * Time.deltaTime);
                m_Actor.AimPoint.transform.localPosition = m_Controller.center;
            }
        }

        // returns false if there was an obstruction
        internal bool BeginCoverStance() => IsGrounded && (tacticalView.TryCoverFromOrder() || SetCrouchingState(true, false));

        bool SetCrouchingState(bool crouched, bool ignoreObstructions)
        {
            // set appropriate heights
            if (crouched)
            {
                m_TargetCharacterHeight = CapsuleHeightCrouching;
            }
            else
            {
                // Already standing on the apron: an overlap at the boot sole is not a ceiling.
                if (LunarEVA && !IsCrouching) return true;
                if (!ignoreObstructions)
                {
                    Collider[] standingOverlaps = Physics.OverlapCapsule(
                        LunarEVA ? GetCapsuleTopHemisphere(m_Controller.height) : GetCapsuleBottomHemisphere(),
                        GetCapsuleTopHemisphere(CapsuleHeightStanding),
                        m_Controller.radius,
                        -1,
                        QueryTriggerInteraction.Ignore);
                    foreach (Collider c in standingOverlaps)
                    {
                        if (c != m_Controller)
                        {
                            return false;
                        }
                    }
                }

                m_TargetCharacterHeight = CapsuleHeightStanding;
            }

            if (OnStanceChanged != null)
            {
                OnStanceChanged.Invoke(crouched);
            }

            IsCrouching = crouched;
            return true;
        }
    }
}
