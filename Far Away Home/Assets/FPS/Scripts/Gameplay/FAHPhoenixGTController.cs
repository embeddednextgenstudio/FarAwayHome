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
        public bool SoloVariant;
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
        readonly VehicleTeamTravel team = new();
        FAHPhoenixGTController escort;
        bool HasDriver => IsDriving || team.IsEscorting;
        float throttle, steer;
        bool brake, handbrake, requestedTakeover;
        Transform leftDoor, rightDoor;
        float openDoorSide;
        bool bothDoorsOpen;
        Vector3 boardingOrigin;
        Vector3? exitFoot, passengerExitFoot;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            EnsureCyberpunkPassenger();
            CarDoorTransfer.AddNavigationObstacle(transform);
            var parts = GetComponentsInChildren<Transform>(true);
            leftDoor = CarDoorTransfer.Hinge(transform, System.Array.Find(parts, p => p.name == "Left Door"),
                System.Array.Find(parts, p => p.name == "Left door glass"));
            rightDoor = CarDoorTransfer.Hinge(transform, System.Array.Find(parts, p => p.name == "Right Door"),
                System.Array.Find(parts, p => p.name == "Right door glass"));
            body.centerOfMass = new Vector3(0,-.45f,0);
            BindStockWheels();
            VehicleIntegrity.Attach(gameObject, 320f, DisableWreck, onRepair: () => enabled = true);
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
            if (EngineAudio)
            {
                MeridianTrafficCar.UseSteadyMotor(EngineAudio);
                EngineAudio.loop = true;
                EngineAudio.playOnAwake = false;
                EngineAudio.dopplerLevel=0f;
            }
        }

        void DisableWreck()
        {
            foreach (var wheel in stockWheelColliders)
            {
                if (!wheel) continue;
                wheel.motorTorque = 0f;
                wheel.brakeTorque = BrakeTorque;
            }
            if (EngineAudio) EngineAudio.Stop();
            enabled = false;
        }

        void EnsureCyberpunkPassenger()
        {
            if (SoloVariant) return;
            bool cyberpunk = name.Contains("Cyberpunk Car");
            foreach (var part in GetComponentsInChildren<Transform>(true))
                if (part.name.StartsWith("Cyberpunk_Car")) { cyberpunk=true; break; }
            if (!cyberpunk) return;
            var chassis=GetComponent<BoxCollider>();
            if (!chassis) return;
            var b=new Bounds(chassis.center,chassis.size);
            if (!DriverSeat.Seat) DriverSeat=CyberpunkSeat(b,-1f);
            if (!PassengerSeat.Seat) PassengerSeat=CyberpunkSeat(b,1f);
        }

        VehicleSeatPose CyberpunkSeat(Bounds b,float side)
        {
            var seat=new GameObject(side>0 ? "Companion front passenger seat" : "Cyberpunk driver seat").transform;
            seat.SetParent(transform,false);
            seat.localPosition=new Vector3(b.center.x+side*b.size.x*.23f,b.min.y+b.size.y*.32f-.32f-(side<0f?.15f:0f)-VehicleSeatPose.CarSeatDrop,b.center.z-b.size.z*.08f);
            return new VehicleSeatPose {
                Seat=seat, Lean=-10f, LeftHand=new Vector3(-.19f,-.08f+VehicleSeatPose.CarSeatDrop,.28f), RightHand=new Vector3(.19f,-.08f+VehicleSeatPose.CarSeatDrop,.28f),
                LeftFoot=new Vector3(-.17f,-.23f+VehicleSeatPose.CarSeatDrop,.48f), RightFoot=new Vector3(.17f,-.23f+VehicleSeatPose.CarSeatDrop,.48f)
            };
        }

        // ==================================================================
        // Update: input, enter/exit, escort
        // ==================================================================
        PlayerInputHandler vehicleInput;

        void Start()
        {
            vehicleInput=FindAnyObjectByType<PlayerInputHandler>();
            if(!vehicleInput) return;
            var approach=new GameObject("Driver interaction").transform;
            approach.SetParent(transform,false);
            approach.localPosition=new Vector3(0,.9f,0);
            vehicleInput.RegisterContextInteraction(this,approach,"Enter car",EnterDistance+.7f,22,
                ()=>isActiveAndEnabled&&!HasDriver&&!team.IsEscorting,()=>
                {
                    var controller=vehicleInput.GetComponent<CharacterController>();
                    if(controller) Enter(controller);
                });
        }

        bool carTransition;
        bool airborne;
        float climb;
        void Update()
        {
            if(carTransition){throttle=steer=0; brake=true;return;}
            if (Time.timeScale <= 0f || PhotoMode.CapturesInput || PlayerCompanionActivities.IsActive) return;
            UpdateEngineAudio();
            if (team.IsEscorting)
            {
                team.Read(transform,body.linearVelocity.magnitude,out throttle,out steer,out brake);
                return;
            }
            if (!IsDriving) return;
            if (vehicleInput?.Pressed(UnifiedControl.Companion)==true || VehicleTeamTravel.CommandPressed)
            {
                if (crew.AllyDriving) requestedTakeover=true;
                else if (body.linearVelocity.magnitude < 2.5f && !crew.SwapSeats()) ToggleEscort();
            }
            if (requestedTakeover && body.linearVelocity.magnitude < 2.5f)
            { crew.SwapSeats();requestedTakeover=false; }
            if (crew.AllyDriving)
            {
                team.Read(transform,body.linearVelocity.magnitude,out throttle,out steer,out brake);
                if (requestedTakeover) {throttle=0f;brake=true;}
                handbrake = false;
            }
            else
            {
                throttle = ForwardAxis();
                steer = SideAxis();
                brake = BrakePressed() || GamepadBraking();
                handbrake = HandbrakePressed();
            }
            var keys=Keyboard.current;
            var pad=Gamepad.current;
            climb=(keys?.pageUpKey.isPressed==true || pad?.dpad.up.isPressed==true ? 1f : 0f) -
                (keys?.pageDownKey.isPressed==true || pad?.dpad.down.isPressed==true ? 1f : 0f);
            if (!airborne && vehicleInput?.Pressed(UnifiedControl.Interact)==true && body.linearVelocity.magnitude < 2.5f) StartCoroutine(AnimateCarExit());
        }
        void OnCollisionEnter(Collision collision)
        {
            CarInteractionMotion.HitPedestrian(collision.collider,collision.relativeVelocity.magnitude);
        }
        void FixedUpdate()
        {
            if (IsDriving && !carTransition && (airborne || climb>0f) && gameObject.scene.name=="Main_Scene")
            {
                airborne=true;
                body.useGravity=false;
                body.angularVelocity=Vector3.zero;
                var heading=Quaternion.Euler(0f,body.rotation.eulerAngles.y+steer*62f*Time.fixedDeltaTime,0f);
                body.MoveRotation(heading);
                var velocity=heading*Vector3.forward*(brake ? 0f : throttle*23f);
                velocity.y=body.position.y>280f ? Mathf.Min(0f,climb*12f) : climb*12f;
                if (climb<0f && Physics.Raycast(body.position+Vector3.up*.45f,Vector3.down,out var floor,1.3f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && floor.normal.y>.65f && !floor.rigidbody)
                {
                    airborne=false;
                    body.useGravity=true;
                    velocity.y=0f;
                }
                body.linearVelocity=velocity;
                return;
            }
            if (!FrontLeft || !FrontRight || !RearLeft || !RearRight) return;
            float speed = body.linearVelocity.magnitude * 3.6f;
            float turn = steer * Mathf.Lerp(SteeringAngle,SteeringAngle*.35f,
                Mathf.InverseLerp(0,MaxSpeedKmh,speed));
            FrontLeft.steerAngle = HasDriver ? turn : 0f;
            FrontRight.steerAngle = HasDriver ? turn : 0f;
            float torque = HasDriver && speed < (crew.AllyDriving || team.IsEscorting || escort ? 49f : MaxSpeedKmh) ? throttle * MotorTorque : 0f;
            RearLeft.motorTorque = torque;
            RearRight.motorTorque = torque;
            float stopping = HasDriver && brake ? BrakeTorque : 0f;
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
            MoveDoor(leftDoor, -1f);
            MoveDoor(rightDoor, 1f);
            UpdateStockWheels();
            if (HasDriver && !carTransition) crew.UpdateSeating();
            else if (!carTransition) crew.UpdateCarPassengerExit(transform);
        }

        void MoveDoor(Transform door, float side)
        {
            if (door)
                door.localRotation = Quaternion.RotateTowards(door.localRotation,
                    Quaternion.Euler(0f, bothDoorsOpen || side == openDoorSide ? -side * 68f : 0f, 0f), 250f * Time.deltaTime);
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
            if (!isActiveAndEnabled || HasDriver || !controller || body.linearVelocity.magnitude >= 2.5f) return;
            var seat = DriverSeat.Seat;
            float side = CarDoorTransfer.Side(transform, seat);
            if (!CarDoorTransfer.TryFoot(transform, seat, side, controller.transform, controller, out var foot))
                foot = controller.transform.position;
            player = controller.gameObject;
            boardingOrigin = player.transform.position;
            vehicleInput=controller.GetComponent<PlayerInputHandler>();
            vehicleInput?.SetMountedControl(this,GameplayControlContext.GroundVehicle);
            playerControllerEnabled = controller.enabled;
            var passenger = SoloVariant || VehicleTeamTravel.SoloHeld ? default : PassengerSeat;
            // Keep normal eligibility checks; give the active ally time and room to board.
            if (!MountedPlayerAvatar && DriverSeat.Seat && DriverSeat.Seat.name=="Cyberpunk driver seat")
            {
                foreach(var car in FindObjectsByType<FAHPhoenixGTController>())
                    if(car!=this && car.MountedPlayerAvatar){MountedPlayerAvatar=car.MountedPlayerAvatar;break;}
                if(!MountedPlayerAvatar)
                    foreach(var bike in FindObjectsByType<FAHHoverbike>())
                        if(bike.MountedPlayerAvatar){MountedPlayerAvatar=bike.MountedPlayerAvatar;break;}
                if(!MountedPlayerAvatar) Debug.LogWarning("Cyberpunk car: no mounted player avatar found.",this);
            }
            float range = passenger.Seat && passenger.Seat.name=="Companion front passenger seat" ? 25f : 14f;
            var maxime = passenger.Seat ? CarDoorTransfer.FindMaxime(boardingOrigin, range) : null;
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
            StartCoroutine(BoardAfterDoor(seat, foot, side, passenger, range, maxime));
        }

        System.Collections.IEnumerator BoardAfterDoor(Transform seat, Vector3 foot, float side, VehicleSeatPose passenger,
            float range, MainHubFemaleSoldierCompanion maxime)
        {
            yield return OpenCarDoor(seat, foot, side, maxime != null);
            crew.Board(MountedPlayerAvatar, DriverSeat, passenger, boardingOrigin, range, maxime,
                driverController: player ? player.GetComponent<PlayerCharacterController>() : null);
            openDoorSide = 0f;
            bothDoorsOpen = false;
            carTransition = false;
            if (orbit) orbit.enabled = true;
        }

        System.Collections.IEnumerator AnimateCarExit()
        {
            var seat = crew.AllyDriving ? PassengerSeat.Seat : DriverSeat.Seat;
            float side = CarDoorTransfer.Side(transform, seat);
            var capsule = player ? player.GetComponent<CharacterController>() : null;
            if (!capsule) yield break;
            if (!CarDoorTransfer.TryExitFoot(transform, seat, side, player.transform, capsule, out var foot, out side))
            {
                FreeRoamEconomy.Instance?.GetComponent<FreeRoamSession>()?.Notify("There is no clear ground around the car.");
                yield break;
            }
            exitFoot = foot;
            if (crew.Passenger && crew.TryCarPassengerExit(transform, foot, out var companionPlace))
                passengerExitFoot = companionPlace;
            yield return OpenCarDoor(seat, foot, side, crew.Passenger != null);
            Exit();
        }

        System.Collections.IEnumerator OpenCarDoor(Transform seat, Vector3 foot, float side, bool openBoth)
        {
            carTransition = true;
            body.linearVelocity = Vector3.Project(body.linearVelocity, Vector3.up);
            body.angularVelocity = Vector3.zero;
            openDoorSide = side;
            bothDoorsOpen = openBoth;
            if (orbit) orbit.enabled = false;
            CarDoorTransfer.FrameDoor(ChaseCamera, transform, seat, foot, side);
            yield return new WaitForSeconds(CarDoorTransfer.DoorPause);
        }
        internal void Exit()
        {
            StopAllCoroutines();carTransition=false;
            openDoorSide = 0f;
            bothDoorsOpen = false;
            vehicleInput?.ClearMountedControl(this);
            if (escort) escort.StopEscort();
            escort=null;
            IsDriving = false;
            requestedTakeover=false;
            throttle = steer = 0f;
            brake = handbrake = false;
            PhotoMode.EndMounted(ChaseCamera);
            if (orbit) orbit.enabled = false;
            if (chaseListener) chaseListener.enabled = false;
            if (ChaseCamera) ChaseCamera.enabled = false;
            if (EngineAudio) EngineAudio.Stop();
            Vector3 destination = exitFoot ?? boardingOrigin;
            Transform exitPlayer = player ? player.transform : null;
            if (player)
            {
                var controller = player.GetComponent<CharacterController>();
                var seat = crew.AllyDriving ? PassengerSeat.Seat : DriverSeat.Seat;
                float side = CarDoorTransfer.Side(transform, seat);
                if (!exitFoot.HasValue &&
                    CarDoorTransfer.TryExitFoot(transform, seat, side, player.transform, controller, out var ground, out _))
                    destination = ground;
                if (controller) controller.enabled = false;
                player.transform.SetPositionAndRotation(destination,
                    Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
                if (player.TryGetComponent<PlayerCharacterController>(out var onFoot)) onFoot.ResetEarthGrounding();
                player.SetActive(true);
                if (controller) controller.enabled = playerControllerEnabled;
            }
            Vector3 companionPlace = passengerExitFoot ?? transform.TransformPoint(new Vector3(2.8f, .5f, -.5f));
            bool verifiedPassenger = passengerExitFoot.HasValue;
            if (!verifiedPassenger && crew.TryCarPassengerExit(transform, destination, out var safePassengerFoot))
            {
                companionPlace = safePassengerFoot;
                verifiedPassenger = true;
            }
            crew.Exit(transform, companionPlace, verifiedPassenger,
                waitForPassenger: !verifiedPassenger, exitPlayer: exitPlayer);
            player = null;
            exitFoot = null;
            passengerExitFoot = null;
        }
        void OnDisable()
        {
            if (airborne && body) body.useGravity=true;
            airborne=false;
            if (team.IsEscorting) StopEscort();
            if (IsDriving) Exit();
            crew.UpdateCarPassengerExit(transform, force: true);
        }

        void ToggleEscort()
        {
            if (escort) { escort.StopEscort();escort=null;return; }
            var ally=VehicleTeamTravel.FindDriver(transform.position);
            if (!ally) return;
            float distance=29f*29f;
            foreach (var candidate in FindObjectsByType<FAHPhoenixGTController>())
            {
                if (candidate==this || !candidate.SoloVariant || candidate.HasDriver || !candidate.DriverSeat.Seat) continue;
                float sqr=(candidate.transform.position-ally.transform.position).sqrMagnitude;
                if (sqr>=distance) continue;
                escort=candidate;
                distance=sqr;
            }
            if (!escort) return;
            escort.crew.Board(null,default,escort.DriverSeat,ally.transform.position,29f,ally);
            if (escort.crew.PassengerCompanion) escort.team.Follow(transform);
            else escort=null;
        }

        void StopEscort()
        {
            team.Stop();
            throttle=steer=0f;
            crew.Exit(transform,transform.TransformPoint(new Vector3(2.8f,.5f,-.5f)));
            if (EngineAudio) EngineAudio.Stop();
        }

        void OnGUI()
        {
            if (FieldTerminal.CapturesInput || PhotoMode.IsActive || !vehicleInput) return;
            string use = vehicleInput.BindingName(UnifiedControl.Interact, vehicleInput.UsesGamepad);
            if (!IsDriving)
            {
                if (vehicleInput.OwnsContextInteraction(this))
                    GUI.Box(new Rect((Screen.width-240)*.5f,Screen.height-69,240,28),$"{use}  -  Enter car");
                return;
            }
            string crewCommand = vehicleInput.BindingName(UnifiedControl.Companion, vehicleInput.UsesGamepad);
            string exit = bodySpeedForReverse() < 2.5f ? $"{use} · Exit car" : "Brake to exit";
            GUI.Box(new Rect((Screen.width-240)*.5f,Screen.height-74,240,28), exit);
            string hint = crew.AllyDriving ? $"Ally driving · follows map waypoint · {crewCommand} request the wheel" :
                crew.PassengerCompanion ? $"{crewCommand} · Swap driver when stopped" :
                escort ? $"Ally escort active · {crewCommand} to park escort" : $"{crewCommand} · Ask nearby ally to take a spare solo car";
            GUI.Box(new Rect((Screen.width-510)*.5f,Screen.height-109,510,27),hint);
        }
        void UpdateEngineAudio()
        {
            if (!EngineAudio || !EngineAudio.clip) return;
            if (!HasDriver) return;
            if (!EngineAudio.isPlaying) EngineAudio.Play();
            float speedFactor = Mathf.Clamp01(body.linearVelocity.magnitude * 3.6f / Mathf.Max(1f,MaxSpeedKmh));
            float load = Mathf.Max(Mathf.Abs(throttle) * .6f,speedFactor);
            EngineAudio.pitch = Mathf.Lerp(EngineAudio.pitch,Mathf.Lerp(IdlePitch,HighRpmPitch,load),Time.deltaTime * 4f);
            EngineAudio.volume = Mathf.Lerp(EngineAudio.volume,Mathf.Lerp(IdleVolume,DrivingVolume,load),Time.deltaTime * 3f);
        }
        float bodySpeedForReverse() => body ? Vector3.Dot(body.linearVelocity,transform.forward) : 0f;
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
