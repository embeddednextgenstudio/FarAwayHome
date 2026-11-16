using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Low-cost wandering for placed dinosaur prefabs; no NavMesh required.</summary>
    public sealed class FarAwayHomeDinosaurRoamer : MonoBehaviour
    {
        public Vector3 Home;
        public float WanderRadius = 16f;
        public Transform[] HabitatWaypoints;
        public Collider HabitatTerrain;
        public float MoveSpeed = 1.15f;
        public float TurnSpeed = 85f;
        public float GroundOffset = 0f;
        public float MaxGroundSlope = 38f;
        public float ActivationDistance = 125f;
        public float MinimumIdleSeconds = 2f;
        public float MaximumIdleSeconds = 7f;
        public AudioClip[] Calls;
        [Range(0f, 1f)] public float CallVolume = .35f;

        Camera viewer;
        Animator animator;
        AudioSource voice;
        Vector3 target;
        float nextDecision, nextCall, nextGroundCheck;
        bool moving, nearGround;
        int habitatStop = -1;
        int terrainMask;

        void Awake()
        {
            Home = transform.position;
            animator = GetComponentInChildren<Animator>(true);
            // The asset's authored animation controllers are preserved by default.
            if (animator != null) animator.applyRootMotion = false;
            voice = GetComponent<AudioSource>();
            if (voice == null) voice = gameObject.AddComponent<AudioSource>();
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.maxDistance = 35f;
            voice.playOnAwake = false;
            voice.volume = CallVolume;
            terrainMask = ~0;
            target = Home;
            nextDecision = Time.time + Random.Range(1f, 4f);
            nextCall = Time.time + Random.Range(10f, 30f);
        }

        void Update()
        {
            if (!viewer || !viewer.isActiveAndEnabled) viewer = Camera.main;
            if (viewer && (viewer.transform.position - transform.position).sqrMagnitude >
                ActivationDistance * ActivationDistance) return;

            if (Time.time >= nextCall)
            {
                nextCall = Time.time + Random.Range(16f, 42f);
                if (Calls != null && Calls.Length > 0)
                {
                    AudioClip clip = Calls[Random.Range(0, Calls.Length)];
                    if (clip != null) voice.PlayOneShot(clip, CallVolume);
                }
            }

            if (Time.time >= nextDecision)
            {
                moving = !moving;
                if (moving)
                {
                    if (HabitatWaypoints is { Length: > 0 })
                    {
                        habitatStop = (habitatStop + 1) % HabitatWaypoints.Length;
                        var marker = HabitatWaypoints[habitatStop];
                        target = marker ? marker.position : Home;
                    }
                    else
                    {
                        Vector2 offset = Random.insideUnitCircle * WanderRadius;
                        target = Home + new Vector3(offset.x, 0f, offset.y);
                    }
                    nextDecision = Time.time + Random.Range(4f, 9f);
                }
                else nextDecision = Time.time + Random.Range(MinimumIdleSeconds, MaximumIdleSeconds);
            }

            if (!moving) return;
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 2f) { moving = false; nextDecision = Time.time + 2f; return; }

            Vector3 forward = flat.normalized;
            Quaternion desiredRotation = Quaternion.LookRotation(forward, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredRotation,
                TurnSpeed * Time.deltaTime);

            // Sample ground at the next step. Reject cliffs, buildings and steep slopes.
            Vector3 next = transform.position + transform.forward * MoveSpeed * Time.deltaTime;
            if (HabitatWaypoints is { Length: > 0 } && Vector2.Distance(new Vector2(next.x,next.z),
                new Vector2(Home.x,Home.z)) > WanderRadius)
            {
                moving = false;
                nextDecision = Time.time + 1f;
                return;
            }
            if (Time.time >= nextGroundCheck)
            {
                nextGroundCheck = Time.time + .12f;
                nearGround = TryGround(next, out _);
            }
            if (!nearGround) { moving = false; nextDecision = Time.time + 2f; return; }
            if (TryGround(next, out float y))
                transform.position = new Vector3(next.x, y + GroundOffset, next.z);
        }

        bool TryGround(Vector3 position, out float y)
        {
            y = 0f;
            if (HabitatTerrain)
            {
                if (!HabitatTerrain.Raycast(new Ray(position + Vector3.up * 5f, Vector3.down), out var ground, 14f) ||
                    Vector3.Angle(ground.normal, Vector3.up) > MaxGroundSlope) return false;
                y = ground.point.y;
                return true;
            }
            RaycastHit[] hits = Physics.RaycastAll(position + Vector3.up * 70f,
                Vector3.down, 145f, terrainMask, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            bool found = false;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (Vector3.Angle(hit.normal, Vector3.up) > MaxGroundSlope) continue;
                // Only terrain or named landscape meshes; never walk on rooftops.
                string name = hit.collider.name.ToLowerInvariant();
                if (!(hit.collider is TerrainCollider) &&
                    !name.Contains("terrain") && !name.Contains("ground") &&
                    !name.Contains("mars") && !name.Contains("landscape")) continue;
                if (hit.point.y > best) { best = hit.point.y; found = true; }
            }
            if (found) y = best;
            return found;
        }
    }
}
