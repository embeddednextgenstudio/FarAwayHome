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
            public int District, PlacementAttempts;
            public bool Driving;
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
        const int ResidentsPerCity = 50;
        const int CityActiveCap = 10;
        const float CityStreamIn = 64f, CityStreamOut = 80f, CitySpawnClearance = 8f;
        int activeCount, activeDistrict = -1;
        readonly List<Citizen> localResidents = new();
        MarsDayNightWeather cityClock;
        List<GameObject> cityTemplates;
        LivingWorld.FAHLivingWorldZone[] cityZones;

        public IEnumerator Run(MarsUmaPopulation config, List<GameObject> prefabs)
        {
            if (config.gameObject.scene.name == "Main_Scene")
            {
                yield return RunCityPopulation(config, prefabs);
                yield break;
            }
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

        IEnumerator RunCityPopulation(MarsUmaPopulation config, List<GameObject> prefabs)
        {
            cityTemplates=prefabs;
            citizens.Clear();
            for (int district = 0; district < CityStreet.Centers.Length; district++)
            {
                for (int slot = 0; slot < ResidentsPerCity; slot++)
                {
                    int id = citizens.Count + 1;
                    var rng = new System.Random(config.RandomSeed + (id - 1) * 7907);
                    Vector3 home = CityStreet.Centers[district] + new Vector3(
                        (slot % 7 - 3) * 26f + (float)rng.NextDouble() * 8f - 4f, 0f,
                        (slot / 7 - 2.5f) * 26f + (float)rng.NextDouble() * 8f - 4f);
                    if (district == 1 && slot >= 34 && slot < 42)
                    {
                        int approachSlot = slot - 34;
                        float along = .38f + (approachSlot % 4) * .16f;
                        home = Vector3.Lerp(CityStreet.Centers[district], CityStreet.ParkCenters[district], along);
                        home.z += approachSlot < 4 ? -16f : 16f;
                    }
                    else if (slot >= 42)
                    {
                        float angle = (slot - 42) * 2.399963f;
                        float radius = 6f + (slot % 5) * 1.55f;
                        home = CityStreet.ParkCenters[district] +
                            new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius);
                    }
                    citizens.Add(new Citizen
                    {
                        Id = id, District = district, Home = home, PrefabIndex = rng.Next(prefabs.Count),
                        AppearanceSeed = rng.Next(), WanderSeed = rng.Next(),
                        Hair = HairPalette[rng.Next(HairPalette.Length)],
                        Rotation = Quaternion.Euler(0f, rng.Next(360), 0f)
                    });
                }
            }

            LivingWorld.FAHLivingWorldInteraction.Ensure();
            cityClock = FindAnyObjectByType<MarsDayNightWeather>();
            cityZones = FindObjectsByType<LivingWorld.FAHLivingWorldZone>();
            Debug.Log($"City roster: {citizens.Count} civilians, with up to {CityActiveCap} active at once.", this);
            var tick = new WaitForSeconds(.23f);
            while (config && enabled)
            {
                if (!player)
                {
                    var controller = FindAnyObjectByType<Unity.FPS.Gameplay.PlayerCharacterController>();
                    if (controller) player = controller.transform;
                }
                if (player && !MarsInvasion.RemoteBattle && !MarsInvasion.CityAirCombat) StreamCity(config, prefabs);
                yield return tick;
            }
        }

        void StreamCity(MarsUmaPopulation config, List<GameObject> prefabs)
        {
            Vector3 viewer = player.position;
            Camera camera = Camera.main;
            if (camera && camera.gameObject.scene == gameObject.scene && !player.gameObject.activeInHierarchy)
            {
                var orbit = camera.GetComponent<MarsRoverOrbitCamera>();
                Vector3 anchor = orbit && orbit.Target ? orbit.Target.position : camera.transform.position;
                int cameraDistrict = CityStreet.District(anchor);
                if (Mathf.Abs(anchor.y - CityStreet.Centers[cameraDistrict].y) <= 25f)
                    viewer = anchor;
            }

            int district = CityStreet.District(viewer);
            if (district != activeDistrict)
            {
                foreach (var resident in localResidents) RetireCityResident(resident);
                localResidents.Clear();
                foreach (var resident in citizens)
                    if (resident.District == district) localResidents.Add(resident);
                activeDistrict = district;
            }

            candidates.Clear();
            int active = 0;
            Citizen replace = null;
            float replacementDistance = 0f;
            foreach (var resident in localResidents)
            {
                if (resident.Driving) continue;
                if (resident.Instance)
                {
                    Vector3 position = resident.Instance.transform.position;
                    float distance = (position - viewer).sqrMagnitude;
                    if (distance > CityStreamOut * CityStreamOut)
                        RetireCityResident(resident);
                    else
                    {
                        active++;
                        if (distance > replacementDistance && !InCrowdView(camera, position) &&
                            !CivilianMedicalResponse.IsDowned(resident.Instance.transform))
                        {
                            replace = resident;
                            replacementDistance = distance;
                        }
                        continue;
                    }
                }

                if ((resident.Home - viewer).sqrMagnitude <= CityStreamIn * CityStreamIn)
                    candidates.Add(resident);
            }

            if (active >= CityActiveCap && replace == null) return;

            candidates.Sort((a, b) => CityCandidateDistance(a, viewer).CompareTo(CityCandidateDistance(b, viewer)));
            int probes = 0;
            foreach (var resident in candidates)
            {
                Vector3 requested = resident.Home;
                if ((requested - viewer).sqrMagnitude < CitySpawnClearance * CitySpawnClearance) continue;
                if (probes++ >= 16) break;
                int attempt = resident.PlacementAttempts;
                float angle = attempt * 2.399963f + resident.Id * .71f;
                float radius = attempt == 0 ? 0f : 4f + ((attempt - 1) % 16) * 1.35f;
                requested += new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius);
                if (!CityStreet.OpenPoint(requested, out Vector3 position))
                {
                    resident.PlacementAttempts++;
                    continue;
                }

                float distance = (position - viewer).sqrMagnitude;
                if (distance < CitySpawnClearance * CitySpawnClearance ||
                    distance > CityStreamIn * CityStreamIn)
                {
                    resident.PlacementAttempts++;
                    continue;
                }
                if (active >= CityActiveCap)
                {
                    if (distance + 100f >= replacementDistance) continue;
                    RetireCityResident(replace);
                }
                resident.Home = position;
                resident.PlacementAttempts = 0;
                SpawnResident(config, prefabs, resident, position, true);
                break;
            }
        }

        static float CityCandidateDistance(Citizen resident, Vector3 viewer)
        {
            return (resident.Home - viewer).sqrMagnitude + Mathf.Min(resident.PlacementAttempts, 16) * 90f;
        }

        // Keep a margin around the frame so camera turns do not immediately evict nearby residents.
        static bool InCrowdView(Camera camera, Vector3 position)
        {
            if (!camera) return true;
            Vector3 view = camera.WorldToViewportPoint(position + Vector3.up);
            return view.z > 0f && view.x > -.15f && view.x < 1.15f &&
                view.y > -.15f && view.y < 1.15f;
        }

        // Borrow a roster identity once. The street streamer must not spawn a second
        // copy or evict the driver when the car leaves the residential district.
        internal TrafficDriver BoardDriver(Transform seat, int district, bool suspect=false,bool officer=false,bool maleOfficer=false)
        {
            if (cityTemplates==null || !seat) return null;
            foreach(var resident in citizens)
            {
                if (resident.District!=district || resident.Instance || resident.Driving) continue;
                var template=cityTemplates[resident.PrefabIndex];
                if (officer)
                {
                    // Use the resident's own UMA face, wardrobe and appearance seed.
                    if (!template || !(maleOfficer ?
                        template.name.EndsWith("_03") || template.name.EndsWith("_04") :
                        template.name.EndsWith("_01") || template.name.EndsWith("_02"))) continue;
                }
                if (!template || HomeCompanionImports.ReservedForStory(template.name)) continue;
                var actor=Instantiate(template,seat,false);
                actor.name=(officer ? "Police officer " : suspect ? "Road suspect " : "Driver ")+resident.Id.ToString("0000");
                resident.Driving=true;
                resident.Instance=actor;
                var appearance=actor.GetComponent<MarsUmaAppearance>() ?? actor.AddComponent<MarsUmaAppearance>();
                appearance.Seed=resident.AppearanceSeed;
                appearance.HairColor=resident.Hair;
                appearance.Variation=.95f;
                var driver=actor.AddComponent<TrafficDriver>();
                driver.ReleaseIdentity=()=>{resident.Driving=false;resident.Instance=null;};
                driver.Officer=officer;
                if(officer) driver.IssueUniform(maleOfficer);
                driver.Board(seat);
                return driver;
            }
            return null;
        }

        void RetireCityResident(Citizen resident)
        {
            if (!resident.Instance) return;
            var actor = resident.Instance;
            resident.Rotation = actor.transform.rotation;
            actor.SetActive(false);
            Destroy(actor);
            resident.Instance = null;
        }

        void SpawnResident(MarsUmaPopulation config,List<GameObject> prefabs,Citizen c,Vector3 position,bool city)
        {
            GameObject npc=Instantiate(prefabs[c.PrefabIndex],position,c.Rotation,transform);
            npc.transform.localScale=Vector3.one*Mathf.Clamp(npc.transform.localScale.x,.93f,.95f);
            npc.name=(city?"City resident ":"UMA Colony Civilian ")+c.Id.ToString("0000");
            var civilian=npc.GetComponent<MarsUmaCivilian>() ?? npc.AddComponent<MarsUmaCivilian>();
            civilian.Home=position;
            civilian.Role=(MarsUmaCivilian.CivilianRole)((c.Id-1)%5);
            civilian.WanderRadius=city?8f:Mathf.Min(22f,config.ColonyRadius*.18f);
            civilian.EnableWandering=config.EnableWandering;
            civilian.RandomOffset=c.WanderSeed;
            civilian.StreetFallback=city;
            if (city)
            {
                civilian.CityDistrict = c.District;
                civilian.CityClock = cityClock;
                civilian.CityZones = cityZones;
            }
            var appearance=npc.GetComponent<MarsUmaAppearance>() ?? npc.AddComponent<MarsUmaAppearance>();
            appearance.Seed=c.AppearanceSeed;
            appearance.Variation=.95f;
            appearance.HairColor=c.Hair;
            c.Instance=npc;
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
                SpawnResident(config,prefabs,c,c.Home,false);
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
