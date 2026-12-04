using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using FarAwayHome.Gameplay;

namespace FarAwayHome.SpaceTravel
{
    public sealed partial class FAHSpaceTravelManager
    {
        const int VesperOrbitLayer = 28;
        const float PatrolWarning = 24f;
        readonly Dictionary<GameObject, int> surfaceLayers = new();
        readonly List<Raider> raiders = new();
        Transform planet;
        Vector3 planetDirection;
        Material tracer;
        bool orbitalView;
        int wave;
        float hull, nextWave, nextCannon;
        bool patrolStarted, emergencyReturn;

        sealed class Raider
        {
            public Transform ship;
            public int armor;
            public float nextAttack, chargeUntil;
            public Vector3 lockedAim;
        }

        void SetOrbitalView(bool visible)
        {
            if (visible == orbitalView) return;
            orbitalView = visible;
            if (visible)
            {
                foreach (var mesh in exteriorMeshes ?? System.Array.Empty<Renderer>())
                    if (mesh) SetOrbitLayer(mesh.gameObject);
                if (cockpit)
                    foreach (var child in cockpit.GetComponentsInChildren<Renderer>(true)) SetOrbitLayer(child.gameObject);
                flightCamera.cullingMask = 1 << VesperOrbitLayer;
                EnsurePlanet();
            }
            else
            {
                if (flightCamera) flightCamera.cullingMask = deckMask;
                foreach (var entry in surfaceLayers)
                    if (entry.Key) entry.Key.layer = entry.Value;
                surfaceLayers.Clear();
                if (planet) Destroy(planet.gameObject);
                planet = null;
            }
            if (Companion)
                CompanionCameraOverlay.SetFlightComms(Companion, visible && State == FlightState.InOrbit);
        }

        void SetOrbitLayer(GameObject go)
        {
            if (surfaceLayers.ContainsKey(go)) return;
            surfaceLayers.Add(go, go.layer);
            go.layer = VesperOrbitLayer;
        }

        void EnsurePlanet()
        {
            if (planet) return;
            Material surface = OverEuropa ? europaIce : OverSidon && sidon ? sidon.OrbitSurface : null;
            if (surface)
            {
                var globe=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                globe.name = OverEuropa ? "Europa · orbital globe" : "Earth · orbital globe";
                globe.layer=VesperOrbitLayer;
                planet=globe.transform;
                planet.SetParent(transform,false);
                planet.localScale=Vector3.one*2200f;
                globe.GetComponent<Collider>().enabled=false;
                globe.GetComponent<Renderer>().sharedMaterial = surface;
            }
            else
            {
                var prefab = Resources.Load<GameObject>("WorldAdditions/invasion-mars");
                if (!prefab) return;
                planet = MakeOrbitVisual(prefab, "Mars · orbital globe", 2200f, transform);
            }
            Vector3 facing = Vector3.ProjectOnPlane(ExteriorShip.forward, Vector3.up).normalized;
            if (facing == Vector3.zero) facing = Vector3.forward;
            planetDirection = (Quaternion.AngleAxis(11f, Vector3.up) * facing - Vector3.up * .23f).normalized;
            PositionPlanet();
        }

        void PositionPlanet()
        {
            if (planet && flightCamera)
                planet.position = flightCamera.transform.position + planetDirection * 4650f;
        }

