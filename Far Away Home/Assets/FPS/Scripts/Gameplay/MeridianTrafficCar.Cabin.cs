using System.Collections;
using System.Linq;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MeridianTrafficCar
    {
        static MeridianTrafficCar activeInteraction;
        public static bool InCar => activeInteraction != null;
        internal static Transform ActiveStolenVehicle => activeInteraction && activeInteraction.controllingPlayer
            ? activeInteraction.transform : null;
        static FAHPhoenixGTController donor;
        static float nextCabinBuild;
        const float ExitSpeed = 2.25f;
        float reclaimAt;
        Transform steeringWheel;
        Quaternion steeringRest;
        float routeSteer;

        internal static void ReleaseActiveTrafficCar()
        {
            if (activeInteraction) activeInteraction.ExitStolenCar();
        }
        readonly MountedVehicleCrew playerCrew = new();
        readonly MountedVehicleCrew seatSolver = new();
        Transform seat, passengerSeat, door, rightDoor;
        GameObject occupant, passenger;
        Animator driverAnimator, passengerAnimator;
        TrafficDriver driver;
        Camera chase, oldView;
        AudioListener chaseListener, oldListener;
        AudioSource motor;
        CharacterController controllingPlayer;
        PlayerCharacterController stagingPlayer;
        PlayerInputHandler mountedInput;
        bool takeover, abandoned, parkedDriverOutside, oldViewEnabled, oldListenerEnabled;
        bool airborne;
        internal bool SafeCover => !airborne && !controllingPlayer && Mathf.Abs(currentSpeed)<.25f;
        float lift;
        float nextCabinCheck, parkUntil, doorAngle, rightDoorAngle, driveThrottle, driveTurn, nextPark;
        bool braking;
        float steeringInput;
        bool simulateTraffic = true;
        Vector3 stagingOrigin;
        Vector3? exitFoot, passengerExitFoot;
        VehicleSeatPose driverPose;
        Vector3 doorSide;

        void CacheCabin()
        {
            // Traffic clones may retain the donor car's partially 2D engine.
            // Reuse it as the sole distance-limited traffic motor.
            foreach (var source in GetComponents<AudioSource>())
            {
                if (!source.clip || !source.clip.name.StartsWith("PHOENIX_GT_Engine_Loop")) continue;
                source.playOnAwake = false;
                source.Stop();
                if (!motor) { motor = source; ConfigureTrafficMotor(motor); }
                else source.enabled = false;
            }
            var parts = GetComponentsInChildren<Transform>(true);
            seat = parts.FirstOrDefault(t => t.name == "CyberSoldier driver seat");
            passengerSeat = parts.FirstOrDefault(t => t.name == "Companion front passenger seat");
            if (!name.Contains("xpressway"))
            {
                if (seat) seat.position -= transform.up * VehicleSeatPose.CarSeatDrop;
                if (passengerSeat && passengerSeat != seat) passengerSeat.position -= transform.up * VehicleSeatPose.CarSeatDrop;
            }
            door = CarDoorTransfer.Hinge(transform, parts.FirstOrDefault(t => t.name == "Left Door"),
                parts.FirstOrDefault(t => t.name == "Left door glass"));
            rightDoor = CarDoorTransfer.Hinge(transform, parts.FirstOrDefault(t => t.name == "Right Door"),
                parts.FirstOrDefault(t => t.name == "Right door glass"));
            doorSide = new Vector3(-1.85f, 0f, .25f);
            steeringWheel = parts.FirstOrDefault(t => t.name == "Sport Steering Wheel");
            if (steeringWheel) steeringRest = steeringWheel.localRotation;
            nextCabinCheck = Time.time + Random.Range(.1f, 1.4f);
            nextPark = Time.time + 22f;
        }

        void Update()
        {
            if (!seat) return;
            if (takeover) return;
            if (!controllingPlayer && (MarsInvasion.CityAirCombat || MarsInvasion.RemoteBattle))
            {
                if (motor && motor.isPlaying) motor.Stop();
                return;
            }
            if (controllingPlayer)
            {
                var k = Keyboard.current;
                var pad = Gamepad.current;
                bool blocked = PhotoMode.CapturesInput || Time.timeScale <= 0f;
                driveThrottle = blocked ? 0f : (k?.wKey.isPressed == true ? 1f : 0f) - (k?.sKey.isPressed == true ? 1f : 0f);
                driveTurn = blocked ? 0f : (k?.dKey.isPressed == true ? 1f : 0f) - (k?.aKey.isPressed == true ? 1f : 0f);
                braking = !blocked && (k?.spaceKey.isPressed == true || pad?.buttonEast.isPressed == true);
                lift = !ExpresswayOwned || blocked ? 0f :
                    (k?.pageUpKey.isPressed==true || pad?.dpad.up.isPressed==true ? 1f : 0f) -
                    (k?.pageDownKey.isPressed==true || pad?.dpad.down.isPressed==true ? 1f : 0f);
                if (!blocked && pad != null)
                {
                    driveThrottle = Mathf.Clamp(driveThrottle + pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue(), -1, 1);
                    driveTurn = Mathf.Clamp(driveTurn + pad.leftStick.x.ReadValue(),-1,1);
                }
                if (!blocked && (Interact() || mountedInput?.Pressed(UnifiedControl.Interact)==true) &&
                    Mathf.Abs(currentSpeed) < ExitSpeed && !airborne)
                    StartCoroutine(AnimateStolenExit());
                return;
            }

            playerCrew.UpdateCarPassengerExit(transform);
            if (Time.time >= nextCabinCheck)
            {
                nextCabinCheck = Time.time + .85f;
                Camera view = Camera.main;
                float square = view ? (view.transform.position - transform.position).sqrMagnitude : 0f;
                bool close = square < 100f * 100f;
                simulateTraffic = square < 185f * 185f;
                if (!simulateTraffic) currentSpeed = 0;
                if (abandoned && !PoliceCar && view && square > 100f * 100f && Time.time >= reclaimAt &&
                    Route != null && Route.Length >= 3 && transform.parent) RejoinTraffic();
                if (close && !occupant && !abandoned && Route != null && Route.Length >= 3 && Time.time >= nextCabinBuild)
                {
                    nextCabinBuild = Time.time + .19f;
                    CreateOccupants();
                }
                if (occupant && !parkedDriverOutside && occupant.activeSelf != close) occupant.SetActive(close);
                if (passenger && passenger.activeSelf != close) passenger.SetActive(close);
                UpdateEngine(square < 44f * 44f);
            }

            if (parkedDriverOutside && Time.time >= parkUntil)
            {
                if (driver && CivilianMedicalResponse.IsDowned(driver.transform))
                    parkUntil = Time.time + .5f;
                else
                {
                    parkedDriverOutside = false;
                    if (driver) driver.Board(seat);
                    driverAnimator = null;
                    doorAngle = 0f;
                }
            }
            if (PoliceCar || ambientStolen || waitingForThief || activeInteraction || !CanTakeCar(out var player)) return;
            if (Interact() || player.GetComponent<PlayerInputHandler>()?.Pressed(UnifiedControl.Interact)==true)
                StartCoroutine(TakeCar(player));
        }

        void RejoinTraffic()
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < Route.Length; i++)
            {
                float d = (transform.parent.TransformPoint(Route[i]) - transform.position).sqrMagnitude;
                if (d < best) { best = d; target = (i + 1) % Route.Length; }
            }
            abandoned = false;
            driver = null;
            occupant = null;
            driverAnimator = null;
        }

        static bool Interact() => Keyboard.current?.eKey.wasPressedThisFrame == true ||
            Gamepad.current?.buttonWest.wasPressedThisFrame == true;

        internal void TryExpresswayEntry(PlayerCharacterController player)
        {
            if (ExpresswayVehicle && !activeInteraction && CanTakeCar(out var candidate) && candidate==player)
                StartCoroutine(TakeCar(player));
        }

        bool CanTakeCar(out PlayerCharacterController player)
        {
            player = null;
            if (!seat || !isActiveAndEnabled || GetComponent<VehicleIntegrity>()?.Wrecked == true) return false;
            var view = Camera.main;
            player = view ? view.GetComponentInParent<PlayerCharacterController>() : null;
            if (!player) player = FindAnyObjectByType<PlayerCharacterController>();
            if (player && player.PlayerCamera && player.PlayerCamera.enabled) view = player.PlayerCamera;
            if (!view) return false;
            if (!player || player.IsDead || Mathf.Abs(currentSpeed) > ExitSpeed || Time.timeScale <= 0f ||
                !ExpresswayVehicle && HomecomingMission.HasNearbyInteraction) return false;
            var input = player.GetComponent<PlayerInputHandler>();
            if (!input || input.ActivityCapturesInput || FieldTerminal.CapturesInput ||
                PhotoMode.CapturesInput || !ExpresswayVehicle && !input.CanProcessInput()) return false;
            if (ExpresswayVehicle)
            {
                var relative=transform.InverseTransformPoint(player.transform.position);
                if (Mathf.Abs(relative.y)>2f || Mathf.Abs(relative.x)>3.6f || Mathf.Abs(relative.z)>3.4f) return false;
                var eye=player.transform.position+Vector3.up*1.25f;
                return !Physics.Linecast(eye,seat.position,out var obstruction,Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || obstruction.transform.IsChildOf(transform) ||
                    obstruction.transform.IsChildOf(player.transform);
            }
            Vector3 at = seat.position - transform.right * .58f + Vector3.up * .26f;
            Vector3 eyeToDoor = at - view.transform.position;
            return eyeToDoor.sqrMagnitude < 11.6f && Vector3.Dot(view.transform.forward, eyeToDoor.normalized) > .16f &&
                (!Physics.Linecast(view.transform.position, at, out var hit, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(player.transform));
        }

        void ResolveDonor()
        {
            if (donor && donor.MountedPlayerAvatar) return;
            donor = FindObjectsByType<FAHPhoenixGTController>(FindObjectsSortMode.None).FirstOrDefault(c => c && c.MountedPlayerAvatar);
        }

        internal void AssignHighwayDriver(TrafficDriver operatorActor)
        {
            if (!operatorActor || !seat) return;
            driver=operatorActor;
            occupant=driver.gameObject;
            if(PoliceCar)driver.transform.SetParent(seat,true);
            else driver.Board(seat);
            ResolveDonor();
            driverPose=HighwayPose(seat);
            driverPose.Seat=seat;
        }

        internal static VehicleSeatPose HighwayPose(Transform anchor) => new VehicleSeatPose
        {
            Seat = anchor, SteeringWheel = true, Lean = -16f,
            LeftHand = new(-.17f,.09f+VehicleSeatPose.CarSeatDrop,.35f), RightHand = new(.17f,.09f+VehicleSeatPose.CarSeatDrop,.35f),
            LeftFoot = new(-.12f,-.19f+VehicleSeatPose.CarSeatDrop,.54f), RightFoot = new(.12f,-.19f+VehicleSeatPose.CarSeatDrop,.54f)
        };

        void CreateOccupants()
        {
            if(occupant || !seat) return;
            var roster=FindAnyObjectByType<MarsUmaStreaming>();
            if (roster)
            {
                AssignHighwayDriver(roster.BoardDriver(seat,CityStreet.District(transform.position),
                    officer:PoliceCar,maleOfficer:CityStreet.District(transform.position)==1));
                return;
            }
            if(PoliceCar) return;
            ResolveDonor();
            if (!donor || !donor.MountedPlayerAvatar) return;
            driverPose = donor.DriverSeat;
            driverPose.Seat = seat;
            var population = FindAnyObjectByType<MarsUmaPopulation>();
            var model = ResortHumanMotion.PopulationModel(population, false, Mathf.RoundToInt(transform.position.x + transform.position.z));
            if (!model) model = donor.MountedPlayerAvatar;
            occupant = Instantiate(model, seat, false);
            occupant.name = "Civilian driver";
            ResortHumanMotion.PrepareVisual(occupant);
            driver = occupant.AddComponent<TrafficDriver>();
            if (!PoliceCar && passengerSeat && passengerSeat.gameObject.activeInHierarchy && passengerSeat != seat && Mathf.Abs(name.GetHashCode() % 4) == 0)
            {
                passenger = Instantiate(donor.MountedPlayerAvatar, passengerSeat, false);
                passenger.name = "Taxi passenger";
                ResortHumanMotion.PrepareVisual(passenger);
            }
        }

        void ParkForStop()
        {
            if (!driver || !occupant.activeInHierarchy || PoliceCar || ambientStolen || Time.time < nextPark ||
                !NavMesh.SamplePosition(transform.TransformPoint(doorSide + Vector3.left), out var foot, 1.4f, NavMesh.AllAreas)) return;
            if (Mathf.Abs(foot.position.y - transform.position.y) > 1.2f) return;
            currentSpeed = 0f;
            parkUntil = Time.time + 5f;
            nextPark = Time.time + Random.Range(28f, 43f);
            parkedDriverOutside = true;
            doorAngle = 55f;
            driver.Disembark(foot.position, false, transform.position);
        }

        void UpdateCabinPose()
        {
            if (door)
                door.localRotation = Quaternion.RotateTowards(door.localRotation,
                    Quaternion.Euler(0f, doorAngle, 0f), 250f * Time.deltaTime);
            if (rightDoor)
                rightDoor.localRotation = Quaternion.RotateTowards(rightDoor.localRotation,
                    Quaternion.Euler(0f, -rightDoorAngle, 0f), 250f * Time.deltaTime);
            if (steeringWheel)
            {
                float angle = controllingPlayer ? driveTurn : routeSteer;
                var desired = steeringRest * Quaternion.AngleAxis(-angle * 53f, Vector3.forward);
                steeringWheel.localRotation = Quaternion.RotateTowards(steeringWheel.localRotation, desired, 135f * Time.deltaTime);
            }
            if (motor)
            {
                float speed=Mathf.InverseLerp(0,24,Mathf.Abs(currentSpeed));
                float load=controllingPlayer && !braking ? Mathf.Abs(driveThrottle) : speed;
                float pitch=.78f+.72f*speed+.11f*load;
                motor.pitch=Mathf.MoveTowards(motor.pitch,pitch,Time.deltaTime*(pitch>motor.pitch ? .85f : .65f));
                float level=controllingPlayer ? .19f+.13f*speed+.08f*load : .075f+.10f*speed;
                motor.volume=Mathf.Lerp(motor.volume,level,1f-Mathf.Exp(-4f*Time.deltaTime));
            }
            if (controllingPlayer) { if(!takeover)playerCrew.UpdateSeating(); return; }
            if (ExpresswayVehicle && driver && occupant && !parkedDriverOutside && !abandoned)
                driver.SeatDriver(driverPose, seatSolver);
            else if (occupant && occupant.activeInHierarchy && !takeover && !parkedDriverOutside && !abandoned)
                SeatActor(occupant.transform, driverPose, ref driverAnimator);
            if (passenger && passenger.activeInHierarchy && passenger.transform.parent == passengerSeat)
            {
                var pose = driverPose;
                pose.Seat = passengerSeat;
                pose.SteeringWheel = false;
                pose.LeftHand = new Vector3(-.2f,-.09f+VehicleSeatPose.CarSeatDrop,.24f);
                pose.RightHand = new Vector3(.19f,-.09f+VehicleSeatPose.CarSeatDrop,.24f);
                SeatActor(passenger.transform, pose, ref passengerAnimator);
            }
        }

        void SeatActor(Transform actor, VehicleSeatPose pose, ref Animator cached)
        {
            if (!cached || cached.enabled || (cached.transform != actor && !cached.transform.IsChildOf(actor)))
            {
                var animator = actor.GetComponentInChildren<Animator>();
                if (!animator || !seatSolver.ApplyPose(animator, actor, pose)) return;
                cached = animator;
            }

            if (!cached.avatar || !cached.avatar.isValid || !cached.isHuman) return;
            var hips = cached.GetBoneTransform(HumanBodyBones.Hips);
            if (!hips || !pose.Seat) return;
            // UMA can rebuild the skeleton after the first seating pass.
            // Keep the gameplay actor anchored to the seat even after the animator stops.
            actor.rotation = pose.Seat.rotation;
            actor.position += pose.Seat.position - hips.position;
        }

        static AudioClip steadyMotor;
        internal static void UseSteadyMotor(AudioSource source)
        {
            if(!source || !source.clip || !source.clip.name.StartsWith("PHOENIX_GT_Engine_Loop")) return;
            if(!steadyMotor) steadyMotor=Resources.Load<AudioClip>("HighwayMotor");
            if(steadyMotor) source.clip=steadyMotor;
        }

        static void ConfigureTrafficMotor(AudioSource source)
        {
            UseSteadyMotor(source);
            source.volume=0f;
            source.pitch=.78f;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 3f;
            source.maxDistance = 34f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.dopplerLevel = 0f;
        }

        void UpdateEngine(bool audible)
        {
            if (!motor && audible && donor && donor.EngineAudio && donor.EngineAudio.clip)
            {
                motor = gameObject.AddComponent<AudioSource>();
                motor.clip = donor.EngineAudio.clip;
                ConfigureTrafficMotor(motor);
            }
            if (!motor || !motor.isActiveAndEnabled) return;
            if (audible && (!abandoned || controllingPlayer)) { if (!motor.isPlaying) motor.Play(); }
            else if (motor.isPlaying) motor.Stop();
        }

        IEnumerator TakeCar(PlayerCharacterController player)
        {
            var boarding = BoardCar(player);
            try
            {
                while (boarding.MoveNext()) yield return boarding.Current;
            }
            finally
            {
                if (stagingPlayer && (takeover || !controllingPlayer || !chase)) CancelBoarding();
            }
        }

        void CancelBoarding()
        {
            try { playerCrew.Exit(transform, stagingOrigin, true); }
            finally { RestoreAfterInteraction(); }
        }

        IEnumerator BoardCar(PlayerCharacterController player)
        {
            ResolveDonor();
            var avatar = donor && donor.MountedPlayerAvatar ? donor.MountedPlayerAvatar :
                FindAnyObjectByType<PlayerCompanionActivities>()?.Avatar;
            var capsule = player.GetComponent<CharacterController>();
            if (!capsule) yield break;
            if (!CarDoorTransfer.TryFoot(transform, seat, -1f, player.transform, capsule, out var pavement))
                pavement = player.transform.position;
            activeInteraction = this;
            takeover = true;
            stagingPlayer = player;
            mountedInput = player.GetComponent<PlayerInputHandler>();
            stagingOrigin = player.transform.position;
            currentSpeed = 0;
            if (!occupant && !abandoned && Route != null && Route.Length >= 3) CreateOccupants();
            bool occupied = driver && !parkedDriverOutside && !abandoned;
            bool owned = !abandoned && !ExpresswayOwned;
            var maxime = passengerSeat && passengerSeat != seat ? CarDoorTransfer.FindMaxime(stagingOrigin, 14f) : null;
            oldView = player.PlayerCamera;
            oldViewEnabled = oldView && oldView.enabled;
            oldListener = player.GetComponentInChildren<AudioListener>(true);
            oldListenerEnabled = oldListener && oldListener.enabled;
            if (oldListener) oldListener.enabled = false;
            var cameraObject = new GameObject("Traffic door and chase camera");
            chase = cameraObject.AddComponent<Camera>();
            if (oldView) { chase.CopyFrom(oldView); oldView.enabled = false; }
            chase.enabled = true;
            chase.tag = "MainCamera";
            chaseListener = cameraObject.AddComponent<AudioListener>();

            CarDoorTransfer.FrameDoor(chase, transform, seat, pavement, -1f);
            doorAngle = 68f;
            if (maxime || passenger) rightDoorAngle = 68f;
            yield return new WaitForSecondsRealtime(CarDoorTransfer.DoorPause);
            if (!takeover || !chase || !stagingPlayer || !capsule || !isActiveAndEnabled ||
                player.IsDead || GetComponent<VehicleIntegrity>()?.Wrecked == true) yield break;
            if (occupied && driver && takeover)
            {
                var driverFoot = CarDoorTransfer.TryFoot(transform, seat, -1f, occupant.transform, null,
                    out var adjacent, .78f) ||
                    CarDoorTransfer.TryFoot(transform, seat, 1f, occupant.transform, null, out adjacent, .40f)
                    ? adjacent : pavement;
                ReleaseDriver(driver, driverFoot);
                driver = null;
                occupant = null;
            }
            if (!takeover || !chase || !stagingPlayer || !capsule) { ExitStolenCar(); yield break; }

            if (passenger)
            {
                var spare = passenger.GetComponent<TrafficDriver>();
                if (!spare) spare = passenger.AddComponent<TrafficDriver>();
                var curb = CarDoorTransfer.TryFoot(transform, passengerSeat, 1f, passenger.transform, null,
                    out var passengerFoot, -.48f) ||
                    CarDoorTransfer.TryFoot(transform, passengerSeat, -1f, passenger.transform, null, out passengerFoot, -.85f)
                    ? passengerFoot : pavement;
                spare.Disembark(curb, true, transform.position);
                passenger = null;
            }
            if (occupant && driver && parkedDriverOutside) { driver.Depart(transform.position); occupant = null; }
            parkedDriverOutside = false;
            parkUntil = 0;
            abandoned = true;
            driverPose = donor ? donor.DriverSeat : new VehicleSeatPose
            {
                LeftHand = new Vector3(-.25f, -.06f, .31f), RightHand = new Vector3(.25f, -.06f, .31f),
                LeftFoot = new Vector3(-.15f, -.25f, .47f), RightFoot = new Vector3(.15f, -.25f, .47f),
                SteeringWheel = true
            };
            driverPose.Seat = seat;
            if (ExpresswayVehicle) driverPose = HighwayPose(seat);
            var passengerPose = maxime ? PassengerPose() : default;
            player.gameObject.SetActive(false);
            playerCrew.Board(avatar, driverPose, passengerPose, stagingOrigin, 14f, maxime,
                driverController: player);
            doorAngle = rightDoorAngle = 0f;
            controllingPlayer = capsule;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var orbit = chase.gameObject.AddComponent<MarsRoverOrbitCamera>();
            orbit.Target = transform;
            orbit.Distance = 7.4f;
            orbit.Height = 2.15f;
            orbit.FollowVehicleHeading = true;
            PhotoMode.BeginMounted(chase, player);
            takeover = false;
            UpdateEngine(true);
            if (motor) motor.spatialBlend = 0f;
            if (owned) RegisterVehicleTheft();
        }

        VehicleSeatPose PassengerPose()
        {
            var pose = ExpresswayVehicle ? HighwayPose(passengerSeat) :
                donor && donor.PassengerSeat.Seat ? donor.PassengerSeat : driverPose;
            pose.Seat = passengerSeat;
            pose.SteeringWheel = false;
            pose.LeftHand = new Vector3(-.2f, -.09f+VehicleSeatPose.CarSeatDrop, .24f);
            pose.RightHand = new Vector3(.19f, -.09f+VehicleSeatPose.CarSeatDrop, .24f);
            if (ExpresswayVehicle)
            {
                pose.LeftFoot=new(-.12f,-.085f,.72f);
                pose.RightFoot=new(.12f,-.085f,.72f);
                pose.LeftHand=new(-.09f,.16f,.26f);
                pose.RightHand=new(.10f,.16f,.28f);
            }
            return pose;
        }

        void RegisterVehicleTheft()
        {
            bool witnessed = MainHubGuard.ReportTheft(transform.position);
            witnessed |= CitySecurityPatrol.ReportRoadCrime(transform.position);
            PoliceResponder.DispatchFoot(this);
            if (driver) witnessed |= MainHubGuard.ReportFromDriver(transform.position);
            FarAwayHome.LivingWorld.FAHLivingWorldAgent.PublishEvent(FarAwayHome.LivingWorld.FAHLivingWorldAgent.WorldEvent.Danger,
                transform.position, 24f);
            var economy = FreeRoamEconomy.Instance;
            if (!economy) return;
            economy.Data.vehicleThefts++;
            if (witnessed) economy.Data.reportedVehicleThefts++;
            economy.GetComponent<FreeRoamSession>()?.Notify(witnessed ? "Vehicle theft reported · Police investigating" : "Vehicle theft · No police report yet");
            economy.Commit();
        }

        void DriveStolenCar()
        {
            float dt = Time.fixedDeltaTime;
            float speed=Mathf.Abs(currentSpeed);
            float throttle=Mathf.Abs(driveThrottle)<.06f ? 0f : driveThrottle;
            bool changingDirection=currentSpeed*throttle<0f;
            float aim = braking || changingDirection ? 0f : throttle * (throttle < 0f ? 6f : 24f);
            float acceleration=braking ? 16f : changingDirection ? 11f :
                throttle==0f ? 1.15f+.065f*speed : Mathf.Lerp(7.6f,3.8f,speed/24f);
            currentSpeed = Mathf.MoveTowards(currentSpeed,aim,acceleration*dt);
            steeringInput=Mathf.MoveTowards(steeringInput,driveTurn,dt*(Mathf.Abs(driveTurn)<.04f ? 5f : 3.6f));
            if (Mathf.Abs(currentSpeed) < .05f && !airborne && lift<=0f) return;
            // Bicycle steering model. Curvature decreases at speed and reverses with travel.
            float lockAngle=30f/(1f+.012f*speed*speed);
            float yaw=currentSpeed/2.69f*Mathf.Tan(steeringInput*lockAngle*Mathf.Deg2Rad)*Mathf.Rad2Deg;
            if(airborne) yaw=steeringInput*50f;
            var rotation = Quaternion.AngleAxis(yaw*dt,Vector3.up)*body.rotation;
            var step = rotation * Vector3.forward * (currentSpeed * dt);
            if (ExpresswayOwned && (airborne || lift>0f))
            {
                airborne=true;
                step.y = Mathf.Clamp(lift*12f*dt,-12f*dt,Mathf.Max(0f,280f-body.position.y));
                var destination=body.position+step;
                if (lift<0f && TryRoadHeight(destination,out float floor) && floor>=destination.y-.16f &&
                    floor<=body.position.y+.1f)
                {
                    destination.y=floor;
                    airborne=false;
                    FitRoad(ref destination,ref rotation);
                }
                if (step.sqrMagnitude>.00001f && body.SweepTest(step.normalized,out var collision,
                    step.magnitude+.04f,QueryTriggerInteraction.Ignore) && collision.normal.y<.65f)
                {
                    currentSpeed=0f;
                    return;
                }
                body.MoveRotation(rotation);
                body.MovePosition(destination);
                return;
            }
            if(ExpresswayVehicle) GuideAlongRail(ref step,ref rotation);
            if (body.SweepTest(step.normalized,out var obstacle, step.magnitude + .035f,QueryTriggerInteraction.Ignore) &&
                obstacle.collider.name!="Expressway · deck" &&
                obstacle.normal.y < .65f)
            {
                var wall=Vector3.ProjectOnPlane(obstacle.normal,Vector3.up).normalized;
                float into=-Vector3.Dot(step.normalized,wall);
                if(ExpresswayVehicle && !obstacle.rigidbody && obstacle.collider.name=="Expressway · rail" &&
                    wall.sqrMagnitude>.5f && into<.68f)
                {
                    if(into>0f)
                    {
                        step=Vector3.ProjectOnPlane(step,wall);
                        rotation=Quaternion.LookRotation(step*Mathf.Sign(currentSpeed),Vector3.up);
                        currentSpeed*=Mathf.Sqrt(1f-into*into);
                    }
                }
                else
                {
                    CarInteractionMotion.HitPedestrian(obstacle.collider, Mathf.Abs(currentSpeed));
                    if (Mathf.Abs(currentSpeed)>8f)
                    {
                        GetComponent<VehicleIntegrity>()?.HitObstacle(Mathf.Abs(currentSpeed),obstacle.point);
                        obstacle.collider.GetComponentInParent<VehicleIntegrity>()?.HitObstacle(Mathf.Abs(currentSpeed),obstacle.point);
                        CitySecurityPatrol.ReportRoadCrime(obstacle.point);
                    }
                    currentSpeed = 0f;
                    return;
                }
            }
            var next = body.position + step;
            if (ExpresswayVehicle)
            {
                int count = Physics.OverlapBoxNonAlloc(next + rotation * Vector3.up * .72f,
                    new Vector3(.96f,.52f,2.29f), cabinObstacles, rotation,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var hit = cabinObstacles[i];
                    if (!hit || !hit.attachedRigidbody || hit.attachedRigidbody == body) continue;
                    // Allow a car already touching another hull to back away from it.
                    if (Vector3.Dot(hit.bounds.center-body.position,step)<0f) continue;
                    currentSpeed = 0f;
                    return;
                }
            }
            if (!FitRoad(ref next,ref rotation) || Mathf.Abs(next.y - body.position.y) > .64f)
            { currentSpeed = 0f; return; }
            body.MoveRotation(rotation);
            body.MovePosition(next);
        }

        // A straight sweep misses the outside corner swept by steering. Check both
        // ends at bumper height, independent of which road triangle the tyres touch.
        void GuideAlongRail(ref Vector3 step,ref Quaternion rotation)
        {
            var forward=rotation*Vector3.forward;
            var right=rotation*Vector3.right;
            for(int end=-1;end<=1;end+=2)
            {
                var origin=body.position+step+forward*(end*2.22f)+Vector3.up*.31f;
                for(int side=-1;side<=1;side+=2)
                {
                    if(!Physics.Raycast(origin,right*side,out var hit,1.04f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                        hit.collider.name!="Expressway · rail") continue;
                    var wall=Vector3.ProjectOnPlane(hit.normal,Vector3.up).normalized;
                    float approach=-Vector3.Dot(step.normalized,wall);
                    if(approach<=0f || approach>.68f) continue;
                    step=Vector3.ProjectOnPlane(step,wall);
                    rotation=Quaternion.LookRotation(step*Mathf.Sign(currentSpeed),Vector3.up);
                    currentSpeed*=Mathf.Sqrt(1f-approach*approach);
                    steeringInput=0f;
                    return;
                }
            }
        }

        readonly Collider[] cabinObstacles = new Collider[24];

        IEnumerator AnimateStolenExit()
        {
            if (!CarDoorTransfer.TryExitFoot(transform, seat, -1f, stagingPlayer.transform, controllingPlayer,
                out var place, out float exitSide))
            {
                FreeRoamEconomy.Instance?.GetComponent<FreeRoamSession>()?.Notify("There is no clear ground around the car.");
                yield break;
            }
            exitFoot = place;
            if (playerCrew.Passenger && playerCrew.TryCarPassengerExit(transform, place, out var companionPlace))
                passengerExitFoot = companionPlace;
            takeover = true;
            currentSpeed = driveThrottle = driveTurn = 0f;
            if (chase && chase.TryGetComponent<MarsRoverOrbitCamera>(out var orbit)) orbit.enabled = false;
            CarDoorTransfer.FrameDoor(chase, transform, seat, place, exitSide);
            if (exitSide < 0f || (passengerExitFoot.HasValue && transform.InverseTransformPoint(passengerExitFoot.Value).x < 0f))
                doorAngle = 68f;
            if (exitSide > 0f || (passengerExitFoot.HasValue && transform.InverseTransformPoint(passengerExitFoot.Value).x > 0f))
                rightDoorAngle = 68f;
            yield return new WaitForSecondsRealtime(CarDoorTransfer.DoorPause);
            ExitStolenCar();
        }

        internal void ExitStolenCar()
        {
            if (motor) motor.spatialBlend = 1f;
            if (body) body.interpolation = RigidbodyInterpolation.None;
            StopAllCoroutines();
            if (!stagingPlayer) { RestoreAfterInteraction(); return; }
            try { RestoreOccupants(); }
            finally { RestoreAfterInteraction(); }
        }

        void RestoreOccupants()
        {
            var player = stagingPlayer;
            Vector3 place = exitFoot ?? stagingOrigin;
            if (!exitFoot.HasValue && controllingPlayer &&
                CarDoorTransfer.TryExitFoot(transform, seat, -1f, player.transform, controllingPlayer, out var ground, out _))
                place = ground;
            Vector3 companionPlace = passengerExitFoot ?? place;
            bool verifiedPassenger = passengerExitFoot.HasValue;
            if (!verifiedPassenger && playerCrew.TryCarPassengerExit(transform, place, out var safePassengerFoot))
            {
                companionPlace = safePassengerFoot;
                verifiedPassenger = true;
            }
            playerCrew.Exit(transform, companionPlace, verifiedPassenger,
                waitForPassenger: !verifiedPassenger, exitPlayer: player.transform);
            player.transform.SetPositionAndRotation(place,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up)));
            player.ResetEarthGrounding();
        }

        void RestoreAfterInteraction()
        {
            mountedInput?.ClearMountedControl(this);
            if (chase) PhotoMode.EndMounted(chase);
            if (chase) { chase.enabled = false; if (chaseListener) chaseListener.enabled = false; Destroy(chase.gameObject); }
            if (stagingPlayer) stagingPlayer.gameObject.SetActive(true);
            if (oldView) oldView.enabled = oldViewEnabled;
            if (oldListener) oldListener.enabled = oldListenerEnabled;
            if (activeInteraction == this) activeInteraction = null;
            if (abandoned) reclaimAt = Time.time + 45f;
            stagingPlayer = null;
            mountedInput = null;
            exitFoot = null;
            passengerExitFoot = null;
            controllingPlayer = null;
            takeover = false;
            chase = null;
            currentSpeed = doorAngle = rightDoorAngle = 0f;
            UpdateEngine(false);
        }

        void OnDisable()
        {
            StopAllCoroutines();
            if (motor) motor.Stop();
            if (stagingPlayer && takeover && !controllingPlayer) CancelBoarding();
            else if (stagingPlayer) ExitStolenCar();
            playerCrew.UpdateCarPassengerExit(transform, force: true);
        }

        internal void EvacuateOfficer(bool attacked=false)
        {
            if (!PoliceCar || !driver || !occupant || parkedDriverOutside || !seat) return;
            if (CarDoorTransfer.TryExitFoot(transform, seat, -1f, driver.transform, null, out var foot, out var side))
            {
                occupant.SetActive(true);
                var crew=driver;
                driver = null;
                occupant = null;
                abandoned = true;
                currentSpeed = 0f;
                crew.StartCoroutine(crew.ExitCruiser(this,foot,side,attacked));
            }
        }

        internal void OfficerDoor(float side,float angle)
        {
            if(side<0)doorAngle=angle;
            else rightDoorAngle=angle;
        }

        internal void DisableWreck()
        {
            if (driver && occupant)
            {
                if (parkedDriverOutside) driver.Depart(transform.position);
                else ReleaseCivilian(driver, seat, -1f);
            }
            if (passenger)
            {
                if (!passenger.TryGetComponent<TrafficDriver>(out var spare)) spare = passenger.AddComponent<TrafficDriver>();
                ReleaseCivilian(spare, passengerSeat, 1f);
            }
            if (!ambientStolen) occupant = null;
            passenger = null;
            driver = null;
            currentSpeed = driveThrottle = driveTurn = 0f;
            if (motor) motor.Stop();
            enabled = false;
        }

        void ReleaseCivilian(TrafficDriver civilian, Transform cushion, float side)
        {
            if (CarDoorTransfer.TryExitFoot(transform, cushion, side, civilian.transform, null, out var foot, out _))
                ReleaseDriver(civilian, foot);
            else civilian.gameObject.SetActive(false);
        }

        void ReleaseDriver(TrafficDriver actor, Vector3 foot)
        {
            if (!ExpresswayVehicle || NavMesh.SamplePosition(foot, out _, .45f, NavMesh.AllAreas))
                actor.Disembark(foot, true, transform.position);
            else
            {
                // Elevated lanes have no pedestrian escape route.
                actor.gameObject.SetActive(false);
                Destroy(actor.gameObject);
            }
        }

        internal void RestoreAfterRepair()
        {
            parkedDriverOutside = false;
            waitingForThief = false;
            enabled = true;
        }

        void OnGUI()
        {
            if (controllingPlayer)
            {
                if (!PhotoMode.IsActive)
                {
                    string binding = mountedInput ? mountedInput.BindingName(UnifiedControl.Interact, mountedInput.UsesGamepad) : "E / A / X";
                    string exit = airborne ? "PgDn land" : Mathf.Abs(currentSpeed) < ExitSpeed ? $"{binding} exit car" : "Brake to exit";
                    FAHMegaHighway.TrafficHint(26f,
                        $"{Mathf.Abs(currentSpeed)*3.6f:0} km/h   ·   Space / B brake   ·   {exit}" +
                        (ExpresswayOwned ? "   ·   PgUp / PgDn fly" : ""));
                }
                return;
            }
            if (PoliceCar || ambientStolen || waitingForThief || activeInteraction || !CanTakeCar(out _)) return;
            FAHMegaHighway.TrafficHint(Mathf.Max(116f,Screen.height*.15f),
                abandoned || ExpresswayOwned ? "E / X · Enter vehicle" : driver && !parkedDriverOutside ? "E / X · Take occupied vehicle" : "E / X · Take parked vehicle");
        }
    }

    internal sealed class TrafficDriver : MonoBehaviour
    {
        internal bool Officer;
        static readonly System.Collections.Generic.Dictionary<UMA.CharacterSystem.UMAWardrobeRecipe,UMA.CharacterSystem.UMAWardrobeRecipe> dutyKit=new();
        internal void IssueUniform(bool male)
        {
            var profile=Resources.Load<CityLocomotionProfile>("CityLocomotion");
            var avatar=GetComponentInChildren<UMA.CharacterSystem.DynamicCharacterAvatar>(true);
            if(!profile || !avatar)return;
            var kit=male?profile.MalePatrol:profile.FemalePatrol;
            if(kit==null || kit.Length!=3 || kit.Any(piece=>!piece))return;
            avatar.preloadWardrobeRecipes.loadDefaultRecipes=false;
            var hair=male?profile.MaleHair:profile.FemaleHair;
            if(hair && !avatar.WardrobeRecipes.ContainsKey("Hair"))avatar.SetSlot(hair);
            avatar.preloadWardrobeRecipes.recipes.RemoveAll(r=>r._recipe && kit.Any(item=>item.wardrobeSlot==r._recipe.wardrobeSlot));
            foreach(var piece in kit)
            {
                if(!dutyKit.TryGetValue(piece,out var issued)||!issued)
                {
                    issued=Instantiate(piece);
                    issued.name="Patrol "+piece.name;
                    string tint=piece.wardrobeSlot=="Chest"?"30,48,81":piece.wardrobeSlot=="Feet"?"28,32,39":"52,65,84";
                    issued.recipeString=piece.recipeString.Replace("[255,255,255,255,0,0,0,0]","["+tint+",255,0,0,0,0]");
                    dutyKit[piece]=issued;
                }
                avatar.ClearSlot(piece.wardrobeSlot);
                avatar.SetSlot(issued);
            }
        }

        internal System.Collections.IEnumerator ExitCruiser(MeridianTrafficCar car,Vector3 foot,float side,bool attacked)
        {
            var facing=car.transform.rotation;
            var origin=car.transform.position;
            car.OfficerDoor(side,68);
            var start=transform.position;
            transform.SetParent(null,true);
            SetVisible(true);
            var clip=CarInteractionMotion.Play(gameObject,"Exiting Car");
            if(clip)clip.SetDuration(1.25f);
            float begin=Time.time;
            while(Time.time-begin<1.25f)
            {
                float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,1.18f,Time.time-begin));
                transform.position=Vector3.Lerp(start,foot,t);
                transform.rotation=facing*Quaternion.Euler(0,side*t*80,0);
                yield return null;
            }
            if(clip)clip.Dispose();
            if(car)car.OfficerDoor(side,0);
            Disembark(foot,true,origin,attacked);
            // Health initializes in Start. Dispatch only once this crew member is eligible.
            yield return null;
            var stolen=MeridianTrafficCar.ActiveStolenVehicle;
            if(!attacked && stolen && CitySecurityPatrol.PursuingDriver(stolen.position))
                PoliceResponder.DispatchFoot(stolen.GetComponent<MeridianTrafficCar>(),GetComponent<PoliceResponder>());
        }
        internal System.Action ReleaseIdentity;
        void OnDestroy() => ReleaseIdentity?.Invoke();
        bool uniformReady;
        NavMeshAgent route;
        PenalColonyActor motion;
        Animator animator;
        bool fleeing;
        float departAt;
        Vector3? deferredDeparture;
        CapsuleCollider physicalBody;
        Transform seatedHips;
        Avatar seatedAvatar;
        Renderer[] skins;
        bool seated;
        bool standingWatch;
        internal void StandWatch()
        {
            standingWatch=true;
            SetVisible(true);
        }

        internal void SeatDriver(VehicleSeatPose pose, MountedVehicleCrew solver)
        {
            if (!pose.Seat || transform.parent != pose.Seat) return;
            if (!animator) animator = GetComponentInChildren<Animator>();
            bool ready = animator && animator.avatar && animator.avatar.isValid && animator.isHuman;
            if (ready && (!seatedHips || seatedAvatar != animator.avatar || animator.enabled ||
                seatedHips != animator.GetBoneTransform(HumanBodyBones.Hips)))
            {
                seatedHips = null;
                if (solver.ApplyPose(animator, transform, pose))
                {
                    seatedAvatar = animator.avatar;
                    seatedHips = animator.GetBoneTransform(HumanBodyBones.Hips);
                }
            }
            if (ready && seatedHips)
            {
                transform.rotation = pose.Seat.rotation;
                transform.position += pose.Seat.position - seatedHips.position;
                if (pose.Seat.name=="Driver position" || pose.Seat.name=="CyberSoldier driver seat")
                {
                    var head=animator.GetBoneTransform(HumanBodyBones.Head);
                    if (head)
                    {
                        float excess=Vector3.Dot(head.position-pose.Seat.position,pose.Seat.up)-.69f;
                        transform.position-=pose.Seat.up*Mathf.Clamp(excess,0f,.16f);
                    }
                }
            }
            SetVisible(ready && seatedHips && !animator.enabled);
        }

        void SetVisible(bool visible)
        {
            if (skins == null || seated != visible || !visible)
                skins = GetComponentsInChildren<Renderer>(true);
            foreach (var skin in skins)
                if (skin) skin.forceRenderingOff = !visible;
            seated = visible;
        }

        internal void Board(Transform seat)
        {
            seatedHips = null;
            SetVisible(false);
            fleeing = false;
            deferredDeparture = null;
            if (TryGetComponent<MarsUmaCivilian>(out var civilian)) civilian.enabled = false;
            if (!route) route=GetComponent<NavMeshAgent>();
            if (route) route.enabled = false;
            if (physicalBody) physicalBody.enabled = false;
            if (motion) { motion.enabled = false; Destroy(motion); motion = null; }
            transform.SetParent(seat, false);
            transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (animator) animator.enabled = true;
        }

        internal void Disembark(Vector3 pavement, bool danger, Vector3 car, bool attacked=false)
        {
            seatedHips = null;
            transform.SetParent(null, true);
            transform.position = pavement;
            if (!physicalBody)
            {
                physicalBody = gameObject.AddComponent<CapsuleCollider>();
                physicalBody.center = Vector3.up * .88f;
                physicalBody.height = 1.76f;
                physicalBody.radius = .25f;
                if (!GetComponent<Health>()) gameObject.AddComponent<Health>().MaxHealth = 100f;
                if (!GetComponent<Damageable>()) gameObject.AddComponent<Damageable>();
            }
            physicalBody.enabled = true;
            CivilianMedicalResponse.Attach(gameObject);
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (animator)
            {
                animator.enabled = true;
                animator.Rebind();
                animator.Update(0f);
            }
            var model = Resources.Load<CityLocomotionProfile>("CityLocomotion");
            if (animator && animator.isHuman && animator.avatar && animator.avatar.isValid &&
                model && model.Idle && model.Idle.isHumanMotion && model.Walk && model.Walk.isHumanMotion)
            {
                if (motion) Destroy(motion);
                motion = gameObject.AddComponent<PenalColonyActor>();
                motion.Bind(animator, model.Idle, danger && model.Run && model.Run.isHumanMotion ? model.Run : model.Walk,
                    null, groundFeet:true);
            }
            var civilian = GetComponent<MarsUmaCivilian>();
            if (!civilian)
            {
                civilian = gameObject.AddComponent<MarsUmaCivilian>();
                civilian.PassiveDialogue = true;
                civilian.CityDistrict = CityStreet.District(pavement);
                civilian.Role = MarsUmaCivilian.CivilianRole.Technician;
            }
            civilian.enabled = !danger;
            if (Officer && danger)
            {
                StandWatch();
                PoliceResponder.Enlist(this,transform,true,attacked);
            }
            else if (danger) Depart(car);
            SetVisible(standingWatch || motion && animator && animator.isHuman);
        }

        internal void Depart(Vector3 car)
        {
            if (fleeing) return;
            if (CivilianMedicalResponse.IsDowned(transform))
            {
                deferredDeparture = car;
                return;
            }
            fleeing = true;
            if (TryGetComponent<MarsUmaCivilian>(out var civilian)) civilian.enabled = false;
            standingWatch = false;
            if (!route) route = GetComponent<NavMeshAgent>();
            if (route) route.enabled = false;
            if (NavMesh.SamplePosition(transform.position, out var floor, .55f, NavMesh.AllAreas) &&
                Mathf.Abs(floor.position.y - transform.position.y) <= .26f)
            {
                transform.position = floor.position;
                if (!route) route = gameObject.AddComponent<NavMeshAgent>();
                route.enabled = true;
                route.speed = 4.1f;
                if (route.isOnNavMesh)
                {
                    Vector3 away = Vector3.ProjectOnPlane(transform.position - car,Vector3.up).normalized;
                    for (int i = 0; i < 5; i++)
                    {
                        var point = floor.position + Quaternion.AngleAxis((i-2)*32f, Vector3.up)*away*14f;
                        if (!NavMesh.SamplePosition(point,out var goal,3f,NavMesh.AllAreas)) continue;
                        var path = new NavMeshPath();
                        if (route.CalculatePath(goal.position,path) && path.status == NavMeshPathStatus.PathComplete &&
                            route.SetPath(path)) break;
                    }
                }
            }
            departAt = Time.time + 35f;
        }

        void LateUpdate()
        {
            if (standingWatch && !motion)
            {
                if (!animator) animator=GetComponentInChildren<Animator>();
                if (animator && animator.avatar && animator.avatar.isValid && animator.isHuman)
                {
                    var profile=Resources.Load<CityLocomotionProfile>("CityLocomotion");
                    if (profile && profile.Idle && profile.Walk)
                    {
                        motion=gameObject.AddComponent<PenalColonyActor>();
                        motion.Bind(animator,profile.Idle,profile.Walk,null,groundFeet:true);
                    }
                    SetVisible(true);
                }
            }
            if (Officer && !uniformReady)
            {
                var rig=GetComponentInChildren<Animator>();
                if (rig && rig.isHuman && rig.avatar && rig.avatar.isValid)
                {
                    var chest=rig.GetBoneTransform(HumanBodyBones.Chest);
                    var highway=FindAnyObjectByType<FAHMegaHighway>();
                    if(highway && chest)
                        uniformReady=highway.FitOfficer(chest,rig.GetBoneTransform(HumanBodyBones.Hips));
                }
            }
            if (deferredDeparture.HasValue && !CivilianMedicalResponse.IsDowned(transform))
            {
                Depart(deferredDeparture.Value);
                deferredDeparture = null;
            }
            if (fleeing && Time.time >= departAt && !CivilianMedicalResponse.IsDowned(transform))
            {
                Destroy(gameObject);
                return;
            }
            if (motion && route && route.enabled && route.isOnNavMesh) motion.SetLocomotion(route.velocity.magnitude);
            else if (fleeing && Time.time<departAt-29f)
            {
                var heading=transform.forward;
                var next=transform.position+heading*(Time.deltaTime*3.1f);
                if (Physics.Raycast(next+Vector3.up*.7f,Vector3.down,out var deck,1.3f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && deck.normal.y>.65f &&
                    !Physics.SphereCast(transform.position+Vector3.up*.8f,.28f,heading,out _,.55f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                {
                    transform.position=deck.point+Vector3.up*.04f;
                    motion?.SetLocomotion(3.1f);
                }
                else motion?.SetLocomotion(0f);
            }
            else if (fleeing) motion?.SetLocomotion(0f);
        }
    }
}
