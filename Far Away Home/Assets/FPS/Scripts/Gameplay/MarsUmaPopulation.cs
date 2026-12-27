using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FarAwayHome.Gameplay
{
    /// <summary>
    /// Optional civilian population for the Mars colony.
    /// Assign one or more configured UMA DynamicCharacterAvatar prefabs as templates.
    /// No compile-time UMA dependency: UMA itself builds the characters.
    /// </summary>
    public sealed class MarsUmaPopulation : MonoBehaviour
    {
        [Header("UMA avatar prefabs (configured race and wardrobe required)")]
        public GameObject[] CharacterPrefabs;
        [Range(1, 1000)] public int PopulationCount = 12;
        [Header("Streaming")]
        public bool EnableStreaming = true;
        [Range(20f, 350f)] public float StreamInDistance = 120f;
        [Range(30f, 450f)] public float StreamOutDistance = 155f;
        [Range(.2f, 5f)] public float StreamingUpdateSeconds = 1f;
        [Header("Performance: active UMA characters")]
        [Range(1, 100)] public int MaxActiveCharacters = 50;
        [Tooltip("Limits simultaneous full-detail UMA instances. Streaming is not yet implemented.")]
        public bool LimitActiveCharacters = true;
        [Range(20f, 650f)] public float ColonyRadius = 160f;
        [Min(2f)] public float MinimumSeparation = 6f;
        [Range(1, 10)] public int SpawnPerFrame = 2;
        public int RandomSeed = 4382;
        public Transform PopulationCenter;
        public bool RequireNavMesh = true;
        public bool EnableWandering = true;
        [Min(0f)] public float PlayerExclusionRadius = 18f;
        [Min(0f)] public float SpawnHeightOffset = .04f;
        [Header("Ground and collision")]
        public LayerMask GroundLayers = ~0;
        public LayerMask ObstacleLayers = ~0;
        public Transform[] AdditionalExclusionCenters;

        readonly List<Vector3> accepted = new List<Vector3>();
        readonly List<GameObject> spawned = new List<GameObject>();
        int noGround, offNavMesh, blocked, tooNearPlayer, tooNearOther;

        System.Collections.IEnumerator Start()
        {
            if (CharacterPrefabs == null || CharacterPrefabs.Length == 0)
            {
                Debug.LogWarning("Mars UMA Population: assign a configured UMA character prefab first.", this);
                yield break;
            }
            var available = new List<GameObject>();
            foreach (GameObject prefab in CharacterPrefabs)
                if (prefab && !HomeCompanionImports.ReservedForStory(prefab.name) && !available.Contains(prefab)) available.Add(prefab);
            if (available.Count == 0) yield break;

            if (EnableStreaming || gameObject.scene.name == "Main_Scene")
            {
                MarsUmaStreaming streaming = GetComponent<MarsUmaStreaming>();
                if (streaming == null) streaming = gameObject.AddComponent<MarsUmaStreaming>();
                yield return StartCoroutine(streaming.Run(this, available));
                yield break;
            }
            var random = new System.Random(RandomSeed);
            Vector3 center = PopulationCenter != null ? PopulationCenter.position : transform.position;
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            int requested = PopulationCount;
            int spawnTarget = LimitActiveCharacters ? Mathf.Min(requested, MaxActiveCharacters) : requested;
            if (requested > spawnTarget)
                Debug.LogWarning("Mars UMA Population: target " + requested +
                    " NPCs, spawning only " + spawnTarget +
                    " full-detail UMA characters. Distant streaming is not implemented.", this);
            int created = 0;
            int attempts = 0;
            while (created < spawnTarget && attempts < spawnTarget * 60)
            {
                attempts++;
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float radius = Mathf.Sqrt((float)random.NextDouble()) * ColonyRadius;
                Vector3 target = center + new Vector3(Mathf.Cos(angle) * radius, 0f,
                    Mathf.Sin(angle) * radius);
                if (!TryPlace(target, player != null ? player.transform : null, out Vector3 point))
                    continue;
                bool tooClose = false;
                foreach (Vector3 other in accepted)
                    if ((other - point).sqrMagnitude < MinimumSeparation * MinimumSeparation)
                    { tooClose = true; break; }
                if (tooClose) { tooNearOther++; continue; }
                accepted.Add(point);
                GameObject npc = Instantiate(available[random.Next(available.Count)],
                    point, Quaternion.Euler(0f, random.Next(0, 360), 0f), transform);
                // Normalize legacy oversized civilian prefabs while retaining smaller variants.
                npc.transform.localScale = Vector3.one * Mathf.Clamp(npc.transform.localScale.x, .93f, 1f);
                npc.name = "UMA Colony Civilian " + (created + 1).ToString("00");
                MarsUmaCivilian civilian = npc.GetComponent<MarsUmaCivilian>();
                if (civilian == null) civilian = npc.AddComponent<MarsUmaCivilian>();
                civilian.Home = point;
                civilian.Role = (MarsUmaCivilian.CivilianRole)(created % 5);
                civilian.WanderRadius = Mathf.Min(22f, ColonyRadius * .18f);
                civilian.EnableWandering = EnableWandering;
                civilian.RandomOffset = random.Next(1, 100000);
                MarsUmaAppearance appearance = npc.GetComponent<MarsUmaAppearance>();
                if (appearance == null) appearance = npc.AddComponent<MarsUmaAppearance>();
                appearance.Seed = random.Next(1, int.MaxValue);
                appearance.Variation = .95f;
                Color[] hairPalette = {
                    new Color(.045f, .035f, .03f), new Color(.16f, .09f, .055f),
                    new Color(.34f, .18f, .085f), new Color(.73f, .54f, .24f),
                    new Color(.47f, .17f, .075f)
                };
                appearance.HairColor = hairPalette[random.Next(hairPalette.Length)];
                // A generated UMA prefab should already contain its configured
                // DynamicCharacterAvatar; this component never overrides recipes.
                spawned.Add(npc);
                created++;
                if (created % Mathf.Max(1, SpawnPerFrame) == 0)
                    yield return null;
            }
            Debug.Log("Mars UMA Population: spawned " + created + " / " +
                spawnTarget + " active civilians (target " + requested + "). Rejections: ground=" + noGround + ", NavMesh=" + offNavMesh + ", obstacles=" + blocked + ", exclusion=" + tooNearPlayer + ", spacing=" + tooNearOther + ". Center=" + center, this);
        }

        bool TryPlace(Vector3 candidate, Transform player, out Vector3 position)
        {
            position = candidate;
            if (player != null &&
                (new Vector2(player.position.x - candidate.x, player.position.z - candidate.z)).sqrMagnitude
                < PlayerExclusionRadius * PlayerExclusionRadius) { tooNearPlayer++; return false; }
            if (AdditionalExclusionCenters != null)
                foreach (Transform exclusion in AdditionalExclusionCenters)
                    if (exclusion != null && Vector3.Distance(exclusion.position, candidate) < 12f)
                        { tooNearPlayer++; return false; }
            RaycastHit[] hits = Physics.RaycastAll(candidate + Vector3.up * 400f,
                Vector3.down, 900f, GroundLayers, QueryTriggerInteraction.Ignore);
            float bestY = float.NegativeInfinity;
            bool found = false;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;
                // Prefer planetary terrain, not a platform roof or rover.
                bool terrain = hit.collider is TerrainCollider ||
                    hit.collider.name.ToLowerInvariant().Contains("mars") ||
                    hit.collider.transform.root.name.Contains("FAH Mars Planetary");
                if (!terrain && !(hit.collider is MeshCollider)) continue;
                if (hit.point.y > bestY)
                { bestY = hit.point.y; found = true; }
            }
            if (!found) { noGround++; return false; }
            position.y = bestY + SpawnHeightOffset;
            if (RequireNavMesh)
            {
                NavMeshHit navHit;
                if (!NavMesh.SamplePosition(position, out navHit, 2f, NavMesh.AllAreas)) { offNavMesh++; return false; }
                if (Mathf.Abs(navHit.position.y - position.y) > 1.5f) { offNavMesh++; return false; }
                position = navHit.position + Vector3.up * SpawnHeightOffset;
            }
            // Avoid placing a character through buildings, props or other actors.
            Collider[] overlaps = Physics.OverlapCapsule(
                position + Vector3.up * .4f, position + Vector3.up * 1.65f,
                .42f, ObstacleLayers, QueryTriggerInteraction.Ignore);
            foreach (Collider overlap in overlaps)
            {
                if (overlap == null) continue;
                if (overlap is TerrainCollider ||
                    overlap.transform.root.name.Contains("FAH Mars Planetary"))
                    continue;
                blocked++;
                return false;
            }
            return true;
        }
    }
}
