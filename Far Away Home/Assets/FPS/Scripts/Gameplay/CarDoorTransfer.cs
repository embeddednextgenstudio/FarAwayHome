using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    internal static class CarDoorTransfer
    {
        static readonly float[] DoorOffsets = { 0f, -.34f, .34f, -.68f, .68f };
        static readonly float[] EndOffsets = { 0f, -.65f, .65f };
        internal const float DoorPause = .28f;

        internal static float Side(Transform car, Transform seat) =>
            seat && car.InverseTransformPoint(seat.position).x > 0f ? 1f : -1f;

        internal static Transform Hinge(Transform car, Transform leaf, Transform glass)
        {
            if (!leaf) return null;
            var hinge = new GameObject(leaf.name + " hinge").transform;
            hinge.SetParent(car, false);
            hinge.position = leaf.position;
            leaf.SetParent(hinge, true);
            if (glass && !glass.IsChildOf(leaf)) glass.SetParent(hinge, true);
            return hinge;
        }

        internal static void AddNavigationObstacle(Transform car)
        {
            if (!car.TryGetComponent<BoxCollider>(out var hull) || hull.isTrigger ||
                car.TryGetComponent<NavMeshObstacle>(out _)) return;
            var obstacle = car.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = hull.center;
            obstacle.size = hull.size;
            obstacle.carveOnlyStationary = true;
            obstacle.carvingTimeToStationary = .30f;
            obstacle.carving = true;
        }

        internal static void FrameDoor(Camera camera, Transform car, Transform seat, Vector3 foot, float side)
        {
            if (!camera || !seat) return;
            Vector3 focus = (foot + seat.position) * .5f + Vector3.up * .78f;
            Vector3 offset = car.right * (side * 3.2f) - car.forward * 1.45f + Vector3.up * .82f;
            Vector3 from = focus + offset;
            if (Physics.Linecast(focus, from, out var obstruction, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !obstruction.transform.IsChildOf(car))
                from = focus + offset.normalized * Mathf.Max(.85f, obstruction.distance - .15f);
            camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(focus - from));
        }

        internal static bool TryFoot(Transform car, Transform seat, float side, Transform actor,
            CharacterController capsule, out Vector3 foot, float doorOffset = 0f, Vector3? keepClear = null)
        {
            return TryFoot(car, VehicleBounds(car), seat, side, actor, capsule, out foot, doorOffset, keepClear);
        }

        static bool TryFoot(Transform car, Bounds body, Transform seat, float side, Transform actor,
            CharacterController capsule, out Vector3 foot, float doorOffset, Vector3? keepClear)
        {
            var local = seat ? car.InverseTransformPoint(seat.position) : Vector3.zero;
            float radius = LocalClearance(car, capsule, Vector3.right);
            float halfWidth = Mathf.Max(.72f, side * body.center.x + body.extents.x);
            float lateral = Mathf.Max(halfWidth + radius + .10f, Mathf.Abs(local.x) + .64f);

            for (int step = 0; step < 3; step++)
            foreach (float along in DoorOffsets)
            {
                var test = car.TransformPoint(new Vector3(side * (lateral + step * .23f), 0f, local.z + doorOffset + along));
                if (TryStandingPlace(car, body, seat, actor, capsule, test, keepClear, out foot)) return true;
            }

            foot = default;
            return false;
        }

        internal static bool TryExitFoot(Transform car, Transform seat, float side, Transform actor,
            CharacterController capsule, out Vector3 foot, out float exitSide, Vector3? keepClear = null)
        {
            Bounds body = VehicleBounds(car);
            exitSide = side;
            if (TryFoot(car, body, seat, side, actor, capsule, out foot, 0f, keepClear)) return true;
            exitSide = -side;
            if (TryFoot(car, body, seat, -side, actor, capsule, out foot, 0f, keepClear)) return true;

            float radius = LocalClearance(car, capsule, Vector3.forward);
            for (int end = -1; end <= 1; end += 2)
            for (int row = 0; row < 2; row++)
            {
                float depth = body.extents.z + radius + .22f + row * .42f;
                foreach (float across in EndOffsets)
                {
                    var test = car.TransformPoint(body.center + new Vector3(across * body.extents.x, 0f, end * depth));
                    if (!TryStandingPlace(car, body, seat, actor, capsule, test, keepClear, out foot)) continue;
                    exitSide = Mathf.Abs(across) < .01f ? side : Mathf.Sign(across);
                    return true;
                }
            }

            foot = default;
            exitSide = side;
            return false;
        }

        static float LocalClearance(Transform car, CharacterController capsule, Vector3 axis) =>
            (capsule ? capsule.radius : .30f) / Mathf.Max(.01f, car.TransformVector(axis).magnitude);

        static Bounds VehicleBounds(Transform car)
        {
            var rigidbody = car.GetComponent<Rigidbody>();
            var result = new Bounds(Vector3.zero, new Vector3(2.12f, 1.30f, 4.2f));
            bool found = false;
            foreach (var collider in car.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled || collider.isTrigger || collider.attachedRigidbody != rigidbody ||
                    collider is WheelCollider || collider is CharacterController ||
                    collider.GetComponentInParent<Animator>()) continue;

                // Use oriented box corners so a car parked diagonally keeps the same door clearance.
                var box = collider as BoxCollider;
                var bounds = box ? new Bounds(box.center, box.size) : collider.bounds;
                if (bounds.size.sqrMagnitude < .0001f) continue;
                for (int i = 0; i < 8; i++)
                {
                    var corner = bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 local = car.InverseTransformPoint(box ? box.transform.TransformPoint(corner) : corner);
                    if (found) result.Encapsulate(local);
                    else
                    {
                        result = new Bounds(local, Vector3.zero);
                        found = true;
                    }
                }
            }
            return result;
        }

        static bool TryStandingPlace(Transform car, Bounds body, Transform seat, Transform actor,
            CharacterController capsule, Vector3 test, Vector3? keepClear, out Vector3 foot)
        {
            foot = default;
            float radius = capsule ? capsule.radius : .30f;
            float height = Mathf.Max(radius * 2f, capsule ? capsule.height : 1.76f);
            float bottomOffset = capsule ? capsule.center.y - height * .5f : 0f;
            float seatHeight = seat ? seat.position.y : car.position.y;
            float centerY = car.TransformPoint(body.center).y;
            float extentY = Mathf.Abs(car.TransformVector(Vector3.right * body.extents.x).y) +
                Mathf.Abs(car.TransformVector(Vector3.up * body.extents.y).y) +
                Mathf.Abs(car.TransformVector(Vector3.forward * body.extents.z).y);
            float highest = Mathf.Max(seatHeight + .74f, centerY + extentY + .24f);
            float lowest = Mathf.Min(seatHeight - 1.55f, centerY - extentY - 1.20f);
            test.y = highest;
            if (!TryStreet(car, actor, test, highest - lowest, out var ground)) return false;
            if (keepClear.HasValue && Vector3.ProjectOnPlane(ground - keepClear.Value, Vector3.up).sqrMagnitude < .85f * .85f)
                return false;

            ground += Vector3.up * .045f;
            var below = ground + Vector3.up * radius;
            var above = ground + Vector3.up * (height - radius);
            foreach (var collider in Physics.OverlapCapsule(below, above, radius, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
                if (!actor || !collider.transform.IsChildOf(actor)) return false;

            foot = ground - Vector3.up * bottomOffset;
            return true;
        }

        static bool TryStreet(Transform car, Transform actor, Vector3 start, float travel, out Vector3 ground)
        {
            float nearest = float.PositiveInfinity;
            ground = default;
            foreach (var hit in Physics.RaycastAll(start, Vector3.down, travel, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= nearest || hit.normal.y < .65f || (hit.rigidbody && !hit.rigidbody.isKinematic) ||
                    hit.transform.IsChildOf(car) || (actor && hit.transform.IsChildOf(actor)) ||
                    hit.transform.GetComponentInParent<Animator>() || IsCarBody(hit.collider)) continue;
                nearest = hit.distance;
                ground = hit.point;
            }
            return nearest < float.PositiveInfinity;
        }

        internal static bool IsCarBody(Collider collider)
        {
            var body = collider.attachedRigidbody;
            return body && (body.GetComponent<MeridianTrafficCar>() || body.GetComponent<FAHPhoenixGTController>());
        }

        internal static MainHubFemaleSoldierCompanion FindMaxime(Vector3 playerPosition, float range)
        {
            MainHubFemaleSoldierCompanion nearest = null;
            float distance = range * range;
            foreach (var companion in Object.FindObjectsByType<MainHubFemaleSoldierCompanion>(FindObjectsSortMode.None))
            {
                if (!MaximeVoice.IsMaxime(companion) || !MountedVehicleCrew.CanBoard(companion, invited: true)) continue;
                float current = (companion.transform.position - playerPosition).sqrMagnitude;
                if (current >= distance) continue;
                nearest = companion;
                distance = current;
            }
            return nearest;
        }
    }
}
