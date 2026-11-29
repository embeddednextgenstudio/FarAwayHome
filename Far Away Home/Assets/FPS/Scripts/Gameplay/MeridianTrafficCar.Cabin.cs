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
        Transform steeringWheel;
        Quaternion steeringRest;
        float routeSteer;

        internal static void ReleaseActiveTrafficCar()
        {
            if (activeInteraction) activeInteraction.ExitStolenCar();
        }
        readonly MountedVehicleCrew playerCrew = new();
        readonly MountedVehicleCrew seatSolver = new();
        Transform seat, passengerSeat, door;
        GameObject occupant, passenger, stagedPlayer;
        Animator driverAnimator, passengerAnimator;
        TrafficDriver driver;
        Camera chase, oldView;
        AudioListener chaseListener, oldListener;
        AudioSource motor;
        CharacterController controllingPlayer;
        PlayerCharacterController stagingPlayer;
        bool takeover, abandoned, parkedDriverOutside, oldViewEnabled, oldListenerEnabled;
        float nextCabinCheck, parkUntil, doorAngle, driveThrottle, driveTurn, nextPark;
        bool braking;
        bool simulateTraffic = true;
        CompanionRinseMotion.Limb stagedPull;
        VehicleSeatPose driverPose;
        Vector3 doorSide;

        void CacheCabin()
        {
            var parts = GetComponentsInChildren<Transform>(true);
            seat = parts.FirstOrDefault(t => t.name == "CyberSoldier driver seat");
            passengerSeat = parts.FirstOrDefault(t => t.name == "Companion front passenger seat");
            door = parts.FirstOrDefault(t => t.name == "Left Door");
            doorSide = new Vector3(-1.85f, 0f, .25f);
            steeringWheel = parts.FirstOrDefault(t => t.name == "Sport Steering Wheel");
            if (steeringWheel) steeringRest = steeringWheel.localRotation;
            if (door)
            {
                var hinge = new GameObject("Driver door hinge").transform;
                hinge.SetParent(transform, false);
                hinge.position = door.position;
                door.SetParent(hinge, true);
                var glass = parts.FirstOrDefault(t => t.name == "Left door glass");
                if (glass && !glass.IsChildOf(door)) glass.SetParent(hinge, true);
                door = hinge;
            }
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
                if (!blocked && Interact() && Mathf.Abs(currentSpeed) < 2.25f) StartCoroutine(AnimateStolenExit());
                return;
            }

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
                parkedDriverOutside = false;
                if (driver) driver.Board(seat);
                driverAnimator = null;
                doorAngle = 0f;
            }
            if (PoliceCar || ambientStolen || waitingForThief || activeInteraction || !Interact() || !CanTakeCar(out var player)) return;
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
            if (!player || player.IsDead || Mathf.Abs(currentSpeed) > 2.25f || Time.timeScale <= 0f ||
                HomecomingMission.HasNearbyInteraction) return false;
            var input = player.GetComponent<PlayerInputHandler>();
            if (!input || !input.CanProcessInput() || input.ActivityCapturesInput) return false;
            Vector3 at = transform.TransformPoint(doorSide + Vector3.up * .9f);
            Vector3 eyeToDoor = at - view.transform.position;
            return eyeToDoor.sqrMagnitude < 8.5f && Vector3.Dot(view.transform.forward, eyeToDoor.normalized) > .4f &&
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
            if (door) door.localRotation = Quaternion.Euler(0f, doorAngle, 0f);
            if (steeringWheel)
            {
                float angle = controllingPlayer ? driveTurn : routeSteer;
                var desired = steeringRest * Quaternion.AngleAxis(-angle * 53f, Vector3.forward);
                steeringWheel.localRotation = Quaternion.RotateTowards(steeringWheel.localRotation, desired, 135f * Time.deltaTime);
            }
            if (takeover && stagedPlayer && door && !CarInteractionMotion.IsPlaying(stagedPlayer))
            {
                var animator = stagedPlayer.GetComponentInChildren<Animator>();
                if (animator && animator.isHuman && animator.avatar && animator.avatar.isValid)
                {
                    stagedPull ??= new CompanionRinseMotion.Limb(animator, HumanBodyBones.RightUpperArm,
                        HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
                    stagedPull.Restore();
                    var grab = driver && occupant && doorAngle > 35f ? driver.transform.position + Vector3.up * 1.15f :
                        transform.TransformPoint(doorSide + Vector3.up * 1.08f);
                    stagedPull.Reach(grab, -transform.up - transform.forward, true);
                }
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

        void UpdateEngine(bool audible)
        {
            if (!motor && audible && donor && donor.EngineAudio && donor.EngineAudio.clip)
            {
                motor = gameObject.AddComponent<AudioSource>();
                motor.clip = donor.EngineAudio.clip;
                motor.loop = true;
                motor.spatialBlend = 1f;
                motor.minDistance = 3f;
                motor.maxDistance = 34f;
                motor.rolloffMode = AudioRolloffMode.Linear;
            }
            if (!motor) return;
            if (audible && (!abandoned || controllingPlayer)) { if (!motor.isPlaying) motor.Play(); }
            else if (motor.isPlaying) motor.Stop();
        }

        IEnumerator TakeCar(PlayerCharacterController player)
        {
            ResolveDonor();
            if (!donor || !donor.MountedPlayerAvatar) yield break;
            activeInteraction = this;
            takeover = true;
            stagingPlayer = player;
            currentSpeed = 0;
            if (!occupant && !abandoned && Route != null && Route.Length >= 3) CreateOccupants();
            bool occupied = driver && !parkedDriverOutside && !abandoned;
            bool owned = !abandoned;
            var target = transform.TransformPoint(doorSide + Vector3.left * .32f);
            var pavement = MountedVehicleCrew.GroundOutsideVehicle(transform, target, player.transform);
            var capsule = player.GetComponent<CharacterController>();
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

            stagedPlayer = Instantiate(donor.MountedPlayerAvatar, pavement, transform.rotation);
            stagedPlayer.name = "Driver door interaction";
            ResortHumanMotion.PrepareVisual(stagedPlayer);
            var originalPosition = player.transform.position;
            player.gameObject.SetActive(false);

            Vector3 focus = transform.TransformPoint(doorSide + Vector3.up * 1.03f);
            Vector3 offset = -transform.right * 3.35f - transform.forward * 1.55f + Vector3.up * .7f;
            var from = focus + offset;
            if (Physics.Linecast(focus, from, out var obstruction, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !obstruction.transform.IsChildOf(transform))
                from = focus + offset.normalized * Mathf.Max(.85f, obstruction.distance - .15f);
            chase.transform.SetPositionAndRotation(from, Quaternion.LookRotation(focus - from));
            yield return null;
            var entry = CarInteractionMotion.Play(stagedPlayer, "Entering Car");
            var leaving = occupied ? CarInteractionMotion.Play(occupant, "Exiting Car") : null;
            float duration = Mathf.Max(entry?.Duration ?? .92f, leaving?.Duration ?? 0f, 1.45f);
            Vector3 seatedPosition = occupied ? driver.transform.position : pavement;
            Vector3 opposite = MountedVehicleCrew.GroundOutsideVehicle(transform,
                transform.TransformPoint(new Vector3(2.15f,0f,.25f)),null);
            for (float t=0; t<duration && chase && stagingPlayer; t+=Time.deltaTime)
            {
                doorAngle = Mathf.SmoothStep(0f,68f,Mathf.Clamp01(t/.42f));
                if (stagedPlayer && entry == null) stagedPlayer.transform.position = Vector3.Lerp(pavement,seat.position-Vector3.up*.65f,Mathf.Clamp01(t/duration));
                else if (stagedPlayer && entry != null) stagedPlayer.transform.SetPositionAndRotation(pavement,transform.rotation);
                if (occupied && driver)
                {
                    float progress = Mathf.Clamp01(t/(leaving?.Duration ?? duration));
                    driver.transform.position = Vector3.Lerp(seatedPosition,opposite,progress);
                    driver.transform.rotation = Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(transform.right),progress);
                }
                yield return null;
            }
            entry?.Dispose();
            leaving?.Dispose();
            if (occupied && driver && takeover)
            {
                driver.Disembark(opposite,true,transform.position);
                occupant=null;
            }
            if (!takeover || !chase || !stagingPlayer || !capsule) { RestoreAfterInteraction(); yield break; }
            if (stagedPlayer) Destroy(stagedPlayer);
            stagedPlayer = null;
            stagedPull = null;

            if (passenger)
            {
                var spare = passenger.GetComponent<TrafficDriver>();
                if (!spare) spare = passenger.AddComponent<TrafficDriver>();
                spare.Disembark(MountedVehicleCrew.GroundOutsideVehicle(transform,
                    transform.TransformPoint(new Vector3(2.15f,0f,-.5f)),null),true,transform.position);
                passenger = null;
            }
            if (occupant && driver && parkedDriverOutside) { driver.Depart(transform.position); occupant = null; }
            parkedDriverOutside = false;
            takeover = false;
            controllingPlayer = capsule;
            parkUntil = 0;
            abandoned = true;
            doorAngle = 0f;
            driverPose = donor.DriverSeat;
            driverPose.Seat = seat;
            playerCrew.Board(donor.MountedPlayerAvatar, driverPose, default, originalPosition);
            var orbit = chase.gameObject.AddComponent<MarsRoverOrbitCamera>();
            orbit.Target = transform;
            orbit.Distance = 7.4f;
            orbit.Height = 2.15f;
            orbit.FollowVehicleHeading = true;
            PhotoMode.BeginMounted(chase, player);
            UpdateEngine(true);
            if (owned) RegisterVehicleTheft();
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
            takeover=true;currentSpeed=0;driveThrottle=driveTurn=0;
            var actor=playerCrew.Driver;
            var orbit=chase?chase.GetComponent<MarsRoverOrbitCamera>():null;
            if(orbit)orbit.enabled=false;
            if(chase){var focus=transform.TransformPoint(doorSide+Vector3.up);var from=focus-transform.right*3.35f-transform.forward*1.55f+Vector3.up*.7f;chase.transform.SetPositionAndRotation(from,Quaternion.LookRotation(focus-from));}
            var motion=CarInteractionMotion.Play(actor,"Exiting Car");
            if(motion && actor){
                var origin=MountedVehicleCrew.GroundOutsideVehicle(transform,transform.TransformPoint(doorSide+Vector3.left*.32f),actor.transform);
                for(float t=0;t<motion.Duration&&actor;t+=Time.deltaTime){doorAngle=Mathf.SmoothStep(0,68,Mathf.Clamp01(t/.3f));actor.transform.SetPositionAndRotation(origin,transform.rotation);yield return null;}
                motion.Dispose();
            }
            ExitStolenCar();
        }
        internal void ExitStolenCar()
        {
            StopAllCoroutines();
            if (!stagingPlayer) { RestoreAfterInteraction(); return; }
            var player = stagingPlayer;
            var place = MountedVehicleCrew.GroundOutsideVehicle(transform,transform.TransformPoint(doorSide + Vector3.left*.34f),player.transform);
            playerCrew.Exit(transform,place);
            player.transform.position = place;
            player.CharacterVelocity = Vector3.zero;
            RestoreAfterInteraction();
        }

        void RestoreAfterInteraction()
        {
            PhotoMode.EndMounted(chase);
            if (chase) { chase.enabled = false; if (chaseListener) chaseListener.enabled = false; Destroy(chase.gameObject); }
            if (stagedPlayer) Destroy(stagedPlayer);
            if (stagingPlayer) stagingPlayer.gameObject.SetActive(true);
            if (oldView) oldView.enabled = oldViewEnabled;
            if (oldListener) oldListener.enabled = oldListenerEnabled;
            if (activeInteraction == this) activeInteraction = null;
            stagingPlayer = null;
            stagedPull = null;
            controllingPlayer = null;
            takeover = false;
            chase = null;
            currentSpeed = doorAngle = 0f;
            UpdateEngine(false);
        }

        void OnDisable()
        {
            StopAllCoroutines();
            if (stagingPlayer) ExitStolenCar();
        }

        void OnGUI()
        {
            if (controllingPlayer)
            {
                if (!PhotoMode.IsActive) GUI.Box(new Rect(Screen.width*.5f-192,Screen.height-113,384,34),
                    $"{Mathf.Abs(currentSpeed)*3.6f:0} km/h   ·   Space / B brake   ·   E / A / X exit when stopped");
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
            fleeing = true;
            if (TryGetComponent<MarsUmaCivilian>(out var civilian)) civilian.enabled = false;
            if (!route) route = gameObject.AddComponent<NavMeshAgent>();
            route.enabled = false;
            if (NavMesh.SamplePosition(transform.position, out var floor, 2.5f, NavMesh.AllAreas))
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
            Destroy(gameObject, 35f);
        }

        void LateUpdate()
        {
            if (motion && route && route.enabled && route.isOnNavMesh) motion.SetLocomotion(route.velocity.magnitude);
        }
    }
}
