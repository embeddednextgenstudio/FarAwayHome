using UnityEngine;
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
        GameObject player;
        Transform playerCamera;
        Vector3 lastPlayerPosition;
        Quaternion lastPlayerRotation;
        float throttle, steer;
        bool brake, handbrake;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.centerOfMass = new Vector3(0,-.45f,0);
            if (ChaseCamera) ChaseCamera.enabled = false;
        }
        void Update()
        {
            if (!IsDriving)
            {
                Camera cam = Camera.main;
                if (cam && PressedInteract() &&
                    Vector3.Distance(cam.transform.position,transform.position) <= EnterDistance)
                {
                    var controller = cam.GetComponentInParent<CharacterController>();
                    if (controller) Enter(controller);
                }
                return;
            }
            throttle = ForwardAxis();
            steer = SideAxis();
            brake = BrakePressed();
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
            if (IsDriving && ChaseCamera)
            {
                Vector3 target = transform.TransformPoint(new Vector3(0,2.8f,-7.5f));
                ChaseCamera.transform.position = Vector3.Lerp(ChaseCamera.transform.position,target,
                    Time.deltaTime*7f);
                ChaseCamera.transform.LookAt(transform.TransformPoint(new Vector3(0,1.1f,3f)));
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
            player = controller.gameObject;
            playerCamera = Camera.main ? Camera.main.transform : null;
            lastPlayerPosition = player.transform.position;
            lastPlayerRotation = player.transform.rotation;
            // Deactivate only while driving. Restore on exit, without changing FPS scripts.
            player.SetActive(false);
            IsDriving = true;
            if (ChaseCamera)
            {
                ChaseCamera.enabled = true;
                ChaseCamera.tag = "MainCamera";
            }
        }
        void Exit()
        {
            IsDriving = false;
            throttle = steer = 0f;
            brake = handbrake = false;
            if (ChaseCamera) ChaseCamera.enabled = false;
            if (player)
            {
                Vector3 destination = ExitPoint ? ExitPoint.position :
                    transform.TransformPoint(new Vector3(-2.8f,.5f,0));
                var controller = player.GetComponent<CharacterController>();
                if (controller) controller.enabled = false;
                player.transform.SetPositionAndRotation(destination,transform.rotation);
                player.SetActive(true);
                if (controller) controller.enabled = true;
            }
            player = null;
            playerCamera = null;
        }
        void OnDisable()
        {
            if (IsDriving) Exit();
        }
        static bool PressedInteract()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null) return Keyboard.current.eKey.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.E);
#else
            return false;
#endif
        }
        static float ForwardAxis()
        {
#if ENABLE_INPUT_SYSTEM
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
            if (Keyboard.current != null) return Keyboard.current.leftShiftKey.isPressed;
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
            if (Keyboard.current != null) return Keyboard.current.spaceKey.isPressed;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.Space);
#else
            return false;
#endif
        }
    }
}
