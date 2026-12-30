using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Unity.FPS.Gameplay
{
    public partial class PlayerInputHandler : MonoBehaviour
    {
        [Tooltip("Sensitivity multiplier for moving the camera around")]
        public float LookSensitivity = 1.25f;

        [Tooltip("Additional sensitivity multiplier for WebGL")]
        public float WebglLookSensitivityMultiplier = 0.25f;

        [Tooltip("Limit to consider an input when using a trigger on a controller")]
        public float TriggerAxisThreshold = 0.4f;

        [Tooltip("Used to flip the vertical input axis")]
        public bool InvertYAxis = false;

        [Tooltip("Used to flip the horizontal input axis")]
        public bool InvertXAxis = false;

        public System.Func<bool> WorldInteractionUsesJump { get; set; }

        GameFlowManager m_GameFlowManager;
        PlayerCharacterController m_PlayerCharacterController;
        bool m_FireInputWasHeld;
        bool m_FireNeedsRelease;

        private InputAction m_MoveAction;
        private InputAction m_LookAction;
        private InputAction m_JumpAction;
        private InputAction m_FireAction;
        private InputAction m_AimAction;
        private InputAction m_SprintAction;
        private InputAction m_CrouchAction;
        private InputAction m_ReloadAction;
        private InputAction m_NextWeaponAction;

        void Start()
        {
            m_PlayerCharacterController = GetComponent<PlayerCharacterController>();
            DebugUtility.HandleErrorIfNullGetComponent<PlayerCharacterController, PlayerInputHandler>(
                m_PlayerCharacterController, this, gameObject);
            m_GameFlowManager = FindAnyObjectByType<GameFlowManager>();
            DebugUtility.HandleErrorIfNullFindObject<GameFlowManager, PlayerInputHandler>(m_GameFlowManager, this);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            m_MoveAction = InputSystem.actions.FindAction("Player/Move");
            m_LookAction = InputSystem.actions.FindAction("Player/Look");
            m_JumpAction = InputSystem.actions.FindAction("Player/Jump");
            m_FireAction = InputSystem.actions.FindAction("Player/Fire");
            m_AimAction = InputSystem.actions.FindAction("Player/Aim");
            m_SprintAction = InputSystem.actions.FindAction("Player/Sprint");
            m_CrouchAction = InputSystem.actions.FindAction("Player/Crouch");
            m_ReloadAction = InputSystem.actions.FindAction("Player/Reload");
            m_NextWeaponAction = InputSystem.actions.FindAction("Player/NextWeapon");
            
            m_MoveAction.Enable();
            m_LookAction.Enable();
            m_JumpAction.Enable();
            m_FireAction.Enable();
            m_AimAction.Enable();
            m_SprintAction.Enable();
            m_CrouchAction.Enable();
            m_ReloadAction.Enable();
            m_NextWeaponAction.Enable();
            InitializeUnifiedControls();
        }

        void LateUpdate()
        {
            if (!m_FireAction.IsPressed())
                m_FireNeedsRelease = false;
            else if (!CanProcessGameplayInput())
                m_FireNeedsRelease = true;

            m_FireInputWasHeld = GetFireInputHeld();
        }

        public bool CanProcessInput()
        {
            return Cursor.lockState == CursorLockMode.Locked && !FarAwayHome.Gameplay.WorldHackPanel.CapturesInput && !FarAwayHome.Gameplay.Social.SocialWorld.CapturesInput && !FarAwayHome.Gameplay.HomePoolGame.IsAnyActive && !m_GameFlowManager.GameIsEnding &&
                   !FarAwayHome.Gameplay.FieldTerminal.CapturesInput && !FarAwayHome.Gameplay.FieldTerminal.ClosedThisFrame && !FarAwayHome.Gameplay.HomeCompanionComputer.CapturesInput && !FarAwayHome.Gameplay.PhotoMode.CapturesInput;
        }

        public bool ActivityCapturesInput => FarAwayHome.Gameplay.CarrierSuiteShower.CapturesInput || FarAwayHome.Gameplay.CarrierSuiteConversation.CapturesInput || FarAwayHome.Gameplay.CarrierSuiteAccess.CapturesInput || FarAwayHome.LivingWorld.FAHLivingWorldInteraction.GuideCapturesInput || FarAwayHome.Gameplay.WorldHackPanel.CapturesInput || FarAwayHome.Gameplay.HomePoolGame.IsAnyActive || FarAwayHome.Gameplay.DialogueCloseUp.IsActive
            || FarAwayHome.Gameplay.AnimeStoryPlayback.IsActive
            || FarAwayHome.Gameplay.LakeRaceIntroduction.IsActive
            || FarAwayHome.Gameplay.MarsInvasion.CapturesInput
            || FarAwayHome.Gameplay.OrbitalPrisonWalkthrough.NegotiationCapturesInput
            || FarAwayHome.Gameplay.MoonMission.CapturesInput
            || FarAwayHome.Gameplay.RoseyKissCutscene.IsActive
            || FarAwayHome.Gameplay.CompanionBedSleep.IsRomanceActive
            || FarAwayHome.Gameplay.PlayerCompanionActivities.IsActive
            || FarAwayHome.Gameplay.AtlantisTowerKart.Active
            || FarAwayHome.Gameplay.LeisureVenue.IsActive || FarAwayHome.Gameplay.HomeArcade.IsActive || FarAwayHome.Gameplay.HomeFoodStation.CapturesInput;

        bool CanProcessGameplayInput() => CanProcessInput() && !ActivityCapturesInput;

        public Vector3 GetMoveInput()
        {
            if (CanProcessGameplayInput())
            {
                var input = m_MoveAction.ReadValue<Vector2>();
                Vector3 move = new Vector3(input.x, 0f, input.y);

                // constrain move input to a maximum magnitude of 1, otherwise diagonal movement might exceed the max move speed defined
                move = Vector3.ClampMagnitude(move, 1);

                return move;
            }

            return Vector3.zero;
        }

        public Vector2 GetLookInput()
        {
            if (!CanProcessGameplayInput())
                return Vector2.zero;

            Vector2 look = m_LookAction.ReadValue<Vector2>();
            if (InvertXAxis)
                look.x = -look.x;
            if (InvertYAxis)
                look.y = -look.y;

            // Pointer input is displacement. The right stick represents a turn rate.
            var device = m_LookAction.activeControl?.device;
            if (device is Gamepad)
                look *= 90f * Time.deltaTime;
#if UNITY_WEBGL
            else if (device is Pointer)
                look *= WebglLookSensitivityMultiplier;
#endif
            return look * LookSensitivity;
        }

        public bool GetJumpInputDown()
        {
            if (CanProcessGameplayInput())
            {
                return m_JumpAction.WasPressedThisFrame() && WorldInteractionUsesJump?.Invoke()!=true;
            }

            return false;
        }

        public bool GetJumpInputHeld()
        {
            if (CanProcessGameplayInput())
            {
                return m_JumpAction.IsPressed() && WorldInteractionUsesJump?.Invoke()!=true;
            }

            return false;
        }

        internal static bool IsWeaponBashChordDown => Gamepad.current is { } pad &&
            pad.leftTrigger.isPressed && pad.rightStickButton.wasPressedThisFrame;

        public bool GetWeaponBashInputDown()
        {
            return CanProcessGameplayInput() &&
                ControlContext is (GameplayControlContext.OnFoot or GameplayControlContext.Combat) &&
                (Keyboard.current?.vKey.wasPressedThisFrame == true || IsWeaponBashChordDown);
        }

        internal void RequireFireRelease()
        {
            m_FireNeedsRelease = true;
            m_FireInputWasHeld = false;
        }

        internal void RestoreOnFootInput()
        {
            if (!m_PlayerCharacterController || InputSystem.actions == null) return;
            m_FireAction = InputSystem.actions.FindAction("Player/Fire");
            if (m_FireAction != null && !m_FireAction.enabled) m_FireAction.Enable();
            m_FireNeedsRelease = m_FireAction != null && m_FireAction.IsPressed();
            m_FireInputWasHeld = false;
            if (!mountedControl) mountedControl = null;
        }

        bool CanFireFromCover => !FarAwayHome.Gameplay.InvasionTacticalCamera.BlocksFire;

        public bool GetFireInputDown()
        {
            return CanProcessGameplayInput() && CanFireFromCover && !m_FireNeedsRelease && !m_PlayerCharacterController.DrivingPickup &&
                (m_FireAction.WasPressedThisFrame() || (m_FireAction.IsPressed() && !m_FireInputWasHeld));
        }

        public bool GetFireInputReleased()
        {
            return CanProcessGameplayInput() && !m_FireNeedsRelease && !m_PlayerCharacterController.DrivingPickup &&
                (m_FireAction.WasReleasedThisFrame() || (!m_FireAction.IsPressed() && m_FireInputWasHeld));
        }

        public bool GetFireInputHeld()
        {
            if (CanProcessGameplayInput())
            {
                return CanFireFromCover && !m_FireNeedsRelease && !m_PlayerCharacterController.DrivingPickup && m_FireAction.IsPressed();
            }

            return false;
        }

        public bool GetAimInputHeld()
        {
            if (CanProcessGameplayInput())
            {
                return !m_PlayerCharacterController.DrivingPickup && m_AimAction.IsPressed();
            }

            return false;
        }

        public bool GetSprintInputHeld()
        {
            if (CanProcessGameplayInput())
            {
                return m_SprintAction.IsPressed();
            }

            return false;
        }

        public bool GetCrouchInputDown()
        {
            if (CanProcessGameplayInput())
            {
                return m_CrouchAction.WasPressedThisFrame();
            }

            return false;
        }

        public bool GetCrouchInputReleased()
        {
            if (CanProcessGameplayInput())
            {
                return m_CrouchAction.WasReleasedThisFrame();
            }

            return false;
        }

        public bool GetReloadButtonDown()
        {
            if (CanProcessGameplayInput())
            {
                return m_ReloadAction.WasPressedThisFrame();
            }

            return false;
        }

        public int GetSwitchWeaponInput()
        {
            if (FarAwayHome.Gameplay.InvasionTacticalCamera.QuickSelect && m_NextWeaponAction.activeControl?.device is Gamepad)
                return 0;
            if (CanProcessGameplayInput())
            {
                var input = m_NextWeaponAction.ReadValue<float>();

                if (input > 0f)
                    return -1;
                
                if (input < 0f)
                    return 1;
            }

            return 0;
        }

        public System.Func<bool> LiftFloorSelectionActive { get; set; }

        public int GetSelectWeaponInput()
        {
            if (CanProcessGameplayInput() && LiftFloorSelectionActive?.Invoke() != true &&
                FarAwayHome.Gameplay.InvasionTacticalCamera.QuickSelect && Gamepad.current is { } pad)
            {
                if (pad.dpad.left.wasPressedThisFrame) return 1;
                if (pad.dpad.right.wasPressedThisFrame) return 2;
                if (pad.dpad.down.wasPressedThisFrame) return 3;
                if (pad.dpad.up.wasPressedThisFrame) return 4;
            }
            if (CanProcessGameplayInput() && LiftFloorSelectionActive?.Invoke() != true && Keyboard.current != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame)
                    return 1;
                if (Keyboard.current.digit2Key.wasPressedThisFrame)
                    return 2;
                if (Keyboard.current.digit3Key.wasPressedThisFrame)
                    return 3;
                if (Keyboard.current.digit4Key.wasPressedThisFrame)
                    return 4;
                if (Keyboard.current.digit5Key.wasPressedThisFrame)
                    return 5;
                if (Keyboard.current.digit6Key.wasPressedThisFrame)
                    return 6;
                if (Keyboard.current.digit7Key.wasPressedThisFrame)
                    return 7;
                if (Keyboard.current.digit8Key.wasPressedThisFrame)
                    return 8;
                if (Keyboard.current.digit9Key.wasPressedThisFrame)
                    return 9;
            }

            return 0;
        }
    }
}

