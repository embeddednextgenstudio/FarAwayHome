using UnityEngine;

public class FishSwim : MonoBehaviour
{
    [Header("Water")]
    public Transform waterSurface;          // optional: uses its Y if set
    public float waterLevel = -5.796f;      // used if no surface assigned
    public float minDepth = 0.5f;           // closest to surface
    public float maxDepth = 3f;             // deepest it will go

    [Header("Swimming area")]
    public float swimRadius = 8f;
    public float arriveDistance = 0.6f;
    public Vector2 retargetTime = new Vector2(6f, 12f);

    [Header("Movement")]
    public float cruiseSpeed = 0.8f;
    public float acceleration = 1f;
    public float turnRate = 1.5f;           // radians per second
    public float maxPitch = 0.4f;           // limits steep diving/climbing

    [Header("Body motion")]
    public float wiggleAngle = 12f;
    public float wiggleSpeed = 6f;
    public float bankAmount = 0.08f;
    public float maxBank = 25f;
    public Transform tail;                  // optional tail bone/child

    [Header("Model orientation")]
    public Vector3 modelOffset = Vector3.zero;  // fix if fish swims sideways/backwards

    [Header("Avoidance")]
    public LayerMask obstacleMask = ~0;
    public float avoidDistance = 1.2f;

    [Header("Scare (optional)")]
    public Transform scareTarget;           // e.g. the player or duck
    public float scareDistance = 3f;
    public float fleeSpeed = 2.5f;

    Vector3 home;
    Vector3 target;
    Vector3 heading;
    float currentSpeed;
    float seed;
    float speedVariation;
    float retargetTimer;
    float bank;
    float prevYaw;

    void Awake()
    {
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.useGravity = false;
            rb.isKinematic = true;
        }
    }

    void Start()
    {
        home = transform.position;
        seed = Random.value * 100f;
        speedVariation = Random.Range(0.85f, 1.15f);
        heading = transform.forward;
        heading.y = 0f;
        if (heading.sqrMagnitude < 0.01f) heading = Vector3.forward;
        heading.Normalize();
        prevYaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
        PickTarget(GetLevel());
    }

    float GetLevel()
    {
        return waterSurface != null ? waterSurface.position.y : waterLevel;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float level = GetLevel();
        float yMin = level - maxDepth;
        float yMax = level - minDepth;
        Vector3 pos = transform.position;

        // ---- Choose a target ----
        retargetTimer -= dt;
        Vector3 toTarget = target - pos;
        if (toTarget.magnitude < arriveDistance || retargetTimer <= 0f)
        {
            PickTarget(level);
            toTarget = target - pos;
        }

        Vector3 desired = toTarget.normalized;
        float noise = Mathf.PerlinNoise(Time.time * 0.3f, seed);
        float speedWanted = cruiseSpeed * speedVariation * Mathf.Lerp(0.6f, 1.2f, noise);

        // ---- Flee from scary things ----
        if (scareTarget != null)
        {
            Vector3 away = pos - scareTarget.position;
            if (away.magnitude < scareDistance)
            {
                desired = away.normalized;
                speedWanted = fleeSpeed;
            }
        }

        // ---- Stay inside the depth band ----
        if (pos.y < yMin) desired.y = Mathf.Max(desired.y, 0.5f);
        if (pos.y > yMax) desired.y = Mathf.Min(desired.y, -0.5f);

        // ---- Avoid obstacles (seabed, walls, rocks) ----
        RaycastHit hit;
        if (Physics.Raycast(pos, heading, out hit, avoidDistance, obstacleMask,
                            QueryTriggerInteraction.Ignore))
        {
            Vector3 slide = Vector3.ProjectOnPlane(desired, hit.normal);
            desired = (slide + hit.normal * 0.6f).normalized;
            speedWanted *= 0.6f;
        }

        // ---- Limit steepness ----
        desired.y = Mathf.Clamp(desired.y, -maxPitch, maxPitch);
        if (desired.sqrMagnitude < 0.0001f) desired = heading;
        desired.Normalize();

        // ---- Steer and move ----
        heading = Vector3.RotateTowards(heading, desired, turnRate * dt, 0f).normalized;

        float alignment = Vector3.Dot(heading, desired) * 0.5f + 0.5f;
        float targetSpeed = speedWanted * Mathf.Lerp(0.5f, 1f, alignment);
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * dt);

        pos += heading * currentSpeed * dt;
        pos.y = Mathf.Clamp(pos.y, yMin, yMax);
        transform.position = pos;

        // ---- Rotation: face heading + tail sway + bank into turns ----
        float yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
        float yawRate = Mathf.DeltaAngle(prevYaw, yaw) / dt;
        prevYaw = yaw;

        float bankTarget = Mathf.Clamp(-yawRate * bankAmount, -maxBank, maxBank);
        bank = Mathf.Lerp(bank, bankTarget, dt * 4f);

        float speedFraction = cruiseSpeed > 0f ? Mathf.Clamp01(currentSpeed / (cruiseSpeed * 1.5f)) : 0f;
        float phase = Time.time * (wiggleSpeed * (0.5f + speedFraction)) + seed;
        float sway = Mathf.Sin(phase) * wiggleAngle * (0.3f + speedFraction);

        Quaternion look = Quaternion.LookRotation(heading, Vector3.up);
        transform.rotation = look
                           * Quaternion.Euler(0f, sway, bank)
                           * Quaternion.Euler(modelOffset);

        if (tail != null)
        {
            float tailSway = Mathf.Sin(phase - 0.8f) * wiggleAngle * 2f * (0.3f + speedFraction);
            tail.localRotation = Quaternion.Euler(0f, tailSway, 0f);
        }
    }

    void PickTarget(float level)
    {
        Vector3 p = home + Random.insideUnitSphere * swimRadius;
        p.y = Mathf.Clamp(p.y, level - maxDepth, level - minDepth);
        target = p;
        retargetTimer = Random.Range(retargetTime.x, retargetTime.y);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Vector3 c = Application.isPlaying ? home : transform.position;
        Gizmos.DrawWireSphere(c, swimRadius);
        if (Application.isPlaying)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, target);
        }
    }
}