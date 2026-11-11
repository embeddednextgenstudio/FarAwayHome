using UnityEngine;
using UnityEngine.AI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Single-player two-seat rover prototype. The player's existing FPS camera
    /// stays attached to the player; boarding temporarily moves the player to
    /// the driver seat and disables their movement controller.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class MarsTwoSeatRover : MonoBehaviour
    {
        [Header("Seats and entry")]
        public Transform DriverSeat;
        public Transform PassengerSeat;
        public Transform ExitPoint;
        public Transform Player;
        public MainHubFemaleSoldierCompanion Companion;
        [Min(1f)] public float EnterDistance = 4f;
        [Header("Driving")]
        [Min(1f)] public float Acceleration = 13f;
        [Min(1f)] public float ReverseAcceleration = 7f;
        [Min(1f)] public float MaxSpeed = 18f;
        [Min(1f)] public float SteeringDegreesPerSecond = 65f;
        [Range(.1f,5f)] public float BrakingStrength = 2.5f;
        public Transform[] Wheels;
        public Light[] Headlights;

        Rigidbody body;
        CharacterController playerCharacter;
        Behaviour[] playerMovement;
        bool[] playerMovementEnabled;
        NavMeshAgent companionAgent;
        bool companionAgentEnabled;
        bool companionControllerEnabled;
        Transform companionOriginalParent;
        bool driving;
        float steer;
        float throttle;
        bool headlightsOn = true;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.mass = 1500f;
            body.linearDamping = 1.1f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }
        void Update()
        {
            if (Player == null)
            {
                GameObject tagged = GameObject.FindGameObjectWithTag("Player");
                if (tagged != null) Player = tagged.transform;
            }
            if (Companion == null)
                Companion = Object.FindFirstObjectByType<MainHubFemaleSoldierCompanion>();

            if (PressedInteract())
            {
                if (driving) Exit();
                else if (Player != null && Vector3.Distance(Player.position,transform.position) <= EnterDistance)
                    Enter();
            }
            if (driving)
            {
                throttle = (HeldForward() ? 1f : 0f) - (HeldBackward() ? 1f : 0f);
                steer = (HeldRight() ? 1f : 0f) - (HeldLeft() ? 1f : 0f);
                if (DriverSeat != null && Player != null)
                    Player.SetPositionAndRotation(DriverSeat.position,DriverSeat.rotation);
                if (Companion != null && PassengerSeat != null)
                    Companion.transform.SetPositionAndRotation(PassengerSeat.position,PassengerSeat.rotation);
            }
            else { throttle = 0f; steer = 0f; }
            if (PressedLights())
            {
                headlightsOn = !headlightsOn;
                if (Headlights != null)
                    foreach (Light light in Headlights) if (light != null) light.enabled = headlightsOn;
            }
        }
        void FixedUpdate()
        {
            if (!driving) return;
            float speed = Vector3.Dot(body.linearVelocity,transform.forward);
            float accel = throttle >= 0f ? Acceleration : ReverseAcceleration;
            if (Mathf.Abs(throttle) < .01f)
                body.AddForce(-body.linearVelocity * BrakingStrength,ForceMode.Acceleration);
            else if (Mathf.Abs(speed) < MaxSpeed || Mathf.Sign(throttle) != Mathf.Sign(speed))
                body.AddForce(transform.forward * (throttle * accel),ForceMode.Acceleration);
            float speedFactor = Mathf.Clamp01(body.linearVelocity.magnitude / 3f);
            Quaternion delta = Quaternion.Euler(0f,steer * SteeringDegreesPerSecond * speedFactor * Time.fixedDeltaTime,0f);
            body.MoveRotation(body.rotation * delta);
            if (Wheels != null)
                foreach (Transform wheel in Wheels)
                    if (wheel != null) wheel.Rotate(Vector3.right,speed * Time.fixedDeltaTime * 90f,Space.Self);
        }
        void Enter()
        {
            if (Player == null || DriverSeat == null) return;
            playerCharacter = Player.GetComponent<CharacterController>();
            if (playerCharacter != null) playerCharacter.enabled = false;
            // Disable only movement input components; keep camera and gameplay active.
            System.Collections.Generic.List<Behaviour> movement = new System.Collections.Generic.List<Behaviour>();
            foreach (Behaviour component in Player.GetComponents<Behaviour>())
                if (component != null && (component.GetType().Name == "PlayerCharacterController" ||
                    component.GetType().Name == "PlayerInputHandler"))
                    movement.Add(component);
            playerMovement = movement.ToArray();
            playerMovementEnabled = new bool[playerMovement.Length];
            for (int i=0;i<playerMovement.Length;i++)
            {
                playerMovementEnabled[i] = playerMovement[i].enabled;
                playerMovement[i].enabled = false;
            }
            Player.SetPositionAndRotation(DriverSeat.position,DriverSeat.rotation);
            if (Companion != null && PassengerSeat != null)
            {
                companionAgent = Companion.GetComponent<NavMeshAgent>();
                companionAgentEnabled = companionAgent != null && companionAgent.enabled;
                if (companionAgent != null) companionAgent.enabled = false;
                companionControllerEnabled = Companion.enabled;
                Companion.enabled = false;
                companionOriginalParent = Companion.transform.parent;
                Companion.transform.SetParent(PassengerSeat,true);
                Companion.transform.SetPositionAndRotation(PassengerSeat.position,PassengerSeat.rotation);
            }
            driving = true;
        }
        void Exit()
        {
            driving = false;
            throttle = steer = 0f;
            if (Player != null)
            {
                Vector3 exit = ExitPoint != null ? ExitPoint.position : transform.position - transform.right * 3f;
                Player.SetPositionAndRotation(exit,Quaternion.Euler(0f,transform.eulerAngles.y,0f));
                if (playerMovement != null)
                    for (int i=0;i<playerMovement.Length;i++)
                        if (playerMovement[i] != null) playerMovement[i].enabled = playerMovementEnabled[i];
                if (playerCharacter != null) playerCharacter.enabled = true;
            }
            if (Companion != null && PassengerSeat != null)
            {
                Companion.transform.SetParent(companionOriginalParent,true);
                Vector3 exit = ExitPoint != null ? ExitPoint.position + transform.forward * 2f : transform.position + transform.right * 3f;
                NavMeshHit hit;
                if (NavMesh.SamplePosition(exit,out hit,8f,NavMesh.AllAreas)) exit = hit.position;
                Companion.transform.position = exit;
                if (companionAgent != null)
                {
                    companionAgent.enabled = companionAgentEnabled;
                    if (companionAgent.enabled && companionAgent.isOnNavMesh) companionAgent.Warp(exit);
                }
                Companion.enabled = companionControllerEnabled;
            }
        }
        void OnDisable() { if (driving) Exit(); }
        static bool PressedInteract()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
            if (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton2);
#else
            return false;
#endif
        }
        static bool PressedLights()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.L);
#else
            return false;
#endif
        }
        static bool HeldForward()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.wKey.isPressed) return true;
            if (Gamepad.current != null && Gamepad.current.leftStick.ReadValue().y > .2f) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.W);
#else
            return false;
#endif
        }
        static bool HeldBackward()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.sKey.isPressed) return true;
            if (Gamepad.current != null && Gamepad.current.leftStick.ReadValue().y < -.2f) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.S);
#else
            return false;
#endif
        }
        static bool HeldLeft()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.aKey.isPressed) return true;
            if (Gamepad.current != null && Gamepad.current.leftStick.ReadValue().x < -.2f) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.A);
#else
            return false;
#endif
        }
        static bool HeldRight()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.dKey.isPressed) return true;
            if (Gamepad.current != null && Gamepad.current.leftStick.ReadValue().x > .2f) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.D);
#else
            return false;
#endif
        }
    }
}
