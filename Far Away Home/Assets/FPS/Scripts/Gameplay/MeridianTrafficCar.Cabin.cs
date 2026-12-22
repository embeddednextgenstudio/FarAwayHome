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
        internal static Transform ActiveStolenVehicle => activeInteraction && activeInteraction.controllingPlayer
            ? activeInteraction.transform : null;
        static FAHPhoenixGTController donor;
        static float nextCabinBuild;
        const float ExitSpeed = 2.25f;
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
        float nextCabinCheck, parkUntil, doorAngle, rightDoorAngle, driveThrottle, driveTurn, nextPark;
        bool braking;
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
            if (controllingPlayer)
            {
                var k = Keyboard.current;
                var pad = Gamepad.current;
                bool blocked = PhotoMode.CapturesInput || Time.timeScale <= 0f;
                driveThrottle = blocked ? 0f : (k?.wKey.isPressed == true ? 1f : 0f) - (k?.sKey.isPressed == true ? 1f : 0f);
                driveTurn = blocked ? 0f : (k?.dKey.isPressed == true ? 1f : 0f) - (k?.aKey.isPressed == true ? 1f : 0f);
                braking = !blocked && (k?.spaceKey.isPressed == true || pad?.buttonEast.isPressed == true);
                if (!blocked && pad != null)
                {
                    driveThrottle = Mathf.Clamp(driveThrottle + pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue(), -1, 1);
                    driveTurn = Mathf.Clamp(driveTurn + pad.leftStick.x.ReadValue(),-1,1);
                }
                if (!blocked && (Interact() || mountedInput?.Pressed(UnifiedControl.Interact)==true) &&
                    Mathf.Abs(currentSpeed) < ExitSpeed)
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

        static bool Interact() => Keyboard.current?.eKey.wasPressedThisFrame == true ||
            (Gamepad.current?.buttonWest.wasPressedThisFrame == true || Gamepad.current?.buttonSouth.wasPressedThisFrame == true);

        bool CanTakeCar(out PlayerCharacterController player)
        {
            var view = Camera.main;
            player = view ? view.GetComponentInParent<PlayerCharacterController>() : null;
            if (!player) player = FindAnyObjectByType<PlayerCharacterController>();
            if (player && player.PlayerCamera) view = player.PlayerCamera;
            if (!view) return false;
            if (!player || player.IsDead || Mathf.Abs(currentSpeed) > Mathf.Max(2.25f, Speed + 2f) || Time.timeScale <= 0f ||
                HomecomingMission.HasNearbyInteraction) return false;
            var input = player.GetComponent<PlayerInputHandler>();
            if (!input || !input.CanProcessInput() || input.ActivityCapturesInput) return false;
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

        void CreateOccupants()
        {
            if(occupant || !seat) return;
            ResolveDonor();
            if (!donor || !donor.MountedPlayerAvatar) return;
            driverPose = donor.DriverSeat;
            driverPose.Seat = seat;
            var population = FindAnyObjectByType<MarsUmaPopulation>();
            var model = PoliceCar ? donor.MountedPlayerAvatar :
                ResortHumanMotion.PopulationModel(population, false, Mathf.RoundToInt(transform.position.x + transform.position.z));
            if (!model) model = donor.MountedPlayerAvatar;
            occupant = Instantiate(model, seat, false);
            occupant.name = PoliceCar ? "Patrol officer" : "Civilian driver";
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
                motor.pitch = .72f + Mathf.Abs(currentSpeed) * .043f;
                motor.volume = Mathf.Lerp(motor.volume, .16f + Mathf.Abs(currentSpeed) * .012f, Time.deltaTime * 6f);
            }
            if (controllingPlayer) { if(!takeover)playerCrew.UpdateSeating(); return; }
            if (occupant && occupant.activeInHierarchy && !takeover && !parkedDriverOutside && !abandoned)
                SeatActor(occupant.transform, driverPose, ref driverAnimator);
            if (passenger && passenger.activeInHierarchy && passenger.transform.parent == passengerSeat)
            {
                var pose = driverPose;
                pose.Seat = passengerSeat;
                pose.SteeringWheel = false;
                pose.LeftHand = new Vector3(-.2f,-.09f,.24f);
                pose.RightHand = new Vector3(.19f,-.09f,.24f);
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

        static void ConfigureTrafficMotor(AudioSource source)
        {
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
            if (!motor) return;
            if (audible && (!abandoned || controllingPlayer)) { if (!motor.isPlaying) motor.Play(); }
            else if (motor.isPlaying) motor.Stop();
        }

        IEnumerator TakeCar(PlayerCharacterController player)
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
            bool owned = !abandoned;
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

            player.gameObject.SetActive(false);
            CarDoorTransfer.FrameDoor(chase, transform, seat, pavement, -1f);
            doorAngle = 68f;
            if (maxime || passenger) rightDoorAngle = 68f;
            yield return new WaitForSeconds(CarDoorTransfer.DoorPause);
            if (occupied && driver && takeover)
            {
                var driverFoot = CarDoorTransfer.TryFoot(transform, seat, -1f, occupant.transform, null,
                    out var adjacent, .78f) ||
                    CarDoorTransfer.TryFoot(transform, seat, 1f, occupant.transform, null, out adjacent, .40f)
                    ? adjacent : pavement;
                driver.Disembark(driverFoot, true, transform.position);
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
            var passengerPose = maxime ? PassengerPose() : default;
            playerCrew.Board(avatar, driverPose, passengerPose, stagingOrigin, 14f, maxime,
                driverController: player);
            doorAngle = rightDoorAngle = 0f;
            takeover = false;
            controllingPlayer = capsule;
            var orbit = chase.gameObject.AddComponent<MarsRoverOrbitCamera>();
            orbit.Target = transform;
            orbit.Distance = 7.4f;
            orbit.Height = 2.15f;
            orbit.FollowVehicleHeading = true;
            PhotoMode.BeginMounted(chase, player);
            UpdateEngine(true);
            if (owned) RegisterVehicleTheft();
        }

        VehicleSeatPose PassengerPose()
        {
            var pose = donor && donor.PassengerSeat.Seat ? donor.PassengerSeat : driverPose;
            pose.Seat = passengerSeat;
            pose.SteeringWheel = false;
            pose.LeftHand = new Vector3(-.2f, -.09f, .24f);
            pose.RightHand = new Vector3(.19f, -.09f, .24f);
            return pose;
        }

        void RegisterVehicleTheft()
        {
            bool witnessed = MainHubGuard.ReportTheft(transform.position);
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
            float aim = braking ? 0f : driveThrottle * (driveThrottle < 0f ? 6f : 24f);
            currentSpeed = Mathf.MoveTowards(currentSpeed, aim, (braking ? 23f : 8.5f) * dt);
            if (Mathf.Abs(currentSpeed) < .05f) return;
            var rotation = body.rotation * Quaternion.Euler(0f, driveTurn * Mathf.Sign(currentSpeed) *
                Mathf.Lerp(82f,46f,Mathf.Abs(currentSpeed)/24f) * dt, 0f);
            var step = rotation * Vector3.forward * (currentSpeed * dt);
            if (body.SweepTest(step.normalized,out var obstacle, step.magnitude + .12f,QueryTriggerInteraction.Ignore) &&
                obstacle.normal.y < .65f)
            {
                CarInteractionMotion.HitPedestrian(obstacle.collider, Mathf.Abs(currentSpeed));
                currentSpeed = 0f;
                return;
            }
            var next = body.position + step;
            if (!TryRoadHeight(next, out next.y) || Mathf.Abs(next.y - body.position.y) > .64f)
            { currentSpeed = 0f; return; }
            body.MoveRotation(rotation);
            body.MovePosition(next);
        }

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
            yield return new WaitForSeconds(CarDoorTransfer.DoorPause);
            ExitStolenCar();
        }

        internal void ExitStolenCar()
        {
            StopAllCoroutines();
            if (!stagingPlayer) { RestoreAfterInteraction(); return; }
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
            RestoreAfterInteraction();
        }

        void RestoreAfterInteraction()
        {
            PhotoMode.EndMounted(chase);
            if (chase) { chase.enabled = false; if (chaseListener) chaseListener.enabled = false; Destroy(chase.gameObject); }
            if (stagingPlayer) stagingPlayer.gameObject.SetActive(true);
            if (oldView) oldView.enabled = oldViewEnabled;
            if (oldListener) oldListener.enabled = oldListenerEnabled;
            if (activeInteraction == this) activeInteraction = null;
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
            if (stagingPlayer) ExitStolenCar();
            playerCrew.UpdateCarPassengerExit(transform, force: true);
        }

        void DisableWreck()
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
                civilian.Disembark(foot, true, transform.position);
            else civilian.gameObject.SetActive(false);
        }

        void RestoreAfterRepair()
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
                    string exit = Mathf.Abs(currentSpeed) < ExitSpeed ? $"{binding} exit car" : "Brake to exit";
                    GUI.Box(new Rect(Screen.width*.5f-192,Screen.height-113,384,34),
                        $"{Mathf.Abs(currentSpeed)*3.6f:0} km/h   ·   Space / B brake   ·   {exit}");
                }
                return;
            }
            if (PoliceCar || ambientStolen || waitingForThief || activeInteraction || !CanTakeCar(out _)) return;
            GUI.Box(new Rect(Screen.width*.5f-158,Screen.height-143,316,34),
                abandoned ? "E / X · Enter vehicle" : driver && !parkedDriverOutside ? "E / X · Take occupied vehicle" : "E / X · Take parked vehicle");
        }
    }

    internal sealed class TrafficDriver : MonoBehaviour
    {
        NavMeshAgent route;
        PenalColonyActor motion;
        Animator animator;
        bool fleeing;
        float departAt;
        Vector3? deferredDeparture;
        CapsuleCollider physicalBody;

        internal void Board(Transform seat)
        {
            if (TryGetComponent<MarsUmaCivilian>(out var civilian)) civilian.enabled = false;
            if (route) route.enabled = false;
            if (physicalBody) physicalBody.enabled = false;
            if (motion) { motion.enabled = false; Destroy(motion); motion = null; }
            transform.SetParent(seat, false);
            transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (animator) animator.enabled = true;
        }

        internal void Disembark(Vector3 pavement, bool danger, Vector3 car)
        {
            transform.SetParent(null, true);
            transform.position = pavement;
            if (!physicalBody)
            {
                physicalBody = gameObject.AddComponent<CapsuleCollider>();
                physicalBody.center = Vector3.up * .88f;
                physicalBody.height = 1.76f;
                physicalBody.radius = .25f;
                gameObject.AddComponent<Health>().MaxHealth = 100f;
                gameObject.AddComponent<Damageable>();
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
            if (animator && model)
            {
                if (motion) Destroy(motion);
                motion = gameObject.AddComponent<PenalColonyActor>();
                motion.Bind(animator, model.Idle, danger && model.Run ? model.Run : model.Walk, null);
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
            if (danger) Depart(car);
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
            if (!route) route = gameObject.AddComponent<NavMeshAgent>();
            route.enabled = false;
            if (NavMesh.SamplePosition(transform.position, out var floor, .55f, NavMesh.AllAreas) &&
                Mathf.Abs(floor.position.y - transform.position.y) <= .26f)
            {
                transform.position = floor.position;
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
        }
    }
}
