using UnityEngine;

public class DuckWaterMotion : MonoBehaviour
{
    [Header("Water")]
    public Transform waterSurface;          // optional: uses its Y if set
    public float waterLevel = -5.796f;      // used if no surface assigned
    public float floatOffset = 0f;
    public float waveHeight = 0.04f;
    public float waveSpeed = 1.2f;
    public float tiltAmount = 3f;

    [Header("Swimming")]
    public bool wander = true;
    public float wanderRadius = 6f;
    public float swimSpeed = 0.5f;
    public float acceleration = 0.6f;
    public float turnSmooth = 0.6f;
    public Vector2 pauseTime = new Vector2(1.5f, 5f);

    [Header("Follow (optional)")]
    public Transform leader;                // mother duck or player
    public float followDistance = 1.2f;
    public float sideOffset = 0.4f;

    [Header("Body language")]
    public float turnLean = 0.15f;
    public float maxLean = 15f;
    public float speedPitch = 4f;

    [Header("Optional parts")]
    public Transform head;
    public Transform tail;

    [Header("Effects (optional)")]
    public ParticleSystem ripples;          // child particle system at the waterline
    public TrailRenderer wake;              // trail at the back of the duck
    public AudioSource audioSource;
    public AudioClip[] peeps;
    public Vector2 peepInterval = new Vector2(5f, 12f);

    Vector3 home;
    Vector3 target;
    float pauseTimer;
    float seed;
    float currentSpeed;
    float yaw;
    float yawVel;
    float turnRoll;
    float pitchLean;
    float speedVariation;

    float idleTimer;
    float dipTimer;
    float headPitch;
    float headYaw;
    float lookYawTarget;
    float peepTimer;

    void Start()
    {
        home = transform.position;
        seed = Random.value * 100f;
        speedVariation = Random.Range(0.85f, 1.15f);
        yaw = transform.eulerAngles.y;
        idleTimer = Random.Range(1f, 3f);
        peepTimer = Random.Range(peepInterval.x, peepInterval.y);
        PickTarget();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        float t = Time.time * waveSpeed + seed;
        float level = waterSurface != null ? waterSurface.position.y : waterLevel;

        // ---- Decide where to go ----
        Vector3 toGoal = Vector3.zero;
        bool moving = false;
        float desiredSpeed = 0f;

        if (leader != null)
        {
            Vector3 goal = leader.position - leader.forward * followDistance
                           + leader.right * sideOffset;
            toGoal = goal - transform.position;
            toGoal.y = 0f;
            float d = toGoal.magnitude;
            if (d > 0.15f)
            {
                moving = true;
                desiredSpeed = Mathf.Clamp(d * 0.8f, 0.1f, swimSpeed * 1.8f);
            }
        }
        else if (wander)
        {
            if (pauseTimer > 0f)
            {
                pauseTimer -= dt;
            }
            else
            {
                toGoal = target - transform.position;
                toGoal.y = 0f;
                if (toGoal.magnitude < 0.3f)
                {
                    pauseTimer = Random.Range(pauseTime.x, pauseTime.y);
                    PickTarget();
                }
                else
                {
                    moving = true;
                    float burst = Mathf.Lerp(0.6f, 1.2f,
                        Mathf.PerlinNoise(Time.time * 0.3f, seed));
                    desiredSpeed = swimSpeed * speedVariation * burst;
                }
            }
        }

        // ---- Turning and speed ----
        if (moving && toGoal.sqrMagnitude > 0.0001f)
        {
            float wanted = Mathf.Atan2(toGoal.x, toGoal.z) * Mathf.Rad2Deg;
            yaw = Mathf.SmoothDampAngle(yaw, wanted, ref yawVel, turnSmooth);
        }
        else
        {
            yawVel = Mathf.Lerp(yawVel, 0f, dt * 5f);
        }

        currentSpeed = Mathf.MoveTowards(currentSpeed, desiredSpeed, acceleration * dt);
        float speedFraction = swimSpeed > 0f ? Mathf.Clamp01(currentSpeed / swimSpeed) : 0f;

        // ---- Position ----
        Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 pos = transform.position + forward * currentSpeed * dt;

        float bob = Mathf.Sin(t) * 0.6f + Mathf.PerlinNoise(t * 0.5f, seed) * 0.4f;
        pos.y = level + floatOffset + bob * waveHeight;
        transform.position = pos;

        // ---- Rotation: waves + lean into turns + nose up when fast ----
        float waveRoll = (Mathf.PerlinNoise(t * 0.7f, seed + 10f) - 0.5f) * 2f * tiltAmount;
        float wavePitch = (Mathf.PerlinNoise(seed + 20f, t * 0.7f) - 0.5f) * 2f * tiltAmount;

        float leanTarget = Mathf.Clamp(-yawVel * turnLean, -maxLean, maxLean);
        turnRoll = Mathf.Lerp(turnRoll, leanTarget, dt * 4f);
        pitchLean = Mathf.Lerp(pitchLean, -speedFraction * speedPitch, dt * 3f);

        transform.rotation = Quaternion.Euler(wavePitch + pitchLean, yaw, waveRoll + turnRoll);

        // ---- Head: look around and dip when idle ----
        if (head != null)
        {
            idleTimer -= dt;
            if (idleTimer <= 0f)
            {
                idleTimer = Random.Range(2f, 6f);
                if (!moving && Random.value < 0.5f)
                    dipTimer = 0.9f;
                else
                    lookYawTarget = Random.Range(-50f, 50f);
            }
            if (dipTimer > 0f) dipTimer -= dt;

            float pitchTarget = dipTimer > 0f
                ? 45f
                : Mathf.Sin(t * 1.5f) * 5f * (0.2f + speedFraction);
            headPitch = Mathf.Lerp(headPitch, pitchTarget, dt * 6f);
            headYaw = Mathf.Lerp(headYaw, moving ? 0f : lookYawTarget, dt * 3f);
            head.localRotation = Quaternion.Euler(headPitch, headYaw, 0f);
        }

        // ---- Tail wiggle, faster when swimming ----
        if (tail != null)
        {
            float wiggle = Mathf.Sin(Time.time * (3f + speedFraction * 4f)) * (6f + speedFraction * 10f);
            tail.localRotation = Quaternion.Euler(0f, wiggle, 0f);
        }

        // ---- Effects ----
        if (ripples != null)
        {
            var em = ripples.emission;
            em.rateOverTime = 1f + speedFraction * 6f;
        }
        if (wake != null)
        {
            wake.emitting = currentSpeed > 0.05f;
        }
        if (audioSource != null && peeps != null && peeps.Length > 0)
        {
            peepTimer -= dt;
            if (peepTimer <= 0f)
            {
                peepTimer = Random.Range(peepInterval.x, peepInterval.y);
                audioSource.pitch = Random.Range(0.9f, 1.1f);
                audioSource.PlayOneShot(peeps[Random.Range(0, peeps.Length)]);
            }
        }
    }

    void PickTarget()
    {
        Vector2 r = Random.insideUnitCircle * wanderRadius;
        target = home + new Vector3(r.x, 0f, r.y);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(Application.isPlaying ? home : transform.position, wanderRadius);
    }
}