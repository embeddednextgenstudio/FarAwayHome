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

        const string ViewKey = "FarAwayHome.JetSki.FirstPerson";
        float m_Yaw, m_Slip, m_Rise, m_Pitch, m_AirTime, m_LastWater, m_LookYaw, m_LookPitch, m_ChaseFov, m_ChaseNear;
        bool m_Airborne, m_FirstPerson, m_ViewActive, m_HasWater;
        Quaternion m_LastRotation;
        Transform m_HiddenHead;
        Vector3 m_HeadScale;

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
            m_FirstPerson = PlayerPrefs.GetInt(ViewKey, 0) == 1;
            m_Yaw = transform.eulerAngles.y;
            m_LastRotation = transform.rotation;
            if (!ChaseCamera) return;
            m_ChaseFov = ChaseCamera.fieldOfView;
            m_ChaseNear = ChaseCamera.nearClipPlane;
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
            if (!IsFishingBoat && (keyboard?.vKey.wasPressedThisFrame == true || pad?.leftStickButton.wasPressedThisFrame == true))
            {
                m_FirstPerson = !m_FirstPerson;
                PlayerPrefs.SetInt(ViewKey, m_FirstPerson ? 1 : 0);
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
        public void ResetRacer(Vector3 point,Quaternion rotation){m_Speed=m_Throttle=m_Steer=m_Slip=m_Rise=m_Pitch=m_AirTime=0;m_Airborne=m_HasWater=false;m_Yaw=rotation.eulerAngles.y;m_LastRotation=rotation;NextGate=1;Laps=0;FinishedAt=-1;m_Body.position=point;m_Body.rotation=rotation;transform.SetPositionAndRotation(point,rotation);}
        public void ReleaseAI(){m_Crew.Exit(transform,Course.Dock.position);ClearWaterWardrobe();aiSeated=false;}
        void FixedUpdate(){if(!Lake || CinematicControl)return;float dt=Time.fixedDeltaTime;
            if(AIRacer){if(Course&&Course.Racing&&FinishedAt<0){var d=Course.Gates[NextGate].position-transform.position;d.y=0;float angle=Vector3.SignedAngle(transform.forward,d,Vector3.up);m_Steer=Mathf.Clamp(angle/32,-1,1);m_Throttle=Mathf.Lerp(.55f,.91f,1-Mathf.Clamp01(Mathf.Abs(angle)/80));}else{m_Steer=0;m_Throttle=0;}}
            bool moving=IsDriving && !FishingMode ||(AIRacer&&Course&&Course.Racing&&FinishedAt<0);
            float target=moving&&!m_Braking?m_Throttle*TopSpeed*(m_Throttle<0?.26f:1):0;if(Course&&Course.CountingDown)target=0;
            bool ski=!IsFishingBoat;
            // Pick up any rotation set from outside (race reset, mooring, cinematics).
            if(Quaternion.Angle(m_Body.rotation,m_LastRotation)>1f)m_Yaw=m_Body.rotation.eulerAngles.y;
            float rate=m_Braking?16:7;
            if(ski)
            {
                float ratio=Mathf.Clamp01(Mathf.Abs(m_Speed)/TopSpeed);
                bool powering=Mathf.Abs(target)>Mathf.Abs(m_Speed)&&target*m_Speed>=0;
                // Hard launch that tails off, water drag when coasting, reverse bucket to brake.
                rate=m_Braking?11f:powering?Mathf.Lerp(10f,3f,ratio*ratio):1.5f+m_Speed*m_Speed*.012f;
                if(m_Airborne)rate=.5f;
            }
            m_Speed=Mathf.MoveTowards(m_Speed,target,rate*dt);
            float turn=moving?m_Steer*Mathf.Lerp(95,48,Mathf.Abs(m_Speed)/TopSpeed)*dt:0;
            if(ski)
            {
                // A jet drive steers with thrust: lift off the throttle and you mostly carry straight on.
                float authority=Mathf.Max(Mathf.Clamp01(Mathf.Abs(m_Throttle)*2f),.3f*Mathf.Clamp01(Mathf.Abs(m_Speed)/6f));
                turn*=m_Airborne?0f:authority;
                // Momentum keeps its old direction for a moment, so the stern slides in turns.
                float radians=turn*Mathf.Deg2Rad, forward=m_Speed;
                m_Slip=(m_Slip*Mathf.Cos(radians)-forward*Mathf.Sin(radians))*Mathf.Exp(-(m_Airborne?0f:AIRacer?7f:3.2f)*dt);
            }
            else m_Slip=0;
            m_Yaw+=turn;
            var heading=Quaternion.Euler(0,m_Yaw,0);var motion=heading*new Vector3(m_Slip,0,m_Speed)*dt;
            if(motion.sqrMagnitude>.000001f&&m_Body.SweepTest(motion.normalized,out var obstacle,motion.magnitude+.08f,QueryTriggerInteraction.Ignore)&&obstacle.normal.y<.6f){motion=Vector3.zero;m_Speed*=.6f;m_Slip=0;}
            var next=Lake.ClampToWater(m_Body.position+motion, IsFishingBoat ? .98f : .92f);float water=Lake.HeightAt(next)+.03f;
            if(ski)next.y=Float(water,dt);
            else next.y=Mathf.Lerp(m_Body.position.y,water,1-Mathf.Exp(-7*dt));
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
                    m_Yaw -= turn;
                    heading = Quaternion.Euler(0f, m_Yaw, 0f);
                }
            }
            var normal=m_Airborne?Vector3.up:Lake.NormalAt(next);
            var rotation=Quaternion.FromToRotation(Vector3.up,normal)*heading;
            if(ski)
            {
                // Negative X pitch lifts the bow.
                float bow=m_Airborne?Mathf.Clamp(-m_Rise*5f,-18f,18f):
                    moving?-Mathf.Max(0,m_Throttle)*Mathf.Lerp(8f,3f,Mathf.Abs(m_Speed)/TopSpeed):0f;
                m_Pitch=Mathf.Lerp(m_Pitch,bow,1-Mathf.Exp(-5*dt));
                rotation=Quaternion.Slerp(m_Body.rotation,rotation*Quaternion.Euler(m_Pitch,0,0),1-Mathf.Exp(-12*dt));
                m_Yaw=heading.eulerAngles.y;
            }
            m_LastRotation=rotation;
            m_Body.MovePosition(next);m_Body.MoveRotation(rotation);
            float speed01=Mathf.Clamp01(Mathf.Abs(m_Speed)/TopSpeed);
            if(Engine)
            {
                Engine.volume=moving?.06f+speed01*.16f:0;
                float pitch=.7f+speed01*.9f;
                // The impeller revs freely when it leaves the water.
                if(ski)pitch=Mathf.Lerp(Engine.pitch,.7f+speed01*.6f+Mathf.Abs(m_Throttle)*(m_Airborne?.8f:.3f),1-Mathf.Exp(-9*dt));
                Engine.pitch=pitch;
            }
            if(Spray){var emission=Spray.emission;emission.rateOverTime=m_Airborne?0:Mathf.Abs(m_Speed)*2.5f+Mathf.Abs(m_Slip)*14f;}
        }

        // Spring buoyancy plus gravity, so the hull bobs, leaves crests and lands.
        float Float(float water,float dt)
        {
            const float stiffness=60f,damping=11f,gravity=9.81f;
            float y=m_Body.position.y;
            float surfaceRise=m_HasWater?Mathf.Clamp((water-m_LastWater)/dt,-4f,4f):0f;
            m_LastWater=water;m_HasWater=true;
            float depth=water+gravity/stiffness-y;
            float accel=-gravity;
            if(depth>0)accel+=stiffness*depth-damping*(m_Rise-surfaceRise);
            m_Rise+=accel*dt;
            y+=m_Rise*dt;
            bool airborne=y>water+.22f;
            if(airborne)m_AirTime+=dt;
            else
            {
                if(m_AirTime>.25f)
                {
                    m_Speed*=.9f;
                    if(Spray)Spray.Emit(60);
                }
                m_AirTime=0;
            }
            m_Airborne=airborne;
            if(y<water-.45f){y=water-.45f;m_Rise=Mathf.Max(0,m_Rise);}
            return y;
        }

        void LateUpdate()
        {
            if (!IsDriving && !AIRacer) return;
            if (LeaningFrame)
            {
                float bank = -m_Steer * (IsFishingBoat ? 17f : 26f) * Mathf.Clamp01(Mathf.Abs(m_Speed) / (IsFishingBoat ? 5f : 12f));
                LeaningFrame.localRotation = Quaternion.Slerp(LeaningFrame.localRotation,
                    Quaternion.Euler(0f, 0f, bank), 1f - Mathf.Exp(-8f * Time.deltaTime));
            }
            m_Crew.UpdateSeating();
            UpdateView();
            if (m_Crew.Passenger == dressedPassenger) return;
            ClearWaterWardrobe();
            dressedPassenger=m_Crew.Passenger;
            clothing=WaterActivityWardrobe.Acquire(dressedPassenger);
        }

        void UpdateView()
        {
            if (!IsDriving || IsFishingBoat || !ChaseCamera) return;
            if (PhotoMode.IsActive) { if (m_ViewActive) EndFirstPerson(false); return; }
            if (!m_FirstPerson)
            {
                if (m_ViewActive) EndFirstPerson(true);
                return;
            }
            var seat = DriverSeat.Seat;
            var head = m_Crew.DriverHead;
            if (!m_ViewActive)
            {
                m_ViewActive = true;
                m_LookYaw = m_LookPitch = 0f;
                if (m_Orbit) m_Orbit.enabled = false;
            }
            if (head && m_HiddenHead != head)
            {
                // Shrink the rider's own head so it cannot block the lens.
                m_HiddenHead = head;
                m_HeadScale = head.localScale;
                head.localScale = Vector3.one * .001f;
            }
            if (Time.timeScale <= 0f) return;

            var mouse = Mouse.current;
            var pad = Gamepad.current;
            Vector2 look = Vector2.zero;
            if (mouse != null && mouse.rightButton.isPressed) look = mouse.delta.ReadValue() * .12f;
            if (pad != null) look += pad.rightStick.ReadValue() * (120f * Time.unscaledDeltaTime);
            m_LookYaw = Mathf.Clamp(m_LookYaw + look.x, -110f, 110f);
            m_LookPitch = Mathf.Clamp(m_LookPitch - look.y, -35f, 45f);
            if (look.sqrMagnitude < .0001f)
            {
                float settle = Mathf.Exp(-3f * Time.deltaTime);
                m_LookYaw *= settle;
                m_LookPitch *= settle;
            }

            Vector3 eye = head ? head.position : seat.position + transform.up * .72f;
            eye += transform.up * .1f + transform.forward * .1f;
            // Damp the hull's pitch and roll to keep the horizon comfortable.
            var level = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            var view = Quaternion.Slerp(level, transform.rotation, .45f);
            ChaseCamera.transform.SetPositionAndRotation(eye, view * Quaternion.Euler(m_LookPitch + 6f, m_LookYaw, 0f));
            ChaseCamera.nearClipPlane = .05f;
            ChaseCamera.fieldOfView = Mathf.Lerp(72f, 82f, Mathf.Clamp01(Mathf.Abs(m_Speed) / TopSpeed));
        }

        void EndFirstPerson(bool restoreChase)
        {
            m_ViewActive = false;
            if (m_HiddenHead) m_HiddenHead.localScale = m_HeadScale;
            m_HiddenHead = null;
            if (ChaseCamera) { ChaseCamera.fieldOfView = m_ChaseFov; ChaseCamera.nearClipPlane = m_ChaseNear; }
            if (restoreChase && m_Orbit) m_Orbit.enabled = true;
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
            if (m_ViewActive) EndFirstPerson(false);
            m_Slip = m_Rise = m_Pitch = m_AirTime = 0f;
            m_Airborne = m_HasWater = false;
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
                ? "R / X · Race or cancel    Space / B · Brake    V / L3 · View    E / A · Return to dock"
                : $"{boardingInput.BindingName(UnifiedControl.Interact, boardingInput.UsesGamepad)} · Ride jet ski";
            GUI.Box(new Rect((Screen.width - 900f*uiScale) * .5f, Screen.height - 74f*uiScale, 900f*uiScale, 40f*uiScale), hint, m_PromptStyle);
        }
    }
}