        static Transform MakeOrbitVisual(GameObject prefab, string label, float diameter, Transform parent)
        {
            var root = new GameObject(label).transform;
            root.SetParent(parent, false);
            var model = Instantiate(prefab, root, false);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var part in model.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = VesperOrbitLayer;
            var meshes = model.GetComponentsInChildren<Renderer>();
            if (meshes.Length == 0) return root;
            var bounds = meshes[0].bounds;
            foreach (var mesh in meshes) bounds.Encapsulate(mesh.bounds);
            var size = bounds.size;
            model.transform.position -= bounds.center - root.position;
            root.localScale *= diameter / Mathf.Max(.01f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            return root;
        }

        void BeginOrbitalPatrol()
        {
            patrolStarted = true;
            hull = 100f;
            wave = 0;
            nextCannon = 0f;
            nextWave = Time.time + PatrolWarning;
            if (Companion && orbitalView) CompanionCameraOverlay.SetFlightComms(Companion, true);
        }

        void EndOrbitalPatrol()
        {
            patrolStarted = false;
            foreach (var raider in raiders) if (raider.ship) Destroy(raider.ship.gameObject);
            raiders.Clear();
            if (tracer) Destroy(tracer);
            tracer = null;
            if (Companion) CompanionCameraOverlay.SetFlightComms(Companion, false);
        }

        void TickOrbitalPatrol()
        {
            if (!patrolStarted) BeginOrbitalPatrol();
            float now = Time.time;
            if (raiders.Count == 0 && now >= nextWave) SpawnRaiders(now);
            bool firing = Mouse.current?.leftButton.isPressed == true || Keyboard.current?.spaceKey.isPressed == true ||
                (Gamepad.current != null && Gamepad.current.rightTrigger.ReadValue() > .3f);
            if (firing && now >= nextCannon) ShootCannon(now);
            for (int i = raiders.Count - 1; i >= 0; i--)
            {
                var raider = raiders[i];
                Vector3 offset = ExteriorShip.position - raider.ship.position;
                float range = offset.magnitude;
                Vector3 forward = range > .01f ? offset / range : ExteriorShip.forward;
                Vector3 dodge = Vector3.Cross(Vector3.up, forward) * Mathf.Sin(now * .96f + i * 1.9f);
                Vector3 desired = forward * Mathf.Clamp((range - 110f) * .53f, -40f, 148f) + dodge * 41f;
                if (raider.chargeUntil <= 0f) raider.ship.position += desired * Time.deltaTime;
                raider.ship.rotation = Quaternion.RotateTowards(raider.ship.rotation, Quaternion.LookRotation(forward),
                    Time.deltaTime * 155f);
                if (raider.chargeUntil > 0f && now >= raider.chargeUntil)
                {
                    raider.chargeUntil = 0f;
                    raider.nextAttack = now + Random.Range(3.2f, 5.4f);
                    Vector3 aim = raider.lockedAim;
                    bool hit = (aim - ExteriorShip.position).sqrMagnitude < 19f * 19f && range < 360f;
                    Trace(raider.ship.position, hit ? ExteriorShip.position : aim, new Color(1f,.22f,.16f));
                    if (hit) hull -= 6f + Mathf.Min(wave, 8);
                }
                else if (raider.chargeUntil <= 0f && range < 260f && now >= raider.nextAttack)
                {
                    raider.chargeUntil = now + 1.05f;
                    raider.lockedAim = ExteriorShip.position + ExteriorShip.forward * (speed * 1.05f);
                }
            }
            if (hull > 0f || !CurrentPort) return;
            emergencyReturn = true;
            Land(CurrentPort);
        }

        void SpawnRaiders(float now)
        {
            var prefab = Resources.Load<GameObject>("WorldAdditions/invasion-earth-fighter");
            if (!prefab)
            {
                nextWave = now + PatrolWarning;
                return;
            }
            wave++;
            int count = Mathf.Min(5, 1 + wave);
            for (int i = 0; i < count; i++)
            {
                var craft = MakeOrbitVisual(prefab, "Earth military interceptor", 16f, transform);
                craft.SetPositionAndRotation(ExteriorShip.position + ExteriorShip.forward * (180f + i * 24f) +
                    ExteriorShip.right * ((i - (count - 1) * .5f) * 48f) + Vector3.up * ((i % 2 == 0 ? 1f : -1f) * 27f),
                    Quaternion.LookRotation(-ExteriorShip.forward));
                raiders.Add(new Raider { ship = craft, armor = 3 + Mathf.Min(wave / 2, 3), nextAttack = now + 4f + i * 1.35f });
            }
        }

        void ShootCannon(float now)
        {
            nextCannon = now + .20f;
            if (now >= nextCannonSound)
            {
                nextCannonSound = now + .36f;
                PlayShipCue(SciFiSoundBank.Cue.Cannon,.21f);
            }
            Ray ray = flightCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
            int target = -1;
            float depth = 480f;
            for (int i = 0; i < raiders.Count; i++)
            {
                Vector3 offset = raiders[i].ship.position - ray.origin;
                float ahead = Vector3.Dot(offset, ray.direction);
                if (ahead < 2f || ahead >= depth ||
                    (offset - ray.direction * ahead).sqrMagnitude > 100f) continue;
                depth = ahead;
                target = i;
            }
            Vector3 end = ray.GetPoint(target < 0 ? 460f : depth);
            Trace(ExteriorShip.position + ExteriorShip.forward * 6f - ExteriorShip.up * .4f, end, new Color(.28f,.85f,1f));
            if (target < 0 || --raiders[target].armor > 0) return;
            Destroy(raiders[target].ship.gameObject);
            raiders.RemoveAt(target);
            if (raiders.Count == 0) nextWave = now + 12f;
        }

        void Trace(Vector3 from, Vector3 to, Color color)
        {
            if (!tracer)
            {
                var shader = Shader.Find("Sprites/Default");
                if (!shader) return;
                tracer = new Material(shader);
            }
            var go = new GameObject("Orbital pulse") { layer = VesperOrbitLayer };
            go.transform.SetParent(transform, true);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = tracer;
            line.startColor = line.endColor = color;
            line.startWidth = .22f;
            line.endWidth = .045f;
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            Destroy(go, .14f);
        }

        void DrawOrbitalPatrol()
        {
            float w = Screen.width, h = Screen.height;
            GUI.Label(new Rect(w * .5f - 5, h * .5f - 10, 20, 22), "+");
            string status = raiders.Count > 0 ? $"Wave {wave}  ·  {raiders.Count} hostile spacecraft" :
                wave == 0 ? $"Patrol enters orbit in {Mathf.Max(0, Mathf.CeilToInt(nextWave - Time.time))}s" :
                $"Wave {wave} cleared  ·  Next contact in {Mathf.Max(0, Mathf.CeilToInt(nextWave - Time.time))}s";
            if (hull <= 0f) status = "Hull critical · Emergency return";
            GUI.Box(new Rect(w * .5f - 155f, 20f, 310f, 38f), $"Hull {Mathf.Max(0, hull):0}%   |   {status}");
            foreach (var raider in raiders)
            {
                Vector3 viewport = flightCamera.WorldToViewportPoint(raider.ship.position);
                if (viewport.z <= 0 || viewport.x < .035f || viewport.x > .965f || viewport.y < .06f || viewport.y > .93f) continue;
                float x = viewport.x * w, y = (1f - viewport.y) * h;
                GUI.Box(new Rect(x - 49f, y - 38f, 98f, 24f),
                    raider.chargeUntil > 0f ? "INCOMING" : $"Hostile · {raider.armor}");
            }
        }
    }
}
