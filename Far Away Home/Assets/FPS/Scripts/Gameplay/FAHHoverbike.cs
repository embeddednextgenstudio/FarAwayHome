using Unity.FPS.Gameplay;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed partial class FAHHoverbike : MonoBehaviour
    {
        public string VehicleLabel = "hoverbike";
        public GameObject MountedPlayerAvatar;
        public VehicleSeatPose DriverSeat, PassengerSeat;
        public bool SoloVariant;
        public Transform LeaningFrame;
        public Camera ChaseCamera;
        [Min(2f)] public float TopSpeed = 20f;
        [Min(1f)] public float EnterDistance = 3.5f;
        [Min(.25f)] public float HoverHeight = .66f;

        readonly MountedVehicleCrew m_Crew = new MountedVehicleCrew();
        readonly VehicleTeamTravel m_Team = new();
        FAHHoverbike m_Escort;
        bool HasDriver => IsDriving || m_Team.IsEscorting;
        readonly RaycastHit[] m_Hits = new RaycastHit[20];
        Rigidbody m_Body;
        VehicleIntegrity m_Integrity;
        AudioListener m_Listener;
        MarsRoverOrbitCamera m_Orbit;
        readonly Dictionary<Renderer, ShadowCastingMode> m_RiderShadows = new();
        float m_NextRiderVisibilityCheck;
        CharacterController m_Player;
        float m_Speed, m_Throttle, m_Steer;
        bool m_Braking, m_PlayerControllerEnabled, m_RequestedTakeover;
        int m_LastExitFrame = -1;
        int m_MountedFrame = -1;
        GUIStyle m_PromptStyle;

        internal static FAHHoverbike PlayerRide { get; private set; }
        public bool IsDriving => m_Player != null;
        internal bool ExpresswayFlight;
        float liftInput;
        public float CurrentSpeed => m_Speed;
        public float CurrentThrottle => m_Throttle;
        internal bool HasGunner => m_Crew.PassengerCompanion != null;
        internal void AimPursuitGunner(Vector3 direction) => m_Crew.AimSeatedPassenger(direction);

        void Awake()
        {
            m_Body = GetComponent<Rigidbody>();
            m_Body.isKinematic = true;
            m_Body.useGravity = false;
            m_Body.interpolation = RigidbodyInterpolation.Interpolate;
            m_Integrity = VehicleIntegrity.Attach(gameObject, 215f, DisableWreck, onRepair: () => enabled = true);
            if (!ChaseCamera) return;
            ChaseCamera.enabled = false;
            m_Orbit = ChaseCamera.GetComponent<MarsRoverOrbitCamera>();
            if (m_Orbit) m_Orbit.enabled = false;
            m_Listener = ChaseCamera.GetComponent<AudioListener>();
            if (m_Listener) m_Listener.enabled = false;
        }

        void DisableWreck()
        {
            enabled = false;
            m_Speed = m_Throttle = m_Steer = 0f;
            m_Braking = false;
            if (LeaningFrame) LeaningFrame.localRotation = Quaternion.identity;
        }

        PlayerInputHandler vehicleInput;
        MarsInvasion invasionBoarding;
        bool IsMissionBoarding => invasionBoarding && invasionBoarding.IsInvasionTransport(this);

        internal void ConfigureInvasionBoarding(MarsInvasion invasion, PlayerInputHandler input)
        {
            invasionBoarding = invasion;
            vehicleInput = input;
        }

        void Start()
        {
            if (!vehicleInput) vehicleInput = FindAnyObjectByType<PlayerInputHandler>();
            if (!vehicleInput) return;

            var approach = new GameObject("Rider interaction").transform;
            approach.SetParent(transform, false);
            approach.localPosition = Vector3.up * .72f;
            vehicleInput.RegisterContextInteraction(this, approach, "Mount " + VehicleLabel, EnterDistance + .5f, 23,
                () => !IsMissionBoarding && CanBoard(), BoardFromInteraction,requiresFocus:false);
            if (invasionBoarding)
                vehicleInput.RegisterContextInteraction(this, approach, "Board " + VehicleLabel, 6f, 50,
                    () => IsMissionBoarding && CanBoard(), BoardFromInteraction, requiresFocus: false);
        }

        bool CanBoard() => isActiveAndEnabled && !HasDriver && Time.frameCount != m_LastExitFrame &&
            ChaseCamera && DriverSeat.Seat && MountedPlayerAvatar;

        void BoardFromInteraction()
        {
            if (vehicleInput.TryGetComponent<CharacterController>(out var controller)) Enter(controller);
        }

        void Update()
        {
            if (Time.timeScale <= 0f || PhotoMode.CapturesInput || PlayerCompanionActivities.IsActive) return;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (m_Team.IsEscorting)
            {
                m_Team.Read(transform,Mathf.Abs(m_Speed),out m_Throttle,out m_Steer,out m_Braking);
                return;
            }
            if (!IsDriving) return;
            ExpresswayFlight |= gameObject.scene.name=="Main_Scene" && !IsMissionBoarding;
            liftInput = ExpresswayFlight ? Axis(keyboard?.pageUpKey.isPressed==true,keyboard?.pageDownKey.isPressed==true) : 0f;
            if (ExpresswayFlight && pad != null)
                liftInput += Axis(pad.dpad.up.isPressed,pad.dpad.down.isPressed);
            if (Time.frameCount != m_MountedFrame && vehicleInput?.Pressed(UnifiedControl.Interact) == true &&
                Mathf.Abs(m_Speed) < 2.5f && (!ExpresswayFlight ||
                    TryGround(transform.position,out var floor) && Mathf.Abs(floor+HoverHeight-transform.position.y)<1.2f))
            {
                Exit();
                return;
            }

            if ((vehicleInput?.Pressed(UnifiedControl.Companion)==true || VehicleTeamTravel.CommandPressed) &&
                (!mountedInvasion || !mountedInvasion.IsPursuitCraft(this)))
            {
                if(m_Crew.AllyDriving)m_RequestedTakeover=true;
                else if (Mathf.Abs(m_Speed)<2.5f && !m_Crew.SwapSeats()) ToggleEscort();
            }
            if(m_RequestedTakeover && Mathf.Abs(m_Speed)<2.5f)
            { m_Crew.SwapSeats();m_RequestedTakeover=false; }
            if (m_Crew.AllyDriving)
            {
                m_Team.Read(transform,Mathf.Abs(m_Speed),out m_Throttle,out m_Steer,out m_Braking);
                if(m_RequestedTakeover){m_Throttle=0f;m_Braking=true;}
                return;
            }
            m_Throttle = keyboard == null ? 0f : Axis(keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed,
                keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed);
            m_Steer = keyboard == null ? 0f : Axis(keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed,
                keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed);
            m_Braking = keyboard != null && (keyboard.spaceKey.isPressed || keyboard.leftShiftKey.isPressed);
            if (pad != null)
            {
                float throttle = pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
                if (Mathf.Abs(throttle) > .07f) m_Throttle = throttle;
                float steer = pad.leftStick.x.ReadValue();
                if (Mathf.Abs(steer) > .12f) m_Steer = steer;
                m_Braking |= pad.buttonEast.isPressed;
            }
            if (m_Escort) m_Throttle=Mathf.Clamp(m_Throttle,-.45f,.59f);
        }

        static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);

        void Enter(CharacterController driver)
        {
            if (!isActiveAndEnabled || HasDriver || !driver || !ChaseCamera || !DriverSeat.Seat || !MountedPlayerAvatar) return;
            m_Player = driver;
            m_MountedFrame = Time.frameCount;
            PlayerRide = this;
            vehicleInput=driver.GetComponent<PlayerInputHandler>();
            vehicleInput?.SetMountedControl(this,GameplayControlContext.Hovercraft);
            mountedInvasion = FindAnyObjectByType<MarsInvasion>();
            m_PlayerControllerEnabled = driver.enabled;
            bool hasPassengerSeat = !SoloVariant && (!mountedInvasion || !mountedInvasion.UsesShadowsHovercraft(this)) && PassengerSeat.Seat && PassengerSeat.Seat != DriverSeat.Seat &&
                (PassengerSeat.Seat.position - DriverSeat.Seat.position).sqrMagnitude >= .65f * .65f;
            var invited = mountedInvasion && hasPassengerSeat ? mountedInvasion.PickupAlly : null;
            Vector3 boardingPoint = IsMissionBoarding ? transform.position : driver.transform.position;
            if (invited && (invited.transform.position - boardingPoint).sqrMagnitude < 8.5f * 8.5f &&
                MountedVehicleCrew.CanBoard(invited, invited: true))
                mountedInvasion.BoardPickupAlly(invited);
            else invited = null;
            nextMountedScan = nextMountedShot = lastMountedShot = 0f;
            var passenger = hasPassengerSeat && (invited || !VehicleTeamTravel.SoloHeld) ? PassengerSeat : default;
            m_Crew.Board(MountedPlayerAvatar, DriverSeat, passenger, boardingPoint, 8.5f, invited);
            driver.gameObject.SetActive(false);
            UpdateRiderView();
            ChaseCamera.tag = "MainCamera";
            ChaseCamera.enabled = true;
            PhotoMode.BeginMounted(ChaseCamera, driver.GetComponent<PlayerCharacterController>());
            if (m_Listener) m_Listener.enabled = true;
        }

        void FixedUpdate()
        {
            if (!HasDriver) return;
            float dt = Time.fixedDeltaTime;
            float desiredSpeed = m_Braking ? 0f : m_Throttle * TopSpeed * (m_Throttle < 0f ? .26f : 1f);
            m_Speed = Mathf.MoveTowards(m_Speed, desiredSpeed, (m_Braking ? 21f : 9f) * dt);
            float turn = m_Steer * Mathf.Lerp(98f, 47f, Mathf.Abs(m_Speed) / TopSpeed);
            Quaternion heading = m_Body.rotation * Quaternion.Euler(0f, turn * dt, 0f);
            m_Body.MoveRotation(heading);
            Vector3 motion = heading * Vector3.forward * m_Speed * dt;
            if (ExpresswayFlight && IsDriving)
            {
                motion.y = Mathf.Clamp(liftInput,-1f,1f)*12f*dt;
                if (TryGround(m_Body.position+motion,out var deck) && deck+HoverHeight<=m_Body.position.y+.65f)
                    motion.y = Mathf.Max(motion.y,deck+HoverHeight-m_Body.position.y);
                motion.y = Mathf.Min(motion.y,280f-m_Body.position.y);
            }
            if (motion.sqrMagnitude < .000001f) return;

            if (m_Body.SweepTest(motion.normalized, out var obstacle, motion.magnitude + .10f,
                QueryTriggerInteraction.Ignore) && obstacle.normal.y < .64f)
            {
                float impactSpeed = Mathf.Max(0f, -Vector3.Dot(motion.normalized, obstacle.normal)) * Mathf.Abs(m_Speed);
                m_Speed = 0f;
                m_Integrity.HitObstacle(impactSpeed, obstacle.point);
                return;
            }
            Vector3 next = m_Body.position + motion;
            if (ExpresswayFlight && IsDriving)
            {
                m_Body.MovePosition(next);
                return;
            }
            if (!TryGround(next, out float groundY) || Mathf.Abs(groundY + HoverHeight - next.y) > 1.25f)
            {
                m_Speed = 0f;
                return;
            }
            next.y = Mathf.MoveTowards(next.y, groundY + HoverHeight, 5f * dt);
            m_Body.MovePosition(next);
        }

        bool TryGround(Vector3 point, out float ground)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * 1.8f, Vector3.down, m_Hits,
                5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            ground = point.y;
            for (int i = 0; i < count; i++)
            {
                var hit = m_Hits[i];
                if (hit.transform.IsChildOf(transform) || hit.normal.y < .65f || hit.distance >= nearest) continue;
                nearest = hit.distance;
                ground = hit.point.y;
            }
            return !float.IsPositiveInfinity(nearest);
        }

        void LateUpdate()
        {
            if (!HasDriver) return;
            if (LeaningFrame)
            {
                float bank = -m_Steer * 17f * Mathf.Clamp01(Mathf.Abs(m_Speed) / 5f);
                LeaningFrame.localRotation = Quaternion.Slerp(LeaningFrame.localRotation,
                    Quaternion.Euler(0f, 0f, bank), 1f - Mathf.Exp(-8f * Time.deltaTime));
            }
            m_Crew.UpdateSeating();
            if (IsDriving) UpdateRiderView();
            if (IsDriving && !m_Crew.AllyDriving && !PhotoMode.CapturesInput && Time.timeScale > 0f &&
                (!mountedInvasion || !mountedInvasion.IsPursuitCraft(this))) TickPassengerGunner();
        }

        void UpdateRiderView()
        {
            if (!ChaseCamera) return;
            if (PhotoMode.IsActive)
            {
                RestoreRiderVisibility();
                return;
            }
            bool firstPerson = MarsInvasion.SelectedView == MarsInvasion.MissionView.FirstPerson;
            if (m_Orbit && m_Orbit.enabled == firstPerson) m_Orbit.enabled = !firstPerson;
            if (!firstPerson)
            {
                RestoreRiderVisibility();
                return;
            }

            var rider = m_Crew.Driver;
            if (rider && Time.unscaledTime >= m_NextRiderVisibilityCheck)
            {
                // UMA can finish building or replace the rider's meshes while mounted.
                m_NextRiderVisibilityCheck = Time.unscaledTime + .15f;
                foreach (var renderer in rider.GetComponentsInChildren<Renderer>())
                {
                    if (m_RiderShadows.TryAdd(renderer, renderer.shadowCastingMode))
                        renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
            }

            var seat = m_Crew.AllyDriving && PassengerSeat.Seat ? PassengerSeat.Seat : DriverSeat.Seat;
            var head = m_Crew.DriverHead;
            Vector3 eyes = head
                ? head.position + transform.up * .06f + transform.forward * .14f
                : seat.position + transform.up * .74f + transform.forward * .22f;
            ChaseCamera.transform.SetPositionAndRotation(eyes, transform.rotation);
        }

        void RestoreRiderVisibility()
        {
            foreach (var entry in m_RiderShadows)
                if (entry.Key) entry.Key.shadowCastingMode = entry.Value;
            m_RiderShadows.Clear();
            m_NextRiderVisibilityCheck = 0f;
        }

        internal void Exit()
        {
            if (!IsDriving) return;
            vehicleInput?.ClearMountedControl(this);
            if (m_Escort) m_Escort.StopEscort();
            m_Escort=null;
            var driver = m_Player;
            m_LastExitFrame = Time.frameCount;
            mountedInvasion = null;
            m_Player = null;
            if (PlayerRide == this) PlayerRide = null;
            m_RequestedTakeover=false;
            m_Speed = m_Throttle = m_Steer = 0f;
            m_Braking = false;
            RestoreRiderVisibility();
            PhotoMode.EndMounted(ChaseCamera);
            if (m_Orbit) m_Orbit.enabled = false;
            if (m_Listener) m_Listener.enabled = false;
            if (ChaseCamera) ChaseCamera.enabled = false;
            m_Crew.Exit(transform, transform.TransformPoint(new Vector3(1.65f, 0f, -.65f)));
            if (LeaningFrame) LeaningFrame.localRotation = Quaternion.identity;
            Vector3 exit = MountedVehicleCrew.Ground(transform, transform.TransformPoint(new Vector3(-1.65f, 0f, 0f)), driver.transform);
            driver.enabled = false;
            driver.transform.SetPositionAndRotation(exit, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            driver.gameObject.SetActive(true);
            driver.enabled = m_PlayerControllerEnabled;
        }

        void OnDisable()
        {
            if (m_Team.IsEscorting) StopEscort();
            Exit();
        }

        void ToggleEscort()
        {
            if (m_Escort) {m_Escort.StopEscort();m_Escort=null;return;}
            var ally=VehicleTeamTravel.FindDriver(transform.position);
            if (!ally) return;
            float distance=29f*29f;
            foreach (var candidate in FindObjectsByType<FAHHoverbike>())
            {
                if (candidate==this || !candidate.SoloVariant || candidate.HasDriver || !candidate.DriverSeat.Seat) continue;
                float sqr=(candidate.transform.position-ally.transform.position).sqrMagnitude;
                if (sqr>=distance) continue;
                m_Escort=candidate;
                distance=sqr;
            }
            if (!m_Escort) return;
            m_Escort.m_Crew.Board(null,default,m_Escort.DriverSeat,ally.transform.position,29f,ally);
            if (m_Escort.m_Crew.PassengerCompanion) m_Escort.m_Team.Follow(transform);
            else m_Escort=null;
        }

        void StopEscort()
        {
            m_Team.Stop();
            m_Speed=m_Throttle=m_Steer=0f;
            m_Crew.Exit(transform,transform.TransformPoint(new Vector3(1.65f,0f,-.65f)));
        }

        void OnGUI()
        {
            if (m_Team.IsEscorting || FieldTerminal.CapturesInput ||
                PhotoMode.IsActive || !vehicleInput || (!IsDriving && !vehicleInput.OwnsContextInteraction(this))) return;
            string use = vehicleInput.BindingName(UnifiedControl.Interact, vehicleInput.UsesGamepad);
            string crewCommand = vehicleInput.BindingName(UnifiedControl.Companion, vehicleInput.UsesGamepad);
            m_PromptStyle ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
            string hint = IsDriving
                ? $"Right mouse / right stick · Orbit    Space / B · Brake    {use} · Dismount"
                : IsMissionBoarding ? $"{use} · Board {VehicleLabel}" : $"{use} · Ride {VehicleLabel}";
            if (ExpresswayFlight && IsDriving) hint = $"PgUp / PgDn or D-pad · Fly    Space / B · Brake    {use} · Land and dismount";
            GUI.Box(new Rect((Screen.width - 560f) * .5f, Screen.height - 70f, 560f, 31f), hint, m_PromptStyle);
            if (IsDriving && (!mountedInvasion || !mountedInvasion.IsPursuitCraft(this)))
                GUI.Box(new Rect((Screen.width-510)*.5f,Screen.height-105,510,27),
                    m_Crew.AllyDriving ? $"Ally driving to map waypoint · {crewCommand} request the wheel" :
                    m_Crew.PassengerCompanion ? $"{crewCommand} · Swap driver when stopped" :
                    m_Escort ? $"Ally escort active · {crewCommand} to park escort" : $"{crewCommand} · Ask nearby ally to take a spare solo hovercraft");
        }
    }
}
