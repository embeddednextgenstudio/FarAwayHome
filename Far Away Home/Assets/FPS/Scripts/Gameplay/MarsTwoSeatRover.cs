using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Playables;
using UnityEngine.Animations;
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
        public GameObject MountedPlayerAvatar;
        public VehicleSeatPose DriverVisualSeat;
        readonly MountedVehicleCrew driverVisual = new MountedVehicleCrew();
        public Transform PassengerSeat;
        public Transform ExitPoint;
        public Camera CockpitCamera;
        public MeshCollider TerrainCollider;
        public BoxCollider DrivingHull;
        public bool AutoWheelGroundClearance = true;
        [Min(0f)] public float TireGroundGap = 0.03f;
        public float GroundClearance = 1.45f;
        public Transform Player;
        public MainHubFemaleSoldierCompanion Companion;
        public AnimationClip CompanionSittingClip;
        public Vector3 CompanionSeatOffset = new Vector3(0f,-0.85f,0f);
        public Vector3 CompanionSeatEuler = Vector3.zero;
        public float CompanionExitSearchRadius = 10f;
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
        MarsRoverColdGasThrusters thrusters;
        CharacterController playerCharacter;
        Behaviour[] playerMovement;
        bool[] playerMovementEnabled;
        NavMeshAgent companionAgent;
        bool companionAgentEnabled;
        bool companionControllerEnabled;
        Transform companionOriginalParent;
        Animator companionAnimator;
        RuntimeAnimatorController originalController;
        AnimatorOverrideController seatController;
        PlayableGraph sittingGraph;
        bool sittingGraphActive;
        bool previousApplyRootMotion;
        CharacterController companionCharacter;
        bool companionCharacterWasEnabled;
        bool companionBoarded;
        MainHubCompanionAnimatorDriver companionAnimationDriver;
        bool companionAnimationDriverEnabled;
        bool driving;
        float steer;
        float throttle;
        bool headlightsOn = true;
        Camera[] playerCameras;
        bool[] cameraEnabled;
        AudioListener[] playerListeners;
        bool[] listenerEnabled;
        float forwardSpeed;
        float effectiveGroundClearance;

        // Read-only telemetry for visual effects and sound; no physics changes.
        public bool IsDriving => driving;
        bool m_ResidentVehicle;
        Vector3[] m_ResidentRoute;
        Transform m_ResidentDriver;
        Transform m_ResidentPassenger;
        int m_RouteStop;
        float m_BlockedSeconds;
        internal bool ResidentTripInProgress => m_ResidentRoute != null;
        public float CurrentForwardSpeed => forwardSpeed;
        public float CurrentThrottle => throttle;
        public float CurrentSteer => steer;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            thrusters = GetComponent<MarsRoverColdGasThrusters>();
            body.mass = 1500f;
            body.useGravity = false;
            body.isKinematic = true;
            body.linearDamping = 1.1f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            RefreshGroundClearance();
            if (name=="FAH Mars Exploration Rover") gameObject.AddComponent<HelixRoverFinish>();
            bool restoreEffects = false;
            VehicleIntegrity.Attach(gameObject, 460f, () =>
            {
                StopResidentTrip();
                if (TryGetComponent<MarsRoverEffects>(out var effects))
                {
                    restoreEffects = effects.enabled;
                    effects.enabled = false;
                }
                enabled = false;
            }, onRepair: () =>
            {
                if (restoreEffects && TryGetComponent<MarsRoverEffects>(out var effects)) effects.enabled = true;
                enabled = true;
            });
        }
        void Update()
        {
            if (m_ResidentVehicle || Time.timeScale <= 0f || PhotoMode.CapturesInput ||
                PlayerCompanionActivities.IsActive) return;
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
                else if (Player != null && Vector3.Distance(Player.position,transform.position) <= EnterDistance &&
                    (!Player.TryGetComponent<PlayerInputHandler>(out var input) ||
                        (input.CanProcessInput() && !input.ActivityCapturesInput)))
                    Enter();
            }
            if (driving)
            {
                throttle = (HeldForward() ? 1f : 0f) - (HeldBackward() ? 1f : 0f);
                steer = (HeldRight() ? 1f : 0f) - (HeldLeft() ? 1f : 0f);
                if (DriverSeat != null && Player != null)
                    Player.SetPositionAndRotation(DriverSeat.position,DriverSeat.rotation);
                if (companionBoarded && Companion != null && PassengerSeat != null)
                    Companion.transform.SetPositionAndRotation(PassengerSeat.TransformPoint(CompanionSeatOffset),PassengerSeat.rotation * Quaternion.Euler(CompanionSeatEuler));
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
            if (m_ResidentVehicle)
            {
                UpdateResidentTrip();
                return;
            }
            if (!driving) return;
            float boost = thrusters != null ? thrusters.ForwardBoostMultiplier : 1f;
            float target = throttle >= 0f ? throttle * MaxSpeed * boost : throttle * MaxSpeed * .45f;
            float rate = Mathf.Abs(throttle) < .01f ? BrakingStrength * 5f : (throttle >= 0f ? Acceleration : ReverseAcceleration);
            forwardSpeed = Mathf.MoveTowards(forwardSpeed,target,rate*Time.fixedDeltaTime);
            float factor = Mathf.Clamp01(Mathf.Abs(forwardSpeed)/3f);
            Quaternion rotation = body.rotation * Quaternion.Euler(0f,steer * Mathf.Sign(forwardSpeed) * SteeringDegreesPerSecond * factor * Time.fixedDeltaTime,0f);
            Vector3 position = body.position + rotation * Vector3.forward * (forwardSpeed * Time.fixedDeltaTime);
            if (TerrainCollider != null)
            {
                RaycastHit hit;
                Vector3 origin = new Vector3(position.x,TerrainCollider.bounds.max.y+100f,position.z);
                if (!TerrainCollider.Raycast(new Ray(origin,Vector3.down),out hit,TerrainCollider.bounds.size.y+500f))
                { forwardSpeed = 0f; return; }
                var floor=DrivingSurfaceHeight(position,hit.point.y);
                var delta=floor+effectiveGroundClearance-body.position.y-(thrusters ? thrusters.HopHeight : 0f);
                if (delta>.65f)
                {
                    forwardSpeed=0;
                    return;
                }
                position.y = floor + effectiveGroundClearance;
            }
            if (thrusters != null)
            {
                position.y += thrusters.HopHeight;
                position += rotation * Vector3.right * (thrusters.LateralSpeed * Time.fixedDeltaTime);
            }
            Vector3 horizontalMotion = Vector3.ProjectOnPlane(position - body.position, Vector3.up);
            if (DrivingHull && horizontalMotion.sqrMagnitude > .000001f &&
                body.SweepTest(horizontalMotion.normalized, out var obstacle,
                    horizontalMotion.magnitude + .08f, QueryTriggerInteraction.Ignore) && obstacle.normal.y < .55f)
            {
                forwardSpeed = 0f;
                position = body.position;
            }
            body.MoveRotation(rotation);
            body.MovePosition(position);
            RollWheels(forwardSpeed * Time.fixedDeltaTime);
        }

        readonly RaycastHit[] m_RoadHits = new RaycastHit[16];

        float DrivingSurfaceHeight(Vector3 position, float terrainHeight)
        {
            // Sample locally to stay on the lower level when driving under an overpass.
            var origin = new Vector3(position.x, body.position.y - effectiveGroundClearance + 1.2f, position.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, m_RoadHits, 3.8f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = m_RoadHits[i];
                if (hit.transform.IsChildOf(transform) || (Player && hit.transform.IsChildOf(Player))) continue;
                if (hit.point.y > terrainHeight && hit.normal.y > .65f &&
                    (hit.collider.TryGetComponent<CinderRoadSurface>(out _) ||
                    hit.collider.GetComponentInParent<FarAwayHome.World.FAHFuturisticRoad>() ||
                    hit.collider.name.Contains("street") || hit.collider.name.Contains("Road Surface")))
                    terrainHeight = hit.point.y;
            }
            return terrainHeight;
        }

        internal void ConfigureResidentVehicle()
        {
            m_ResidentVehicle = true;
            Player = null;
            Companion = null;
            if (CockpitCamera) CockpitCamera.gameObject.SetActive(false);
        }

        internal void StartResidentTrip(Vector3[] stops, Transform driver, Transform passenger)
        {
            m_ResidentRoute = stops;
            m_ResidentDriver = driver;
            m_ResidentPassenger = passenger;
            m_RouteStop = 0;
            m_BlockedSeconds = 0f;
            SnapToTerrain();
        }

        internal void StopResidentTrip()
        {
            m_ResidentRoute = null;
            m_ResidentDriver = null;
            m_ResidentPassenger = null;
            forwardSpeed = throttle = steer = 0f;
        }

        readonly RaycastHit[] m_ResidentObstacles = new RaycastHit[16];

        void UpdateResidentTrip()
        {
            if (!ResidentTripInProgress) return;
            float dt = Time.fixedDeltaTime;
            Vector3 toStop = Vector3.ProjectOnPlane(m_ResidentRoute[m_RouteStop] - body.position, Vector3.up);
            if (toStop.sqrMagnitude < .8f * .8f)
            {
                if (++m_RouteStop >= m_ResidentRoute.Length) StopResidentTrip();
                return;
            }

            Quaternion target = Quaternion.LookRotation(toStop);
            Quaternion rotation = Quaternion.RotateTowards(body.rotation, target, 75f * dt);
            var direction = rotation * Vector3.forward;
            int hits = Physics.SphereCastNonAlloc(body.position + Vector3.up * .3f, .85f, direction,
                m_ResidentObstacles, 2.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool blocked = false;
            for (int i = 0; i < hits; i++)
            {
                var hit = m_ResidentObstacles[i];
                if (!hit.collider || hit.collider == TerrainCollider || hit.transform.IsChildOf(transform) ||
                    (m_ResidentDriver && hit.transform.IsChildOf(m_ResidentDriver)) ||
                    (m_ResidentPassenger && hit.transform.IsChildOf(m_ResidentPassenger))) continue;
                blocked = true;
                break;
            }

            if (blocked && Quaternion.Angle(rotation, target) < 30f)
            {
                m_BlockedSeconds += dt;
                if (m_BlockedSeconds > 2.5f)
                {
                    StopResidentTrip();
                    return;
                }
            }
            else m_BlockedSeconds = 0f;

            float speed = !blocked && Quaternion.Angle(rotation, target) < 38f ? Mathf.Min(5f, toStop.magnitude * 2f) : 0f;
            forwardSpeed = Mathf.MoveTowards(forwardSpeed, speed, 6f * dt);
            Vector3 position = body.position + direction * (forwardSpeed * dt);
            if (TerrainCollider && TerrainCollider.Raycast(new Ray(position + 25f * Vector3.up, Vector3.down), out var ground, 65f))
                position.y = ground.point.y + effectiveGroundClearance;
            else if (TerrainCollider)
            {
                StopResidentTrip();
                return;
            }
            body.MoveRotation(rotation);
            body.MovePosition(position);
            RollWheels(forwardSpeed * dt);
        }
        void RollWheels(float distance)
        {
            if (Wheels == null || Mathf.Abs(distance) < .0001f) return;
            foreach (var wheel in Wheels)
            {
                if (!wheel) continue;
                float radius = Mathf.Max(.05f, Mathf.Abs(wheel.lossyScale.x) * .5f);
                wheel.Rotate(transform.right, distance / radius * Mathf.Rad2Deg, Space.World);
            }
        }

        void RefreshGroundClearance()
        {
            effectiveGroundClearance = GroundClearance;
            if (!AutoWheelGroundClearance || Wheels == null) return;
            float lowest = float.PositiveInfinity;
            foreach (Transform wheel in Wheels)
            {
                if (wheel == null) continue;
                Renderer renderer = wheel.GetComponent<Renderer>();
                if (renderer == null) continue;
                lowest = Mathf.Min(lowest, renderer.bounds.min.y - transform.position.y);
            }
            if (!float.IsInfinity(lowest))
                effectiveGroundClearance = Mathf.Max(.05f, -lowest + TireGroundGap);
        }

        void SnapToTerrain()
        {
            if (TerrainCollider == null) return;
            RaycastHit hit;
            Vector3 origin = new Vector3(transform.position.x,TerrainCollider.bounds.max.y+100f,transform.position.z);
            if (TerrainCollider.Raycast(new Ray(origin,Vector3.down),out hit,TerrainCollider.bounds.size.y+500f))
            {
                Vector3 corrected = transform.position;
                corrected.y = DrivingSurfaceHeight(corrected,hit.point.y) + effectiveGroundClearance;
                body.position = corrected;
            }
        }
        void LateUpdate()
        {
            if (driving) driverVisual.UpdateSeating();
        }

        void Enter()
        {
            if (driving || Player == null || DriverSeat == null) return;
            RefreshGroundClearance();
            SnapToTerrain();
            driverVisual.Board(MountedPlayerAvatar, DriverVisualSeat, default, Player.position);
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
            playerCameras = Player.GetComponentsInChildren<Camera>(true);
            cameraEnabled = new bool[playerCameras.Length];
            for (int i=0;i<playerCameras.Length;i++)
            {
                cameraEnabled[i] = playerCameras[i].enabled;
                playerCameras[i].enabled = false;
            }
            playerListeners = Player.GetComponentsInChildren<AudioListener>(true);
            listenerEnabled = new bool[playerListeners.Length];
            for (int i=0;i<playerListeners.Length;i++)
            {
                listenerEnabled[i] = playerListeners[i].enabled;
                playerListeners[i].enabled = false;
            }
            if (CockpitCamera != null)
            {
                CockpitCamera.enabled = true;
                PhotoMode.BeginMounted(CockpitCamera, Player.GetComponent<Unity.FPS.Gameplay.PlayerCharacterController>());
                AudioListener listener = CockpitCamera.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = true;
            }
            forwardSpeed = 0f;
            if (Companion != null && PassengerSeat != null)
            {
                companionAgent = Companion.GetComponent<NavMeshAgent>();
                companionAgentEnabled = companionAgent != null && companionAgent.enabled;
                if (companionAgent != null) companionAgent.enabled = false;
                companionControllerEnabled = Companion.enabled;
                Companion.enabled = false;
                companionAnimationDriver = Companion.GetComponent<MainHubCompanionAnimatorDriver>();
                companionAnimationDriverEnabled = companionAnimationDriver != null && companionAnimationDriver.enabled;
                if (companionAnimationDriver != null)
                {
                    companionAnimationDriver.ResetAfterVehicleExit();
                    companionAnimationDriver.enabled = false;
                }
                companionCharacter = Companion.GetComponent<CharacterController>();
                companionCharacterWasEnabled = companionCharacter != null && companionCharacter.enabled;
                if (companionCharacter != null) companionCharacter.enabled = false;
                companionAnimator = Companion.GetComponentInChildren<Animator>();
                if (companionAnimator != null)
                {
                    originalController = companionAnimator.runtimeAnimatorController;
                    previousApplyRootMotion = companionAnimator.applyRootMotion;
                    companionAnimator.applyRootMotion = false;
                    if (CompanionSittingClip != null)
                    {
                        // Drive the seat pose directly. An idle override alone leaves the
                        // companion's locomotion state machine free to keep walking.
                        sittingGraph = PlayableGraph.Create("Mars Rover Companion Seated Pose");
                        sittingGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                        AnimationClipPlayable sitting = AnimationClipPlayable.Create(sittingGraph,CompanionSittingClip);
                        sitting.SetApplyFootIK(false);
                        AnimationPlayableOutput output = AnimationPlayableOutput.Create(sittingGraph,"Seated Animation",companionAnimator);
                        output.SetSourcePlayable(sitting);
                        sittingGraph.Play();
                        sittingGraphActive = true;
                    }
                }
                companionOriginalParent = Companion.transform.parent;
                Companion.transform.SetParent(PassengerSeat,true);
                Companion.transform.SetPositionAndRotation(PassengerSeat.TransformPoint(CompanionSeatOffset),PassengerSeat.rotation * Quaternion.Euler(CompanionSeatEuler));
                companionBoarded = true;
            }
            driving = true;
        }
        internal void Exit()
        {
            driving = false;
            SnapToTerrain();
            transform.position = body.position;
            driverVisual.Exit(transform, transform.position);
            throttle = steer = forwardSpeed = 0f;
            if (CockpitCamera != null)
            {
                PhotoMode.EndMounted(CockpitCamera);
                CockpitCamera.enabled = false;
                AudioListener listener = CockpitCamera.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = false;
            }
            if (Player != null)
            {
                Vector3 exit = ExitPoint != null ? ExitPoint.position : transform.position - transform.right * 3f;
                exit = MountedVehicleCrew.GroundOutsideVehicle(transform, exit, Player);
                Player.SetPositionAndRotation(exit,Quaternion.Euler(0f,transform.eulerAngles.y,0f));
                if (playerMovement != null)
                    for (int i=0;i<playerMovement.Length;i++)
                        if (playerMovement[i] != null) playerMovement[i].enabled = playerMovementEnabled[i];
                if (playerCharacter != null) playerCharacter.enabled = true;
                if (playerCameras != null)
                    for (int i=0;i<playerCameras.Length;i++)
                        if (playerCameras[i] != null) playerCameras[i].enabled = cameraEnabled[i];
                if (playerListeners != null)
                    for (int i=0;i<playerListeners.Length;i++)
                        if (playerListeners[i] != null) playerListeners[i].enabled = listenerEnabled[i];
            }
            if (companionBoarded && Companion != null)
            {
                Vector3 desired = ExitPoint != null ? ExitPoint.position + transform.forward * 2f : transform.position + transform.right * 3f;
                Vector3 grounded = desired;
                NavMeshHit navHit;
                bool onNavMesh = NavMesh.SamplePosition(desired,out navHit,CompanionExitSearchRadius,NavMesh.AllAreas);
                if (onNavMesh && Mathf.Abs(navHit.position.y-desired.y)>3f) onNavMesh=false;
                bool foundGround = onNavMesh;
                if (onNavMesh) grounded = navHit.position;
                else if (TerrainCollider != null)
                {
                    RaycastHit terrainHit;
                    Vector3 rayOrigin = new Vector3(desired.x,TerrainCollider.bounds.max.y+100f,desired.z);
                    if (TerrainCollider.Raycast(new Ray(rayOrigin,Vector3.down),out terrainHit,TerrainCollider.bounds.size.y+500f))
                    {
                        grounded = terrainHit.point;
                        foundGround = true;
                    }
                }
                if (foundGround)
                {
                    Companion.transform.SetParent(companionOriginalParent,true);
                    Companion.transform.position = grounded;
                    if (sittingGraphActive)
                    {
                        sittingGraph.Destroy();
                        sittingGraphActive = false;
                    }
                    if (companionAnimator != null)
                    {
                        companionAnimator.applyRootMotion = previousApplyRootMotion;
                        if (originalController != null)
                            companionAnimator.runtimeAnimatorController = originalController;
                        companionAnimator.Rebind();
                        companionAnimator.Update(0f);
                    }
                    if (companionAnimationDriver != null)
                    {
                        companionAnimationDriver.ResetAfterVehicleExit();
                        companionAnimationDriver.enabled = companionAnimationDriverEnabled;
                    }
                    if (companionCharacter != null) companionCharacter.enabled = companionCharacterWasEnabled;
                    if (companionAgent != null)
                    {
                        companionAgent.enabled = companionAgentEnabled && onNavMesh;
                        if (companionAgent.enabled) companionAgent.Warp(grounded);
                    }
                    // Restore companion AI even without NavMesh: it supports fallback walking.
                    Companion.enabled = companionControllerEnabled;
                    companionBoarded = false;
                    if (!onNavMesh)
                        Debug.LogWarning("Rover companion exit found terrain but not NavMesh. Companion will use fallback walking until reaching baked NavMesh.",this);
                }
                else
                    Debug.LogWarning("Rover companion exit aborted: no terrain or NavMesh below exit. Companion remains in rover.",this);
            }
        }
        void OnDisable() { if (driving) Exit(); if (sittingGraphActive) { sittingGraph.Destroy(); sittingGraphActive=false; } }
        static bool PressedInteract()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) return true;
            if (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.JoystickButton2);
#else
            return false;
#endif
        }
        static bool PressedLights()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame) return true;
            if (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame) return true;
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
            if (Gamepad.current != null && Gamepad.current.rightTrigger.ReadValue() > .2f) return true;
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
            if (Gamepad.current != null && Gamepad.current.leftTrigger.ReadValue() > .2f) return true;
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
