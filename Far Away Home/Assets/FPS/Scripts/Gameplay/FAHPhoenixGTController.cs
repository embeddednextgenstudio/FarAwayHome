using UnityEngine;
using Unity.FPS.Gameplay;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FarAwayHome.Gameplay
{
    /// <summary>Opt-in four-wheel supercar. Uses existing player only while entering/exiting.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class FAHPhoenixGTController : MonoBehaviour
    {
        public WheelCollider FrontLeft, FrontRight, RearLeft, RearRight;
        public Transform FrontLeftVisual, FrontRightVisual, RearLeftVisual, RearRightVisual;
        public Transform ExitPoint;
        public Camera ChaseCamera;
        public GameObject MountedPlayerAvatar;
        public VehicleSeatPose DriverSeat, PassengerSeat;
        [Header("Engine Audio")]
        public AudioSource EngineAudio;
        [Range(.1f,2f)] public float IdlePitch = .75f;
        [Range(.1f,3f)] public float HighRpmPitch = 1.8f;
        [Range(0f,1f)] public float IdleVolume = .35f;
        [Range(0f,1f)] public float DrivingVolume = .85f;
        [Header("Driving")]
        public float MotorTorque = 1700f;
        public float BrakeTorque = 3500f;
        public float HandbrakeTorque = 5500f;
        public float MaxSpeedKmh = 220f;
        public float SteeringAngle = 30f;
        public float EnterDistance = 3.5f;
        public KeyCode InteractKey = KeyCode.E;
        public KeyCode HandbrakeKey = KeyCode.Space;
        public bool IsDriving { get; private set; }

        Rigidbody body;
        Transform[] stockWheelPivots;
        WheelCollider[] stockWheelColliders;
        float[] stockWheelRadius, stockWheelRoll;
        Vector3[] stockWheelLastPosition;
        AudioListener chaseListener;
        MarsRoverOrbitCamera orbit;
        bool playerControllerEnabled;
        GameObject player;
        readonly MountedVehicleCrew crew = new MountedVehicleCrew();
        float throttle, steer;
        bool brake, handbrake;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.centerOfMass = new Vector3(0,-.45f,0);
            BindStockWheels();
            if (ChaseCamera)
            {
                ChaseCamera.enabled = false;
                orbit = ChaseCamera.GetComponent<MarsRoverOrbitCamera>();
                if (!orbit)
                {
                    orbit = ChaseCamera.gameObject.AddComponent<MarsRoverOrbitCamera>();
                    orbit.Target = transform;
                    orbit.Height = 1.28f;
                    orbit.FollowVehicleHeading = true;
                    orbit.MouseSensitivity = 30f;
                }
                orbit.enabled = false;
                chaseListener = ChaseCamera.GetComponent<AudioListener>();
                if (chaseListener) chaseListener.enabled = false;
            }
            if (EngineAudio) { EngineAudio.loop = true; EngineAudio.playOnAwake = false; }
        }
        void Update()
        {
            if (Time.timeScale <= 0f || PhotoMode.CapturesInput || PlayerCompanionActivities.IsActive) return;
            UpdateEngineAudio();
            if (!IsDriving)
            {
                Camera cam = Camera.main;
                if (cam && PressedInteract() &&
                    Vector3.Distance(cam.transform.position,transform.position) <= EnterDistance)
                {
                    var controller = cam.GetComponentInParent<CharacterController>();
                    if (controller && controller.TryGetComponent<PlayerInputHandler>(out var input) &&
                        input.CanProcessInput() && !input.ActivityCapturesInput)
                        Enter(controller);
                }
                return;
            }
            throttle = ForwardAxis();
            steer = SideAxis();
            brake = BrakePressed() || GamepadBraking();
            handbrake = HandbrakePressed();
            if (PressedInteract() && body.linearVelocity.magnitude < 2.5f) Exit();
        }
        void FixedUpdate()
        {
            if (!FrontLeft || !FrontRight || !RearLeft || !RearRight) return;
            float speed = body.linearVelocity.magnitude * 3.6f;
            float turn = steer * Mathf.Lerp(SteeringAngle,SteeringAngle*.35f,
                Mathf.InverseLerp(0,MaxSpeedKmh,speed));
            FrontLeft.steerAngle = IsDriving ? turn : 0f;
            FrontRight.steerAngle = IsDriving ? turn : 0f;
            float torque = IsDriving && speed < MaxSpeedKmh ? throttle * MotorTorque : 0f;
            RearLeft.motorTorque = torque;
            RearRight.motorTorque = torque;
            float stopping = IsDriving && brake ? BrakeTorque : 0f;
            FrontLeft.brakeTorque = stopping;
            FrontRight.brakeTorque = stopping;
            RearLeft.brakeTorque = handbrake && IsDriving ? HandbrakeTorque : stopping;
            RearRight.brakeTorque = handbrake && IsDriving ? HandbrakeTorque : stopping;
        }
        void LateUpdate()
        {
            WheelVisual(FrontLeft,FrontLeftVisual);
            WheelVisual(FrontRight,FrontRightVisual);
            WheelVisual(RearLeft,RearLeftVisual);
            WheelVisual(RearRight,RearRightVisual);
            UpdateStockWheels();
            if (IsDriving) crew.UpdateSeating();
        }
        void BindStockWheels()
        {
            stockWheelColliders = new[] { FrontLeft, FrontRight, RearLeft, RearRight };
            stockWheelPivots = new Transform[stockWheelColliders.Length];
            stockWheelRadius = new float[stockWheelPivots.Length];
            stockWheelRoll = new float[stockWheelPivots.Length];
            stockWheelLastPosition = new Vector3[stockWheelPivots.Length];
            Transform[] assigned = { FrontLeftVisual, FrontRightVisual, RearLeftVisual, RearRightVisual };
            string[] names = { "Sport FL", "Sport FR", "Sport RL", "Sport RR" };
            Transform[] model = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < names.Length; i++)
            {
                if (assigned[i] || !stockWheelColliders[i]) continue;
                Transform tire = System.Array.Find(model, part => part.name == names[i] + " Tyre");
                Transform rim = System.Array.Find(model, part => part.name == names[i] + " Rim");
                if (!tire || !rim || !tire.TryGetComponent<Renderer>(out var renderer)) continue;

                Transform pivot = new GameObject(names[i] + " Wheel Visual Pivot").transform;
                pivot.SetParent(transform, false);
                pivot.position = renderer.bounds.center;
                pivot.rotation = stockWheelColliders[i].transform.rotation;
                tire.SetParent(pivot, true);
                rim.SetParent(pivot, true);
                stockWheelPivots[i] = pivot;
                stockWheelRadius[i] = Mathf.Max(.1f, renderer.bounds.extents.y);
                stockWheelLastPosition[i] = pivot.position;
            }
        }

        void UpdateStockWheels()
        {
            for (int i = 0; i < stockWheelPivots.Length; i++)
            {
                if (!stockWheelPivots[i] || !stockWheelColliders[i]) continue;
                Transform pivot = stockWheelPivots[i];
                var wheel = stockWheelColliders[i];
                Quaternion steering = wheel.transform.rotation * Quaternion.Euler(0f, wheel.steerAngle, 0f);
                Vector3 position = pivot.position;
                float travel = Vector3.Dot(position - stockWheelLastPosition[i], steering * Vector3.forward);
                stockWheelLastPosition[i] = position;
                if (Mathf.Abs(travel) < 12f)
                    stockWheelRoll[i] = Mathf.Repeat(stockWheelRoll[i] + travel / stockWheelRadius[i] * Mathf.Rad2Deg, 360f);
                pivot.rotation = steering * Quaternion.AngleAxis(stockWheelRoll[i], Vector3.right);
            }
        }

        static void WheelVisual(WheelCollider wheel,Transform visual)
        {
            if (!wheel || !visual) return;
            wheel.GetWorldPose(out Vector3 p,out Quaternion q);
            visual.position = p;
            visual.rotation = q;
        }
        void Enter(CharacterController controller)
        {
            if (IsDriving || !controller) return;
            player = controller.gameObject;
            playerControllerEnabled = controller.enabled;
            crew.Board(MountedPlayerAvatar, DriverSeat, PassengerSeat, player.transform.position);
            // Deactivate only while driving. Restore on exit, without changing FPS scripts.
            player.SetActive(false);
            IsDriving = true;
            if (EngineAudio && EngineAudio.clip && !EngineAudio.isPlaying) EngineAudio.Play();
            if (ChaseCamera)
            {
                if (orbit) orbit.enabled = true;
                ChaseCamera.enabled = true;
                if (chaseListener) chaseListener.enabled = true;
                ChaseCamera.tag = "MainCamera";
                PhotoMode.BeginMounted(ChaseCamera, player.GetComponent<PlayerCharacterController>());
            }
        }
        internal void Exit()
        {
            IsDriving = false;
            throttle = steer = 0f;
            brake = handbrake = false;
            PhotoMode.EndMounted(ChaseCamera);
            if (orbit) orbit.enabled = false;
            if (chaseListener) chaseListener.enabled = false;
            if (ChaseCamera) ChaseCamera.enabled = false;
            if (EngineAudio) EngineAudio.Stop();
            if (player)
            {
                Vector3 destination = ExitPoint ? ExitPoint.position :
                    transform.TransformPoint(new Vector3(-2.8f,.5f,0));
                var controller = player.GetComponent<CharacterController>();
                if (controller) controller.enabled = false;
                player.transform.SetPositionAndRotation(MountedVehicleCrew.GroundOutsideVehicle(transform, destination, player.transform),
                    Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
                player.SetActive(true);
                if (controller) controller.enabled = playerControllerEnabled;
            }
            player = null;
            crew.Exit(transform, transform.TransformPoint(new Vector3(2.8f, .5f, -.5f)));
        }
        void OnDisable()
        {
            if (IsDriving) Exit();
        }
        void UpdateEngineAudio()
        {
            if (!EngineAudio || !EngineAudio.clip) return;
            if (!IsDriving) return;
            float speedFactor = Mathf.Clamp01(body.linearVelocity.magnitude * 3.6f / Mathf.Max(1f,MaxSpeedKmh));
            float load = Mathf.Max(Mathf.Abs(throttle) * .6f,speedFactor);
            EngineAudio.pitch = Mathf.Lerp(EngineAudio.pitch,Mathf.Lerp(IdlePitch,HighRpmPitch,load),Time.deltaTime * 4f);
            EngineAudio.volume = Mathf.Lerp(EngineAudio.volume,Mathf.Lerp(IdleVolume,DrivingVolume,load),Time.deltaTime * 3f);
        }
        static bool PressedInteract()
        {
#if ENABLE_INPUT_SYSTEM
            if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame) return true;
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.E);
#else
            return false;
