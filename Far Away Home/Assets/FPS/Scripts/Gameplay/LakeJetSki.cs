using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class LakeJetSki : MonoBehaviour
    {
        public LakeWaves Lake;
        public LakeRaceCourse Course;
        public bool AIRacer;
        public GameObject FallbackRider;
        public int NextGate=1,Laps;
        public float FinishedAt=-1;
        public AudioSource Engine;
        public ParticleSystem Spray;
        bool aiSeated;
        internal bool CinematicControl;
        internal CompanionBedSleep InvitedRider;
        internal bool Carries(Transform actor) => m_Crew.Passenger == actor;
        internal void FinishVoice(){if(m_Crew.Passenger)m_Crew.Passenger.GetComponent<RoseyGameplayVoice>()?.QueueRaceFinish();}
        public bool HasCompanion=>m_Crew.Passenger!=null;
        WaterActivityWardrobe clothing;
        Transform dressedPassenger;
        public GameObject MountedPlayerAvatar;
        public VehicleSeatPose DriverSeat, PassengerSeat;
        public Transform LeaningFrame;
        public Camera ChaseCamera;
        [Min(2f)] public float TopSpeed = 20f;
        [Min(1f)] public float EnterDistance = 3.5f;
        [Min(.25f)] public float HoverHeight = .66f;

        readonly MountedVehicleCrew m_Crew = new MountedVehicleCrew();
        readonly RaycastHit[] m_Hits = new RaycastHit[20];
        Rigidbody m_Body;
        AudioListener m_Listener;
        MarsRoverOrbitCamera m_Orbit;
        CharacterController m_Player;
        float m_Speed, m_Throttle, m_Steer;
        bool m_Braking, m_PlayerControllerEnabled;
        int m_LastExitFrame = -1;
        GUIStyle m_PromptStyle;
        PlayerInputHandler boardingInput;
        float nextBoardingBind;

        public bool IsDriving => m_Player != null;
        public float CurrentSpeed => m_Speed;
        public float CurrentThrottle => m_Throttle;
        internal LakeFishing BoatFishing;
        internal Transform BoatDock;
        internal bool IsFishingBoat => BoatDock != null;
        internal bool FishingMode { get; private set; }
        Vector3 mooredPosition, helmPosition;
        Quaternion mooredRotation, helmRotation;

        BoxCollider boatHull, dockDeck;

        internal void ConfigureBoat(Transform dock, LakeFishing fishing, BoxCollider hull, BoxCollider deck)
        {
            BoatDock = dock;
            boatHull = hull;
            dockDeck = deck;
            BoatFishing = fishing;
            mooredPosition = transform.position;
            mooredRotation = transform.rotation;
            helmPosition = DriverSeat.Seat.localPosition;
            helmRotation = DriverSeat.Seat.localRotation;
        }

        void SetFishingMode(bool enabled)
        {
            if (FishingMode == enabled) return;
            FishingMode = enabled;
            m_Throttle = m_Steer = m_Speed = 0f;
            m_Braking = false;
            if (BoatFishing) BoatFishing.ResetCast();
            var seat = DriverSeat.Seat;
            if (enabled)
            {
                seat.SetPositionAndRotation(BoatFishing.transform.position + transform.up * .32f,
                    BoatFishing.transform.rotation);
            }
            else seat.SetLocalPositionAndRotation(helmPosition, helmRotation);
            if (m_Orbit)
            {
                m_Orbit.enabled = false;
                m_Orbit.Target = enabled ? BoatFishing.transform : transform;
                m_Orbit.Distance = enabled ? 5.2f : 9f;
                m_Orbit.enabled = IsDriving;
            }
        }

        void Awake()
        {
            m_Body = GetComponent<Rigidbody>();
            m_Body.isKinematic = true;
            m_Body.useGravity = false;
            m_Body.interpolation = RigidbodyInterpolation.Interpolate;
            if (!ChaseCamera) return;
            ChaseCamera.enabled = false;
            m_Orbit = ChaseCamera.GetComponent<MarsRoverOrbitCamera>();
            if (m_Orbit) m_Orbit.enabled = false;
            m_Listener = ChaseCamera.GetComponent<AudioListener>();
            if (m_Listener) m_Listener.enabled = false;
        }

        void Update()
        {
            if(AIRacer || CinematicControl || LakeRaceIntroduction.IsActive)return;
            if (Time.timeScale <= 0f || FieldTerminal.CapturesInput || PhotoMode.CapturesInput || PlayerCompanionActivities.IsActive) return;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            bool interact = (keyboard != null && keyboard.eKey.wasPressedThisFrame) ||
                            (pad != null && pad.buttonSouth.wasPressedThisFrame);
            if (!IsDriving)
            {
                if (!boardingInput && Time.unscaledTime >= nextBoardingBind)
                {
                    nextBoardingBind = Time.unscaledTime + .5f;
                    BindBoarding();
                }
                return;
            }
            if (IsFishingBoat)
            {
                bool toggleFishing = keyboard?.tKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true;
                if (toggleFishing && (FishingMode || Mathf.Abs(m_Speed) < .75f))
                {
                    SetFishingMode(!FishingMode);
                    return;
                }
                if (FishingMode)
                {
                    if (boardingInput && boardingInput.Pressed(UnifiedControl.Interact)) BoatFishing.UseFromBoat();
                    return;
                }
            }
            if((keyboard?.rKey.wasPressedThisFrame==true||pad?.buttonWest.wasPressedThisFrame==true)&&Course){if(Course.Racing||Course.CountingDown)Course.CancelRace();else Course.StartRace();}
            if (interact && Mathf.Abs(m_Speed) < 2.5f)
            {
                Exit();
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
        }

        static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);

        void BindBoarding()
        {
            var player = FindAnyObjectByType<PlayerCharacterController>();
            if (!player || player.gameObject.scene != gameObject.scene ||
                !player.TryGetComponent(out boardingInput)) return;
            var anchor = IsFishingBoat ? BoatDock : transform;
            boardingInput.RegisterContextInteraction(this, anchor, IsFishingBoat ? "Board Helix Rescue" : "Ride jet ski", EnterDistance, IsFishingBoat ? 31 : 19,
                () => TryGetDriver(out _), () =>
                {
                    if (TryGetDriver(out var driver)) Enter(driver);
                }, requiresFocus: false);
        }

        bool TryGetDriver(out CharacterController driver)
        {
            driver = null;
            if (IsDriving || AIRacer || CinematicControl || LakeRaceIntroduction.IsActive ||
                PhotoMode.CapturesInput || Time.frameCount == m_LastExitFrame) return false;
            var camera = Camera.main;
            if (!camera || (camera.transform.position - (IsFishingBoat ? BoatDock.position : transform.position)).sqrMagnitude >
                EnterDistance * EnterDistance) return false;
            driver = camera.GetComponentInParent<CharacterController>();
            return driver && driver.TryGetComponent<PlayerInputHandler>(out var input) &&
                input.CanProcessInput() && !input.ActivityCapturesInput &&
                (IsFishingBoat || !LakeFishing.ReservesInteraction(Lake, driver.transform.position));
        }

        public void Enter(CharacterController driver)
        {
            if (IsDriving || !driver || !ChaseCamera || !DriverSeat.Seat || !MountedPlayerAvatar) return;
            m_Player = driver;
            if (IsFishingBoat && driver.TryGetComponent(out boardingInput))
                boardingInput.SetMountedControl(this, GameplayControlContext.GroundVehicle);
            m_PlayerControllerEnabled = driver.enabled;
            m_Crew.Board(MountedPlayerAvatar, DriverSeat, CinematicControl ? default : PassengerSeat, driver.transform.position, 8f);
            driver.gameObject.SetActive(false);
            if (m_Orbit) m_Orbit.enabled = true;
            ChaseCamera.tag = "MainCamera";
            ChaseCamera.enabled = true;
            PhotoMode.BeginMounted(ChaseCamera, driver.GetComponent<PlayerCharacterController>());
            if (m_Listener) m_Listener.enabled = true;
        }

        public void SeatAI(){if(aiSeated)return;m_Crew.Board(null,default,DriverSeat,Course.Dock.position,80,InvitedRider?InvitedRider.GetComponent<MainHubFemaleSoldierCompanion>():null);if(!m_Crew.Passenger&&FallbackRider)m_Crew.Board(FallbackRider,DriverSeat,default,Course.Dock.position,playerDriver:false);aiSeated=true;}
        public void ResetRacer(Vector3 point,Quaternion rotation){m_Speed=m_Throttle=m_Steer=0;NextGate=1;Laps=0;FinishedAt=-1;m_Body.position=point;m_Body.rotation=rotation;transform.SetPositionAndRotation(point,rotation);}
        public void ReleaseAI(){m_Crew.Exit(transform,Course.Dock.position);ClearWaterWardrobe();aiSeated=false;}
        void FixedUpdate(){if(!Lake || CinematicControl)return;float dt=Time.fixedDeltaTime;
            if(AIRacer){if(Course&&Course.Racing&&FinishedAt<0){var d=Course.Gates[NextGate].position-transform.position;d.y=0;float angle=Vector3.SignedAngle(transform.forward,d,Vector3.up);m_Steer=Mathf.Clamp(angle/32,-1,1);m_Throttle=Mathf.Lerp(.55f,.91f,1-Mathf.Clamp01(Mathf.Abs(angle)/80));}else{m_Steer=0;m_Throttle=0;}}
            bool moving=IsDriving && !FishingMode ||(AIRacer&&Course&&Course.Racing&&FinishedAt<0);
            float target=moving&&!m_Braking?m_Throttle*TopSpeed*(m_Throttle<0?.26f:1):0;if(Course&&Course.CountingDown)target=0;
            m_Speed=Mathf.MoveTowards(m_Speed,target,(m_Braking?16:7)*dt);
            float yaw=m_Body.rotation.eulerAngles.y+(moving?m_Steer*Mathf.Lerp(95,48,Mathf.Abs(m_Speed)/TopSpeed)*dt:0);
            var heading=Quaternion.Euler(0,yaw,0);var motion=heading*Vector3.forward*m_Speed*dt;
            if(motion.sqrMagnitude>.000001f&&m_Body.SweepTest(motion.normalized,out var obstacle,motion.magnitude+.08f,QueryTriggerInteraction.Ignore)&&obstacle.normal.y<.6f){motion=Vector3.zero;m_Speed*=.6f;}
            var next=Lake.ClampToWater(m_Body.position+motion, IsFishingBoat ? .98f : .92f);next.y=Mathf.Lerp(m_Body.position.y,Lake.HeightAt(next)+.03f,1-Mathf.Exp(-7*dt));
            if (boatHull && dockDeck)
            {
                // Check the proposed hull footprint, including turns while stationary.
                var testPosition = next;
                testPosition.y = dockDeck.bounds.center.y - boatHull.center.y;
                if (Physics.ComputePenetration(boatHull, testPosition, heading, dockDeck,
                    dockDeck.transform.position, dockDeck.transform.rotation, out _, out _))
                {
                    m_Speed = 0f;
                    next = m_Body.position;
                    heading = Quaternion.Euler(0f, m_Body.rotation.eulerAngles.y, 0f);
                }
            }
            m_Body.MovePosition(next);m_Body.MoveRotation(Quaternion.FromToRotation(Vector3.up,Lake.NormalAt(next))*heading);
            if(Engine){Engine.volume=moving?.06f+Mathf.Abs(m_Speed)/TopSpeed*.16f:0;Engine.pitch=.7f+Mathf.Abs(m_Speed)/TopSpeed*.9f;}
            if(Spray){var emission=Spray.emission;emission.rateOverTime=Mathf.Abs(m_Speed)*2.5f;}
        }

        void LateUpdate()
        {
            if (!IsDriving && !AIRacer) return;
            if (LeaningFrame)
            {
                float bank = -m_Steer * 17f * Mathf.Clamp01(Mathf.Abs(m_Speed) / 5f);
                LeaningFrame.localRotation = Quaternion.Slerp(LeaningFrame.localRotation,
                    Quaternion.Euler(0f, 0f, bank), 1f - Mathf.Exp(-8f * Time.deltaTime));
            }
            m_Crew.UpdateSeating();
            if (m_Crew.Passenger == dressedPassenger) return;
            ClearWaterWardrobe();
            dressedPassenger=m_Crew.Passenger;
            clothing=WaterActivityWardrobe.Acquire(dressedPassenger);
        }

        void ClearWaterWardrobe()
        {
            clothing?.Dispose();
            clothing=null;
            dressedPassenger=null;
        }

        public void Exit()
        {
            if (!IsDriving) return;
            if (IsFishingBoat)
            {
                SetFishingMode(false);
                if (boardingInput) boardingInput.ClearMountedControl(this);
            }
            ClearWaterWardrobe();
            var driver = m_Player;
            m_LastExitFrame = Time.frameCount;
            m_Player = null;
            m_Speed = m_Throttle = m_Steer = 0f;
            m_Braking = false;
            PhotoMode.EndMounted(ChaseCamera);
            if (m_Orbit) m_Orbit.enabled = false;
            if (m_Listener) m_Listener.enabled = false;
            if (ChaseCamera) ChaseCamera.enabled = false;
            m_Crew.Exit(transform, transform.TransformPoint(new Vector3(1.65f, 0f, -.65f)));
            if (LeaningFrame) LeaningFrame.localRotation = Quaternion.identity;
            if(Course&&(Course.Racing||Course.CountingDown))Course.CancelRace();
            Vector3 exit = IsFishingBoat ? BoatDock.position :
                Course ? Course.Dock.position : transform.position+Vector3.left*2;
            if (IsFishingBoat)
            {
                m_Body.position = mooredPosition;
                m_Body.rotation = mooredRotation;
                transform.SetPositionAndRotation(mooredPosition, mooredRotation);
            }
            driver.enabled = false;
            driver.transform.SetPositionAndRotation(exit, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            driver.gameObject.SetActive(true);
            driver.enabled = m_PlayerControllerEnabled;
        }

        void OnDisable(){Exit();if(AIRacer&&aiSeated)ReleaseAI();}

        void OnGUI()
        {
            if (LakeRaceIntroduction.IsActive || AIRacer || PhotoMode.IsActive || (!IsDriving && (!boardingInput || !boardingInput.OwnsContextInteraction(this)))) return;
            if (FieldTerminal.CapturesInput) return;
            if (IsFishingBoat)
            {
                ReadableGameText.DrawNotice(IsDriving
                    ? FishingMode ? "T / Y · Return to helm" :
                        (Mathf.Abs(m_Speed) <= .75f ? "T / Y · Anchor and fish    E / A · Return to dock" : "Space / B · Brake")
                    : $"{boardingInput.BindingName(UnifiedControl.Interact, boardingInput.UsesGamepad)} · Board Helix Rescue", .91f);
                return;
            }
            m_PromptStyle ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
            float uiScale=Mathf.Clamp(Screen.height/900f,.7f,1.8f);m_PromptStyle.fontSize=Mathf.RoundToInt(20*uiScale);
            string hint = IsDriving
                ? "R / X · Race or cancel    Space / B · Brake    E / A · Return to dock"
                : $"{boardingInput.BindingName(UnifiedControl.Interact, boardingInput.UsesGamepad)} · Ride jet ski";
            GUI.Box(new Rect((Screen.width - 760f*uiScale) * .5f, Screen.height - 74f*uiScale, 760f*uiScale, 40f*uiScale), hint, m_PromptStyle);
        }
    }
}
