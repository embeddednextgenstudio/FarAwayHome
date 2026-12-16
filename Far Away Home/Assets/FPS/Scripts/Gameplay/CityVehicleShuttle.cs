using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    // These routes connect exterior stops. Riders and vehicles stay together for the whole trip.
    internal sealed class CityVehicleShuttle : MonoBehaviour
    {
        internal const string ColonyBikeName = "FAH XR-7 Tandem Hoverbike";
        internal const string PlayerCraftName = "Helix player hovercraft";
        const float Clearance = 1.25f;
        const float StopTime = 12f;
        const int RouteMask = Physics.DefaultRaycastLayers;

        readonly MountedVehicleCrew crew = new();
        readonly RaycastHit[] hits = new RaycastHit[16];
        Vector3[] route;
        Rigidbody body;
        int waypoint;
        int direction = 1;
        float departAt;
        float cruiseSpeed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Main_Scene") return;
            var donorObject = GameObject.Find(ColonyBikeName);
            if (!donorObject || !donorObject.TryGetComponent<FAHHoverbike>(out var donor)) return;
            if (!donor || !donor.MountedPlayerAvatar || !donor.DriverSeat.Seat) return;

            SpawnPlayerCraft(scene);
            var bike = Resources.Load<GameObject>("WorldAdditions/xr7-shuttle-visual");
            var craft = InvasionTransportAsset.LoadTandem();
            Spawn(scene, donor, bike, "XR-7 · Helix local", new Vector2(89, -138), new Vector2(112, -129), 23f, 11f, 3f, false);
            Spawn(scene, donor, craft ? craft.gameObject : null, "Hovercraft · Helix local", new Vector2(112, -175), new Vector2(135, -151), 29f, 14f, 11f, true);
            Spawn(scene, donor, bike, "XR-7 · Helix to Aurora", new Vector2(89, -153), new Vector2(-37, -175), 27f, 17f, 7f, false);
            Spawn(scene, donor, craft ? craft.gameObject : null, "Hovercraft · Aurora to Helix", new Vector2(-57, -218), new Vector2(123, -175), 33f, 23f, 15f, true);
        }

        static void SpawnPlayerCraft(Scene scene)
        {
            var prefab = Resources.Load<GameObject>("WorldAdditions/helix-player-hovercraft");
            if (!prefab || !TryPad(new Vector2(105f, -175f), out var pad)) return;
            var craft = Instantiate(prefab, pad - Vector3.up * .2f, Quaternion.Euler(0f, 90f, 0f));
            SceneManager.MoveGameObjectToScene(craft, scene);
            craft.name = PlayerCraftName;
            craft.GetComponent<FAHHoverbike>().VehicleLabel = "hovercraft";
        }

        internal static Vector3[] BuildRoute(Vector2 from, Vector2 to, float altitude)
        {
            if (!TryPad(from, out var start) || !TryPad(to, out var end)) return null;
            float cruiseHeight = Mathf.Max(start.y, end.y) + altitude;
            var route = new[] { start, new Vector3(start.x, cruiseHeight, start.z),
                new Vector3(end.x, cruiseHeight, end.z), end };

            for (int i = 1; i < route.Length; i++)
            {
                // Leave the ground under the parked craft out of the safety envelope.
                var begin = route[i - 1] + Vector3.up;
                var finish = route[i] + Vector3.up;
                var delta = finish - begin;
                if (Physics.SphereCast(begin, Clearance, delta.normalized, out _, delta.magnitude,
                    RouteMask, QueryTriggerInteraction.Ignore)) return null;
            }
            return route;
        }

        static bool TryPad(Vector2 position, out Vector3 pad)
        {
            pad = default;
            var origin = new Vector3(position.x, 80f, position.y);
            if (!Physics.Raycast(origin, Vector3.down, out var ground, 145f, RouteMask, QueryTriggerInteraction.Ignore) ||
                ground.normal.y < .9f || ground.point.y > -9f) return false;
            pad = ground.point + Vector3.up * .65f;
            return !Physics.CheckSphere(pad + Vector3.up, Clearance, RouteMask, QueryTriggerInteraction.Ignore);
        }

        static void Spawn(Scene scene, FAHHoverbike donor, GameObject prefab, string label,
            Vector2 from, Vector2 to, float altitude, float speed, float delay, bool hovercraft)
        {
            if (!prefab) return;
            var points = BuildRoute(from, to, altitude);
            if (points == null)
            {
                Debug.LogWarning("City shuttle route obstructed: " + label);
                return;
            }

            var root = new GameObject(label);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.SetPositionAndRotation(points[0], Quaternion.LookRotation(points[2] - points[1]));
            var shuttle = root.AddComponent<CityVehicleShuttle>();
            shuttle.route = points;
            shuttle.departAt = Time.time + delay;
            shuttle.cruiseSpeed = speed;
            shuttle.body = root.AddComponent<Rigidbody>();
            shuttle.body.isKinematic = true;
            shuttle.body.useGravity = false;
            shuttle.body.interpolation = RigidbodyInterpolation.Interpolate;

            var seatSource = donor;
            Transform seatParent = root.transform;
            if (hovercraft)
            {
                seatSource = prefab.GetComponent<FAHHoverbike>();
                seatParent = InvasionTransportAsset.BuildTandemShell(seatSource, root.transform, "City tandem hull");
            }
            else
            {
                Instantiate(prefab, root.transform, false);
                var hull = root.AddComponent<BoxCollider>();
                hull.center = new Vector3(0f, -.1f, 0f);
                hull.size = new Vector3(1.2f, .48f, 2.2f);
            }

            if (hovercraft)
                VehicleIntegrity.Attach(root, 215f, () => shuttle.enabled = false, proxyForWeapons: true,
                    onRepair: () =>
                    {
                        shuttle.departAt = Time.time + 1.5f;
                        shuttle.enabled = true;
                    });
            var pose = InvasionTransportAsset.CopySeat(seatSource, seatSource.DriverSeat, seatParent);
            shuttle.crew.Board(donor.MountedPlayerAvatar, pose, default, points[0], playerDriver:false);
            if (shuttle.crew.Driver) shuttle.crew.Driver.name = "City shuttle pilot";
        }

        void FixedUpdate()
        {
            if (route == null || Time.time < departAt) return;

            var delta = route[waypoint] - body.position;
            if (delta.sqrMagnitude < .0025f)
            {
                if ((waypoint == route.Length - 1 && direction > 0) || (waypoint == 0 && direction < 0))
                {
                    direction = -direction;
                    departAt = Time.time + StopTime;
                }
                waypoint += direction;
                return;
            }

            var horizontal = Vector3.ProjectOnPlane(delta, Vector3.up);
            bool cruising = horizontal.sqrMagnitude > .01f;
            if (cruising)
            {
                var facing = Quaternion.LookRotation(horizontal);
                body.MoveRotation(Quaternion.RotateTowards(body.rotation, facing, 145f * Time.fixedDeltaTime));
                if (Quaternion.Angle(body.rotation, facing) > 12f) return;
            }

            var step = Vector3.ClampMagnitude(delta, (cruising ? cruiseSpeed : 5f) * Time.fixedDeltaTime);
            // Probe the downhill side as well as the nose. Ignore our own hull and mounted rider.
            var center = body.position + Vector3.up * (cruising ? .7f : 1f);
            int count = Physics.SphereCastNonAlloc(center, Clearance, step.normalized, hits,
                step.magnitude + (cruising ? 1.2f : .15f), RouteMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!hits[i].transform.IsChildOf(transform)) return;
            body.MovePosition(body.position + step);
        }

        void LateUpdate() => crew.UpdateSeating();
    }
}