#endif
        }
        float bodySpeedForReverse() => body ? body.linearVelocity.magnitude : 0f;
        bool GamepadBraking()
        {
#if ENABLE_INPUT_SYSTEM
            return Gamepad.current != null && Gamepad.current.leftTrigger.ReadValue() > .15f &&
                bodySpeedForReverse() >= 2f;
#else
            return false;
#endif
        }
        float ForwardAxis()
        {
#if ENABLE_INPUT_SYSTEM
            if (Gamepad.current != null)
            {
                float forward = Gamepad.current.rightTrigger.ReadValue();
                float reverse = Gamepad.current.leftTrigger.ReadValue();
                // Left trigger brakes while rolling forward; reverses from near-rest.
                if (forward > .05f || reverse > .05f)
                    return forward - (reverse > .05f && bodySpeedForReverse() < 2f ? reverse : 0f);
            }
            if (Keyboard.current != null)
                return (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed ? 1f : 0f) -
                    (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed ? 1f : 0f);
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetAxisRaw("Vertical");
#else
            return 0f;
#endif
        }
        static float SideAxis()
        {
#if ENABLE_INPUT_SYSTEM
            if (Gamepad.current != null && Mathf.Abs(Gamepad.current.leftStick.x.ReadValue()) > .12f)
                return Gamepad.current.leftStick.x.ReadValue();
            if (Keyboard.current != null)
                return (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed ? 1f : 0f) -
                    (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed ? 1f : 0f);
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetAxisRaw("Horizontal");
#else
            return 0f;
#endif
        }
        static bool BrakePressed()
        {
#if ENABLE_INPUT_SYSTEM

            if (Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.LeftShift);
#else
            return false;
#endif
        }
        static bool HandbrakePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Gamepad.current != null && Gamepad.current.buttonEast.isPressed) return true;
            if (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.Space);
#else
            return false;
#endif
        }
    }
}
