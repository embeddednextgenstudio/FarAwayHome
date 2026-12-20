using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    /// <summary>Render-only, world-space flights recycled beyond the local horizon.</summary>
    internal sealed class FAHSkyTraffic : MonoBehaviour
    {
        sealed class Flight
        {
            public Transform Ship;
            public Vector3 Velocity;
            public float BankPhase;
        }

        readonly List<Flight> flights = new();
        EarthDistrict earth;
        FAHRegionalPrecipitation weather;
        MarsDayNightWeather mars;
        bool wasVisible;

        internal void Bind(MarsDayNightWeather clock, FAHRegionalPrecipitation precipitation, EarthDistrict region = null)
        {
            mars = clock; weather = precipitation; earth = region;
            var civil = Resources.Load<GameObject>("WorldAdditions/invasion-human-fighter");
            var patrol = PlayerJet.LoadPrefab();
            for (int i = 0; i < 6; i++)
            {
                var prefab = i % 3 == 0 ? patrol : civil;
                if (!prefab) prefab = patrol;
                if (!prefab) continue;
                var ship = CreateVisual(prefab, i, 12f + i % 3 * 3f);
                if (ship) flights.Add(new Flight { Ship = ship, BankPhase = i * 1.73f });
            }
        }

        Transform CreateVisual(GameObject prefab, int number, float length)
        {
            var root = new GameObject("Horizon flight " + (number + 1)).transform;
            root.SetParent(transform, false);
            Bounds bounds = default;
            bool hasBounds = false;
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var source) || !source.enabled) continue;
                var part = new GameObject(filter.name).transform;
                part.SetParent(root, false);
                part.SetLocalPositionAndRotation(prefab.transform.InverseTransformPoint(filter.transform.position), Quaternion.Inverse(prefab.transform.rotation) * filter.transform.rotation);
                Vector3 p = prefab.transform.lossyScale, s = filter.transform.lossyScale;
                part.localScale = new Vector3(s.x / Mathf.Max(.001f, Mathf.Abs(p.x)), s.y / Mathf.Max(.001f, Mathf.Abs(p.y)), s.z / Mathf.Max(.001f, Mathf.Abs(p.z)));
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = part.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                Bounds meshBounds = filter.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = meshBounds.center + Vector3.Scale(meshBounds.extents,
                        new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                    point = root.InverseTransformPoint(part.TransformPoint(point));
                    if (!hasBounds) { bounds = new Bounds(point,Vector3.zero); hasBounds = true; }
                    else bounds.Encapsulate(point);
                }
            }
            if (!hasBounds) { Destroy(root.gameObject); return null; }
            root.localScale *= length / Mathf.Max(.1f, Mathf.Max(bounds.size.x, bounds.size.z));
            root.gameObject.SetActive(false);
            return root;
        }

        void Spawn(Flight flight, Vector3 around, int index, bool entering)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            Vector3 tangent = Vector3.Cross(Vector3.up, radial).normalized;
            float range = entering ? Random.Range(510f,680f) : Random.Range(110f,430f);
            flight.Ship.position = around + radial * range + Vector3.up * (90f + index * 24f + Random.Range(0,32f));
            flight.Velocity = (-radial * .8f + tangent * Random.Range(-.52f,.52f)).normalized * Random.Range(33f,62f);
            flight.Ship.rotation = Quaternion.LookRotation(flight.Velocity);
            flight.Ship.gameObject.SetActive(true);
        }

        void Update()
        {
            var camera = MarsInvasion.EnvironmentCamera;
            if (!camera) camera = Camera.main;
            bool visible = camera && !OrbitalPrisonWalkthrough.CampaignTransportActive && (earth ? Mathf.Abs(camera.transform.position.y-earth.transform.position.y)<150f : !MarsInvasion.SuppressSurfaceWeather);
            if (mars && mars.CurrentStormStrength > .72f) visible = false;
            if (weather && weather.Mode == FAHRegionalPrecipitation.WeatherMode.Thunderstorm && weather.CloudCover > .83f) visible = false;
            if (!visible)
            {
                if (wasVisible) foreach (var flight in flights) if (flight.Ship) flight.Ship.gameObject.SetActive(false);
                wasVisible = false;
                return;
            }
            Vector3 around = camera.transform.position;
            for (int i = 0; i < flights.Count; i++)
            {
                var flight = flights[i];
                if (!flight.Ship) continue;
                if (!wasVisible || (flight.Ship.position - around).sqrMagnitude > 850f * 850f)
                    Spawn(flight, around, i, wasVisible);
                flight.Ship.position += flight.Velocity * Time.deltaTime;
                float bank = Mathf.Sin(Time.time*.28f+flight.BankPhase)*12f;
                flight.Ship.rotation = Quaternion.LookRotation(flight.Velocity) * Quaternion.Euler(0,0,bank);
            }
            wasVisible = true;
        }
    }
}
