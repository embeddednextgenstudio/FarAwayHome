using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(20)]
    internal sealed class CombatPickupTruck : MonoBehaviour
    {
        const string Resource = "CombatPickup/";
        const float BedHeight = .87f;
        static readonly Vector3[] ParkingOffsets =
        {
            Vector3.zero, new(6,0,0), new(-6,0,0), new(0,0,7), new(0,0,-7),
            new(9,0,8), new(-8,0,-8), new(-12,0,7), new(11,0,-8)
        };
        static readonly RaycastHit[] GroundHits = new RaycastHit[16];
        readonly MountedVehicleCrew crew = new();
        readonly RaycastHit[] sweepHits = new RaycastHit[16];
        NavMeshPath route;
        FreeRoamSession session;
        PlayerCharacterController player;
        PlayerInputHandler input;
        MainHubFemaleSoldierCompanion ally;
        MarsInvasion invasion;
        ActorsManager actors;
        Health playerHealth, allyHealth;
        Rigidbody body;
        Transform cab, alliedCab, bed;
        Transform[] wheels;
        Quaternion[] wheelRest;
        InvasionCombatMotion gunnerMotion;
        Material paint, glass;
        Transform enemy;
        Actor enemyActor;
        Vector3 aim, desired, waypoint;
        bool mounted, driving, exiting, hasDriveGoal;
        float speed, steering, throttle, wheelSpin, nextThink, nextShot, retreatUntil, blockedSince;
        string label, warning;
        float warningUntil, recentFireUntil, observedHealth;

        void Awake()
        {
            route = new NavMeshPath();
        }

        internal static CombatPickupTruck Spawn(FreeRoamSession session, string id, Vector3 parking, float yaw)
        {
            var model = Resources.Load<GameObject>(Resource + "Pickup");
            var coat = Resources.Load<Texture2D>(Resource + "PickupPaint");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!model || !coat || !shader) return null;
            var rotation = Quaternion.Euler(0, yaw, 0);
            foreach (var offset in ParkingOffsets)
            {
                Vector3 point = parking + offset;
                if (!Ground(point, out Vector3 foot) || Mathf.Abs(foot.y - parking.y) > 2.3f ||
                    Physics.CheckBox(foot + Vector3.up * .95f, new Vector3(.96f, .65f, 2.62f), rotation,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                var root = new GameObject(id);
                root.transform.SetPositionAndRotation(foot, rotation);
                var truck = root.AddComponent<CombatPickupTruck>();
                truck.Initialize(session, model, coat, shader);
                return truck;
            }
            return null;
        }

        void Initialize(FreeRoamSession owner, GameObject asset, Texture2D coat, Shader shader)
        {
            session = owner;
            player = owner.Player;
            input = player.GetComponent<PlayerInputHandler>();
            playerHealth = player.GetComponent<Health>();
            var visual = Instantiate(asset, transform, false);
            paint = new Material(shader) { name = "Pickup paint" };
            paint.SetTexture("_BaseMap", coat);
            paint.SetFloat("_Smoothness", .22f);
            glass = new Material(paint) { name = "Pickup cab glass", color = new Color(.65f, .80f, .85f, .27f) };
            glass.SetFloat("_Surface", 1);
            glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0);
            glass.SetFloat("_Cull", (float)CullMode.Off);
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.renderQueue = (int)RenderQueue.Transparent;
            glass.SetShaderPassEnabled("ShadowCaster", false);
            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = mats[i] && mats[i].name.ToLowerInvariant().Contains("window") ? glass : paint;
                renderer.sharedMaterials = mats;
            }
            var wheelList = new System.Collections.Generic.List<Transform>(4);
            foreach (Transform part in visual.GetComponentsInChildren<Transform>())
                if (part.name.StartsWith("Wheel", System.StringComparison.Ordinal)) wheelList.Add(part);
            wheels = wheelList.ToArray();
            wheelRest = new Quaternion[wheels.Length];
            for (int i = 0; i < wheels.Length; i++) wheelRest[i] = wheels[i].localRotation;

            ColliderBox(new Vector3(0, .43f, 0), new Vector3(1.91f, .74f, 5.23f));
            ColliderBox(new Vector3(0, 1.22f, .4f), new Vector3(1.66f, .91f, 1.68f));
            body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            cab = Anchor("Player cab view", new Vector3(-.47f, .17f, .54f));
            alliedCab = Anchor("Ally driver seat", new Vector3(-.47f, 1.02f, .63f));
            bed = Anchor("Pickup bed gunner", new Vector3(0, BedHeight, -1.70f));
            actors = FindAnyObjectByType<ActorsManager>();
            VehicleIntegrity.Attach(gameObject, 405f, () => enabled = false, onRepair: () => enabled = true);
        }

        void ColliderBox(Vector3 center, Vector3 size)
        {
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        Transform Anchor(string name, Vector3 local)
        {
            var anchor = new GameObject(name).transform;
            anchor.SetParent(transform, false);
            anchor.localPosition = local;
            return anchor;
        }

        void Update()
        {
            label = null;
            if (!player || !player.isActiveAndEnabled || player.IsDead || MarsInvasion.CapturesInput)
            {
                if (mounted) Dismount();
                return;
            }
            if (!input || !input.CanProcessInput() || input.ActivityCapturesInput || Time.timeScale <= 0f)
            {
                throttle = steering = 0f;
                return;
            }
            bool action = Keyboard.current?.eKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonWest.wasPressedThisFrame == true;
            if (!mounted)
            {
                if (player.PickupSeat || player.IsSwimming || Mathf.Abs(speed) > 2f) return;
                Vector3 local = transform.InverseTransformPoint(player.transform.position);
                if (Mathf.Abs(local.x) > 2.15f || Mathf.Abs(local.z) > 3.3f || Mathf.Abs(local.y) > 2.3f) return;
                bool climbBed = local.z < -.62f;
                label = climbBed ? "Jump / E / X  ·  Gunner bed" : "E / X  ·  Drive pickup";
                if (action || climbBed && input.GetJumpInputDown()) Mount(!climbBed);
                return;
            }

            if (action) exiting = true;
            if (exiting || !driving && !AllyAlive())
            {
                throttle = steering = 0f;
                label = "Braking  ·  Dismount";
                if (Mathf.Abs(speed) < 1.5f) Dismount();
                return;
            }

            if (driving)
            {
                var move = input.GetMoveInput();
                throttle = move.z;
                steering = move.x;
                label = ally ? "Pickup  ·  Ally in bed  ·  E / X to exit" : "Pickup  ·  E / X to exit";
            }
            else label = Time.time < retreatUntil ? "Gunner bed  ·  Ally falling back  ·  E / X to exit" :
                hasDriveGoal ? "Gunner bed  ·  Ally approaching hostiles  ·  E / X to exit" :
                "Gunner bed  ·  Ally holding  ·  E / X to exit";

            if (Time.time >= nextThink)
            {
                nextThink = Time.time + .28f;
                FindThreat();
                if (!driving) SetDriveGoal();
            }
            if (driving && AllyAlive()) AimBedGunner();
            else if (driving && ally) ReleaseAlly();
        }

        void Mount(bool playerDrives)
        {
            invasion = session.GetComponent<MarsInvasion>();
            ally = FindAlly();
            if (!playerDrives && !ally)
            {
                warning = "Bring an ally nearby to drive.";
                warningUntil = Time.unscaledTime + 2.5f;
                return;
            }
            if (ally)
            {
                invasion?.BoardPickupAlly(ally);
                var seat = new VehicleSeatPose {
                    Seat = playerDrives ? bed : alliedCab, SteeringWheel = !playerDrives,
                    LeftHand = new Vector3(-.21f, .3f, .32f), RightHand = new Vector3(.21f, .3f, .32f),
                    LeftFoot = new Vector3(-.17f, -.61f, .25f), RightFoot = new Vector3(.17f, -.61f, .27f), Lean = 5f
                };
                crew.Board(null, default, seat, player.transform.position, 8.5f, ally, standingPassenger: playerDrives);
                ally = crew.Passenger ? crew.Passenger.GetComponent<MainHubFemaleSoldierCompanion>() : null;
                if (!ally) crew.Exit(transform, transform.position);
                else
                {
                    allyHealth = ally.GetComponent<Health>();
                    if (playerDrives) gunnerMotion = InvasionCombatMotion.Attach(ally.gameObject);
                }
            }
            if (!playerDrives && !ally || !player.EnterPickupSeat(playerDrives ? cab : bed, playerDrives))
            {
                ReleaseAlly();
                return;
            }
            mounted = true;
            driving = playerDrives;
            nextThink = retreatUntil = blockedSince = recentFireUntil = 0f;
            nextShot = Time.time + .40f;
            observedHealth = playerHealth ? playerHealth.GetRatio() : 1f;
            hasDriveGoal = false;
            InterfaceAudio.Play(InterfaceAudio.Cue.Confirm);
        }

        MainHubFemaleSoldierCompanion FindAlly()
        {
            bool Nearby(MainHubFemaleSoldierCompanion c, bool invited) =>
                MountedVehicleCrew.CanBoard(c, invited) && (c.transform.position - player.transform.position).sqrMagnitude <= 8.5f * 8.5f;
            var scripted = invasion ? invasion.PickupAlly : null;
            if (Nearby(scripted, true)) return scripted;
            var preferred = CompanionBedSleep.CommandOwner;
            var commanded = preferred ? preferred.GetComponent<MainHubFemaleSoldierCompanion>() : null;
            if (Nearby(commanded, true)) return commanded;
            MainHubFemaleSoldierCompanion nearest = null;
            float distance = 8.5f * 8.5f;
            foreach (var candidate in FindObjectsByType<MainHubFemaleSoldierCompanion>())
            {
                if (!Nearby(candidate, false)) continue;
                float square = (candidate.transform.position - player.transform.position).sqrMagnitude;
                if (square >= distance) continue;
                distance = square;
                nearest = candidate;
            }
            return nearest;
        }

        bool AllyAlive() => ally && (!allyHealth || allyHealth.CurrentHealth > 0f);
        int closeThreats;

        void FindThreat()
        {
            enemy = null;
            enemyActor = null;
            closeThreats = 0;
            if (invasion && invasion.PickupThreat(transform.position, out enemy, out aim, out closeThreats)) return;
            if (!actors || actors.Actors == null) return;
            float best = 75f * 75f;
            foreach (var actor in actors.Actors)
            {
                if (!actor || !actor.isActiveAndEnabled || !actor.GetComponent("EnemyController") ||
                    !actor.TryGetComponent<Health>(out var health) || health.CurrentHealth <= 0f) continue;
                var point = actor.AimPoint ? actor.AimPoint.position : actor.transform.position + Vector3.up;
                float range = (point - transform.position).sqrMagnitude;
                if (range < 17f * 17f) closeThreats++;
                if (range >= best) continue;
                best = range;
                enemyActor = actor;
                enemy = actor.transform;
                aim = point;
            }
        }

        void AimBedGunner()
        {
            if (!enemy || (aim - bed.position).sqrMagnitude > 38f * 38f) return;
            Vector3 flat = Vector3.ProjectOnPlane(aim - bed.position, Vector3.up);
            if (flat.sqrMagnitude < .02f) return;
            var facing = Quaternion.LookRotation(flat);
            ally.transform.rotation = Quaternion.RotateTowards(ally.transform.rotation, facing, 260f * Time.deltaTime);
            if (Time.time < nextShot || Quaternion.Angle(ally.transform.rotation, facing) > 15f) return;
            var muzzle = bed.position + Vector3.up * 1.35f + ally.transform.forward * .42f;
            bool fired = enemyActor ? ally.FireFromPickup(enemyActor) : invasion && invasion.ShootFromPickup(enemy, ally.transform, muzzle);
            if (!fired) return;
            nextShot = Time.time + .34f;
            gunnerMotion?.Fire();
        }

        void SetDriveGoal()
        {
            hasDriveGoal = false;
            if (!enemy) return;
            Vector3 offset = Vector3.ProjectOnPlane(aim - transform.position, Vector3.up);
            float range = offset.magnitude;
            if (range < .1f) return;
            bool fragile = playerHealth && playerHealth.GetRatio() < .35f || allyHealth && allyHealth.GetRatio() < .32f;
            float health = playerHealth ? playerHealth.GetRatio() : 1f;
            if (observedHealth - health >= .07f) recentFireUntil = Time.time + 2f;
            observedHealth = health;
            bool danger = range < 8.5f || closeThreats >= 3 || (fragile || Time.time < recentFireUntil) && range < 31f;
            if (danger && Time.time >= retreatUntil)
            {
                retreatUntil = Time.time + 4.5f;
                desired = transform.position - offset.normalized * 22f;
            }

            if (Time.time >= retreatUntil)
            {
                if (range <= 19f && range >= 12f) return;
                desired = aim - offset.normalized * 16f;
                desired.y = transform.position.y;
            }
            hasDriveGoal = true;
            waypoint = desired;
            var straight = Vector3.ProjectOnPlane(desired - transform.position, Vector3.up);
            if (straight.sqrMagnitude < 16f || !Physics.Raycast(transform.position + Vector3.up * 1.35f,
                    straight.normalized, out var barrier, Mathf.Min(straight.magnitude, 15f),
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || barrier.transform.IsChildOf(transform)) return;
            if (!NavMesh.SamplePosition(transform.position, out var start, 3f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(desired, out var goal, 5f, NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(start.position, goal.position, NavMesh.AllAreas, route) ||
                route.status != NavMeshPathStatus.PathComplete) return;
            foreach (var corner in route.corners)
            {
                if ((corner - start.position).sqrMagnitude < 16f) continue;
                waypoint = corner;
                break;
            }
        }

        void FixedUpdate()
        {
            if (!body || Mathf.Abs(speed) < .02f && !mounted) return;
            float dt = Time.fixedDeltaTime;
            float targetSteer = steering, targetThrottle = throttle;
            if (mounted && !driving && !exiting)
            {
                targetThrottle = targetSteer = 0f;
                if (hasDriveGoal && input.CanProcessInput() && !input.ActivityCapturesInput)
                {
                    Vector3 direction = Vector3.ProjectOnPlane(waypoint - body.position, Vector3.up);
                    if (direction.sqrMagnitude > 5f)
                    {
                        float angle = Vector3.SignedAngle(body.rotation * Vector3.forward, direction, Vector3.up);
                        bool reverse = Mathf.Abs(angle) > 105f;
                        float steeringAngle = reverse ? Mathf.DeltaAngle(angle, 180f) : angle;
                        targetSteer = Mathf.Clamp(steeringAngle / 39f, -1f, 1f);
                        targetThrottle = reverse ? -.72f : Mathf.Abs(angle) > 63f ? .36f : .82f;
                        if (Time.time < blockedSince)
                        {
                            targetSteer = .8f;
                            targetThrottle = -targetThrottle * .85f;
                        }
                    }
                }
            }
            if (!mounted || exiting) targetThrottle = targetSteer = 0f;
            speed = Mathf.MoveTowards(speed, targetThrottle * (targetThrottle >= 0f ? 13.0f : 6.3f),
                (Mathf.Abs(targetThrottle) > .02f ? 7.8f : 12f) * dt);
            if (Mathf.Abs(speed) < .04f) return;
            float turn = targetSteer * 78f * Mathf.Clamp01(Mathf.Abs(speed) / 2.4f) * Mathf.Sign(speed) * dt;
            var rotation = Quaternion.Euler(0, body.rotation.eulerAngles.y + turn, 0);
            Vector3 movement = rotation * Vector3.forward * (speed * dt);
            if (!TryStep(body.position, rotation, movement, out Vector3 step))
            {
                if (!driving && Time.time >= blockedSince) blockedSince = Time.time + .85f;
                speed = 0f;
                return;
            }
            body.MovePosition(step);
            body.MoveRotation(rotation);
            wheelSpin = Mathf.Repeat(wheelSpin + speed * dt * Mathf.Rad2Deg / .40f, 360f);
            for (int i = 0; i < wheels.Length; i++)
                wheels[i].localRotation = wheelRest[i] * Quaternion.Euler(wheelSpin, 0, 0);
        }

        bool TryStep(Vector3 position, Quaternion rotation, Vector3 movement, out Vector3 foot)
        {
            Vector3 end = position + movement;
            foot = position;
            if (!Ground(end, out Vector3 ground) || Mathf.Abs(ground.y - position.y) > .46f) return false;
            int n = Physics.BoxCastNonAlloc(position + Vector3.up * .88f, new Vector3(.88f, .50f, 2.35f),
                movement.normalized, sweepHits, rotation, movement.magnitude + .18f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (n >= sweepHits.Length) return false;
            for (int i = 0; i < n; i++)
            {
                var t = sweepHits[i].transform;
                if (!t || t.IsChildOf(transform) || mounted && player && t.IsChildOf(player.transform)) continue;
                return false;
            }
            foot = ground;
            return true;
        }

        static bool Ground(Vector3 point, out Vector3 foot)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * 1.6f, Vector3.down, GroundHits, 3.8f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foot = point;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = GroundHits[i];
                if (hit.distance >= nearest || hit.normal.y < .72f || hit.rigidbody ||
                    hit.collider.GetComponentInParent<Actor>()) continue;
                nearest = hit.distance;
                foot = hit.point + Vector3.up * .035f;
            }
            return nearest < float.PositiveInfinity;
        }

        internal Vector3 PlayerExitPoint() => MountedVehicleCrew.GroundOutsideVehicle(transform,
            transform.TransformPoint(new Vector3(-2.15f, .12f, -.35f)), player ? player.transform : null);

        void ReleaseAlly()
        {
            if (gunnerMotion) gunnerMotion.Release();
            gunnerMotion = null;
            crew.Exit(transform, transform.TransformPoint(new Vector3(2.25f, .15f, -.85f)));
            allyHealth = null;
            ally = null;
        }

        internal void Dismount()
        {
            mounted = exiting = driving = hasDriveGoal = false;
            speed = throttle = steering = 0f;
            if (player && player.PickupSeat && player.PickupSeat.IsChildOf(transform))
                player.LeavePickupSeat(PlayerExitPoint());
            ReleaseAlly();
        }

        void LateUpdate()
        {
            if (mounted && ally) crew.UpdateSeating();
        }

        void OnGUI()
        {
            if (string.IsNullOrEmpty(label) || FieldTerminal.CapturesInput || MarsInvasion.CapturesInput) return;
            string text = Time.unscaledTime < warningUntil ? warning : label;
            GUI.Box(new Rect((Screen.width - 460) * .5f, Screen.height - 87, 460, 36), text);
        }

        void OnDisable()
        {
            if (mounted) Dismount();
        }

        void OnDestroy()
        {
            if (paint) Destroy(paint);
            if (glass) Destroy(glass);
        }
    }
}
