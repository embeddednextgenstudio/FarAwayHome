using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    internal sealed class MainHubVehiclePatrol : MonoBehaviour
    {
        static readonly Vector3 ParkingOffset = Vector3.back * 3f;
        readonly MountedVehicleCrew crew = new();
        readonly List<Transform> wheels = new();
        readonly RaycastHit[] obstacles = new RaycastHit[12];
        MainHubGuard guard;
        VehicleSeatPose seat;
        Vector3[] route;
        Vector3 firstPost, secondPost, firstFootEnd;
        bool airborne, travelling, atSecondPost;
        float departAt, checkAt;
        int waypoint;
        AudioSource engine;

        internal static void Install(FreeRoamSession session, PenalColonyCast cast)
        {
            var guards = session.transform.Find("Free Roam Guard Patrols").GetComponentsInChildren<MainHubGuard>();
            var car = GameObject.Find("FAH PHOENIX GT - Playable")?.GetComponent<FAHPhoenixGTController>();
            var bike = GameObject.Find(CityVehicleShuttle.ColonyBikeName)?.GetComponent<FAHHoverbike>();
            foreach (var officer in guards)
            {
                if (car && officer.PatrolStart.x < -90f)
                {
                    var park = officer.PatrolStart + ParkingOffset + Vector3.left * 3.5f;
                    var corners = new[]
                    {
                        park + Vector3.forward * 9.17f,
                        park + Vector3.forward * 9.17f + Vector3.left * 4.5f,
                        park + Vector3.left * 4.5f,
                        park
                    };
                    if (!GroundCircuit(corners)) continue;
                    Create(session, officer, car.transform, car.DriverSeat, null, corners, corners[corners.Length - 1],
                        officer.PatrolStart, false, car.EngineAudio && car.EngineAudio.clip ? car.EngineAudio.clip : cast.Machinery);
                }
                if (bike && bike.LeaningFrame && Mathf.Abs(officer.PatrolStart.x + 17.17f) < 2f)
                {
                    var post = officer.PatrolStart;
                    var filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
                    if (!NavMesh.SamplePosition(post + Vector3.left * 18f, out var next, 1f, filter) ||
                        NavMesh.Raycast(post, next.position, out _, filter)) continue;
                    var park = post + ParkingOffset + Vector3.up * .5f;
                    var alternate = next.position + ParkingOffset + Vector3.up * .5f;
                    var high = Vector3.up * 19f;
                    if (Blocked(park, park + high) || Blocked(alternate, alternate + high) ||
                        Blocked(park + high, alternate + high)) continue;
                    Create(session, officer, bike.transform, bike.DriverSeat, bike.LeaningFrame,
                        new[] { park + high, alternate + high, alternate }, park, next.position, true, cast.Machinery);
                }
            }
        }

        static bool GroundCircuit(Vector3[] corners)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
            for (int i = 0; i < corners.Length; i++)
            {
                if (!NavMesh.SamplePosition(corners[i], out var hit, .6f, filter)) return false;
                corners[i] = hit.position;
            }
            for (int i = 0; i < corners.Length; i++)
                if (NavMesh.Raycast(corners[i], corners[(i + 1) % corners.Length], out _, filter)) return false;
            return true;
        }

        static bool Blocked(Vector3 from, Vector3 to) => Physics.Linecast(from, to, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);

        static void Create(FreeRoamSession session, MainHubGuard guard, Transform donor, VehicleSeatPose donorSeat,
            Transform frame, Vector3[] route, Vector3 park, Vector3 secondPost, bool air, AudioClip motor)
        {
            if (!donorSeat.Seat) return;
            var go = new GameObject(air ? "Guard Air Patrol · XR-7" : "Guard Road Patrol · Phoenix");
            go.transform.SetParent(session.transform, false);
            go.transform.position = park;
            var patrol = go.AddComponent<MainHubVehiclePatrol>();
            patrol.guard = guard;
            patrol.route = route;
            patrol.airborne = air;
            patrol.firstPost = guard.PatrolStart;
            patrol.firstFootEnd = guard.PatrolEnd;
            patrol.secondPost = secondPost;
            patrol.departAt = Time.time + 12f;

            var visual = new GameObject("Patrol vehicle visual").transform;
            visual.SetParent(go.transform, false);
            visual.localScale = donor.lossyScale;
            var pivotMap = new Dictionary<Transform, Transform>();
            // Copy renderers and pose anchors only. Player controls, cameras and physics stay with the donor.
            foreach (var source in (frame ? frame : donor).GetComponentsInChildren<MeshFilter>())
            {
                if (!source.sharedMesh || !source.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
                Transform parent = visual;
                if (!air && source.transform.parent.name.EndsWith("Wheel Visual Pivot"))
                {
                    var pivot = source.transform.parent;
                    if (!pivotMap.TryGetValue(pivot, out parent))
                    {
                        parent = new GameObject(pivot.name).transform;
                        parent.SetParent(visual, false);
                        CopyRelative(parent, pivot, donor);
                        pivotMap.Add(pivot, parent);
                        patrol.wheels.Add(parent);
                    }
                    var wheelMesh = MakeVisual(source, renderer, parent);
                    wheelMesh.SetLocalPositionAndRotation(source.transform.localPosition, source.transform.localRotation);
                    wheelMesh.localScale = source.transform.localScale;
                    continue;
                }
                CopyRelative(MakeVisual(source, renderer, parent), source.transform, donor);
            }

            var seatAnchor = new GameObject("Guard driver seat").transform;
            seatAnchor.SetParent(visual, false);
            CopyRelative(seatAnchor, donorSeat.Seat, donor);
            donorSeat.Seat = seatAnchor;
            patrol.seat = donorSeat;

            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var collider = go.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, air ? -.13f : .6f, 0f);
            collider.size = air ? new Vector3(1.4f, .42f, 2.4f) : new Vector3(1.76f, 1.12f, 4.15f);
            if (motor)
            {
                patrol.engine = PenalColonyCampaign.SpatialSound(go);
                patrol.engine.clip = motor;
                patrol.engine.loop = true;
                patrol.engine.volume = .26f;
                patrol.engine.maxDistance = 38f;
            }
        }

        static Transform MakeVisual(MeshFilter source, MeshRenderer renderer, Transform parent)
        {
            var mesh = new GameObject(source.name, typeof(MeshFilter), typeof(MeshRenderer));
            mesh.transform.SetParent(parent, false);
            mesh.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            mesh.GetComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            return mesh.transform;
        }

        static void CopyRelative(Transform target, Transform source, Transform donor)
        {
            target.SetLocalPositionAndRotation(donor.InverseTransformPoint(source.position),
                Quaternion.Inverse(donor.rotation) * source.rotation);
            var scale = donor.lossyScale;
            var size = source.lossyScale;
            target.localScale = new Vector3(size.x / scale.x, size.y / scale.y, size.z / scale.z);
        }

        void FixedUpdate()
        {
            if (!guard) return;
            if (!travelling)
            {
                if (Time.time < departAt || Time.time < checkAt) return;
                checkAt = Time.time + .25f;
                if (!guard.TryBoard(seat, crew)) return;
                travelling = true;
                waypoint = 0;
                if (engine) engine.Play();
            }

            Vector3 delta = route[waypoint] - transform.position;
            Vector3 heading = Vector3.ProjectOnPlane(delta, Vector3.up);
            if (heading.sqrMagnitude > .012f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(heading),
                    (airborne ? 230f : 145f) * Time.fixedDeltaTime);
            if (heading.sqrMagnitude > .012f && Vector3.Angle(transform.forward, heading) > 20f) return;
            float speed = airborne ? (heading.sqrMagnitude < .012f ? 5f : 12f) : 5.5f;
            Vector3 step = Vector3.ClampMagnitude(delta, speed * Time.fixedDeltaTime);
            if (!airborne && step.sqrMagnitude > .000001f && RoadBlocked(step)) return;
            transform.position += step;
            foreach (var wheel in wheels) wheel.Rotate(Vector3.right, step.magnitude / .35f * Mathf.Rad2Deg, Space.Self);
            if ((transform.position - route[waypoint]).sqrMagnitude > .0001f) return;
            if (++waypoint < route.Length) return;

            travelling = false;
            if (engine) engine.Stop();
            departAt = Time.time + 12f;
            if (!airborne)
            {
                guard.Dismount(firstPost, firstFootEnd);
                return;
            }

            atSecondPost = !atSecondPost;
            guard.Dismount(atSecondPost ? secondPost : firstPost, atSecondPost ? firstPost : firstFootEnd);
            // Swap the two cruise points and derive the next touchdown from the previous takeoff.
            Vector3 nextLanding = route[0] - Vector3.up * 19f;
            (route[0], route[1]) = (route[1], route[0]);
            route[2] = nextLanding;
        }

        bool RoadBlocked(Vector3 step)
        {
            int count = Physics.BoxCastNonAlloc(transform.position + Vector3.up * .86f,
                new Vector3(.80f, .44f, 1.95f), step.normalized, obstacles, transform.rotation,
                step.magnitude + .12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!obstacles[i].transform.IsChildOf(transform)) return true;
            return false;
        }
    }
}

