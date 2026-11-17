using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Maintains deterministic virtual civilians and streams costly UMA instances near the player.
    /// Identity and home location survive unload/reload during this play session.
    /// </summary>
    public sealed class MarsUmaStreaming : MonoBehaviour
    {
        sealed class Citizen
        {
            public int Id, PrefabIndex, AppearanceSeed, WanderSeed;
            public Vector3 Home;
            public Quaternion Rotation;
            public Color Hair;
            public GameObject Instance;
        }

        readonly List<Citizen> citizens = new List<Citizen>();
        readonly List<Citizen> candidates = new List<Citizen>();
        readonly RaycastHit[] groundHits = new RaycastHit[32];
        static readonly Color[] HairPalette = {
            new Color(.045f,.035f,.03f), new Color(.16f,.09f,.055f),
            new Color(.34f,.18f,.085f), new Color(.73f,.54f,.24f),
            new Color(.47f,.17f,.075f)
        };
        Transform player;
        int activeCount;

        public IEnumerator Run(MarsUmaPopulation config, List<GameObject> prefabs)
        {
            citizens.Clear();
            var rng = new System.Random(config.RandomSeed);
            Vector3 center = config.PopulationCenter != null ?
                config.PopulationCenter.position : config.transform.position;
            int tries = 0;
            int target = Mathf.Clamp(config.PopulationCount, 1, 1000);
            // Failed placement attempts can also take time on sparsely baked terrain.
            double sliceEnd = Time.realtimeSinceStartupAsDouble + .002;
            while (citizens.Count < target && tries < target * 90)
            {
                if (Time.realtimeSinceStartupAsDouble >= sliceEnd)
                {
                    yield return null;
                    sliceEnd = Time.realtimeSinceStartupAsDouble + .002;
                }
                tries++;
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = Mathf.Sqrt((float)rng.NextDouble()) * config.ColonyRadius;
                Vector3 p = center + new Vector3(Mathf.Cos(angle) * radius, 0,
                    Mathf.Sin(angle) * radius);
                if (!FindGround(config, p, out p)) continue;
                bool close = false;
                foreach (Citizen c in citizens)
                    if ((c.Home - p).sqrMagnitude < config.MinimumSeparation * config.MinimumSeparation)
                    { close = true; break; }
                if (close) continue;
                citizens.Add(new Citizen {
                    Id = citizens.Count + 1, Home = p,
                    PrefabIndex = rng.Next(prefabs.Count),
                    AppearanceSeed = rng.Next(1, int.MaxValue),
                    WanderSeed = rng.Next(1, int.MaxValue),
                    Rotation = Quaternion.Euler(0, rng.Next(360), 0),
                    Hair = HairPalette[rng.Next(HairPalette.Length)]
                });
            }
            Debug.Log("Mars UMA streaming: " + citizens.Count + " / " + target +
                " persistent virtual civilian homes generated. UMA instances load near player.", this);

            var wait = new WaitForSeconds(Mathf.Max(.2f, config.StreamingUpdateSeconds));
            while (enabled && config != null)
            {
                if (player == null)
                {
                    GameObject obj = GameObject.FindGameObjectWithTag("Player");
                    if (obj != null) player = obj.transform;
                }
                if (player != null) UpdateStreaming(config, prefabs);
                yield return wait;
            }
        }

        bool FindGround(MarsUmaPopulation config, Vector3 candidate, out Vector3 point)
        {
            point = candidate;
            Vector3 origin = candidate + Vector3.up * 400f;
            RaycastHit[] hits = groundHits;
            int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, hits, 900f, config.GroundLayers,
                QueryTriggerInteraction.Ignore);
            if (hitCount == hits.Length)
            {
                // NonAlloc results are unordered and may omit the highest ground hit when full.
                hits = Physics.RaycastAll(origin, Vector3.down, 900f, config.GroundLayers, QueryTriggerInteraction.Ignore);
                hitCount = hits.Length;
            }
            float best = float.NegativeInfinity;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = hits[i];
                Collider collider = hit.collider;
                if (collider == null) continue;
                bool terrain = collider is TerrainCollider || collider is MeshCollider ||
                    collider.transform.root.name.Contains("FAH Mars Planetary");
                if (!terrain || hit.point.y <= best) continue;
                best = hit.point.y;
            }
            if (float.IsNegativeInfinity(best)) return false;
            point.y = best + config.SpawnHeightOffset;
            if (config.RequireNavMesh)
            {
                NavMeshHit nav;
                if (!NavMesh.SamplePosition(point, out nav, 2f, NavMesh.AllAreas)) return false;
                if (Mathf.Abs(nav.position.y - point.y) > 1.5f) return false;
                point = nav.position + Vector3.up * config.SpawnHeightOffset;
            }
            return true;
        }

        void UpdateStreaming(MarsUmaPopulation config, List<GameObject> prefabs)
        {
            float enter = Mathf.Max(10f, config.StreamInDistance);
            float exit = Mathf.Max(enter + 10f, config.StreamOutDistance);
            float enter2 = enter * enter, exit2 = exit * exit;
            Vector3 playerPos = player.position;
            candidates.Clear();
            activeCount = 0;
            foreach (Citizen c in citizens)
            {
                // Compare horizontal distance: mountainous terrain shouldn't block nearby NPCs.
                float dx = c.Home.x - playerPos.x, dz = c.Home.z - playerPos.z;
                float distance2 = dx * dx + dz * dz;
                if (c.Instance != null)
                {
                    if (distance2 > exit2)
                    {
                        // Preserve current world position when a wandering civilian unloads.
                        // The same identity will resume near its last location.
                        c.Home = c.Instance.transform.position;
                        c.Rotation = c.Instance.transform.rotation;
                        Destroy(c.Instance);
                        c.Instance = null;
                    }
                    else activeCount++;
                }
                if (c.Instance == null && distance2 <= enter2)
                    candidates.Add(c);
            }
            candidates.Sort((a, b) => {
                float da = (a.Home - playerPos).sqrMagnitude;
                float db = (b.Home - playerPos).sqrMagnitude;
                return da.CompareTo(db);
            });
            int cap = config.LimitActiveCharacters ?
                Mathf.Clamp(config.MaxActiveCharacters, 1, 100) : 1000;
            int budget = Mathf.Max(1, config.SpawnPerFrame);
            foreach (Citizen c in candidates)
            {
                if (activeCount >= cap || budget-- <= 0) break;
                if (config.PlayerExclusionRadius > 0 &&
                    (c.Home - playerPos).sqrMagnitude <
                    config.PlayerExclusionRadius * config.PlayerExclusionRadius) continue;
                GameObject npc = Instantiate(prefabs[c.PrefabIndex], c.Home, c.Rotation, transform);
                npc.name = "UMA Colony Civilian " + c.Id.ToString("0000");
                // Configure components before their Start methods run.
                MarsUmaCivilian civilian = npc.GetComponent<MarsUmaCivilian>();
                if (civilian == null) civilian = npc.AddComponent<MarsUmaCivilian>();
                civilian.Home = c.Home;
                civilian.Role = (MarsUmaCivilian.CivilianRole)((c.Id - 1) % 5);
                civilian.WanderRadius = Mathf.Min(22f, config.ColonyRadius * .18f);
                civilian.EnableWandering = config.EnableWandering;
                civilian.RandomOffset = c.WanderSeed;
                MarsUmaAppearance appearance = npc.GetComponent<MarsUmaAppearance>();
                if (appearance == null) appearance = npc.AddComponent<MarsUmaAppearance>();
                appearance.Seed = c.AppearanceSeed;
                appearance.Variation = .95f;
                appearance.HairColor = c.Hair;
                c.Instance = npc;
                activeCount++;
            }
        }

        void OnDestroy()
        {
            foreach (Citizen c in citizens)
                if (c.Instance != null) Destroy(c.Instance);
            citizens.Clear();
        }
    }
}
